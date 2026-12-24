// save_manager.js — 分槽存档读写（IndexedDB持久化）
// 融合: 觅长生纯文本JSON + WulinSH分槽+全局分离
// 存储层: IndexedDB（主）→ localStorage（降级）

class SaveManager {
  constructor() {
    this.currentSlot = -1;
    this.autoSaveInterval = 60000;
    this._autoSaveTimer = null;
    this._db = null;
    this._dbInitPromise = this._initDB();
  }

  // ── IndexedDB 初始化 ──────────────────────────
  async _initDB() {
    // 修复（2026-10-10 审查 P2）：Electron 环境下所有存取走 gameAPI（AppData 文件），
    // IndexedDB 初始化纯属浪费，且测试桩环境下 indexedDB 不存在会抛 TypeError 噪音。
    // 有 gameAPI 就直接短路。
    if (window.gameAPI) {
      this._db = null;
      return false;
    }
    return new Promise((resolve) => {
      try {
        const request = indexedDB.open('dragon_ridge_legend', 1);
        request.onupgradeneeded = (e) => {
          const db = e.target.result;
          if (!db.objectStoreNames.contains('saves')) {
            db.createObjectStore('saves', { keyPath: 'slot' });
          }
          if (!db.objectStoreNames.contains('globals')) {
            db.createObjectStore('globals', { keyPath: 'key' });
          }
        };
        request.onsuccess = (e) => {
          this._db = e.target.result;
          resolve(true);
        };
        request.onerror = () => {
          console.warn('[SaveManager] IndexedDB 不可用，降级到 localStorage');
          this._db = null;
          resolve(false);
        };
        request.onblocked = () => {
          console.warn('[SaveManager] IndexedDB 被阻塞，降级到 localStorage');
          this._db = null;
          resolve(false);
        };
      } catch (e) {
        console.warn('[SaveManager] IndexedDB 异常，降级到 localStorage:', e);
        this._db = null;
        resolve(false);
      }
    });
  }

  async _ensureDB() {
    await this._dbInitPromise;
  }

  _hasDB() { return this._db !== null && this._db !== undefined; }

