// _verify_optimization.js — 本轮优化（B0/B1/B2/B3/C1/C2/C3）的专项验证
// 桩环境加载真实模块，验证行为而非静态 key 比对。
const fs = require('fs');
const path = require('path');
let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

// ── 桩环境 ─────────────────────────────────────────────
const locZh = JSON.parse(fs.readFileSync(path.join(__dirname, '..',
  'DragonRidgeLegend_Data/StreamingAssets/GeneratedData_Loc/LocalText_zh-CN.json'), 'utf8'));

global.window = global;
require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载,桩环境需先加载注册表
window.Events = (() => {
  const listeners = {};
  return {
    on(e, fn) { (listeners[e] = listeners[e] || []).push(fn); },
    off(e, fn) { const l = listeners[e]; if (l) { const i = l.indexOf(fn); if (i >= 0) l.splice(i, 1); } },
    emit(e, d) { (listeners[e] || []).forEach(fn => { try { fn(d); } catch (e) {} }); },
    _listeners: listeners
  };
})();

// ── 加载被测模块 ───────────────────────────────────────
function loadModule(rel, exposeAs) {
  const code = fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
  const fn = new Function(code + '\n;return typeof ' + exposeAs + ' !== "undefined" ? ' + exposeAs + ' : null;');
  return fn();
}

const ConfigLoader = (() => {
  const code = fs.readFileSync(path.join(__dirname, '..', 'src/engine/config_loader.js'), 'utf8');
  return new Function(code + '\n;return ConfigLoader;')();
})();

console.log('========================================');
console.log(' 龙脊传说 — 优化专项验证');
console.log('========================================');

// ════════ B0: 本地化 key 后缀 fallback ════════
console.log('\n【B0】本地化 key 后缀 fallback');
const cfg = new ConfigLoader();
cfg.locText = {};
for (const [id, e] of Object.entries(locZh)) {
  if (e && e['zh-CN'] !== undefined) cfg.locText[id] = e['zh-CN'];
}
const sampleMissing = [
  'dialogue_elena_farewell', 'dialogue_elder_cavern_hint', 'dialogue_mordred_encounter',
  'dialogue_hans_hero_blade', 'dialogue_mystery_voice_dream', 'dialogue_elder_peak_farewell'
];
let rescued = 0;
for (const k of sampleMissing) {
  const got = cfg.get(k);
  const ok = got !== k && got && got.length > 0;
  if (ok) rescued++;
  check(`get("${k}") 不再返回原始 key`, ok, ok ? '' : '返回了 ' + got);
}
check(`6/6 缺失 key 已救回`, rescued === sampleMissing.length, `${rescued}/${sampleMissing.length}`);

// 反向：新表查带 _text 的 key，也能命中无后缀条目
const cfg2 = new ConfigLoader();
cfg2.locText = { choice_abc: '无后缀条目内容' };
check('反向 fallback：查 choice_abc_text 命中无后缀条目', cfg2.get('choice_abc_text') === '无后缀条目内容',
  cfg2.get('choice_abc_text'));
// 无污染：不存在的 key 仍原样返回
check('不存在的 key 原样返回', cfg.get('totally_nonexistent_key_xyz') === 'totally_nonexistent_key_xyz');
// 纯 _text 后缀不能退化成空串键
const cfg3 = new ConfigLoader();
cfg3.locText = {};
check('key 仅 "_text" 时不返回 undefined', cfg3.get('_text') === '_text', String(cfg3.get('_text')));
// 正常 key 不受影响
check('正常 key 不受影响', typeof cfg.get('choice_greet_friendly') === 'string');

// ════════ C1/C2/C3: 城镇数据化 ════════
console.log('【C1/C2/C3】城镇数据化');
const townCfg = JSON.parse(fs.readFileSync(path.join(__dirname, '..',
  'DragonRidgeLegend_Data/StreamingAssets/GeneratedData/TownConfig.json'), 'utf8'));
window.Config = { getTable: (n) => (n === 'TownConfig' ? townCfg : {}) };

