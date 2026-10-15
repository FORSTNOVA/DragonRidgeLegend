// event_bus.js — 全局事件总线（轻量 pub-sub）
// 典型用法：
//   window.Events.on('battle:ended', function(data) { ... });
//   window.Events.emit('battle:ended', { victory: true, ... });
//   window.Events.off('battle:ended', handlerRef);
//
// 阶段 2（2026-10-15）：模块间"通知型"通信从 window.Xxx 直调迁移到本总线。
// 事件目录见 EVENTS.md。查询型调用（需要返回值）仍走直调，不迁。
//
// 开发期排障能力：
//   Events.setDebug(true)          — 打印所有事件流
//   Events.setWarnNoListener(true) — emit 无监听器时 console.warn（默认开；
//                                    迁移期用于抓漏订阅，每个事件名只告警一次防刷屏）
//   Events.stats()                 — 发射/订阅/无监听器统计
//   调试台输入 events 查看以上信息

class EventBus {
  constructor() {
    this._listeners = {};
    this._logEvents = false;        // 设为 true 可在控制台看到所有事件流
    this._warnNoListener = true;    // 无监听器告警（默认开，迁移期防漏订阅）
    this._warnedOnce = {};          // 每个事件名只告警一次
    this._emitCounts = {};          // 各事件发射次数
    this._noListenerCounts = {};    // 各事件无监听器发射次数
  }

  on(event, fn) {
    if (!this._listeners[event]) this._listeners[event] = [];
    this._listeners[event].push(fn);
    return fn; // 返回引用方便后续 off
  }

  off(event, fn) {
    var list = this._listeners[event];
    if (!list) return;
    var idx = list.indexOf(fn);
    if (idx >= 0) list.splice(idx, 1);
  }

  emit(event, data) {
    if (this._logEvents) console.log('[Event]', event, data);
    this._emitCounts[event] = (this._emitCounts[event] || 0) + 1;
    var list = this._listeners[event];
    if (!list || list.length === 0) {
      this._noListenerCounts[event] = (this._noListenerCounts[event] || 0) + 1;
      // 无监听器告警：每个事件名只报一次（附累计次数），防止循环里刷屏。
      // 迁移期这是抓"漏订阅"的主手段；全部事件收口后可 setWarnNoListener(false)。
      if (this._warnNoListener && !this._warnedOnce[event]) {
        this._warnedOnce[event] = true;
        console.warn('[EventBus] 事件无监听器: ' + event +
          '（如需此事件为可选项，请用 Events.markOptional 声明）');
      }
      return;
    }
    // 快照遍历：允许监听器在回调里 off 自己（once 包装器依赖这一点）
    var snapshot = list.slice();
    for (var i = 0; i < snapshot.length; i++) {
      try { snapshot[i](data); } catch (e) { console.error('[EventBus] Error in', event, e); }
    }
  }

  // 声明某事件允许零订阅（如可选 Mod 钩子），消除对应告警
  markOptional(event) {
    this._warnedOnce[event] = true;
  }

  // 一次性监听
  once(event, fn) {
    var self = this;
    var wrapper = function(data) { self.off(event, wrapper); fn(data); };
    return this.on(event, wrapper);
  }

  // 调试：列出所有活跃事件
  listEvents() {
    var result = {};
    for (var e in this._listeners) {
      if (this._listeners[e].length > 0) result[e] = this._listeners[e].length;
    }
    return result;
  }

  // 调试：发射/订阅/无监听器统计
  stats() {
    return {
      listeners: this.listEvents(),
      emitted: Object.assign({}, this._emitCounts),
      noListener: Object.assign({}, this._noListenerCounts)
    };
  }

  // 调试模式开关
  setDebug(on) { this._logEvents = !!on; }
  setWarnNoListener(on) { this._warnNoListener = !!on; }

  // 测试用：重置统计与一次性告警记录（不影响已注册的监听器）
  resetStats() {
    this._emitCounts = {};
    this._noListenerCounts = {};
    this._warnedOnce = {};
  }
}

DRL.register('Events', new EventBus());
