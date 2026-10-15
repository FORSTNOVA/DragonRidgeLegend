// mod_manager.js — Mod扫描/合并/冲突检测
// 融合: BepInEx扁平扫描(觅长生) + JSON覆盖合并(鬼谷) + Lua钩子

class ModManager {
  constructor() {
    this.mods = [];
    this.activeLuaScripts = [];
    this.safeMode = false;
    this.conflictLog = [];
  }

  async init(safeMode = false) {
    this.safeMode = safeMode;
    this.mods = [];
    this.conflictLog = [];
    if (safeMode) return;

    if (window.gameAPI) {
      try {
        const modList = await window.gameAPI.listMods();
        if (modList && modList.length > 0) {
          for (const mod of modList) {
            this.mods.push({
              name: mod.name,
              version: mod.manifest ? mod.manifest.version : undefined,
              path: mod.name,
              manifest: mod.manifest || {},
              priority: (mod.manifest && mod.manifest.priority) || 0
            });
          }
          this.mods.sort((a, b) => a.priority - b.priority);
        }
      } catch (e) {
        console.warn('[ModManager] Failed to list mods:', e);
      }
    }
  }

  async applyOverrides(baseConfigs) {
    if (this.safeMode || this.mods.length === 0) return baseConfigs;

    const merged = JSON.parse(JSON.stringify(baseConfigs));
    for (const mod of this.mods) {
      await this._applyModConfig(mod, merged);
    }
    return merged;
  }

  async _applyModConfig(mod, baseConfigs) {
    if (!window.gameAPI) return;
    const configFiles = mod.manifest && mod.manifest.files ? mod.manifest.files : [];

    for (const tablePath of configFiles) {
      try {
        const modConfig = await window.gameAPI.getModConfig(mod.name, tablePath);
        if (!modConfig) continue;

        // Derive table name from path, e.g. "config/EnemyConfig.json" or "GeneratedData/EnemyConfig.json"
        const tableName = tablePath.replace(/^.*[/\\]/, '').replace('.json', '');
        if (!baseConfigs[tableName]) {
          baseConfigs[tableName] = {};
        }

        for (const [id, entry] of Object.entries(modConfig)) {
          if (baseConfigs[tableName][id]) {
            this.conflictLog.push({
              mod: mod.name,
              table: tableName,
              id: id,
              message: 'Overridden by mod: ' + mod.name
            });
          }
          baseConfigs[tableName][id] = entry;
        }
      } catch (e) {
        console.warn('[ModManager] Failed to apply mod config:', mod.name, tablePath, e);
      }
    }
  }

  async loadLuaScripts() {
    this.activeLuaScripts = [];
    if (this.safeMode) return;

    for (const mod of this.mods) {
      if (mod.manifest && mod.manifest.luaScripts) {
        for (const luaPath of mod.manifest.luaScripts) {
          try {
            const code = await this._fetchLua(mod.name, luaPath);
            if (code) {
              this.activeLuaScripts.push({ mod: mod.name, path: luaPath, code });
            }
          } catch (e) {
            console.warn('[ModManager] Lua load failed:', mod.name, luaPath, e);
          }
        }
      }
    }
  }

  async _fetchLua(modName, luaPath) {
    if (window.gameAPI) {
      return await window.gameAPI.getModLua(modName, luaPath);
    }
    return null;
  }

  getConflictReport() {
    return this.conflictLog;
  }

  getActiveMods() {
    return this.mods.map(m => ({ name: m.name, version: m.version }));
  }
}

DRL.register('ModMgr', new ModManager());
