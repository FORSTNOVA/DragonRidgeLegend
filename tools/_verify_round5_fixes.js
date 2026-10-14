// _verify_round5_fixes.js — 第五轮修复验证（2026-08-21）
// 运行：node _verify_round5_fixes.js
// 验证本轮修复的关键语义（技能遮蔽合并 / 首入剧情时序 / 别名 / achievement 触发 /
// 故事战斗节点跳过 / 自动存档槽位 / AP 校验 / 随机事件消费 / oncePerBattle 重置）

const fs = require('fs');
const path = require('path');
const vm = require('vm');

const ROOT = path.join(__dirname, '..');
let passCount = 0, failCount = 0;
const failures = [];
function assert(cond, msg) {
  if (cond) { passCount++; console.log('  ✓ ' + msg); }
  else { failCount++; failures.push(msg); console.log('  ✗ ' + msg); }
}

// ── 最小 window/DOM 桩 ──
function makeElement() {
  return {
    innerHTML: '', style: {}, className: '',
    classList: { remove(){}, add(){} },
    addEventListener(){}, removeEventListener(){},
    appendChild(){}, insertBefore(){}, getBoundingClientRect(){ return {left:0,top:0,width:10,height:10}; },
    querySelectorAll(){ return []; }, querySelector(){ return null; }
  };
}
const fakeEl = makeElement();
global.document = {
  getElementById: () => fakeEl,
  createElement: () => makeElement(),
  querySelector: () => null,
  querySelectorAll: () => [],
  body: makeElement()
};
global.requestAnimationFrame = () => 0;
global.cancelAnimationFrame = () => {};
global.window = global;
global.localStorage = { getItem(){return null;}, setItem(){}, removeItem(){} };
global.indexedDB = undefined; // 触发 SaveMgr 降级分支（测试 gameAPI 分支即可）

// ── 加载配置表 ──
const skillCfg = JSON.parse(fs.readFileSync(path.join(ROOT, 'DragonRidgeLegend_Data/StreamingAssets/GeneratedData/SkillConfig.json'), 'utf8'));
const skillFx = JSON.parse(fs.readFileSync(path.join(ROOT, 'DragonRidgeLegend_Data/StreamingAssets/GeneratedData/SkillEffects.json'), 'utf8'));
const cavernJson = JSON.parse(fs.readFileSync(path.join(ROOT, 'DragonRidgeLegend_Data/StreamingAssets/GeneratedData_Story/StoryGraph/Story_Cavern.json'), 'utf8'));
const forestJson = JSON.parse(fs.readFileSync(path.join(ROOT, 'DragonRidgeLegend_Data/StreamingAssets/GeneratedData_Story/StoryGraph/Story_Forest.json'), 'utf8'));
const cavernStory = Object.values(cavernJson)[0];
const forestStory = Object.values(forestJson)[0];

window.Config = {
  getById: (table, id) => {
    if (table === 'SkillConfig') return skillCfg[id] || null;
    if (table === 'SkillEffects') return skillFx[id] || null;
    return null;
  },
  getTable: (t) => (t === 'SkillConfig' ? skillCfg : {}),
  get: (k) => k,
  getByKey: () => null
};
window.Events = { emit(){} };
window.Game = {
  storyState: {},
  hero: {
    name: '里奥', level: 5, xp: 0, gold: 100,
    hp: 57, maxHp: 57, baseAtk: 12, baseDef: 5,
    weapon: null, armor: null, potions: 3,
    skills: ['skill_power_strike', 'skill_whirlwind', 'skill_battle_cry', 'skill_last_stand'],
    passives: [], talents: [], stats: { STR: 8, INT: 8, CHA: 8, CON: 8, WIL: 8, AGI: 8 },
    row: 'front', atkBuff: 0, stunTurns: 0, poisonTurns: 0, bleedTurns: 0,
    _combatShield: 0, _partyPassives: {}
  },
  scheduleState: { actionPoints: 10, patiencePoints: 3, activitiesDone: [], npcInteractWeek: {}, totalWeeks: 1 },
  npcRelations: {},
  addLog(){}, updateQuest(){}, saveGame(){}
};
window.StatusFX = {
  applyAtkBuff: (t, d, m) => { t.atkBuff = d; t.atkBuffMult = m; },
  applyBleed: (e, d) => { e.bleedTurns = d; },
  applyDefDebuff: () => {}
};
window.BattleSys = {
  inBattle: true,
  currentEnemies: [
    { key: 'shadow_slime', name: '史莱姆', hp: 30, maxHp: 30, atk: 5, def: 1, row: 'front' },
    { key: 'forest_boar', name: '野猪', hp: 40, maxHp: 40, atk: 6, def: 2, row: 'front' }
  ],
  getValidTargets: (tag) => { if (tag === 'aoe') return window.BattleSys.currentEnemies.slice(); return [window.BattleSys.currentEnemies[0]]; },
  getAllAlive: function() { return window.BattleSys.currentEnemies.filter(e => e.hp > 0); },
  calcDamageModifier: () => 1.0,
  getHeroDef: () => 5,
  startScriptedBattle: (key) => { window.__scriptedBattleCalled = key; return null; }
};