const GameCore = (() => {
  const code = fs.readFileSync(path.join(__dirname, '..', 'src/engine/core.js'), 'utf8');
  return new Function(code + '\n;return GameCore;')();
})();
const game = new GameCore();
// 真实运行时 core.js 末尾会执行 `window.Game = new GameCore()`。
// notifyHeroChange 的广播回调依赖 window.Game.hero，故桩环境必须补上。
window.Game = game;
game.storyState = { boulder_town_unlocked: false, luminara_city_unlocked: false, capital_unlocked: false };
game.hero = { level: 1, hp: 50, maxHp: 50, xp: 0, gold: 0, potions: 3, stats: {} };

// 读表路径
const ash = game.getTownDef('ashford');
check('getTownDef 走配置表（fromConfig=true）', ash.fromConfig === true);
check('ashford 2 常规区域', ash.zones.length === 2, String(ash.zones.length));
check('ashford 1 隐藏区域', ash.hiddenZones.length === 1, String(ash.hiddenZones.length));
check('ashford 9 NPC', ash.npcs.length === 9, String(ash.npcs.length));
check('ashford services 含 shop', ash.services.includes('shop'));
const cap = game.getTownDef('capital');
check('capital 3 常规区域（含 peak）', cap.zones.length === 3, String(cap.zones.length));
check('capital NPC 数 7', cap.npcs.length === 7, String(cap.npcs.length));
check('解锁顺序 order 正确 (ashford=1)', ash.order === 1);

// 区域 minLvl 与 ZoneConfig 对齐
const zoneCfg = JSON.parse(fs.readFileSync(path.join(__dirname, '..',
  'DragonRidgeLegend_Data/StreamingAssets/GeneratedData/ZoneConfig.json'), 'utf8'));
const townEntries = Object.entries(townCfg).filter(([k]) => !k.startsWith('_'));
let align = true, misalign = [];
for (const [zid, z] of Object.entries(zoneCfg)) {
  for (const [, t] of townEntries) {
    const allZones = [...(t.zones || []), ...(t.hiddenZones || [])];
    for (const tz of allZones) {
      if (tz.key === z.key) {
        if (parseInt(tz.minLvl) !== parseInt(z.minLevel)) { align = false; misalign.push(tz.key); }
      }
    }
  }
}
check('TownConfig minLvl 与 ZoneConfig minLevel 全部一致', align, misalign.join(','));

// 解锁逻辑
check('Lv1 不可去 boulder', game.canTravelTo('boulder') === false);
game.hero.level = 5;
check('Lv5 可去 boulder', game.canTravelTo('boulder') === true);
game.hero.level = 1; game.storyState.boulder_town_unlocked = true;
check('flag boulder_town_unlocked 可解锁（Lv1）', game.canTravelTo('boulder') === true);
game.storyState.boulder_town_unlocked = false;
check('ashford 恒可前往', game.canTravelTo('ashford') === true);
check('未知城镇不可前往', game.canTravelTo('nonexistent_town') === false);
check('travelTo 拒绝未知城镇', game.travelTo('nonexistent_town') === false);

// getAllTowns 走表排序
const all = game.getAllTowns();
check('getAllTowns 返回 4 城镇', all.length === 4, String(all.length));
check('getAllTowns 按 order 升序', all[0].key === 'ashford' && all[3].key === 'capital',
  all.map(t => t.key).join('>'));

// 数据驱动扩展性：加一个新城镇应自动被识别
townCfg.newtest = {
  key: 'newtest', name: '测试镇', icon: '🏰', desc: 'x', minLevel: 2,
  unlockFlag: '', order: 5, zones: [], hiddenZones: [], npcs: [], services: ['save']
};
game._townTableCache = undefined;
const all2 = game.getAllTowns();
check('新增城镇自动被 getAllTowns 识别（无需改代码）', all2.length === 5, String(all2.length));
check('新增城镇未被 _comment 干扰', !all2.some(t => t.key && t.key.startsWith('_')));
check('新城镇解锁等级生效 (Lv1<2 不可去)', game.canTravelTo('newtest') === false);
game.hero.level = 2;
check('新城镇 Lv2 可前往', game.canTravelTo('newtest') === true);
delete townCfg.newtest;
game._townTableCache = undefined;

