// _verify_battle_events.js — 战斗结算事件接线验证（阶段 2.2）
// 背景：battle_ui 五条结束路径改为发射事件，原 AchieveSys 直调迁至
// achievement_system.js 底部订阅块。本测试验证"发布方真的发了、
// 订阅方真的收了、效果与原直调等价"。
//
// 验证点：
//   1. battle:victory 订阅：totalKills 计数 + checkAll(hero)（原两处直调）
//   2. battle:ended 订阅：comboStreak 清零（原 flee/handleDeath 两处重复直调的收敛）
//   3. 引擎侧发布：handleDeath 真实死亡路径发射 hero:died（含 payload）
//   4. 免死路径不发射 hero:died
//   5. 桩环境无 window.Events 时引擎发射守卫不抛异常（老测试环境兼容）

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 战斗结算事件接线验证（阶段 2.2）');
console.log('========================================');

// ── 桩环境 ──
global.window = global;
window.Game = { hero: null, storyState: {}, addLog: () => {} };
window.SkillSys = { checkDeathSave: () => false, getTalentDeathSaveBonus: () => 0 };
window.LevelSys = { getStatusResist: () => 0 };
let clearAllCalls = 0;
window.StatusFX = { clearAll: () => { clearAllCalls++; } };

function loadClass(file, className) {
  const code = fs.readFileSync(path.join(__dirname, '..', file), 'utf-8');
  return new Function(code + '\n;return ' + className + ';')();
}

// 真实加载 event_bus + achievement_system（含底部事件订阅块）
require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载,桩环境需先加载注册表
require('../src/engine/event_bus.js');
require('../src/engine/achievement_system.js');
// battle_system 用 loadClass，避免与文件末尾 window.BattleSys 挂载冲突
const BattleSystem = loadClass('src/engine/battle_system.js', 'BattleSystem');
const bs = new BattleSystem();

const Events = window.Events;
const AchieveSys = window.AchieveSys;
check('桩环境就绪：Events / AchieveSys / BattleSys 全部加载',
  Events && AchieveSys && bs && typeof bs.handleDeath === 'function');

// ── 1. battle:victory 订阅：击杀计数 + checkAll ──
{
  AchieveSys.totalKills = 5;
  let checkAllArg = null;
  const orig = AchieveSys.checkAll.bind(AchieveSys);
  AchieveSys.checkAll = (h) => { checkAllArg = h; return orig(h); };
  window.Game.hero = { name: 'hero' };

  Events.emit('battle:victory', { zoneId: 'woods', enemyKeys: ['a', 'b', 'c'], enemyCount: 3 });
  check('battle:victory 使 totalKills +3（5→8）', AchieveSys.totalKills === 8, '实际 ' + AchieveSys.totalKills);
  check('battle:victory 触发 checkAll 且参数为当前 hero', checkAllArg === window.Game.hero);
  AchieveSys.checkAll = orig;
}

// ── 2. battle:ended 订阅：comboStreak 清零 ──
{
  AchieveSys.comboStreak = 9;
  Events.emit('battle:ended', { victory: false, fled: true, zoneId: 'woods' });
  check('battle:ended 使 comboStreak 清零（9→0）', AchieveSys.comboStreak === 0, '实际 ' + AchieveSys.comboStreak);
}

// ── 3. 引擎发布：真实死亡路径发射 hero:died ──
{
  let diedPayload = null;
  Events.on('hero:died', (d) => { diedPayload = d; });
  window.SkillSys.checkDeathSave = () => false;
  const hero = { hp: 0, maxHp: 50, gold: 100, weapon: { nameKey: 'w' }, armor: null, blessingStacks: 2 };
  const result = bs.handleDeath(hero);
  check('真实死亡路径返回 saved:false', result.saved === false);
  check('hero:died 已发射且 payload.cause=battle', diedPayload && diedPayload.cause === 'battle', JSON.stringify(diedPayload));
  check('hero:died payload 含 zoneId 字段', diedPayload && 'zoneId' in diedPayload);
}

// ── 4. 免死路径不发射 hero:died ──
{
  let diedCount = 0;
  Events.on('hero:died', () => { diedCount++; });
  window.SkillSys.checkDeathSave = () => true;   // 不屈意志救下
  const hero2 = { hp: 0, maxHp: 50, gold: 10, blessingStacks: 0 };
  const result2 = bs.handleDeath(hero2);
  check('免死路径返回 saved:true', result2.saved === true);
  check('免死路径不发射 hero:died', diedCount === 0, '实际 ' + diedCount);
  window.SkillSys.checkDeathSave = () => false;
}

// ── 5. 无 Events 的桩环境安全（老测试环境兼容）──
{
  const savedEvents = window.Events;
  delete window.Events;
  try {
    const bs2 = new BattleSystem();
    const r = bs2.handleDeath({ hp: 0, maxHp: 50, gold: 0, blessingStacks: 0 });
    check('无 window.Events 时 handleDeath 不抛异常', r.saved === false);
  } catch (e) {
    check('无 window.Events 时 handleDeath 不抛异常', false, e.message);
  }
  window.Events = savedEvents;
}

console.log(details.join('\n'));
console.log('----------------------------------------');
console.log('PASS: ' + pass + '  FAIL: ' + fail);
process.exit(fail > 0 ? 1 : 0);
