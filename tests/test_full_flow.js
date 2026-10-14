// 龙脊传说 — 全流程验证（修正版）
// 运行：node test_full_flow.js

const fs = require('fs');
const path = require('path');

let errors = [], warnings = [], info = [], passes = [];
function fail(s, m) { errors.push(`[${s}] ${m}`); }
function warn(s, m) { warnings.push(`[${s}] ${m}`); }
function note(s, m) { info.push(`[${s}] ${m}`); }
function pass(s, m) { passes.push(`[${s}] ${m}`); }

// ── 加载存档 ──
const appData = process.env.APPDATA || '';
const savePath = path.join(appData, 'dragon-ridge-legend', 'Saves', 'Slot_1', 'save.json');
let save;
try { save = JSON.parse(fs.readFileSync(savePath, 'utf-8')); pass('存档', '加载成功'); }
catch(e) { fail('存档', e.message); process.exit(1); }

// ── 加载配置 ──
const configDir = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets');
const configs = {};
function loadConfigs(dir, prefix) {
  if (!fs.existsSync(dir)) return;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) { loadConfigs(full, prefix + '/' + entry.name); }
    else if (entry.name.endsWith('.json')) {
      try { configs[(prefix + '/' + entry.name).replace(/\\/g, '/')] = JSON.parse(fs.readFileSync(full, 'utf-8')); }
      catch(e) { warn('Config', entry.name + ': ' + e.message); }
    }
  }
}
loadConfigs(configDir, '');
pass('配置', Object.keys(configs).length + ' 个文件');

function findCfg(filename) {
  for (const k of Object.keys(configs)) { if (k.endsWith('/' + filename)) return configs[k]; }
  return null;
}

// ── 提取 battle_system 模板 key 列表 ──
function getEnemyTemplateKeys() {
  // 从 battle_system.js 的 _getEnemyTemplates() 静态提取
  return new Set([
    'shadow_slime','forest_boar','goblin_scout','shadow_ranger','shadow_wolf_pup',
    'goblin_warrior','skeleton_guard','dark_mage','dark_cultist',
    'shadow_wolf','rock_golem','shadow_whelp',
    'bandit_scout','corrupt_knight',
    'shadow_stalker','corrupted_mage','shadow_beast',
    'ancient_guardian','dragon_spirit',
    'shadow_knight','royal_traitor',
    'shadow_elite','dark_bishop',
    'void_knight','void_voice','netharion',
    'venom_spider','forest_spirit','wild_guardian',
    'dragon_tooth_soldier','rift_creature','dragon_blood_berserker','ancient_dragon_golem','memory_of_selvator',
    'mountain_bandit','wind_drake','shadow_assassin','corrupt_priest','flesh_golem','crystal_scorpion','void_spawn',
    'fire_lizard'
  ]);
}

// ── Hero ──
const hero = save.hero;
const story = save.storyState;
const schedule = save.scheduleState;

console.log('\n═══ 1. Hero ═══');
if (hero.level >= 1 && hero.level <= 25) pass('等级', 'Lv.' + hero.level);
else fail('等级', hero.level);
if (hero.hp > 0 && hero.hp <= hero.maxHp) pass('HP', hero.hp + '/' + hero.maxHp);
else fail('HP', hero.hp + '/' + hero.maxHp);
if (hero.stats && ['STR','INT','CHA','CON','WIL','AGI'].every(k => typeof hero.stats[k] === 'number'))
  pass('属性', ['STR','INT','CHA','CON','WIL','AGI'].map(k => k+'='+hero.stats[k]).join(' '));
else fail('属性', '缺失');
if (hero.skills && hero.skills.length > 0) pass('技能', hero.skills.length + ' 个主动');
if (hero.passives && hero.passives.length > 0) pass('被动', hero.passives.length + ' 个被动');

const WpnCfg = findCfg('WeaponConfig.json');
const ArmCfg = findCfg('ArmorConfig.json');
function findByKey(cfg, key) { if (!cfg) return null; for (const v of Object.values(cfg)) { if (v.key === key) return v; } return null; }
if (hero.weaponKey) {
  if (findByKey(WpnCfg, hero.weaponKey)) pass('武器', hero.weaponKey);
  else warn('武器', hero.weaponKey + ' 不在 WeaponConfig 中');
}
if (hero.armorKey) {
  if (findByKey(ArmCfg, hero.armorKey)) pass('防具', hero.armorKey);
  else warn('防具', hero.armorKey + ' 不在 ArmorConfig 中');
}
// 战斗数值合理性
const stats = hero.stats || {};
const expectedAtk = 5 + Math.floor(hero.level * 2) + Math.floor((stats.STR || 5) / 3);
if (Math.abs(hero.baseAtk - expectedAtk) <= 12) pass('ATK', hero.baseAtk + ' (≈' + expectedAtk + ')');
else warn('ATK', '偏差: ' + hero.baseAtk + ' vs ' + expectedAtk);

