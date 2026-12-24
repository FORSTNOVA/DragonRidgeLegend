// module_registry.js — 全局模块注册表（阶段 2.5）
// 背景：31 个 window 全局名散乱挂载。本注册表把"模块清单"收敛到单一入口 window.DRL，
// 为阶段 3 转 ES Module 打包铺路。
//
// 用法（模块定义文件末尾）：
//   window.BattleSys = new BattleSystem();        // 旧
//   DRL.register('BattleSys', new BattleSystem()); // 新
//
// 兼容期策略：register 同时保留旧 window.<Name> 访问路径——
//   - 读：开发环境（未打包）首次访问打印一次 deprecation 提示，指向 DRL.<Name>
//   - 写：静默写穿到注册表（测试桩覆盖场景依赖此行为）
// 兼容期结束后：删除 defineProperty 段，只保留 registry[name]。
//
// 必须在所有引擎模块之前加载（index.html 第一个 script）。

window.DRL = (function() {
  const registry = {};
  const classes = {};
  const warned = {};
  const api = {
    has: function(name) { return name in registry; },
    names: function() { return Object.keys(registry); },
    // 测试与模块化用：底层存储（register 同时把名字挂到 api 本身，保证 DRL.X 可读）
    _registry: registry,
    _classes: classes
  };

  function register(name, obj, ctor) {
    registry[name] = obj;
    api[name] = obj;   // window.DRL.<Name> 与 window.<Name> 双路径同值
    var resolvedCtor = ctor || (obj && obj.constructor && obj.constructor !== Object ? obj.constructor : null);
    if (resolvedCtor && resolvedCtor.name) {
      classes[resolvedCtor.name] = resolvedCtor;
      api[resolvedCtor.name] = resolvedCtor;
    }
    try {
      Object.defineProperty(window, name, {
        configurable: true,
        enumerable: true,
        get: function() {
          // 开发环境提示一次；打包版静默（避免玩家控制台噪音）
          if (!warned[name] && !window.__isPackaged) {
            warned[name] = true;
            console.warn('[DRL] window.' + name + ' 为兼容期保留，请改用 window.DRL.' + name);
          }
          return registry[name];
        },
        set: function(v) { registry[name] = v; api[name] = v; }  // 写穿（测试桩 window.X = {...} 依赖）
      });
    } catch (e) {
      // 极端环境（属性不可重定义）退回直挂
      window[name] = obj;
    }
    return obj;
  }

  api.register = register;
  return api;
})();
