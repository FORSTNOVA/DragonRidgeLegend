// _verify_event_bus.js — EventBus 行为专项验证（阶段 2.1）
// 背景：阶段 2 将把 355 处跨模块直调中的通知型调用迁移到 EventBus。
// 迁移期间"emit 了没人听"是最大的静默故障源，因此本次增强的核心是：
//   - 无监听器告警（默认开，每个事件名只报一次防刷屏）
//   - markOptional：声明可选钩子（Mod 用），消除告警
//   - stats()：发射/订阅/无监听器统计
//   - emit 遍历改为快照：允许监听器在回调里 off 自己（once 依赖此）
//
// 验证点：
//   1. on/off/emit 基础语义 + payload 传递
//   2. once 只触发一次
//   3. 监听器抛异常不阻断后续监听器
//   4. 无监听器：console.warn 每个事件名只触发一次；stats 计数正确
//   5. markOptional / setWarnNoListener(false) 抑制告警
//   6. 快照遍历：第一个监听器注销自己后，第二个仍被调用
//   7. resetStats 清空统计与告警记录

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' EventBus 行为专项验证（阶段 2.1）');
console.log('========================================');

// ── 桩环境：加载真实 event_bus.js ──
global.window = global;
require('../src/engine/module_registry.js'); // 阶段2.5: 模块文件经 DRL.register 挂载,桩环境需先加载注册表
require('../src/engine/event_bus.js');
const bus = window.Events;
check('event_bus.js 加载并创建 window.Events', bus && typeof bus.emit === 'function');

// 捕获 console.warn / console.error
let warnMsgs = [], errorMsgs = [];
const origWarn = console.warn, origError = console.error;
console.warn = (...a) => { warnMsgs.push(a.join(' ')); };
console.error = (...a) => { errorMsgs.push(a.join(' ')); };

// ── 1. on/off/emit 基础语义 ──
{
  let got = null;
  const fn = bus.on('t:basic', (d) => { got = d; });
  bus.emit('t:basic', { v: 42 });
  check('on/emit 传递 payload', got && got.v === 42);
  bus.off('t:basic', fn);
  got = null;
  bus.emit('t:basic', { v: 1 });
  check('off 后不再接收', got === null);
}

// ── 2. once 只触发一次 ──
{
  let n = 0;
  bus.once('t:once', () => { n++; });
  bus.emit('t:once', {});
  bus.emit('t:once', {});
  check('once 恰好触发一次', n === 1, '实际 ' + n);
}

// ── 3. 异常隔离 ──
{
  let second = false;
  bus.on('t:err', () => { throw new Error('boom'); });
  bus.on('t:err', () => { second = true; });
  bus.emit('t:err', {});
  check('监听器异常不阻断后续监听器', second === true);
  check('监听器异常打印 console.error', errorMsgs.some(m => m.includes('t:err')));
}

// ── 4. 无监听器告警（每事件名一次）──
{
  warnMsgs = [];
  bus.emit('t:noone', { a: 1 });
  bus.emit('t:noone', { a: 2 });
  const warnsAbout = warnMsgs.filter(m => m.includes('t:noone'));
  check('无监听器告警恰好一次（两次发射）', warnsAbout.length === 1, '实际 ' + warnsAbout.length);
  const s = bus.stats();
  check('stats.noListener 计数=2', s.noListener['t:noone'] === 2, JSON.stringify(s.noListener));
  check('stats.emitted 计数=2', s.emitted['t:noone'] === 2);
}

// ── 5. 告警抑制途径 ──
{
  warnMsgs = [];
  bus.markOptional('t:opt');
  bus.emit('t:opt', {});
  check('markOptional 抑制告警', !warnMsgs.some(m => m.includes('t:opt')));

  bus.setWarnNoListener(false);
  warnMsgs = [];
  bus.emit('t:quiet', {});
  check('setWarnNoListener(false) 抑制告警', warnMsgs.length === 0);
  bus.setWarnNoListener(true);
  warnMsgs = [];
  bus.emit('t:loud', {});
  check('setWarnNoListener(true) 恢复告警', warnMsgs.some(m => m.includes('t:loud')));
}

// ── 6. 快照遍历：回调里 off 自己不漏发后续 ──
{
  let second = false;
  const f1 = bus.on('t:reentrant', () => { bus.off('t:reentrant', f1); });
  bus.on('t:reentrant', () => { second = true; });
  bus.emit('t:reentrant', {});
  check('快照遍历：off 自己后同批后续仍执行', second === true);
}

// ── 7. resetStats ──
{
  bus.resetStats();
  const s = bus.stats();
  check('resetStats 清空统计', Object.keys(s.emitted).length === 0 && Object.keys(s.noListener).length === 0);
}

console.warn = origWarn;
console.error = origError;

console.log(details.join('\n'));
console.log('----------------------------------------');
console.log('PASS: ' + pass + '  FAIL: ' + fail);
process.exit(fail > 0 ? 1 : 0);