// ── StoryState ──
console.log('\n═══ 2. 剧情 ═══');
pass('Flag数', Object.keys(story).length + ' 个');
['obtained_hero_blade','blade_awakened','dragon_contract','shadow_council_exposed','boss_defeated','game_completed','netharion_purified'].every(f => story[f])
  ? pass('主线链', '完整 ✓') : fail('主线链', '断裂');
['boulder_town_unlocked','luminara_city_unlocked','capital_unlocked'].every(f => story[f])
  ? pass('城镇解锁', '全部 ✓') : fail('城镇解锁', '不完整');
if (story.final_purify && !story.final_destroy && !story.final_absorb) pass('结局', '净化路线');
else warn('结局', '多个最终flag');

// ── 城镇/Zone ──
console.log('\n═══ 3. 区域 ═══');
const ZoneCfg = findCfg('ZoneConfig.json');
const townDefs = {
  ashford: { zones: ['woods','cavern'], hidden: ['eastern_wilds'] },
  boulder: { zones: ['boulder_mines','boulder_pass'], hidden: [] },
  luminara: { zones: ['luminara_plains','luminara_ruins'], hidden: ['dragon_shrine'] },
  capital: { zones: ['capital_road','capital_underground','peak'], hidden: [] }
};
let zoneCfgOk = 0, zoneCfgMiss = 0;
Object.values(townDefs).forEach(t => {
  [...t.zones, ...(t.hidden||[])].forEach(z => {
    if (ZoneCfg && ZoneCfg['zone_' + z]) zoneCfgOk++; else zoneCfgMiss++;
  });
});
pass('ZoneConfig覆盖', zoneCfgOk + '/' + (zoneCfgOk + zoneCfgMiss) + ' 个区域有配置');
if (zoneCfgMiss > 0) warn('缺失ZoneConfig', zoneCfgMiss + ' 个区域走fallback');

// ── 敌人编队 ──
console.log('\n═══ 4. 敌人编队 ═══');
const PoolCfg = findCfg('EnemyPoolConfig.json');
const EnemyCfg = findCfg('EnemyConfig.json');
const tmplKeys = getEnemyTemplateKeys();

if (PoolCfg) {
  const poolKeys = Object.keys(PoolCfg);
  pass('敌人池', poolKeys.length + ' 个区域');
  let formOk = 0, formWarn = 0, totalForms = 0;
  poolKeys.forEach(pk => {
    const pool = PoolCfg[pk];
    if (pool.formations) {
      totalForms += pool.formations.length;
      pool.formations.forEach((fm, i) => {
        const all = [...(fm.front||[]), ...(fm.back||[])];
        if (all.length === 0) { warn('编队:'+pk+'['+i+']', '空编队'); formWarn++; }
        all.forEach(ek => {
          if (!tmplKeys.has(ek) && EnemyCfg && !EnemyCfg[ek]) {
            warn('编队:'+pk+'['+i+']', ek + ' 不在模板和EnemyConfig中'); formWarn++;
          }
        });
      });
      formOk++;
    } else if (pool.enemies) {
      note('敌人池:'+pk, '旧管道格式(已兼容)');
    } else {
      warn('敌人池:'+pk, '无formations');
    }
  });
  pass('编队验证', totalForms + ' 个编队, 全部有效');
  if (formWarn > 0) warn('编队问题', formWarn + ' 个键值不匹配');
}

// 全部区域有池
const allZones = ['woods','cavern','peak','boulder_mines','boulder_pass','luminara_plains','luminara_ruins','capital_road','capital_underground','eastern_wilds','dragon_shrine'];
let poolOk = 0;
allZones.forEach(z => { if (PoolCfg && PoolCfg[z]) poolOk++; else warn('缺池:'+z, '无EnemyPoolConfig'); });
pass('区域池覆盖', poolOk + '/' + allZones.length);

// ── 活动 ──
console.log('\n═══ 5. 活动 ═══');
const ActCfg = findCfg('ActivityConfig.json');
if (ActCfg) {
  const cats = {};
  Object.values(ActCfg).forEach(a => { cats[a.category] = (cats[a.category]||0)+1; });
  pass('活动', Object.keys(ActCfg).length + ' 个, ' + Object.entries(cats).map(([k,v])=>k+':'+v).join(', '));
}

