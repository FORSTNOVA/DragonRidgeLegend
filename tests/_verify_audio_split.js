// _verify_audio_split.js — 音频拆分完整性回归（2026-10-16）
//
// 背景：阶段 2.7/2.8 把 audio_system.js 拆出 audio_sfx_bank / audio_ambience 时，
// 用 `Object.assign(proto, Class.prototype)` 挂载 —— class 方法 enumerable=false，
// Object.assign 只拷贝可枚举自有属性 → 该调用是静默 no-op，
// 82 个方法（71 音效合成 + 11 环境音）全部丢失。
// 连锁故障：playSfx 分发到 _synth* 时抛 "is not a function" →
// TitleUI.startNewGame 中断（标题隐藏、#game 未显示 → 空白页）→
// Electron 冒烟在未捕获的 Promise 拒绝上挂死（套件永不完成）。
//
// 本测试防该 bug 类复发，四个层面：
//   1. 静态完整性：分发表引用的每个 _synth* 必须存在于原型
//   2. 动态分发：桩化 WebAudio 后真实调用 playSfx 全量分发名，不得抛异常
//   3. 环境音：playAmbience / stopAmbience 存在 + 动态调用无异常
//   4. 挂载语义：显式覆盖「非枚举来源拷贝」路径（即 getOwnPropertyNames 复制生效）

'use strict';
const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 音频拆分完整性回归（阶段 2.7/2.8 防复发）');
console.log('========================================');

// ── 桩环境 ──
global.window = global;
global.performance = { now: () => Date.now() };
require('../src/engine/module_registry.js');

const ENGINE_DIR = path.join(__dirname, '..', 'src', 'engine');
function srcOf(f) { return fs.readFileSync(path.join(ENGINE_DIR, f), 'utf-8'); }

// 按 index.html 顺序加载音频四件套（真实文件，非桩）
for (const f of ['audio_system.js', 'audio_bgm.js', 'audio_sfx_bank.js', 'audio_ambience.js']) {
  require(path.join(ENGINE_DIR, f));
}
const AudioSys = window.AudioSys;
const proto = Object.getPrototypeOf(AudioSys);

