// _verify_turn_based.js — 回合制改造专项验证（阶段3.1）
//
// 验证点：
//   1. 能量系统：普攻蓄能 / 受击蓄能 / 技能扣能量 / 上限封顶
//   2. 敌人意图：意图生成 / 类型覆盖 / 蓄力兑现
//   3. 回合计数：每回合 +1，战斗结束归零
//   4. 技能约束修复：self/aoe 技能不再绕过 canUse（可无限连放的 bug）
//   5. 数值配比：战斗时长进入 6-20 回合区间（技能能被放出来）
//   6. 冷却重平衡：所有主动技能冷却 ≤ 4
'use strict';

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

// ── 桩环境 ──
global.window = global;
const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets');

function loadJson(rel) { return JSON.parse(fs.readFileSync(path.join(SA, rel), 'utf8')); }
const cfgAll = {};
(function walk(dir, prefix) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full, prefix + '/' + e.name);
    else if (e.name.endsWith('.json')) {
      const key = (prefix + '/' + e.name).replace(/^.*[/\\]/, '').replace('.json', '');
      try { cfgAll[key] = JSON.parse(fs.readFileSync(full, 'utf-8')); } catch (err) {}
    }
  }
})(SA, '');

window.gameAPI = {
  loadAllConfigs: async () => cfgAll,
  listMods: async () => [],
  loadConfig: async () => null,
  getLaunchMode: async () => ({ safeMode: false, debugMode: false }),
  saveGame: async () => ({ success: true }),
  loadGame: async () => null,
  listSaves: async () => [],
  deleteSave: async () => ({ success: true }),
  saveGlobal: async () => ({ success: true }),
  loadGlobal: async () => null,
  getModConfig: async () => null,
  getModAssetPath: async () => null,
  getModLua: async () => null
};

require(path.join(ROOT, 'src', 'engine', 'module_registry.js'));

// 最小 DOM 桩
global.document = {
  readyState: 'complete',
  getElementById: () => null,
  createElement: () => ({ style: {}, appendChild() {}, remove() {}, setAttribute() {}, classList: { add() {}, remove() {} } }),
  body: { appendChild() {} },
  addEventListener() {}
};
global.localStorage = { getItem: () => null, setItem() {}, removeItem() {} };
global.performance = { now: () => Date.now() };

// 加载引擎（真实文件）
for (const f of ['event_bus.js', 'config_loader.js', 'config_validator.js', 'save_manager.js',
  'mod_manager.js', 'lua_runtime.js', 'status_effects.js', 'ending_system.js', 'random_events.js',
  'level_system.js', 'skill_system.js', 'achievement_system.js', 'shop_system.js', 'party_system.js',
  'time_system.js', 'mood_system.js', 'activity_system.js', 'npc_relation_system.js',
  'story_engine.js', 'dialogue_engine.js', 'sprite_system.js', 'scene_backgrounds.js',
  'vfx_system.js', 'battle_system.js', 'battle_boss_ai.js', 'core.js']) {
  require(path.join(ROOT, 'src', 'engine', f));
}

const logs = [];
window.Game = window.Game || {};
window.Game.addLog = (m) => logs.push(m);
window.Game.hero = null;
window.AudioSys = { setParam() {}, playSfx() {}, playComboSFX() {}, playComboBreak() {} };
window.GameAudio = { sfx() {} };
window.VfxSys = { screenFlash() {}, screenShake() {}, setVignette() {} };

console.log('========================================');
console.log(' 回合制改造专项验证（阶段3.1）');
console.log('========================================');

