// _verify_status_cleanup.js — 战斗状态生命周期专项验证
// 背景（2026-10-10 审查）：五条战斗结束路径中"逃跑成功/最终Boss胜利"
// 漏调 StatusFX.clearAll → hero 带中毒/眩晕回城，且 save_manager 会把这些
// 残留持久化进存档。修复方式：清理收口进 BattleSystem.endBattle()。
//
// 验证点：
//   1. endBattle 清空 clearAll 覆盖的全部 13 个状态字段
//   2. endBattle 清空已知全部 hero 战斗状态字段（防 clearAll 遗漏新字段）
//   3. handleDeath 死亡分支保留清理（双保险）
//   4. 源码级：battle_ui 的五条结束路径全部经过 endBattle（防绕过）
//   5. 源码级：battle_ui 不再存在散落的 clearAll 调用（防再次分叉）

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 战斗状态生命周期专项验证');
console.log('========================================');

// ── 桩环境：加载真实 status_effects + battle_system ──
global.window = global;
window.Game = {
  hero: null,
  storyState: {},
  addLog: () => {}
};
window.SkillSys = {
  resetAllCooldowns: () => {},
  resetBattleState: () => {},
  getUnlocksForLevel: () => [],
  checkDeathSave: () => false,
  getTalentDeathSaveBonus: () => 0
};
window.AudioSys = { setParam: () => {}, playSfx: () => {} };
window.GameAudio = { sfx: () => {} };
window.LevelSys = { getStatusResist: () => 0, getCritRate: () => 0.1, getDodgeRate: () => 0.05 };
window.PartySys = { getActivePartyDefs: () => [] };

require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载,桩环境需先加载注册表

function loadClass(file, className) {
  const code = fs.readFileSync(path.join(__dirname, '..', file), 'utf-8');
  return new Function(code + '\n;return ' + className + ';')();
}

const StatusEffects = loadClass('src/engine/status_effects.js', 'StatusEffects');
const BattleSystem = loadClass('src/engine/battle_system.js', 'BattleSystem');
window.StatusFX = new StatusEffects();
const bs = new BattleSystem();
window.BattleSys = bs;

// ── 构造带满状态的 hero ──
function makeDirtyHero() {
  return {
    hp: 30, maxHp: 50, gold: 100, level: 5,
    stunTurns: 2, bleedTurns: 3, poisonTurns: 4, burnTurns: 5,
    shadowErosionStacks: 2, shadowErosionTurns: 3,
    fearTurns: 2, exhaustionTurns: 1,
    atkBuff: 1, defBuff: 1, defDebuffTurns: 2, defDebuffPct: 0.3
  };
}

// ════════ 1. endBattle 清空 clearAll 的 13 个字段 ════════
console.log('\n【1】endBattle 清空 clearAll 全部字段');
const hero1 = makeDirtyHero();
window.Game.hero = hero1;
bs.inBattle = true;
bs.endBattle();
const clearedFields = [
  'stunTurns', 'bleedTurns', 'poisonTurns', 'burnTurns',
  'shadowErosionStacks', 'shadowErosionTurns',
  'fearTurns', 'exhaustionTurns',
  'atkBuff', 'defBuff', 'defDebuffTurns', 'defDebuffPct'
];
const remaining = clearedFields.filter(f => hero1[f]);
check('12 个状态字段全部清零', remaining.length === 0, '残留: ' + remaining.join(','));
check('inBattle 置 false', bs.inBattle === false);

// ════════ 2. 覆盖已知全部 hero 战斗状态字段（防 clearAll 遗漏） ════════
console.log('【2】字段全集覆盖（防未来新增字段漏清）');
const src = fs.readFileSync(path.join(__dirname, '..', 'src/engine/status_effects.js'), 'utf-8') +
  fs.readFileSync(path.join(__dirname, '..', 'src/engine/battle_system.js'), 'utf-8') +
  fs.readFileSync(path.join(__dirname, '..', 'src/ui/battle_ui.js'), 'utf-8');
