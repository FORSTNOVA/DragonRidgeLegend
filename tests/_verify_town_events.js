// _verify_town_events.js — 城镇/任务事件接线验证（阶段 2.3）
// 背景：core.travelTo 的音频三直调与 core.updateQuest 的提示音直调
// 迁至 audio_system.js 底部的事件订阅块。本测试验证发布方发射、
// 订阅方收到并执行与原直调等价的音频调用。
//
// 验证点：
//   1. travelTo 发射 town:entered（payload.townId 正确）且 return true
//   2. town:entered 订阅：whoosh + switchTownBGM + switchAmbience 三个音频调用
//   3. updateQuest 发射 quest:updated 且 currentQuest 已更新（发射点在赋值后）
//   4. quest:updated 订阅：sfx_quest_complete 播放
//   5. travelTo 非法城镇不发射事件

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 城镇/任务事件接线验证（阶段 2.3）');
console.log('========================================');

// ── 桩环境 ──
global.window = global;
const townCfg = JSON.parse(fs.readFileSync(path.join(__dirname, '..',
  'DragonRidgeLegend_Data/StreamingAssets/GeneratedData/TownConfig.json'), 'utf8'));
window.Config = {
  getTable: (n) => (n === 'TownConfig' ? townCfg : {}),
  get: (k) => k,
  getById: (t, id) => (t === 'QuestConfig' ? { nameKey: 'q_' + id + '_name', descKey: 'q_' + id + '_desc' } : undefined)
};

function loadClass(file, className) {
  const code = fs.readFileSync(path.join(__dirname, '..', file), 'utf-8');
  return new Function(code + '\n;return ' + className + ';')();
}

// 真实加载 event_bus + audio_system（含底部城镇/任务事件订阅块）
require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载,桩环境需先加载注册表
require('../src/engine/event_bus.js');
require('../src/engine/audio_system.js');
const GameCore = loadClass('src/engine/core.js', 'GameCore');

const game = new GameCore();
window.Game = game;
game.storyState = {};
game.hero = { level: 1, hp: 50, maxHp: 50, xp: 0, gold: 0, potions: 3, stats: {} };

// 音频调用探针（替换真实音频实现）
const sfxLog = [];
window.AudioSys.playSfx = (k) => { sfxLog.push('sfx:' + k); };
const bgmLog = [];
window.GameAudio = {
  switchTownBGM: (k) => { bgmLog.push('bgm:' + k); },
  switchAmbience: (k) => { bgmLog.push('amb:' + k); }
};

// 事件探针
const townEvents = [];
window.Events.on('town:entered', (d) => { townEvents.push(d); });
const questEvents = [];
window.Events.on('quest:updated', (d) => { questEvents.push(d); });

// ── 1. travelTo 发射 town:entered ──
{
  const ok = game.travelTo('ashford');
  check('travelTo(ashford) 返回 true', ok === true);
  check('town:entered 恰好发射一次', townEvents.length === 1, '实际 ' + townEvents.length);
  check('payload.townId=ashford', townEvents[0] && townEvents[0].townId === 'ashford',
    JSON.stringify(townEvents[0]));
  check('currentTown 已更新', game.currentTown === 'ashford');
}

// ── 2. 订阅执行等价音频调用 ──
{
  check('订阅播放旅行音效 whoosh', sfxLog.includes('sfx:sfx_travel_whoosh'), sfxLog.join(','));
  check('订阅切换城镇 BGM', bgmLog.includes('bgm:ashford'), bgmLog.join(','));
  check('订阅切换环境音', bgmLog.includes('amb:ashford'), bgmLog.join(','));
}

// ── 3/4. updateQuest 发射 quest:updated + 提示音 ──
{
  game.updateQuest('lilian_herb');
  check('currentQuest 已更新', game.currentQuest && game.currentQuest.name === 'q_lilian_herb_name',
    JSON.stringify(game.currentQuest));
  check('quest:updated 恰好发射一次', questEvents.length === 1, '实际 ' + questEvents.length);
  check('payload.questId 正确', questEvents[0] && questEvents[0].questId === 'lilian_herb');
  check('订阅播放任务提示音', sfxLog.includes('sfx:sfx_quest_complete'), sfxLog.join(','));
}

// ── 5. 非法城镇不发射 ──
{
  const before = townEvents.length;
  const ok = game.travelTo('nonexistent_town');
  check('travelTo 非法城镇返回 false', ok === false);
  check('非法城镇不发射事件', townEvents.length === before);
}

console.log(details.join('\n'));
console.log('----------------------------------------');
console.log('PASS: ' + pass + '  FAIL: ' + fail);
process.exit(fail > 0 ? 1 : 0);