function loadEngine(rel) {
  const code = fs.readFileSync(path.join(ROOT, rel), 'utf8');
  vm.runInThisContext(code, { filename: rel });
}
loadEngine('src/engine/skill_system.js');
loadEngine('src/engine/story_engine.js');
loadEngine('src/ui/story_ui.js');
loadEngine('src/engine/save_manager.js');
loadEngine('src/engine/activity_system.js');
loadEngine('src/engine/random_events.js');

console.log('═══ 1. SkillConfig 遮蔽合并（getSkillDef） ═══');
const whirl = window.SkillSys.getSkillDef('skill_whirlwind');
const cry = window.SkillSys.getSkillDef('skill_battle_cry');
const ps = window.SkillSys.getSkillDef('skill_power_strike');
assert(whirl.targetTag === 'aoe', '旋风斩 targetTag 应为 aoe（原被配置遮蔽为 undefined→melee）');
assert(whirl.category === 'active', '旋风斩 category 应补齐为 active');
assert(cry.targetTag === 'self', '战斗怒吼 targetTag 应为 self');
assert(!!whirl.upgradeKey, '升级链 upgradeKey 应补齐（skill_whirlwind_ii）');
assert(ps.effectKey === 'skill_effect_power_strike', '配置的 effectKey 覆盖仍生效');

console.log('═══ 2. 战斗怒吼 self 路径真实生效 ═══');
const cryRes = window.SkillSys.execute('skill_battle_cry', window.Game.hero, null, -1);
assert(cryRes.success === true, '战斗怒吼执行成功');
assert(window.Game.hero.atkBuff === 3 && parseFloat(window.Game.hero.atkBuffMult) === 0.5, '战斗怒吼实际施加 ATK buff（原退化为单体空转）');
assert(cryRes.messages.length > 0 && cryRes.messages[0].text.indexOf('攻击力大幅提升') >= 0, '战斗怒吼有正确反馈文案');

console.log('═══ 3. 旋风斩 AoE 命中全部存活敌人 ═══');
window.BattleSys.currentEnemies[0].hp = 30; window.BattleSys.currentEnemies[1].hp = 40;
const whirlRes = window.SkillSys.execute('skill_whirlwind', window.Game.hero, null, -1);
assert(whirlRes.success === true, '旋风斩执行成功');
assert(window.BattleSys.currentEnemies[0].hp < 30 && window.BattleSys.currentEnemies[1].hp < 40, '旋风斩命中多个敌人（原只打当前目标）');
assert(whirlRes.messages.length >= 2, 'AoE 有多个目标的消息');

console.log('═══ 4. 首入剧情时序（zone_enter|…|first） ═══');
const SE = window.StoryEng;
SE.stories = {
  story_forest: { key: 'story_forest', startNode: 'node_forest_entry', nodes: { node_forest_entry: { type: 'cutscene' } } },
  story_cavern: { key: 'story_cavern', startNode: 'node_cavern_entry', nodes: { node_cavern_entry: { type: 'cutscene' } } },
  story_peak: { key: 'story_peak', startNode: 'node_peak_entry', nodes: { node_peak_entry: { type: 'cutscene' } } },
  scenario_elena: { key: 'scenario_elena', triggerType: 'zone_enter|woods|repeat', startNode: 'node_elena_meet', nodes: { node_elena_meet: { type: 'cutscene' } } }
};
// 修复后的时序：先触发、后置标志
delete window.Game.storyState.woods_entered;
const firstNode = SE.triggerByType('zone_enter|woods|first');
assert(!!firstNode && firstNode.type === 'cutscene', '修复后（未置标志时触发）首入剧情应返回节点');
// 旧时序（标志已置）应跳过（防止重复触发是预期行为）
window.Game.storyState.woods_entered = true;
const repeatNode = SE.triggerByType('zone_enter|woods|first');
assert(repeatNode === null, '标志已置后不再重复触发（防重播守卫仍有效）');

console.log('═══ 5. 敌人别名修正（dark_mage ↔ enemy_dark_mage） ═══');
SE.stories.story_cavern = cavernStory;
SE.stories.story_cavern.key = 'story_cavern';
const zerasNode = SE.triggerByType('enemy_defeated|dark_mage');
assert(!!zerasNode, '击败洞窟暗影法师（dark_mage）应命中泽拉斯剧情节点');
assert(SE.triggerByType('enemy_defeated|shadow_whelp') === null, '击败暗影幼龙（shadow_whelp）不应再误触发泽拉斯剧情');