  // ── 事务辅助 ──────────────────────────────────
  _dbOp(storeName, mode, fn) {
    return new Promise((resolve, reject) => {
      if (!this._hasDB()) { resolve(null); return; }
      try {
        const tx = this._db.transaction(storeName, mode);
        const store = tx.objectStore(storeName);
        let result;
        const req = fn(store);
        req.onsuccess = () => { result = req.result; };
        tx.oncomplete = () => resolve(result);
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error || new Error('Transaction aborted'));
      } catch (e) {
        reject(e);
      }
    });
  }

  // ── 游戏存档读写 ──────────────────────────────
  async saveGame(slot, data) {
    await this._ensureDB();
    if (window.gameAPI) {
      // 修复：Electron 路径此前不设置 currentSlot → startAutoSave 的 `currentSlot >= 0`
      // 守卫恒 false，新开档的自动存档（60s 间隔）从未生效。
      this.currentSlot = slot;
      return await window.gameAPI.saveGame(slot, data);
    }
    this.currentSlot = slot;
    if (this._hasDB()) {
      try {
        await this._dbOp('saves', 'readwrite', store => store.put({ slot, data, timestamp: Date.now() }));
        return true;
      } catch (e) {
        console.warn('[SaveManager] IndexedDB 保存失败，降级 localStorage:', e);
      }
    }
    // 降级 localStorage
    try {
      localStorage.setItem('dragon_ridge_save_' + slot, JSON.stringify({ data, timestamp: Date.now() }));
    } catch (e) { return false; }
    return true;
  }

  async loadGame(slot) {
    await this._ensureDB();
    if (window.gameAPI) {
      const data = await window.gameAPI.loadGame(slot);
      if (data && Object.keys(data).length > 0) {
        this.currentSlot = slot;
        return data;
      }
      return null;
    }
    // 尝试 IndexedDB
    if (this._hasDB()) {
      try {
        const record = await this._dbOp('saves', 'readonly', store => store.get(slot));
        if (record && record.data) {
          this.currentSlot = slot;
          return record.data;
        }
      } catch (e) {
        console.warn('[SaveManager] IndexedDB 读取失败，尝试 localStorage:', e);
      }
    }
    // 降级 localStorage
    return this._localFallbackLoad(slot);
  }

  async listSaves() {
    await this._ensureDB();
    if (window.gameAPI) {
      return await window.gameAPI.listSaves();
    }
    // 尝试 IndexedDB
    if (this._hasDB()) {
      try {
        const records = await this._dbOp('saves', 'readonly', store => store.getAll());
        if (records && records.length > 0) {
          return records.map(r => ({
            slot: r.slot,
            level: (r.data && r.data.hero) ? (r.data.hero.level || 1) : 1,
            playTime: r.timestamp ? new Date(r.timestamp).toLocaleString() : '?'
          }));
        }
      } catch (e) {
        console.warn('[SaveManager] IndexedDB 列表失败，尝试 localStorage:', e);
      }
    }
    // 降级 localStorage：扫描所有槽位
    const results = [];
    for (let i = 0; i <= 4; i++) {
      const raw = localStorage.getItem('dragon_ridge_save_' + i);
      if (raw) {
        try {
          const record = JSON.parse(raw);
          const data = record.data || record;
          results.push({
            slot: i,
            level: (data.hero && data.hero.level) || 1,
            playTime: record.timestamp ? new Date(record.timestamp).toLocaleString() : '?'
          });
        } catch (e) {}
      }
    }
    return results;
  }

  async deleteSave(slot) {
    await this._ensureDB();
    if (window.gameAPI) {
      return await window.gameAPI.deleteSave(slot);
    }
    if (this._hasDB()) {
      try {
        await this._dbOp('saves', 'readwrite', store => store.delete(slot));
        return true;
      } catch (e) {}
    }
    localStorage.removeItem('dragon_ridge_save_' + slot);
    return true;
  }

  // ── 全局设置读写 ──────────────────────────────
  async saveGlobal(key, data) {
    await this._ensureDB();
    if (window.gameAPI) {
      return await window.gameAPI.saveGlobal(key, data);
    }
    if (this._hasDB()) {
      try {
        await this._dbOp('globals', 'readwrite', store => store.put({ key, value: data }));
        return true;
      } catch (e) {}
    }
    try {
      localStorage.setItem('dragon_ridge_global_' + key, JSON.stringify(data));
    } catch (e) {}
    return true;
  }

  async loadGlobal(key) {
    await this._ensureDB();
    if (window.gameAPI) {
      return await window.gameAPI.loadGlobal(key);
    }
    if (this._hasDB()) {
      try {
        const record = await this._dbOp('globals', 'readonly', store => store.get(key));
        if (record && record.value !== undefined) return record.value;
      } catch (e) {}
    }
    try {
      const raw = localStorage.getItem('dragon_ridge_global_' + key);
      return raw ? JSON.parse(raw) : null;
    } catch (e) { return null; }
  }

  // ── Hero 打包/解包 ────────────────────────────
  packHeroData(hero) {
    return {
      name: hero.name, level: hero.level, xp: hero.xp, gold: hero.gold,
      maxHp: hero.maxHp, hp: hero.hp, baseAtk: hero.baseAtk, baseDef: hero.baseDef,
      weaponKey: hero.weapon ? hero.weapon.key || hero.weapon.name : null,
      armorKey: hero.armor ? hero.armor.key || hero.armor.name : null,
      potions: hero.potions, skills: hero.skills || [],
      passives: hero.passives || [],
      talents: hero.talents || [],
      atkBuff: hero.atkBuff || 0, stunTurns: hero.stunTurns || 0,
      poisonTurns: hero.poisonTurns || 0, bleedTurns: hero.bleedTurns || 0,
      blessingStacks: hero.blessingStacks || 0,
      defDebuff: hero.defDebuff || 0, defDebuffPct: hero.defDebuffPct || 0, defDebuffTurns: hero.defDebuffTurns || 0,
      defBuff: hero.defBuff || 0,
      _deathSaveUsed: hero._deathSaveUsed || false,
      rallyStacks: hero.rallyStacks || 0,
      _combatShield: hero._combatShield || 0,
      _awakeningTurns: hero._awakeningTurns || 0,
      _awakeningAtkBuff: hero._awakeningAtkBuff || 0,
      _awakeningDefBuff: hero._awakeningDefBuff || 0,
      _awakeningCdAccel: hero._awakeningCdAccel || 0,
      stats: hero.stats || { STR: 5, INT: 5, CHA: 5, CON: 5, WIL: 5, AGI: 5 },
      row: hero.row || 'front',
      _curveGainHp: hero._curveGainHp || 0,
      _curveGainAtk: hero._curveGainAtk || 0,
      _curveGainDef: hero._curveGainDef || 0,
      _talentGoldSpent: hero._talentGoldSpent || 0,
      _respecUsed: !!hero._respecUsed,
      _boostTrainUsed: hero._boostTrainUsed || 0,
      _boostTrainWeek: hero._boostTrainWeek || 0
    };
  }

  unpackHeroData(data) {
    return {
      name: data.name, level: data.level, xp: data.xp, gold: data.gold,
      maxHp: data.maxHp, hp: data.hp, baseAtk: data.baseAtk, baseDef: data.baseDef,
      weapon: null, armor: null,
      potions: data.potions, skills: data.skills || [],
      passives: data.passives || [],
      talents: data.talents || [],
      atkBuff: data.atkBuff || 0, stunTurns: data.stunTurns || 0,
      poisonTurns: data.poisonTurns || 0, bleedTurns: data.bleedTurns || 0,
      blessingStacks: data.blessingStacks || 0,
      defDebuff: data.defDebuff || 0, defDebuffPct: data.defDebuffPct || 0, defDebuffTurns: data.defDebuffTurns || 0,
      defBuff: data.defBuff || 0,
      _deathSaveUsed: data._deathSaveUsed || false,
      rallyStacks: data.rallyStacks || 0,
      _combatShield: data._combatShield || 0,
      _awakeningTurns: data._awakeningTurns || 0,
      _awakeningAtkBuff: data._awakeningAtkBuff || 0,
      _awakeningDefBuff: data._awakeningDefBuff || 0,
      _awakeningCdAccel: data._awakeningCdAccel || 0,
      stats: data.stats || { STR: 5, INT: 5, CHA: 5, CON: 5, WIL: 5, AGI: 5 },
      row: data.row || 'front',
      _curveGainHp: data._curveGainHp || 0,
      _curveGainAtk: data._curveGainAtk || 0,
      _curveGainDef: data._curveGainDef || 0,
      _talentGoldSpent: data._talentGoldSpent || 0,
      _respecUsed: !!data._respecUsed,
      _boostTrainUsed: data._boostTrainUsed || 0,
      _boostTrainWeek: data._boostTrainWeek || 0
    };
  }

  // ── 自动存档 ──────────────────────────────────
  startAutoSave(callback) {
    this._autoSaveTimer = setInterval(() => {
      // 只要已有活跃存档（currentSlot >= 0），自动存档回调固定写 Slot 0，防止覆盖手动槽位 1~4
      if (this.currentSlot >= 0 && callback) callback(0);
    }, this.autoSaveInterval);
  }

  stopAutoSave() {
    if (this._autoSaveTimer) {
      clearInterval(this._autoSaveTimer);
      this._autoSaveTimer = null;
    }
  }

  _localFallbackLoad(slot) {
    try {
      const raw = localStorage.getItem('dragon_ridge_save_' + slot);
      if (!raw) return null;
      const record = JSON.parse(raw);
      return record.data || record;
    } catch (e) { return null; }
  }
}

DRL.register('SaveMgr', new SaveManager());