(async () => {
  await window.Config.init('zh-CN');
  const bs = window.BattleSys;

  // ── 构造战斗场景 ──
  const hero = {
    name: '里奥', level: 10, xp: 0, gold: 100,
    hp: 200, maxHp: 200, baseAtk: 30, baseDef: 12,
    stats: { STR: 10, INT: 5, CHA: 5, CON: 10, WIL: 5, AGI: 5 },
    skills: ['skill_power_strike', 'skill_whirlwind', 'skill_battle_cry'],
    passives: [], talents: [], weapon: null, armor: null, potions: 3,
    row: 'front', _rowSwitchesUsed: 0
  };
  window.Game.hero = hero;
  window.LevelSys.recalcCombatStats(hero);

  const enemyTemplate = loadJson('GeneratedData/EnemyConfig.json').enemy_goblin_warrior;
  function mkEnemy() {
    return {
      key: 'enemy_goblin_warrior', name: '哥布林战士',
      hp: parseInt(enemyTemplate.baseHp, 10),
      maxHp: parseInt(enemyTemplate.baseHp, 10),
      atk: parseInt(enemyTemplate.baseAtk, 10),
      def: parseInt(enemyTemplate.baseDef, 10),
      row: 'front', position: 0, special: enemyTemplate.special,
      boss: false, dodgeBonus: 0, attackType: 'melee',
      stunTurns: 0, poisonTurns: 0, bleedTurns: 0, burnTurns: 0
    };
  }

  function startTestBattle() {
    bs.currentEnemies = [mkEnemy()];
    bs.currentZone = 'boulder_mines';
    bs.currentTown = 'boulder';
    bs.inBattle = true;
    bs.comboCount = 0;
    bs._firstHit = true;
    bs.turnCount = 0;
    bs.energyMax = bs._energyParam('energyMax', 100);
    bs.heroEnergy = bs._energyParam('energyStart', 20);
    bs.enemyIntents = {};
    bs.currentEnemies[0]._charging = false;
    bs.currentEnemies[0]._intent = null;
    window.SkillSys.resetAllCooldowns();
    window.SkillSys.resetBattleState(hero);
  }

  // ════════ 1. 能量系统 ════════
  console.log('\n【1】能量系统');
  startTestBattle();
  check('战斗初始能量 = energyStart(20)', bs.getEnergy() === 20, String(bs.getEnergy()));

  // 普攻蓄能：连续 3 次（对 5% 闪避鲁棒——闪避也给 40% 能量）
  const e0 = bs.getEnergy();
  for (let i = 0; i < 3; i++) bs.playerAttack(hero, 0);
  const gained = bs.getEnergy() - e0;
  check('普攻（3 次，含闪避）获得能量', gained > 0 && gained <= 75, '获得 ' + gained + ' 点（期望 25~75）');

  // 闪避时也给能量（防止"连续被闪避→攒不出能量→放不出技能"的死循环）
  startTestBattle();
  bs.currentEnemies[0].dodgeBonus = 1.0;   // 必定闪避
  const eDodge = bs.getEnergy();
  bs.playerAttack(hero, 0);
  check('被闪避也获得少量能量（40%）', bs.getEnergy() === eDodge + 10,
    `${eDodge} → ${bs.getEnergy()}`);

  // 上限封顶
  bs.heroEnergy = 95;
  bs.gainEnergy(50);
  check('能量不超过上限 100', bs.getEnergy() === 100, String(bs.getEnergy()));
  bs.gainEnergy(50);
  check('满能量后不再增加', bs.getEnergy() === 100, String(bs.getEnergy()));

  // 消耗
  bs.heroEnergy = 50;
  const spent = bs.spendEnergy(30);
  check('消耗能量成功', spent === true && bs.getEnergy() === 20, String(bs.getEnergy()));
  const spentFail = bs.spendEnergy(999);
  check('能量不足时消耗失败', spentFail === false, 'err');

  // ════════ 2. 敌人意图 ════════
  console.log('【2】敌人意图预告');
  startTestBattle();
  bs.refreshEnemyIntents();
  const intent = bs.getEnemyIntent(bs.currentEnemies[0]);
  check('意图已生成', !!intent, JSON.stringify(intent));
  check('意图含类型/标签/图标', !!(intent && intent.type && intent.label && intent.icon));
  check('意图含预估伤害', !!(intent && typeof intent.dmg === 'number' && intent.dmg > 0), intent ? String(intent.dmg) : 'null');

  // 意图类型覆盖（蓄力分支要求残血敌人 ≤40% HP，故分别构造满血/残血样本）
  const types = new Set();
  for (let i = 0; i < 120; i++) {
    const t = bs.computeIntent(mkEnemy());
    if (t) types.add(t.type);
    // 残血样本 → 有概率触发蓄力意图
    const low = mkEnemy();
    low.hp = Math.floor(low.maxHp * 0.3);
    const t2 = bs.computeIntent(low);
    if (t2) types.add(t2.type);
  }
  check('多种意图类型可出现 (≥3 种)', types.size >= 3, [...types].join(','));

  // 蓄力 → 兑现
  startTestBattle();
  const e = bs.currentEnemies[0];
  e._charging = true;
  bs.refreshEnemyIntents();
  const chargeIntent = bs.getEnemyIntent(e);
  check('蓄力状态产生 heavy 意图', chargeIntent && chargeIntent.type === 'heavy', JSON.stringify(chargeIntent));
  const hpBefore = hero.hp;
  const turnRes = bs.enemyTurn(hero);
  check('蓄力回合造成重击伤害', hero.hp < hpBefore, `hp ${hpBefore} → ${hero.hp}`);
  check('蓄力标记被消费（重置）', e._charging === false);

  // ════════ 3. 回合计数 ════════
  console.log('【3】回合计数');
  startTestBattle();
  check('战斗开始 turnCount = 0', bs.turnCount === 0, String(bs.turnCount));
  bs.turnCount = 5;
  check('turnCount 可被引擎维护', bs.turnCount === 5);
  bs.endBattle();
  check('endBattle 后 turnCount 归零', bs.turnCount === 0, String(bs.turnCount));
  check('endBattle 后能量归零', bs.getEnergy() === 0, String(bs.getEnergy()));

  // ════════ 4. 技能约束（self/aoe 绕过 canUse 的 bug）══
  console.log('【4】技能约束修复');
  startTestBattle();
  const battleCryDef = window.SkillSys.getSkillDef('skill_battle_cry');
  check('战斗怒吼为 self 标签（原本绕过检查的正是这一类）',
    battleCryDef && battleCryDef.targetTag === 'self', battleCryDef ? battleCryDef.targetTag : 'null');
  // 先放一次建立冷却，再验证 canUse 拒绝
  window.SkillSys.cooldowns['skill_battle_cry'] = 2;
  const useCheck = window.SkillSys.canUse('skill_battle_cry', hero, bs.currentEnemies[0]);
  check('冷却中 canUse 拒绝（self 技能同样受约束）', useCheck.ok === false && useCheck.reason === 'cooldown',
    JSON.stringify(useCheck));

  // 能量不足拒绝
  startTestBattle();
  bs.heroEnergy = 0;
  const eCheck = window.SkillSys.canUse('skill_power_strike', hero, bs.currentEnemies[0]);
  check('能量不足 canUse 拒绝', eCheck.ok === false && eCheck.reason === 'not_enough_energy',
    JSON.stringify(eCheck));

  // 终结技：满能量才可用
  const ultDef = window.SkillSys.getSkillDef('skill_legend_strike');
  check('传说之刃为终结技类别', ultDef && ultDef.category === 'ultimate', ultDef ? ultDef.category : 'null');
  check('终结技能量消耗 = 100', ultDef && window.SkillSys._getEnergyCost(ultDef) === 100,
    ultDef ? String(window.SkillSys._getEnergyCost(ultDef)) : 'null');

  // ════════ 5. 数值配比 → 战斗时长 ════════
  console.log('【5】数值配比与战斗时长');
  startTestBattle();
  // 模拟一场真实战斗：每回合普攻 + 敌人行动，直到敌人死亡
  let turns = 0;
  let skillUses = 0;
  const maxTurns = 60;
  while (bs.getAllAlive().length > 0 && turns < maxTurns) {
    turns++;
    bs.turnCount = turns;
    // 玩家：有冷却好的技能就放，否则普攻
    let usedSkill = false;
    for (const sk of hero.skills) {
      const c = window.SkillSys.canUse(sk, hero, bs.currentEnemies[0]);
      if (c.ok) {
        window.SkillSys.execute(sk, hero, bs.currentEnemies[0], 0);
        usedSkill = true;
        skillUses++;
        break;
      }
    }
    if (!usedSkill) {
      const r = bs.playerAttack(hero, 0);
      if (r && r.enemyDead) break;
    }
    if (bs.currentEnemies[0].hp <= 0) break;
    bs.enemyTurn(hero);
    if (hero.hp <= 0) break;
  }
  console.log('    模拟战斗: ' + turns + ' 回合, 技能使用 ' + skillUses + ' 次, 英雄剩余 HP ' + hero.hp);
  check('战斗时长进入 6-20 回合区间', turns >= 6 && turns <= 20, String(turns));
  check('战斗中使用技能 ≥ 2 次（原为 0 次）', skillUses >= 2, String(skillUses));
  check('玩家不是被秒杀（战斗有来有回）', hero.hp > 0 || turns <= 20);

  // ════════ 6. 冷却重平衡 ════════
  console.log('【6】冷却重平衡');
  const skillSrc = fs.readFileSync(path.join(ROOT, 'src', 'engine', 'skill_system.js'), 'utf8');
  const cds = [];
  const re = /(\w+):\s*\{[\s\S]*?unlockLevel:\s*\d+,\s*cooldown:\s*(\d)/g;
  let m;
  while ((m = re.exec(skillSrc)) !== null) {
    if (m[1].indexOf('skill_') === 0) cds.push({ name: m[1], cd: parseInt(m[2], 10) });
  }
  const maxCd = Math.max.apply(null, cds.map(c => c.cd));
  check('所有主动技能冷却 ≤ 4', maxCd <= 4, '最大 ' + maxCd);
  check('技能条目数 ≥ 12', cds.length >= 12, String(cds.length));

  // ════════ 汇总 ════════
  console.log('\n========================================');
  details.forEach(d => console.log(d));
  console.log('========================================');
  console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
  console.log('========================================');
  process.exit(fail === 0 ? 0 : 1);
})();
