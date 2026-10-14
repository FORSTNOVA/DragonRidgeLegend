// lua_runtime.js — 可选Lua脚本引擎
// 使用 lua-in-js 库支持Mod热重载脚本
// 参考: 觅长生xLua热重载 / WulinSH的XLua集成

class LuaRuntime {
  constructor() {
    this.engine = null;
    this.loaded = false;
    this.hooks = {};
  }

  async init() {
    if (typeof lua !== 'undefined') {
      try {
        this.engine = await lua.createEngine();
        this.loaded = true;
      } catch (e) {
        console.warn('[LuaRuntime] Lua engine not available, scripts disabled');
      }
    }
    this.hooks = {
      onBattleStart: [],
      onBattleEnd: [],
      onLevelUp: [],
      onItemBuy: [],
      onDeath: [],
      onStoryNode: []
    };
  }

  registerHook(event, luaFuncName) {
    if (!this.loaded) return;
    this.hooks[event] = this.hooks[event] || [];
    this.hooks[event].push(luaFuncName);
  }

  async executeHook(event, context = {}) {
    if (!this.loaded || !this.engine) return;
    const funcs = this.hooks[event] || [];
    for (const funcName of funcs) {
      try {
        await this.engine.call(funcName, JSON.stringify(context));
      } catch (e) {
        console.warn('[LuaRuntime] Hook error:', event, funcName, e);
      }
    }
  }

  async loadScript(code, modName) {
    if (!this.loaded || !this.engine) return false;
    try {
      await this.engine.doString(code);
      return true;
    } catch (e) {
      console.warn('[LuaRuntime] Script load failed:', modName, e);
      return false;
    }
  }

  async loadModScripts() {
    if (!window.ModMgr) return;
    for (const script of window.ModMgr.activeLuaScripts) {
      await this.loadScript(script.code, script.mod);
    }
  }
}

window.LuaRT = new LuaRuntime();