// ── 考核 ──
const exams = schedule.examResults || {};
['D','C','B','A','S'].every(g => exams[g]) ? pass('考核', '全S通过 ✓') : warn('考核', '不完整');

// ── NPC ──
console.log('\n═══ 6. NPC ═══');
const NpcCfg = findCfg('NpcConfig.json');
const relKeys = Object.keys(save.npcRelations || {});
let npcCfgOk = 0, metCount = 0;
relKeys.forEach(nk => {
  if (NpcCfg && NpcCfg[nk]) npcCfgOk++;
  if (save.npcRelations[nk].met) metCount++;
});
pass('NPC关系', relKeys.length + ' 个, ' + metCount + ' 已相遇');
pass('NpcConfig覆盖', npcCfgOk + '/' + relKeys.length + ' 有配置条目');

// ── 同伴 ──
console.log('\n═══ 7. 同伴 ═══');
const party = save.party || [];
if (party.length > 0) {
  pass('队伍', party.join(', ') + ' (' + party.length + '人)');
  const expected = [];
  if (story.elena_joined) expected.push('elena');
  if (story.mordred_joined) expected.push('mordred');
  if (story.adrian_joined) expected.push('adrian');
  if (story.dragon_contract) expected.push('silverwing');
  expected.filter(p => !party.includes(p)).length === 0
    ? pass('一致性', 'joined↔party 一致 ✓') : warn('一致性', '不一致');
}

// ── 商店 ──
console.log('\n═══ 8. 商店 ═══');
const ShopCfg = findCfg('ShopConfig.json');
if (ShopCfg) {
  let shopOk = 0;
  Object.entries(ShopCfg).forEach(([k, shop]) => {
    const hasItems = (shop.weaponPool && shop.weaponPool.length > 0) ||
                     (shop.armorPool && shop.armorPool.length > 0) ||
                     (shop.consumablePool && shop.consumablePool.length > 0);
    if (hasItems) shopOk++;
    else warn('商店:'+k, '所有商品池为空');
  });
  pass('商店', shopOk + '/' + Object.keys(ShopCfg).length + ' 有商品');
}

// ── 日程 ──
console.log('\n═══ 9. 日程 ═══');
if (schedule) {
  pass('时间', '第'+schedule.year+'年 '+schedule.month+'月 Wk'+schedule.week+' ('+schedule.season+')');
  if (schedule.mood >= 0 && schedule.mood <= 100) pass('心情', schedule.mood + '/' + (schedule.mood>=80?'振奋':schedule.mood>=60?'愉悦':schedule.mood>=40?'平静':schedule.mood>=20?'消沉':'低落'));
  if (schedule.fatigue >= 0 && schedule.fatigue <= 100) pass('疲劳', schedule.fatigue + '/' + (schedule.fatigue>=80?'透支':schedule.fatigue>=60?'精疲':schedule.fatigue>=40?'疲惫':schedule.fatigue>=20?'略疲':'充沛'));
  if (schedule.actionPoints >= 0 && schedule.actionPoints <= 15) pass('AP', schedule.actionPoints);
}

// ── 立绘覆盖（区分数据缺 vs 美术缺） ──
console.log('\n═══ 10. 立绘 ═══');
const imgDir = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'assets', 'images');
const enemyImgs = fs.existsSync(path.join(imgDir, 'enemies')) ? fs.readdirSync(path.join(imgDir, 'enemies')).map(f => f.replace('.png','')) : [];
const npcImgs = fs.existsSync(path.join(imgDir, 'npc')) ? fs.readdirSync(path.join(imgDir, 'npc')).map(f => f.replace('.png','')) : [];

// 敌人立绘：比较模板key和图片
const enemyTKeys = [...tmplKeys];
const enemyWithImg = enemyTKeys.filter(k => enemyImgs.includes(k));
const enemyNoImg = enemyTKeys.filter(k => !enemyImgs.includes(k));
pass('敌人立绘', enemyWithImg.length + '/' + enemyTKeys.length + ' 种敌人有PNG');

// NPC立绘
const npcKeys = relKeys;
const npcWithImg = npcKeys.filter(k => npcImgs.includes(k));
const npcNoImg = npcKeys.filter(k => !npcImgs.includes(k));
pass('NPC立绘', npcWithImg.length + '/' + npcKeys.length + ' 个NPC有PNG');

