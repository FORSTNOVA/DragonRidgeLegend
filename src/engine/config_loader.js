// config_loader.js — JSON配置加载 + 本地化解析 + 引用解析
// 融合: 鬼谷全字符串 + 觅长生字典式 + WulinSH分层

class ConfigLoader {
  constructor() {
    this.configs = {};
    this.locText = {};
    this.locale = 'zh-CN';
    this.loaded = false;
  }

  async init(locale = 'zh-CN') {
    this.locale = locale;
    this.configs = {};
    if (window.gameAPI) {
      try {
        const rawConfigs = await window.gameAPI.loadAllConfigs();
        // Normalize keys: "/GeneratedData/EnemyConfig.json" → "EnemyConfig"
        for (const [key, value] of Object.entries(rawConfigs || {})) {
          const cleanKey = key.replace(/^.*[/\\]/, '').replace('.json', '');
          this.configs[cleanKey] = value;
        }
      } catch (e) {
        console.error('[ConfigLoader] Failed to load configs via IPC:', e);
      }
    }
    await this.loadLocText();
    this.loaded = true;
  }

  async loadLocText() {
    // Loc data already loaded via loadAllConfigs; extract from configs
    this.locText = {};
    // 修复：英文表相对中文缺 244 个 key，原先缺 key 时 get() 直接返回原始 key。
    // 现在先以 zh-CN 打底，locale=en 时再用 en 覆盖——缺失的英文条目回退到中文。
    const zhData = this.configs['LocalText_zh-CN'] || {};
    const enData = this.configs['LocalText_en'] || {};
    for (const [id, entry] of Object.entries(zhData)) {
      if (entry && entry['zh-CN'] !== undefined) this.locText[id] = entry['zh-CN'];
    }
    if (this.locale === 'en') {
      for (const [id, entry] of Object.entries(enData)) {
        if (entry && entry['en'] !== undefined) this.locText[id] = entry['en'];
      }
    }
  }

  get(key) {
    if (this.locText[key]) return this.locText[key];
    // 修复：部分本地化条目带 `_text` 后缀（如 dialogue_elder_cavern_hint_text），
    // 而数据表引用的是无后缀 key（如 dialogue_elder_cavern_hint）。
    // 原先直接返回 key 本身 → 剧情对话在游戏里显示原始 key 字符串。
    // 数据审计实测 19 处引用缺失，其中 14 处可由本 fallback 完全救回。
    // 双向尝试：新写的表用 _text 也能命中老的无后缀 key。
    if (key && this.locText[key + '_text']) return this.locText[key + '_text'];
    if (key && this.locText[key.replace(/_text$/, '')]) {
      return this.locText[key.replace(/_text$/, '')];
    }
    return key;
  }

  getTable(name) {
    return this.configs[name] || {};
  }

  getById(tableName, id) {
    const table = this.configs[tableName];
    return table ? table[id] || null : null;
  }

  getByKey(tableName, key) {
    const table = this.configs[tableName];
    if (!table) return null;
    for (const [id, entry] of Object.entries(table)) {
      if (entry.key === key) return entry;
    }
    return null;
  }

  resolveRefs(tableName, idsStr) {
    if (!idsStr) return [];
    return idsStr.split('|').filter((_, i) => i % 2 === 0)
      .map(id => this.getById(tableName, id))
      .filter(Boolean);
  }

  resolveWithWeights(tableName, pipeStr) {
    if (!pipeStr) return [];
    const parts = pipeStr.split('|');
    const result = [];
    for (let i = 0; i < parts.length; i += 2) {
      const entry = this.getById(tableName, parts[i]);
      if (entry) result.push({ ...entry, key: parts[i], weight: parseFloat(parts[i + 1] || '1.0') });
    }
    return result;
  }

  getParams() {
    return this.configs['GameParams'] || {};
  }

  getParam(key) {
    const params = this.getParams();
    for (const [_, entry] of Object.entries(params)) {
      if (entry.key === key) return entry.value;
    }
    return null;
  }

  getParamNum(key, fallback = 0) {
    const v = this.getParam(key);
    return v !== null ? parseFloat(v) : fallback;
  }

  getHeroConfig() {
    const hero = this.configs['HeroConfig'] || {};
    const result = {};
    for (const [_, entry] of Object.entries(hero)) {
      if (entry.key && entry.value !== undefined) result[entry.key] = entry.value;
    }
    return result;
  }

  getEnemiesForZone(zoneKey) {
    const pool = this.configs['EnemyPoolConfig'];
    if (!pool || !pool[zoneKey]) return [];
    return this.resolveWithWeights('EnemyConfig', pool[zoneKey].enemies);
  }

  getFormationsForZone(zoneKey) {
    var pool = this.configs['EnemyPoolConfig'];
    if (!pool || !pool[zoneKey]) return null;

    var zoneCfg = pool[zoneKey];
    // 新格式：formations 数组
    if (zoneCfg.formations && zoneCfg.formations.length > 0) {
      return zoneCfg.formations;
    }

    // 旧格式兼容：将 enemies 管道字符串转换为单一编队（全部前排）
    if (zoneCfg.enemies) {
      var entries = this.resolveWithWeights('EnemyConfig', zoneCfg.enemies);
      if (entries.length === 0) return null;
      // 将每个敌人分别做成单人编队（加权随机等效于旧行为）
      var result = [];
      for (var i = 0; i < entries.length; i++) {
        result.push({
          formationId: zoneKey + '_legacy_' + i,
          weight: Math.round(entries[i].weight * 100),
          front: [entries[i].key || entries[i].id],
          back: []
        });
      }
      return result;
    }

    return null;
  }
}

DRL.register('Config', new ConfigLoader());
