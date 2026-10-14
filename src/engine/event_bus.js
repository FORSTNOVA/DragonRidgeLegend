// event_bus.js — 全局事件总线（轻量 pub-sub）
// 典型用法：
//   window.Events.on('stat_changed', function(data) { ... });
//   window.Events.emit('stat_changed', { stat: 'STR', old: 5, new: 8 });
//   window.Events.off('stat_changed', handlerRef);
//
// 向后兼容：不破坏现有 window.Game.xxx 的直接调用，只在关键节点发射事件

class EventBus {
  constructor() {
    this._listeners = {};
    this._logEvents = false; // 设为 true 可在控制台看到所有事件流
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
    var list = this._listeners[event];
    if (!list) return;
    for (var i = 0; i < list.length; i++) {
      try { list[i](data); } catch (e) { console.error('[EventBus] Error in', event, e); }
    }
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

  // 调试模式开关
  setDebug(on) { this._logEvents = !!on; }
}

window.Events = new EventBus();