// ════════ 1. 静态完整性：分发引用 → 原型存在 ════════
console.log('\n【1】静态完整性');
const AUDIO_FILES = ['audio_system.js', 'audio_bgm.js', 'audio_sfx_bank.js', 'audio_ambience.js'];
const referenced = new Set();
for (const f of AUDIO_FILES) {
  for (const m of srcOf(f).matchAll(/this\.(_synth\w+)\s*\(/g)) referenced.add(m[1]);
}
const missingSynth = [...referenced].filter(n => typeof proto[n] !== 'function');
check(`分发表引用的 ${referenced.size} 个 _synth* 方法全部存在于原型`,
  missingSynth.length === 0, '缺失: ' + missingSynth.join(', '));

// ════════ 2. 挂载计数（拆分前后体量守卫） ════════
console.log('【2】挂载计数');
const bankOwn = Object.getOwnPropertyNames(
  // _SfxBank / _AmbienceBank 是各文件模块作用域内的 class，此处通过原型方法名模式统计
  proto
);
const synthCount = bankOwn.filter(n => /^_synth/.test(n)).length;
const ambienceMethods = ['playAmbience', 'stopAmbience', 'setAmbienceVolume'];
check(`原型上 _synth* 方法数 = ${synthCount}（应 ≥ 65）`, synthCount >= 65, String(synthCount));
check('环境音三方法（playAmbience/stopAmbience/setAmbienceVolume）全部存在',
  ambienceMethods.every(m => typeof proto[m] === 'function'),
  ambienceMethods.filter(m => typeof proto[m] !== 'function').join(','));
check('BGM 挂载方法存在（_startBgmGenerative）', typeof proto._startBgmGenerative === 'function');

// ════════ 3. 动态分发：桩化 WebAudio 后真实调用 ════════
console.log('【3】动态分发（桩化 WebAudio）');
function fakeNode() {
  const n = {
    connect() { return n; }, disconnect() {}, start() {}, stop() {},
    gain: { value: 0, setValueAtTime() { return n; }, linearRampToValueAtTime() { return n; }, exponentialRampToValueAtTime() { return n; } },
    frequency: { value: 0, setValueAtTime() { return n; }, linearRampToValueAtTime() { return n; }, exponentialRampToValueAtTime() { return n; } },
    detune: { value: 0, setValueAtTime() { return n; } },
    Q: { value: 0, setValueAtTime() { return n; } },
    type: '', buffer: null, loop: false, onended: null
  };
  return n;
}
const fakeCtx = {
  currentTime: 0, sampleRate: 44100, state: 'running',
  createOscillator: fakeNode, createGain: fakeNode, createBiquadFilter: fakeNode,
  createBufferSource: fakeNode,
  createBuffer: () => ({ getChannelData: () => new Float32Array(256) }),
  destination: fakeNode(),
  resume: () => {}, suspend: () => {}
};
AudioSys.ctx = fakeCtx;
AudioSys.sfxGain = fakeNode();
AudioSys.masterGain = fakeNode();
AudioSys.musicGain = fakeNode();
AudioSys.ambienceGain = fakeNode();
AudioSys.enabled = true;
AudioSys._maxVoices = 999999;
AudioSys._activeVoices = 0;

// 从源码提取全部分发名（自动跟进未来新增）：name === 'x' + startsWith 家族
const dispatchSrc = srcOf('audio_system.js');
const sfxNames = [...dispatchSrc.matchAll(/name === '([^']+)'/g)].map(m => m[1]);
sfxNames.push('sfx_skill_test_for_split', 'sfx_status_bleed', 'sfx_nonexistent_xyz');
const seen = new Set();
const throwList = [];
for (const n of sfxNames) {
  if (seen.has(n)) continue;
  seen.add(n);
  AudioSys._recentVoiceTimes = [];   // 绕过 300ms 滑动窗口限流
  try { AudioSys.playSfx(n); }
  catch (e) { throwList.push(n + ' → ' + e.message); }
}
check(`playSfx 全量 ${seen.size} 个分发名调用无异常`, throwList.length === 0,
  throwList.slice(0, 4).join(' | '));

// 直接复现原始故障路径（游戏启动音）
AudioSys._recentVoiceTimes = [];
let startOk = true, startErr = '';
try { AudioSys.playSfx('sfx_title_start'); }
catch (e) { startOk = false; startErr = e.message; }
check('sfx_title_start 分发可调用（startNewGame 原始故障路径）', startOk, startErr);

// ════════ 4. 环境音动态调用 ════════
console.log('【4】环境音');
let ambOk = true, ambErr = '';
try {
  AudioSys.playAmbience('forest');
  AudioSys.stopAmbience();
} catch (e) { ambOk = false; ambErr = e.message; }
check('playAmbience/stopAmbience 动态调用无异常', ambOk, ambErr);

// ════════ 5. 防复发：非枚举来源拷贝语义 ════════
console.log('【5】挂载语义（防 Object.assign + class 原型复发）');
// 动态断言：source class 原型方法不可枚举，因此必须走 getOwnPropertyNames 复制。
// 本断言直接验证「当前实现确实完成了非枚举方法的复制」——若有人改回
// Object.assign(proto, Class.prototype)，第 1/2/3 节会全线失败。
const sample = proto._synthSlash;
check('原型方法描述符为函数（复制后可用）', typeof sample === 'function');
const desc = Object.getOwnPropertyDescriptor(proto, '_synthSlash');
check('复制采用普通赋值语义（writable/configurable 默认为 true）',
  desc && desc.writable === true && desc.configurable === true);

// ════════ 汇总 ════════
console.log('\n========================================');
details.forEach(d => console.log(d));
console.log('========================================');
console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
console.log('========================================');
process.exit(fail === 0 ? 0 : 1);