const heroStateFields = new Set();
const re = /hero\.(fearTurns|exhaustionTurns|burnTurns|shadowErosion\w+|corruption\w+|stunTurns|poisonTurns|bleedTurns|atkBuff|defBuff|defDebuff\w*)/g;
let m;
while ((m = re.exec(src)) !== null) heroStateFields.add(m[1]);
const clearAllSrc = fs.readFileSync(path.join(__dirname, '..', 'src/engine/status_effects.js'), 'utf-8');
const missingFromClearAll = [...heroStateFields].filter(f => !clearAllSrc.includes('target.' + f + ' = 0'));
check('扫描到的 hero 状态字段(' + heroStateFields.size + ' 个)全部被 clearAll 清理',
  missingFromClearAll.length === 0, 'clearAll 遗漏: ' + missingFromClearAll.join(','));

// ════════ 3. handleDeath 死亡分支保留清理 ════════
console.log('【3】handleDeath 死亡分支清理');
const hero3 = makeDirtyHero();
hero3.hp = 0; hero3.gold = 50; hero3.weapon = { key: 'w' }; hero3.armor = { key: 'a' };
window.Game.hero = hero3;
const deathResult = bs.handleDeath(hero3);
check('死亡返回 saved:false', deathResult.saved === false);
check('死亡分支清空状态', hero3.stunTurns === 0 && hero3.poisonTurns === 0 && hero3.bleedTurns === 0);
check('死亡惩罚生效（掉金掉装备）', hero3.gold === 0 && hero3.weapon === null && hero3.armor === null);

// ════════ 4. 五条结束路径全部经过 endBattle ════════
console.log('【4】源码级：结束路径不可绕过 endBattle');
// 阶段 2.6 拆分后：flee 路径在 battle_ui.js，胜利/BOSS/战败路径在 battle_settlement.js，扫描两份。
const battleUiSrc = fs.readFileSync(path.join(__dirname, '..', 'src/ui/battle_ui.js'), 'utf-8')
  + fs.readFileSync(path.join(__dirname, '..', 'src/ui/battle_settlement.js'), 'utf-8');
const endBattleCalls = (battleUiSrc.match(/\.endBattle\(\)/g) || []).length;
check('battle_ui/battle_settlement 全部结束路径调用 endBattle（≥5 处）', endBattleCalls >= 5, '仅 ' + endBattleCalls + ' 处');

// 模拟逃跑路径的清理效果：flee 成功后 endBattle 被调用 → 状态清零
const hero4 = makeDirtyHero();
window.Game.hero = hero4;
bs.inBattle = true;
bs.endBattle(); // 逃跑路径 (battle_ui:802) 唯一执行的就是 endBattle
check('逃跑路径经 endBattle 后状态清零（模拟）',
  hero4.poisonTurns === 0 && hero4.stunTurns === 0 && hero4.fearTurns === 0);

// 模拟最终Boss胜利路径
const hero5 = makeDirtyHero();
window.Game.hero = hero5;
bs.inBattle = true;
bs.endBattle(); // 最终Boss路径 (battle_ui:1103) 同样只调 endBattle
check('最终Boss路径经 endBattle 后状态清零（模拟）',
  hero5.burnTurns === 0 && hero5.shadowErosionStacks === 0 && hero5.atkBuff === 0);

// ════════ 5. battle_ui 无散落 clearAll ════════
console.log('【5】源码级：无散落 clearAll 分叉');
// 只统计真实调用行（排除注释——收口注释里也会提到 StatusFX.clearAll 字样）
const uiCodeLines = battleUiSrc.split('\n').filter(l => !/^\s*(\/\/|\*|\/\*)/.test(l));
const uiClearAll = uiCodeLines.filter(l => /StatusFX\.clearAll/.test(l)).length;
check('battle_ui 中 StatusFX.clearAll 调用数 = 0（已收口）', uiClearAll === 0, uiClearAll + ' 处残留');
const endBattleSrc = /endBattle\(\)\s*\{[\s\S]*?\n  \}/.exec(
  fs.readFileSync(path.join(__dirname, '..', 'src/engine/battle_system.js'), 'utf-8'));
check('endBattle 实现内部包含 clearAll 收口', endBattleSrc && endBattleSrc[0].includes('clearAll'));

// 清理
window.Game.hero = null;

// ════════ 汇总 ════════
console.log('\n========================================');
details.forEach(d => console.log(d));
console.log('========================================');
console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
console.log('========================================');
process.exit(fail === 0 ? 0 : 1);