console.log('═══ 6. achievement 触发类型 + 森林清剿叙事 ═══');
SE.stories.story_forest = forestStory;
SE.stories.story_forest.key = 'story_forest';
const clearNode = SE.triggerByType('achievement|forest_clear');
assert(!!clearNode && clearNode.type === 'condition', 'achievement|forest_clear 应命中 node_clear_forest');

console.log('═══ 7. 故事 battle 节点跳过已发生的战斗 ═══');
window.__scriptedBattleCalled = null;
window.StoryEng = SE;
window.Renderer = { setStory(){} };
const storyUI = window.StoryUI;
storyUI._active = false; storyUI._queue = [];
storyUI._lastDefeatedKeys = ['shadow_knight'];
SE.activeStory = { key: 'story_peak', nodes: { node_mordred_speech: {type:'dialogue', next:'node_battle_mordred'}, node_battle_mordred: {type:'battle', enemyKey:'enemy_dark_knight', next:'node_mordred_defeat'}, node_mordred_defeat: {type:'dialogue', next:'node_end'}, node_end: {type:'end'} }, midNodes: {} };
storyUI._step({ type: 'battle', enemyKey: 'enemy_dark_knight', next: 'node_mordred_defeat' });
assert(window.__scriptedBattleCalled === null, '莫德雷德已被击败时不应再开脚本战');
assert(SE.currentNode && SE.currentNode.type === 'dialogue', '应直接续播到击败对话');
assert(storyUI._lastDefeatedKeys === null, '已击败记录用后即清');

console.log('═══ 8. clearQueue / 自动存档槽位 ═══');
storyUI._queue = [{ t: 1 }]; storyUI._pendingAfterBattle = 'x';
storyUI.clearQueue();
assert(storyUI._queue.length === 0 && storyUI._pendingAfterBattle === null, 'clearQueue 清空队列与续播指针');
window.gameAPI = { saveGame: async (slot) => ({ success: true }) };
window.SaveMgr.saveGame(2, {}).then(() => {
  assert(window.SaveMgr.currentSlot === 2, 'gameAPI 保存路径应设置 currentSlot（自动存档生效前提）');
  finish();
});
window.SaveMgr.currentSlot = -1;

console.log('═══ 9. 活动 AP/耐心校验 ═══');
// 游戏内 definitions 由 ActivitySys.init() 从配置加载，桩环境手动注入
window.ActivitySys.definitions['act_social_chat'] = {
  id: 'act_social_chat', name: '闲聊', category: 'social', costAP: 1, costPatience: 1,
  requirements: {}, rewards: { affection: 1, mood: 2, fatigue: 1 }, description: ''
};
const g2 = JSON.parse(JSON.stringify(window.Game));
g2.scheduleState.actionPoints = 0;
const apRes = window.ActivitySys.execute('act_social_chat', { npcKey: 'npc_hans' }, g2);
assert(apRes.success === false && apRes.reason === 'not_enough_ap', '0 AP 时 NPC 互动应被拒绝（原可无限刷好感）');
const g3 = JSON.parse(JSON.stringify(window.Game));
const okRes = window.ActivitySys.execute('act_social_chat', { npcKey: 'npc_hans' }, g3);
assert(okRes.success === true && g3.scheduleState.actionPoints === 9, 'AP 充足时互动正常执行并正确扣减');

console.log('═══ 10. 随机事件选项一次性消费 ═══');
const re = { _eventRef: { options: [{ text: 'A', effect(hero){ hero.gold += 5; } }] }, needsChoice: true };
window.RandomEvents.applyChoice(re, 0);
assert(re.needsChoice === false, '选项应用后事件应标记为已消费（原可无限重复点击刷数值）');
assert(window.Game.hero.gold === 105, '选项效果正常生效一次');

console.log('═══ 11. oncePerBattle 每场重置 ═══');
window.Game.hero['_used_skill_legend_strike'] = true;
window.Game.hero.skills.push('skill_legend_strike');
window.SkillSys.resetBattleState(window.Game.hero);
assert(!window.Game.hero['_used_skill_legend_strike'], 'resetBattleState 应清除本场已用标记（legend_strike 每场可用）');

function finish() {
  console.log('════════════════════════');
  console.log('PASS: ' + passCount + '  FAIL: ' + failCount);
  if (failures.length) { console.log('失败项：'); failures.forEach(f => console.log('  - ' + f)); }
  process.exit(failCount > 0 ? 1 : 0);
}