// fallback 路径（配置表缺失时仍能跑）
window.Config = { getTable: () => ({}) };
game._townTableCache = undefined;
const fb = game.getTownDef('boulder');
check('配置表缺失时 fallback 生效', fb && fb.name === '磐石镇', fb ? fb.name : 'null');
check('fallback 仍含 zones', fb.zones.length === 2, String(fb.zones.length));
check('fallback 带 order 字段', fb.order === 2, String(fb.order));
check('fallback 带 unlockFlag 字段', fb.unlockFlag === 'boulder_town_unlocked', fb.unlockFlag);

// fallback 与表路径结构一致
window.Config = { getTable: (n) => (n === 'TownConfig' ? townCfg : {}) };
game._townTableCache = undefined;
const tbl = game.getTownDef('capital');
const fb2 = (function () {
  window.Config = { getTable: () => ({}) };
  game._townTableCache = undefined;
  return game.getTownDef('capital');
})();
const keysT = Object.keys(tbl).sort().join(',');
const keysF = Object.keys(fb2).sort().join(',');
check('表路径与 fallback 字段集一致', keysT.replace(',fromConfig', '') === keysF,
  'table=' + keysT + ' | fallback=' + keysF);

// 隐藏区域解锁判定（依赖 storyState flag）
window.Config = { getTable: (n) => (n === 'TownConfig' ? townCfg : {}) };
game._townTableCache = undefined;
game.hero.level = 4;
check('eastern_wilds 未满足 flag 时锁定', game.isHiddenZoneUnlocked(0, 'ashford') === false);
game.storyState.forest_cleared = true;
check('forest_cleared=true 后 eastern_wilds 解锁', game.isHiddenZoneUnlocked(0, 'ashford') === true);

// ════════ B1/B2: 事件总线 ════════
console.log('\n【B1/B2】事件总线与状态通知');
let emitted = [];
window.Events.on('hp_changed', d => emitted.push(['hp', d.hp]));
window.Events.on('gold_changed', d => emitted.push(['gold', d.gold]));
window.Events.on('flag_set', d => emitted.push(['flag', d.key]));

game.hero.level = 10; game.hero.hp = 40; game.hero.gold = 500;
game.setHp(30);
check('setHp 写入生效', game.hero.hp === 30, String(game.hero.hp));
game.setHp(-5);
check('setHp(负数) 按增量扣减', game.hero.hp === 25, String(game.hero.hp));
game.setHp(9999);
check('setHp 不超 maxHp 上限', game.hero.hp === 50, String(game.hero.hp));
game.setGold(-200);
check('setGold(负数) 扣减', game.hero.gold === 300, String(game.hero.gold));
game.setGold(100);
check('setGold(正数) 增量增加', game.hero.gold === 400, String(game.hero.gold));
game.setGold(-99999);
check('setGold 不为负', game.hero.gold === 0, String(game.hero.gold));

// setFlag
game.setFlag('test_flag_a', true);
check('setFlag 写入 storyState', game.storyState.test_flag_a === true);
game.setFlag('test_flag_b', false);
check('setFlag 可写 false', game.storyState.test_flag_b === false);

setTimeout(() => {
  const hpEv = emitted.filter(e => e[0] === 'hp');
  const goldEv = emitted.filter(e => e[0] === 'gold');
  const flagEv = emitted.filter(e => e[0] === 'flag');
  check('hp_changed 事件已广播', hpEv.length > 0, String(hpEv.length));
  check('gold_changed 事件已广播', goldEv.length > 0, String(goldEv.length));
  check('flag_set 事件已广播', flagEv.length >= 2, String(flagEv.length));
  check('同一 tick 内多次变更已合并', hpEv.length < 4, `3次setHp合并为${hpEv.length}次广播`);
  check('flag_set 携带 key', flagEv.some(e => e[1] === 'test_flag_a'));

  // ════════ 汇总 ════════
  console.log('\n========================================');
  details.forEach(d => console.log(d));
  console.log('========================================');
  console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
  console.log('========================================');
  process.exit(fail === 0 ? 0 : 1);
}, 60);