// lua_runtime.js — 可选Lua脚本引擎（⚠️ 当前未启用）
// 使用 lua-in-js 库支持Mod热重载脚本
// 参考: 觅长生xLua热重载 / WulinSH的XLua集成
//
// ⚠️ 重要（2026-10-14）：lua-in-js 依赖从未安装（package.json 无此依赖），
// 因此 init() 永远走 "engine not available" 分支，Mod 的 Lua 脚本【不会被执行】。
// Mod 作者目前只能使用 JSON 覆盖（manifest.files）与资源（assets/）。
// 若要真正启用：npm i lua-in-js 并在 index.html 中 <script> 引入该库全局 `lua`。
// 在此之前，manifest.luaScripts 字段会被收集但静默忽略。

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

DRL.register('LuaRT', new LuaRuntime());
