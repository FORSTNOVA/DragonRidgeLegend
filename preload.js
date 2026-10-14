// ═══════════════════════════════════════════════
// 龙脊传说 — Electron Preload (上下文桥接)
// ═══════════════════════════════════════════════
const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('gameAPI', {
  // ── 启动信息 ──────────────────────────
  getLaunchMode: () => ipcRenderer.invoke('get-launch-mode'),
  getAppPath: () => ipcRenderer.invoke('get-app-path'),
  getUserDataPath: () => ipcRenderer.invoke('get-userdata-path'),
  getRootDir: () => ipcRenderer.invoke('get-root-dir'),

  // ── 配置加载 ──────────────────────────
  loadConfig: (tablePath) => ipcRenderer.invoke('load-config', tablePath),
  loadAllConfigs: () => ipcRenderer.invoke('load-all-configs'),

  // ── 存档系统 ──────────────────────────
  /**
   * 保存游戏
   * @param {string} slot - '0'|'1'|'2'|'auto'
   * @param {object} data - { hero, story, world, metadata }
   */
  saveGame: (slot, data) => ipcRenderer.invoke('save-game', slot, data),

  /**
   * 加载游戏
   * @param {string} slot - '0'|'1'|'2'|'auto'
   * @returns {object|null} - { hero, story, world, metadata }
   */
  loadGame: (slot) => ipcRenderer.invoke('load-game', slot),

  /**
   * 列出所有存档
   * @returns {Array} - [{ slot, metadata }]
   */
  listSaves: () => ipcRenderer.invoke('list-saves'),

  /**
   * 删除存档
   * @param {string} slot
   */
  deleteSave: (slot) => ipcRenderer.invoke('delete-save', slot),

  // ── 全局持久数据 ──────────────────────
  /**
   * 保存全局数据（跨存档）
   * @param {string} key - 'achievements'|'settings'
   * @param {object} data
   */
  saveGlobal: (key, data) => ipcRenderer.invoke('save-global', key, data),

  /**
   * 加载全局数据
   * @param {string} key
   */
  loadGlobal: (key) => ipcRenderer.invoke('load-global', key),

  // ── Mod 管理 ──────────────────────────
  /**
   * 列出所有已安装Mod
   * @returns {Array} - [{ name, manifest }]
   */
  listMods: () => ipcRenderer.invoke('list-mods'),

  /**
   * 获取Mod配置数据
   * @param {string} modName
   * @param {string} tablePath - e.g. 'GeneratedData/EnemyConfig.json'
   */
  getModConfig: (modName, tablePath) => ipcRenderer.invoke('get-mod-config', modName, tablePath),

  /**
   * 获取Mod资源路径
   * @param {string} modName
   * @param {string} assetPath
   * @returns {string|null} - 文件系统路径或null
   */
  getModAssetPath: (modName, assetPath) => ipcRenderer.invoke('get-mod-asset-path', modName, assetPath),

  /**
   * 获取Mod Lua脚本
   * @param {string} modName
   * @param {string} luaPath
   * @returns {string|null} - Lua源码或null
   */
  getModLua: (modName, luaPath) => ipcRenderer.invoke('get-mod-lua', modName, luaPath),

  // ── 应用控制 ──────────────────────────
  quit: () => ipcRenderer.invoke('quit'),

  /**
   * 调整主窗口尺寸（'small'|'medium'|'large'|'full'）
   */
  setWindowSize: (size) => ipcRenderer.invoke('set-window-size', size),

  // ── 测试 ──────────────────────────────
  testReport: (results) => ipcRenderer.invoke('test-report', results)
});
