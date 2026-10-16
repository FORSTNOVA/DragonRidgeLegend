// _verify_save_roundtrip.js — 存档读写往返测试（阶段 2.8）
// 背景：test_full_flow.js 读的是 AppData 里的真实 Slot_1，其"主线链/城镇解锁"
// 项反映的是玩家通关进度（当前 Lv.4 未通关），每次全量回归都被误读为告警。
// 本测试用内存版 gameAPI 桩替代真实 Electron 通道，验证存档管线本身的
// 数据完整性——写进去什么、读出来就必须是什么，与真实存档无关。
//
// 验证点：
//   1. saveGame → loadGame 逐字段深比较（hero/storyState/schedule/npcRelations）
//   2. 同槽位覆盖写：读到的是新数据
//   3. listSaves / deleteSave 语义正确
//   4. saveGlobal / loadGlobal（成就/设置等跨槽数据）往返一致
//   5. packHeroData / unpackHeroData 英雄序列化往返无损
//   6. saveGame 后 currentSlot 正确设置（自动存档修复的守卫条件）

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 存档读写往返测试（阶段 2.8）');
console.log('========================================');

// ── 桩环境：内存版 Electron gameAPI（不触碰真实 AppData）──
global.window = global;
require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载

function deepCopy(o) { return JSON.parse(JSON.stringify(o)); }
const saves = new Map();
const globals = new Map();
window.gameAPI = {
  saveGame: async (slot, data) => { saves.set(slot, deepCopy(data)); return true; },
  loadGame: async (slot) => deepCopy(saves.get(slot) || null),
  listSaves: async () => Array.from(saves.keys()),
  deleteSave: async (slot) => { saves.delete(slot); return true; },
  saveGlobal: async (key, data) => { globals.set(key, deepCopy(data)); },
  loadGlobal: async (key) => deepCopy(globals.get(key) || null),
};

function loadClass(file, className) {
  const code = fs.readFileSync(path.join(__dirname, '..', file), 'utf-8');
  return new Function(code + '\n;return ' + className + ';')();
}
const SaveManager = loadClass('src/engine/save_manager.js', 'SaveManager');
const mgr = new SaveManager();
check('SaveManager 实例创建（gameAPI 短路不触碰 IndexedDB）', mgr && mgr.currentSlot === -1);

// ── 构造全字段游戏状态 ──
function makeState() {
  return {
    version: 1,
    hero: {
      name: '测试勇者', level: 7, hp: 233, maxHp: 300, xp: 1234, gold: 5678,
      stats: { STR: 12.5, AGI: 8, CON: 15, INT: 20, CHA: 6, WIL: 10 },
      weapon: { key: 'weapon_hero_blade', nameKey: 'w_hb', atk: 99 },
      armor: null,
      potions: 3, talents: ['talent_a', 'talent_b'],
      blessingStacks: 2
    },
    storyState: { woods_entered: true, boss_defeated: false, _zoneClearedEnemies: { woods: ['狼', '熊'] } },
    scheduleState: { fatigue: 42, mood: 77, actionPoints: 5, week: 3 },
    npcRelations: { elena: 55, elder: 20 },
    currentTown: 'ashford',
    achievements: null
  };
}
const eq = (a, b) => JSON.stringify(a) === JSON.stringify(b);

(async () => {
  // ── 1. saveGame → loadGame 逐字段往返 ──
  const state = makeState();
  const okSave = await mgr.saveGame(0, state);
  check('saveGame 返回 true', okSave === true);
  check('saveGame 后 currentSlot=0（自动存档守卫条件）', mgr.currentSlot === 0);
  const loaded = await mgr.loadGame(0);
  check('loadGame 读到对象', loaded && typeof loaded === 'object');
  check('hero 往返无损', loaded && eq(loaded.hero, state.hero));
  check('storyState 往返无损（含嵌套数组）', loaded && eq(loaded.storyState, state.storyState));
  check('scheduleState 往返无损', loaded && eq(loaded.scheduleState, state.scheduleState));
  check('npcRelations 往返无损', loaded && eq(loaded.npcRelations, state.npcRelations));

  // ── 2. 同槽位覆盖写 ──
  const state2 = makeState();
  state2.hero.level = 9;
  state2.currentTown = 'boulder';
  await mgr.saveGame(0, state2);
  const loaded2 = await mgr.loadGame(0);
  check('覆盖写后读到新数据（level 9）', loaded2 && loaded2.hero.level === 9, loaded2 && loaded2.hero.level);
  check('覆盖写后读到新数据（boulder）', loaded2 && loaded2.currentTown === 'boulder');

  // ── 3. listSaves / deleteSave ──
  await mgr.saveGame(1, makeState());
  await mgr.saveGame(2, makeState());
  const list = await mgr.listSaves();
  check('listSaves 含 0/1/2 三槽', list && list.includes(0) && list.includes(1) && list.includes(2), JSON.stringify(list));
  await mgr.deleteSave(1);
  const list2 = await mgr.listSaves();
  check('deleteSave 后槽位 1 消失', list2 && !list2.includes(1) && list2.includes(0));
  const gone = await mgr.loadGame(1);
  check('删除槽位 loadGame 返回 null', gone === null);

  // ── 4. saveGlobal / loadGlobal ──
  await mgr.saveGlobal('achievements', { first_boss: { earned: true }, kill_count: { earned: false } });
  const ach = await mgr.loadGlobal('achievements');
  check('global 往返无损', ach && ach.first_boss && ach.first_boss.earned === true && ach.kill_count.earned === false);
  const missing = await mgr.loadGlobal('never_set_key');
  check('未设置的 global 返回 null', missing === null);

  // ── 5. packHeroData / unpackHeroData 往返 ──
  // 语义说明：pack 存 weaponKey/armorKey（不含装备对象本身），unpack 恒回 null——
  // 装备还原是 core.js loadGame 的职责（Config.getByKey 重建），此处验证 pack 侧 key 无损。
  const hero = makeState().hero;
  hero.maxHp = 300; hero.hp = 233;
  const packed = mgr.packHeroData(hero);
  const unpacked = mgr.unpackHeroData(packed);
  check('英雄序列化往返：数值字段无损', eq(unpacked.stats, hero.stats) && unpacked.level === hero.level && unpacked.gold === hero.gold);
  check('pack 侧 weaponKey 无损（还原归 core.loadGame）', packed.weaponKey === 'weapon_hero_blade', String(packed.weaponKey));
  check('unpack 武器为 null（设计如此，等 core 层还原）', unpacked.weapon === null);
  check('英雄序列化往返：数组字段保留', Array.isArray(unpacked.talents) && unpacked.talents.length === 2);

  console.log(details.join('\n'));
  console.log('----------------------------------------');
  console.log('PASS: ' + pass + '  FAIL: ' + fail);
  process.exit(fail > 0 ? 1 : 0);
})();