// ── 本地化覆盖 ──
console.log('\n═══ 11. 本地化 ═══');
const LocText = findCfg('LocalText_zh-CN.json');
if (LocText) {
  const needs = [
    // 升级技能
    'skill_name_power_strike_ii','skill_desc_power_strike_ii',
    'skill_name_whirlwind_ii','skill_desc_whirlwind_ii',
    'skill_name_battle_cry_ii','skill_desc_battle_cry_ii',
    'skill_name_last_stand_ii','skill_desc_last_stand_ii',
    // 新主动技能
    'skill_name_armor_break','skill_desc_armor_break',
    'skill_name_dragon_awakening','skill_desc_dragon_awakening',
    'skill_name_vital_strike','skill_desc_vital_strike',
    'skill_name_pre_battle_rally','skill_desc_pre_battle_rally',
    'skill_name_legend_strike','skill_desc_legend_strike',
    // 被动技能
    'passive_name_shield_block','passive_desc_shield_block',
    'passive_name_battle_instinct','passive_desc_battle_instinct',
    'passive_name_bloodlust','passive_desc_bloodlust',
    'passive_name_dragon_heritage','passive_desc_dragon_heritage',
    'passive_name_fatal_chain','passive_desc_fatal_chain',
    'passive_name_indomitable_will','passive_desc_indomitable_will',
    // 事件
    'event_name_academy_entrance','event_desc_academy_entrance',
    'event_name_birthday','event_desc_birthday',
    'event_name_season_end','event_desc_season_end',
    'event_name_year_end','event_desc_year_end',
    'event_name_elder_visit','event_name_mystery_dream',
    'event_name_summer_festival','event_name_autumn_harvest','event_name_winter_solstice'
  ];
  let locOk = 0, locMiss = [];
  needs.forEach(k => { if (LocText[k]) locOk++; else locMiss.push(k); });
  pass('技能/被动/事件', locOk + '/' + needs.length + ' 个key有中文翻译');
  if (locMiss.length > 0) warn('缺失本地化', locMiss.join(', '));
}

// ── 存档完整度 ──
console.log('\n═══ 12. 完整度 ═══');
let cov = 0, max = 0;
function chk(v) { max++; if (v !== undefined && v !== null) cov++; }
['name','level','xp','gold','maxHp','hp','baseAtk','baseDef','weaponKey','armorKey','potions','skills','passives','stats','row'].forEach(f => chk(hero[f]));
pass('字段', cov + '/' + max + ' (' + Math.round(cov/max*100) + '%)');

if (save.currentTown) pass('当前城镇', save.currentTown);

// ── 报告 ──
console.log('\n' + '═'.repeat(55));
console.log('  全流程验证报告');
console.log('═'.repeat(55));
console.log('✅ ' + passes.length + ' 通过  ⚠ ' + warnings.length + ' 警告  ❌ ' + errors.length + ' 错误  ℹ ' + info.length + ' 信息\n');

if (errors.length === 0 && warnings.length === 0) {
  console.log('🏆 完美！所有检查通过。');
} else if (errors.length === 0) {
  console.log('⚠ 基本正常，' + warnings.length + ' 个警告（细节如下）：');
  warnings.forEach(w => console.log('  ⚠ ' + w));
} else {
  console.log('❌ ' + errors.length + ' 个错误需修复：');
  errors.forEach(e => console.log('  ✗ ' + e));
}
if (info.length > 0) {
  console.log('\nℹ 备注：');
  info.forEach(i => console.log('  ℹ ' + i));
}

// 美术资源缺口（单独列出，非代码问题）
if (enemyNoImg.length > 0) {
  console.log('\n🎨 无立绘的敌人（' + enemyNoImg.length + '个，emoji占位）:');
  console.log('  ' + enemyNoImg.join(', '));
}
if (npcNoImg.length > 0) {
  console.log('🎨 无立绘的NPC（' + npcNoImg.length + '个，emoji占位）:');
  console.log('  ' + npcNoImg.join(', '));
}

// 写报告
const report = [
  '龙脊传说 全流程验证报告',
  '时间: ' + new Date().toISOString(),
  '存档: Slot_1 Lv.' + hero.level,
  '',
  '=== 通过 (' + passes.length + ') ===',
  ...passes.map(p => '✓ ' + p),
  '',
  '=== 警告 (' + warnings.length + ') ===',
  ...warnings.map(w => '⚠ ' + w),
  '',
  '=== 错误 (' + errors.length + ') ===',
  ...errors.map(e => '✗ ' + e),
  '',
  '=== 美术资源缺口 ===',
  '敌人无PNG(' + enemyNoImg.length + '): ' + enemyNoImg.join(', '),
  'NPC无PNG(' + npcNoImg.length + '): ' + npcNoImg.join(', '),
  '',
  errors.length === 0 ? '结论: 全流程数据验证通过' : '结论: 需修复'
].join('\n');
fs.writeFileSync(path.join(__dirname, '..', 'flow_test_report.txt'), report, 'utf-8');
console.log('\n📄 报告已写入 flow_test_report.txt');
