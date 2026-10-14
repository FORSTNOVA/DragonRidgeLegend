// core.js — 游戏主循环 + 全局状态管理（扩展版：4城镇 + 30章剧情）
// 整合所有引擎模块，提供统一的游戏状态接口

class GameCore {
  constructor() {
    this.hero = null;
    this.storyState = null;
    this.scheduleState = null;
    this.npcRelations = {};
    this.battleLog = [];
    this.maxLogEntries = 60;
    this.initialized = false;
    this.currentTown = 'ashford';
    this.party = [];
    this.scheduleMode = false;
    // 游玩时长追踪（修复：playTime 从未写入 → 存档列表时间恒 '?'）
    this._playTimeMin = 0;
    this._sessionStart = Date.now();
  }

  async init() {
    if (window.Config) await window.Config.init('zh-CN');
    if (window.ModMgr) await window.ModMgr.init(window.__safeMode || false);
    if (window.ModMgr && window.Config) {
      window.Config.configs = await window.ModMgr.applyOverrides(window.Config.configs);
      // TownConfig 可能被 Mod 覆盖，必须在此（覆盖之后）失效城镇表缓存，
      // 否则会缓存到未覆盖的原始表，Mod 加城镇不生效。
      this._townTableCache = undefined;
    }
    if (window.SaveMgr) window.SaveMgr.startAutoSave((slot) => this.autoSave(slot));
    if (window.AchieveSys) await window.AchieveSys.init();
    if (window.StoryEng) await window.StoryEng.loadAll();
    if (window.DialogueEng) await window.DialogueEng.loadAll();
    // 修复：Lua mod 管线原先从未被接线（loadModScripts 无调用方）。
    // 现在按顺序加载 mod Lua 脚本并注入运行时；未提供 lua 库时各步骤自动 no-op。
    if (window.ModMgr) await window.ModMgr.loadLuaScripts();
    if (window.LuaRT) await window.LuaRT.init();
    if (window.LuaRT) await window.LuaRT.loadModScripts();
    if (window.PartySys) await window.PartySys.init();
    if (window.TimeSys) { /* TimeSys is stateless, no init needed */ }
    if (window.MoodSys) { /* MoodSys is stateless */ }
    if (window.ActivitySys) await window.ActivitySys.init();
    if (window.NPCRelSys) await window.NPCRelSys.init(this);
    // 音频系统初始化
    if (window.AudioSys && !window.AudioSys._initialized) window.AudioSys.init();
    this.initialized = true;
  }

  newGame() {
    const heroCfg = window.Config ? window.Config.getHeroConfig() : {};
    this.hero = {
      name: heroCfg.heroName || '里奥',
      level: parseInt(heroCfg.heroStartLevel || '1'),
      xp: parseInt(heroCfg.heroStartXp || '0'),
      gold: parseInt(heroCfg.heroStartGold || '0'),
      maxHp: parseInt(heroCfg.heroBaseHp || '50'),
      hp: parseInt(heroCfg.heroBaseHp || '50'),
      baseAtk: parseInt(heroCfg.heroBaseAtk || '5'),
      baseDef: parseInt(heroCfg.heroBaseDef || '2'),
      weapon: null,
      armor: null,
      potions: parseInt(heroCfg.heroStartPotions || '3'),
      skills: [],
      passives: [],
      talents: [],
      atkBuff: 0,
      stunTurns: 0,
      poisonTurns: 0,
      bleedTurns: 0,
      blessingStacks: 0,
      defDebuff: 0, defDebuffPct: 0, defDebuffTurns: 0,
      defBuff: 0,
      _deathSaveUsed: false,
      rallyStacks: 0,
      _combatShield: 0,
      _awakeningTurns: 0,
      _awakeningAtkBuff: 0,
      _awakeningDefBuff: 0,
      _awakeningCdAccel: 0,
      // ── 站位系统字段 ──
      row: 'front',          // 默认前排
      _rowSwitchesUsed: 0,   // 本场已切换次数

      stats: {
        STR: 5, INT: 5, CHA: 5,
        CON: 5, WIL: 5, AGI: 5
      }
    };

    this.storyState = {
      intro_shown: false,
      // 区域探索标记
      woods_entered: false, cavern_entered: false, peak_entered: false,
      boulder_mines_entered: false, boulder_pass_entered: false,
      luminara_plains_entered: false, luminara_ruins_entered: false,
      capital_road_entered: false, capital_underground_entered: false,
      // 隐藏区域
      eastern_wilds_entered: false, dragon_shrine_entered: false,
      dream_realm_entered: false,
      forest_cleared: false, cavern_cleared: false, // 关卡设计修复：原为空数组 []，导致 isHiddenZoneUnlocked 中 !storyState[flag] 永远为 false，requireFlag 失效
      // NPC相遇标记
      met_elena: false, met_mordred: false, met_adrian: false,
      met_isabel: false, met_merlin: false, met_edmond: false,
      met_silas: false, met_lyra: false, met_cassandra: false,
      met_lilian: false, met_oldethan: false, met_elsa: false,
      met_said: false, met_lucius: false, met_crow: false,
      met_ernest: false, met_cecilia: false, met_augustus: false,
      met_sera: false, met_ironheart: false, met_ivy: false,
      met_gabriel: false, met_kingordwin: false, met_king_reynard: false,
      // 剧情推进标记
      defeated_mordred: false, defeated_zeras: false,
      defeated_shadow_whelp: false, defeated_void_voice: false,
      defeated_wild_guardian: false, defeated_ancient_dragon_golem: false,
      boss_defeated: false, game_completed: false,
      obtained_hero_blade: false,
      blade_awakened: false,        // 英雄之刃觉醒
      dragon_contract: false,       // 龙之契约缔结
      shadow_council_exposed: false, // 暗影议会揭露
      edmond_sacrificed: false,     // 艾德蒙牺牲
      allen_sacrificed: false,      // 艾伦长老牺牲
      netharion_purified: false,    // 奈萨里奥净化
      // 隐藏剧情标记
      dream_of_dragon: false,       // 龙之梦
      dream_of_goddess: false,      // 女神之梦
      lilian_herb_quest: false,     // 莉莉安药草任务
      oldethan_prophecy: false,     // 老伊森预言
      elsa_blessing: false,         // 艾尔莎祝福
      ancient_text_read: 0,        // 古代文献阅读计数
      dragon_scale_collected: 0,   // 龙鳞碎片收集
      goddess_tear_obtained: false, // 女神之泪获得
      shadow_memory_witnessed: false, // 暗影记忆见证
      hidden_boss_defeated: 0,     // 隐藏BOSS击败数
      cecilia_song_heard: false,   // 塞西莉亚之歌
      // 城镇解锁
      boulder_town_unlocked: false,
      luminara_city_unlocked: false,
      capital_unlocked: false,
      // 队伍标记
      elena_joined: false,
      mordred_joined: false,
      adrian_joined: false,
      // ── 叙事Flag（结局判定用） ──
      focus_sword: false, focus_scholar: false,
      trusted_mordred: false,
      saved_village: false, pursued_dragon: false,
      corruption_1: false, corruption_2: false, corruption_final: false,
      final_destroy: false, final_absorb: false, final_purify: false,
      exam_failed_A: false, dragon_defeated: false,
      hans_line_stage4: false, mordred_line_stage4: false, eileen_line_stage3: false,
    };
    if (window.EndingSys) window.EndingSys.initFlags(this.storyState);
    this.currentTown = 'ashford';
    this.party = [];
    this.battleLog = [];
    this.scheduleState = this._createDefaultSchedule();
    this.npcRelations = {};
    this.scheduleMode = true;
    this.addLog('✨ 一段新的传说即将展开……艾尔德兰大陆的命运之轮开始转动。', 'story');
    // 从属性推导战斗数值
    if (window.LevelSys) window.LevelSys.recalcCombatStats(this.hero);
    // 播放阿什福德村 BGM + 环境音
    if (window.GameAudio) {
      window.GameAudio.switchTownBGM('ashford');
      window.GameAudio.switchAmbience('ashford');
    }
    // 修复：序章故事（Story_Prophecy）此前无任何触发点，从未播放
    this.triggerStory('game_start');
  }

  _createDefaultSchedule() {
    return {
      year: 1, month: 3, week: 1, season: 'spring', totalWeeks: 1,
      actionPoints: 10, patiencePoints: 3,
      mood: 100, fatigue: 0, darkValue: 0,
      careerPath: null, courseScores: {}, talentPoints: 0,
      activitiesDone: [],
      firstScheduleWeek: true, tutorialCompleted: false,
      examResults: {},
      examUnlocks: {},
      examTrainingBonus: 0
    };
  }

  async loadGame(slot) {
    if (!window.SaveMgr) return false;
    const data = await window.SaveMgr.loadGame(slot);
    if (!data) return false;

    if (data.hero) {
      this.hero = window.SaveMgr.unpackHeroData(data.hero);
      if (data.hero.weaponKey && window.Config) {
        this.hero.weapon = window.Config.getByKey('WeaponConfig', data.hero.weaponKey);
      }
      if (data.hero.armorKey && window.Config) {
        this.hero.armor = window.Config.getByKey('ArmorConfig', data.hero.armorKey);
      }
    }
    if (data.storyState) { this.storyState = data.storyState; if (window.EndingSys) window.EndingSys.initFlags(this.storyState); }
    if (data.scheduleState) {
      this.scheduleState = data.scheduleState;
      this.scheduleMode = true;
    } else if (!this.scheduleState) {
      this.scheduleState = this._createDefaultSchedule();
    }
    if (data.npcRelations) this.npcRelations = data.npcRelations;
    if (data.battleLog) this.battleLog = data.battleLog;
    if (data.currentTown) this.currentTown = data.currentTown;
    if (data.party) this.party = data.party;
    if (data.totalKills !== undefined && window.AchieveSys) {
      window.AchieveSys.totalKills = data.totalKills;
    }
    if (window.SkillSys) {
      window.SkillSys.resetAllCooldowns();
      if (data.skillCDs) {
        for (const [key, cd] of Object.entries(data.skillCDs)) {
          window.SkillSys.cooldowns[key] = cd;
        }
      }
    }

    if (!this.hero.stats) {
      this.hero.stats = { STR: 5, INT: 5, CHA: 5, CON: 5, WIL: 5, AGI: 5 };
    }
    if (!this.hero.talents) {
      this.hero.talents = [];
    }
    if (window.SkillSys && (!this.hero.passives || this.hero.passives.length === 0)) {
      this._grantRetroactiveUnlocks(this.hero);
    }
    // 从属性重新推导战斗数值
    if (window.LevelSys) window.LevelSys.recalcCombatStats(this.hero);
    // 修复：读档时继承累计游玩时长，并重置会话计时起点
    this._playTimeMin = data.playTime || 0;
    this._sessionStart = Date.now();
    this.addLog('🗡 冒险继续……欢迎回来！', 'heal');
    // 恢复当前城镇的 BGM + 环境音
    if (window.GameAudio) {
      window.GameAudio.switchTownBGM(this.currentTown);
      window.GameAudio.switchAmbience(this.currentTown);
    }
    return true;
  }

  async saveGame(slot) {
    if (!window.SaveMgr) return;
    const data = {
      hero: window.SaveMgr.packHeroData(this.hero),
      storyState: this.storyState,
      scheduleState: this.scheduleState,
      npcRelations: this.npcRelations,
      battleLog: this.battleLog,
      currentTown: this.currentTown,
      party: this.party,
      totalKills: window.AchieveSys ? window.AchieveSys.totalKills : 0,
      skillCDs: window.SkillSys ? { ...window.SkillSys.cooldowns } : {},
      // 修复：写入累计游玩时长（分钟），存档列表不再显示 '?'
      playTime: this._playTimeMin + Math.floor((Date.now() - this._sessionStart) / 60000)
    };
    await window.SaveMgr.saveGame(slot, data);
  }

  async autoSave(slot) {
    await this.saveGame(slot >= 0 ? slot : 0);
  }

  addLog(msg, cls = '') {
    this.battleLog.unshift({ msg, cls });
    if (this.battleLog.length > this.maxLogEntries) this.battleLog.pop();
    if (this.onLogUpdate) this.onLogUpdate();
  }

  getLog() { return this.battleLog; }

  // ── 状态变更通知（渐进解耦的注入点）───────────────────
  // 背景：hero.hp/gold/xp/level 与 storyState 的直接赋值点分散在 10+ 个模块
  // （hp 24 处、gold 19 处）。全量收口风险过高，因此这里提供**统一写入方法 +
  // 事件广播**，但不强制改造既有写入方——新代码走 set* 方法即可自动获得通知，
  // 旧代码保持原样直调，行为不变。
  //
  // 订阅示例：
  //   window.Events.on('hp_changed',   (d) => Renderer.renderStats());
  //   window.Events.on('gold_changed', (d) => Renderer.renderStats());
  //   window.Events.on('stat_changed', (d) => Renderer.renderStats());

  // 广播 hero 属性变更。changed 为变更字段名数组，便于订阅方做增量判断。
  notifyHeroChange(changed, detail) {
    if (!window.Events) return;
    const list = Array.isArray(changed) ? changed : [changed];
    // 合并同一 tick 内的多次变更（如同时掉血又掉蓝），避免 UI 重复重绘
    this._pendingHeroChanges = this._pendingHeroChanges || {};
    for (const k of list) this._pendingHeroChanges[k] = true;

    if (this._heroNotifyTimer) return;
    this._heroNotifyTimer = setTimeout(() => {
      this._heroNotifyTimer = null;
      const keys = Object.keys(this._pendingHeroChanges);
      this._pendingHeroChanges = {};
      if (keys.length === 0 || !window.Game || !window.Game.hero) return;
      const snapshot = {
        hp: window.Game.hero.hp,
        maxHp: window.Game.hero.maxHp,
        xp: window.Game.hero.xp,
        level: window.Game.hero.level,
        gold: window.Game.hero.gold,
        keys: keys
      };
      for (const k of keys) {
        window.Events.emit(k + '_changed', snapshot);
      }
      window.Events.emit('hero_changed', snapshot);
    }, 0);
  }

  // 统一 HP 写入（同时兼容负数增量）
  setHp(value) {
    if (!this.hero) return;
    if (value < 0) this.hero.hp = Math.max(0, this.hero.hp + value);
    else this.hero.hp = Math.min(this.hero.maxHp, value);
    this.notifyHeroChange(['hp']);
  }

  // 统一金币写入（支持增量）
  setGold(value) {
    if (!this.hero) return;
    if (value < 0) this.hero.gold = Math.max(0, this.hero.gold + value);
    else this.hero.gold = this.hero.gold + value;
    this.notifyHeroChange(['gold']);
  }

  // 剧情 flag 唯一写入口。StoryEng.setFlag 也走这里（见 story_engine.js），
  // 保证 flag 变更必定广播 flag_set 事件。
  setFlag(key, value = true) {
    if (!this.storyState) return;
    const old = this.storyState[key];
    this.storyState[key] = value;
    if (window.Events && old !== value) {
      window.Events.emit('flag_set', { key: key, value: value, old: old });
    }
  }

  // ── 城镇系统 ─────────────────────────────────

  getTownDef(townKey) {
    // 优先读 TownConfig.json（数据驱动）。Mod 覆盖本表即可增删城镇/区域/NPC/服务。
    const fromTable = this._getTownDefFromTable(townKey);
    if (fromTable) return fromTable;
    return this._getTownDefFallback(townKey);
  }

  // 配置表路径：窗口化缓存。TownConfig 结构稳定，无需每次重建。
  _getTownDefFromTable(townKey) {
    if (!window.Config) return null;
    if (this._townTableCache === undefined) {
      this._townTableCache = window.Config.getTable('TownConfig') || null;
    }
    const table = this._townTableCache;
    if (!table || !table[townKey]) return null;
    const t = table[townKey];
    // 基本结构校验：缺 zones/npcs/services 任一即视为表损坏，回退 fallback
    if (!Array.isArray(t.zones) || !Array.isArray(t.npcs) || !Array.isArray(t.services)) {
      return null;
    }
    return {
      key: t.key || townKey,
      name: t.name || townKey,
      icon: t.icon || '🏘',
      desc: t.desc || '',
      minLevel: parseInt(t.minLevel) || 1,
      unlockFlag: t.unlockFlag || '',
      order: parseInt(t.order) || 99,
      zones: t.zones.map((z, i) => ({
        name: z.name || z.key,
        key: z.key,
        minLvl: parseInt(z.minLvl) || 1,
        desc: z.desc || '',
        icon: z.icon || '📍',
        idx: i
      })),
      hiddenZones: (t.hiddenZones || []).map((z, i) => ({
        name: z.name || z.key,
        key: z.key,
        minLvl: parseInt(z.minLvl) || 1,
        desc: z.desc || '',
        icon: z.icon || '🔒',
        requireFlag: z.requireFlag || '',
        requireMsg: z.requireMsg || '',
        idx: i
      })),
      npcs: t.npcs.slice(),
      services: t.services.slice(),
      fromConfig: true
    };
  }

  // 内置 fallback：TownConfig 缺失/损坏时（老存档环境、Mod 删表）保证游戏仍可运行。
  _getTownDefFallback(townKey) {
    const towns = {
      ashford: {
        key: 'ashford', name: '阿什福德村', icon: '🏘',
        desc: '边疆小村，宁静祥和，英雄传说的起点',
        minLevel: 1,
        zones: [
          { name: '低语森林', key: 'woods', minLvl: 1, desc: '村外的茂密森林，暗影生物开始出没', icon: '🌲' },
          { name: '暗影洞窟', key: 'cavern', minLvl: 3, desc: '村北废弃矿井深处的黑暗洞窟', icon: '🕳' },
        ],
        hiddenZones: [
          { name: '东部荒野', key: 'eastern_wilds', minLvl: 4, desc: '村庄东侧未开垦的荒野，传闻中有古代遗迹', icon: '🏜', requireFlag: 'forest_cleared', requireMsg: '需先击败低语森林的敌人' },
        ],
        npcs: ['npc_elder_allen', 'npc_hans', 'npc_martha', 'npc_mia', 'npc_old_tom', 'npc_gareth', 'npc_lilian', 'npc_oldethan', 'npc_elsa'],
        services: ['shop', 'inn', 'goddess', 'save']
      },
      boulder: {
        key: 'boulder', name: '磐石镇', icon: '⛰',
        desc: '冒险者汇聚的中级城镇，矿业与贸易的枢纽',
        minLevel: 5,
        zones: [
          { name: '北矿山道', key: 'boulder_mines', minLvl: 5, desc: '通往北矿脉的山道，地精与暗影生物潜伏其中', icon: '⛏' },
          { name: '山麓古道', key: 'boulder_pass', minLvl: 7, desc: '连接磐石镇与辉石城的古老商道', icon: '🏔' },
        ],
        hiddenZones: [],
        npcs: ['npc_isabel', 'npc_garrick', 'npc_elena', 'npc_mordred', 'npc_lyra', 'npc_said', 'npc_lucius', 'npc_crow', 'npc_ernest', 'npc_cecilia'],
        services: ['shop', 'inn', 'guild', 'goddess', 'save']
      },
      luminara: {
        key: 'luminara', name: '辉石城', icon: '🏰',
        desc: '王国军事重镇，辉石学院所在地，古老的辉石之光照耀全城',
        minLevel: 10,
        zones: [
          { name: '辉石平原', key: 'luminara_plains', minLvl: 10, desc: '城外的广袤平原，时有暗影议会斥候出没', icon: '🌾' },
          { name: '古代遗迹', key: 'luminara_ruins', minLvl: 12, desc: '辉石城外的远古龙族遗迹，隐藏着龙之契约的秘密', icon: '🏛' },
        ],
        hiddenZones: [
          { name: '古代龙神殿', key: 'dragon_shrine', minLvl: 13, desc: '隐藏在遗迹深处的龙神祭坛，只有龙契者可以进入', icon: '🐉', requireFlag: 'dragon_contract', requireMsg: '需先缔结龙之契约' },
        ],
        npcs: ['npc_merlin', 'npc_edmond', 'npc_silas', 'npc_adrian', 'npc_cassandra', 'npc_elara', 'npc_augustus', 'npc_sera', 'npc_ironheart', 'npc_ivy'],
        services: ['shop', 'inn', 'academy', 'goddess', 'save']
      },
      capital: {
        key: 'capital', name: '王都艾尔德兰', icon: '👑',
        desc: '艾尔德兰王国的心脏，皇宫所在地，暗流涌动的权力中心',
        minLevel: 15,
        zones: [
          { name: '王都大道', key: 'capital_road', minLvl: 15, desc: '通往王都的主干道，暗影议会残党的伏击地带', icon: '🛤' },
          { name: '王都地下', key: 'capital_underground', minLvl: 17, desc: '王都地下的密道网络，暗影议会的秘密据点', icon: '🕳' },
          { name: '龙脊峰', key: 'peak', minLvl: 18, desc: '暗影魔龙封印之地，最终决战的舞台', icon: '🏔' },
        ],
        hiddenZones: [],
        npcs: ['npc_king_ordwin', 'npc_reynard', 'npc_cassandra', 'npc_adrian', 'npc_klaude', 'npc_gabriel', 'npc_otto'],
        services: ['shop', 'inn', 'palace', 'goddess', 'guild', 'save']
      }
    };
    // 补齐 order / unlockFlag，使 fallback 与 TownConfig 路径返回结构完全一致，
    // 避免消费方（getAllTowns 排序、canTravelTo 判断）在两路径间行为分叉。
    const orderMap = { ashford: 1, boulder: 2, luminara: 3, capital: 4 };
    const flagMap = {
      ashford: '', boulder: 'boulder_town_unlocked',
      luminara: 'luminara_city_unlocked', capital: 'capital_unlocked'
    };
    const result = towns[townKey] || towns['ashford'];
    return Object.assign({}, result, {
      order: orderMap[result.key] || 99,
      unlockFlag: flagMap[result.key] || ''
    });
  }

  getAllTowns() {
    // 数据驱动：按 TownConfig 的 order 字段排序，未配置 order 的排在后面。
    const table = (this._townTableCache !== undefined)
      ? this._townTableCache
      : (window.Config ? window.Config.getTable('TownConfig') : null);
    let keys;
    if (table && Object.keys(table).length) {
      keys = Object.keys(table).filter(k => !k.startsWith('_'));
    } else {
      keys = ['ashford', 'boulder', 'luminara', 'capital'];
    }
    return keys
      .map(k => this.getTownDef(k))
      .sort((a, b) => (a.order - b.order));
  }

  canTravelTo(townKey) {
    const def = this.getTownDef(townKey);
    if (!def) return false;
    // 修复：getTownDef 对未知 key 回退到 ashford（minLevel=1），会导致
    // canTravelTo('任意乱码') 恒为 true。必须先确认拿到的确实是请求的城镇。
    if (def.key !== townKey) return false;
    // 数据驱动：解锁条件 = 等级达标 OR 对应 unlockFlag 为真。
    // 起始城镇 minLevel<=1 且无 unlockFlag，恒可前往。
    if (def.minLevel <= 1 && !def.unlockFlag) return true;
    if (this.hero.level >= def.minLevel) return true;
    if (def.unlockFlag && this.storyState && this.storyState[def.unlockFlag]) return true;
    return false;
  }

  travelTo(townKey) {
    const def = this.getTownDef(townKey);
    // 校验目标确实是配置表里存在的城镇（数据驱动后新增城镇无需改代码）
    if (!def || def.key !== townKey) return false;
    if (!this.canTravelTo(townKey)) return false;
    this.currentTown = townKey;
    this.addLog('📍 抵达了' + def.name + '——' + def.desc, 'story');
    // 旅行过渡音效 + BGM/环境切换
    if (window.AudioSys) window.AudioSys.playSfx('sfx_travel_whoosh');
    if (window.GameAudio) {
      window.GameAudio.switchTownBGM(townKey);
      window.GameAudio.switchAmbience(townKey);
    }
    return true;
  }

  // ── 区域管理 ─────────────────────────────────

  getZoneInfo(zoneIdx, townKey) {
    const town = townKey || this.currentTown;
    const def = this.getTownDef(town);
    const zones = def.zones;
    if (zoneIdx < 0 || zoneIdx >= zones.length) return null;
    const z = zones[zoneIdx];
    const cfg = window.Config;
    // Try config first
    if (cfg) {
      const zc = cfg.getById('ZoneConfig', 'zone_' + z.key);
      if (zc) {
        return {
          key: zc.key || z.key,
          name: cfg.get(zc.nameKey) || z.name,
          desc: cfg.get(zc.descKey) || z.desc,
          minLevel: parseInt(zc.minLevel || z.minLvl),
          enemyPoolKey: zc.enemyPoolKey || z.key,
          tip: cfg.get(zc.tipKey) || ''
        };
      }
    }
    return {
      key: z.key, name: z.name, desc: z.desc,
      minLevel: z.minLvl, enemyPoolKey: z.key, tip: ''
    };
  }

  isZoneUnlocked(zoneIdx, townKey) {
    const zone = this.getZoneInfo(zoneIdx, townKey);
    if (!zone) return false;
    return this.hero.level >= zone.minLevel;
  }

  // ── 隐藏区域管理 ──────────────────────────────

  getHiddenZones(townKey) {
    const town = townKey || this.currentTown;
    const def = this.getTownDef(town);
    return def.hiddenZones || [];
  }

  getHiddenZoneInfo(hiddenIdx, townKey) {
    const town = townKey || this.currentTown;
    const zones = this.getHiddenZones(town);
    if (hiddenIdx < 0 || hiddenIdx >= zones.length) return null;
    return zones[hiddenIdx];
  }

  isHiddenZoneUnlocked(hiddenIdx, townKey) {
    const zone = this.getHiddenZoneInfo(hiddenIdx, townKey);
    if (!zone) return false;
    if (this.hero.level < zone.minLvl) return false;
    // 关卡设计修复 P0-1：原逻辑 !storyState[flag] 对数组 [] 返回 false（[] 是 truthy），
    // 导致 eastern_wilds 的 requireFlag 'forest_cleared' 实际从未生效。
    // 现改为显式布尔判定，并在玩家击败低语森林全部非BOSS敌人后置为 true。
    if (zone.requireFlag) {
      const flagVal = this.storyState[zone.requireFlag];
      // 兼容旧存档：数组类型也算"未完成"（除非非空且包含全部敌人）
      if (Array.isArray(flagVal)) {
        if (flagVal.length === 0) return false;
        // 旧存档兼容：若数组有内容，按"已清场"处理
      } else if (!flagVal) {
        return false;
      }
    }
    return true;
  }

  getHiddenZoneBlockReason(hiddenIdx, townKey) {
    const zone = this.getHiddenZoneInfo(hiddenIdx, townKey);
    if (!zone) return '未知区域';
    if (this.hero.level < zone.minLvl) return '🔒 需要等级 ' + zone.minLvl;
    if (zone.requireFlag && !this.storyState[zone.requireFlag]) return '🔒 ' + (zone.requireMsg || '条件未满足');
    return null;
  }

  // ── 区域总览（跨城镇） ────────────────────────

  getAllZones() {
    const towns = this.getAllTowns();
    let zones = [];
    towns.forEach(t => {
      if (this.canTravelTo(t.key)) {
        t.zones.forEach((z, i) => {
          zones.push({
            ...z,
            townKey: t.key,
            townName: t.name,
            unlocked: this.hero.level >= z.minLvl
          });
        });
      }
    });
    return zones;
  }

  updateQuest(questKey) {
    if (!window.Config) return;
    const quest = window.Config.getById('QuestConfig', questKey);
    if (quest) {
      this.currentQuest = {
        name: window.Config.get(quest.nameKey),
        desc: window.Config.get(quest.descKey)
      };
      // 任务更新提示音
      if (window.AudioSys) window.AudioSys.playSfx('sfx_quest_complete');
    }
    if (this.onQuestUpdate) this.onQuestUpdate();
  }

  // ── 故事集成 ─────────────────────────────────

  triggerStory(type, context = {}) {
    if (!window.StoryEng) return null;
    const node = window.StoryEng.triggerByType(type, context);
    // 修复：状态机返回的节点此前无消费方（全部丢弃）→ 故事从未播放。
    // 现在交给 StoryUI 播放器渲染（战斗中自动排队，战斗结束后 flush）。
    if (node && window.StoryUI) window.StoryUI.play(node);
    return node;
  }

  getTownStoryText() {
    const hero = this.hero;
    const flags = this.storyState;
    const town = this.currentTown;

    // 通用——完成后
    if (flags.game_completed) {
      return '英雄<span class="highlight">里奥</span>站在' + this.getTownDef(this.currentTown).name + '的最高处，望着远方的龙脊峰。那道金色的裂隙在晚霞中微微明灭——<span style="color:#f0c060;">奈萨里奥</span>在那里守护着世界的裂隙。<br><br>银翼在天际划过一道淡淡的航迹。而在他身旁，<span class="highlight">艾琳娜</span>的银发被晚风吹起。<br><br>"故事还没有结束，"他微笑着说，"世界上还有很多需要守护的东西。"<br><br><span style="color:#f0c060;">黎明守夜——传说永存。</span>';
    }

    // ── 阿什福德村 ──────────────────────────
    if (town === 'ashford') {
      if (flags.netharion_purified) {
        return '<span class="highlight">艾伦长老</span>已经不在了。但石屋地下密室里的英雄之刃仍然安静地躺在石台上，等待下一个命定之人。<br><br>你站在古井旁，看着阿什福德村的炊烟在暮色中升起。米娅的面包房炉火正旺，老伊森依然坐在井边给村童们讲故事。<br><br>"你知道吗——最后那一战，那道金色的光，不是剑自己发的。"老伊森对孩子们说，"是持剑的人，把他自己的心打开了一道口子。"';
      }
      if (flags.obtained_hero_blade) {
        return '<span class="highlight">艾伦长老</span>将手放在你的肩上，眼中闪过复杂的光芒。"里奥，这把剑……曾经属于初代勇者<span style="color:#f0c060;">塞尔瓦托</span>。它选择了你——不是因为血统，而是因为你值得。"<br><br>剑身微微发光，仿佛在回应长老的话语。<br><br>"暗影魔龙的封印正在崩塌。去吧，去磐石镇——那里有冒险者公会，有你的伙伴，有你必须面对的真相。"';
      }
      if (hero.level >= 4) {
        return '你的名声已经传遍了整个村庄。村民们用敬畏的目光看着你——那个曾经只会做梦的少年，如今已是真正的战士。<br><br><span class="highlight">艾伦长老</span>的表情依然严肃："低语森林的暗影生物只是开始。更深的黑暗在暗影洞窟中蠢动。准备好面对它，里奥。"';
      }
      if (hero.level >= 2) {
        return '初战告捷！你带着战利品回到村庄。<span class="highlight">艾伦长老</span>看着你手中的剑，满意地点了点头："看来你已经不再是那个只会挥舞木棍的少年了。但记住——真正的勇气不是不害怕，而是带着恐惧依然前行。"<br><br>铁匠汉斯远远朝你喊道："小子！要不要看看我新打造的装备？"';
      }
      return '你是<span class="highlight">里奥</span>，阿什福德村的一个普通少年。你从小就梦想着成为传说中的英雄。<br><br>如今，暗影魔龙的封印正在崩塌，黑暗生物开始出现在森林边缘。<span class="highlight">艾伦长老</span>将一把训练剑交到你手中："去吧，里奥。去成为你想成为的人——英雄不在于力量的大小，而在于面对恐惧时是否依然选择前进。"';
    }

    // ── 磐石镇 ──────────────────────────────
    if (town === 'boulder') {
      if (flags.dragon_contract) {
        return '你站在磐石镇的广场上，心口的龙纹微微发烫。<span class="highlight">银翼</span>——那条银白色的远古巨龙——在云层之上盘旋。她选择了你作为龙之契约的继承者。<br><br><span class="highlight">艾琳娜</span>站在你身边，她的共鸣器在掌心微微发光。"磐石镇北矿脉的调查还差最后一份报告，"她笑着说，"然后我们就可以去辉石城了。"<br><br>冒险者公会的大厅里，<span class="highlight">伊莎贝尔</span>正在为新一批冒险者登记。她抬头看了你一眼，意味深长地笑了笑。';
      }
      if (flags.blade_awakened) {
        return '英雄之刃在你手中发出温热的光芒。剑身上的符文不再是死寂的刻痕——它们在流动，在呼吸，在回应你的心跳。<br><br>"剑醒了，"<span class="highlight">伊莎贝尔</span>在柜台后放下手中的账本，难得地露出了认真的表情，"这意味着你已经被它认可。但也意味着——暗影议会已经知道了你的存在。"<br><br>她推过来一份悬赏令：磐石镇北矿脉——暗影幼龙出没。';
      }
      if (flags.met_elena && flags.met_mordred) {
        return '<span class="highlight">伊莎贝尔</span>坐在冒险者公会柜台后，修长的手指翻着一本羊皮纸账本。她抬了抬银框眼镜，将三份悬赏令推到你面前。<br><br>"北矿山道的暗影狼群、山麓古道的土匪营地、还有一份——"她顿了顿，"D级冒险者<span class="highlight">艾琳娜</span>正在招募队友前往辉石城。她说想见见那个从阿什福德村来的少年。"<br><br>而在铁匠铺门口，一个背着巨剑的银发剑士——<span class="highlight">莫德雷德</span>——正冷冷地看着你。';
      }
      return '你沿着山道抵达了<span class="highlight">磐石镇</span>。这里的规模远超阿什福德村——石砌的街道、叮当作响的铁匠铺、人来人往的冒险者公会大厅。<br><br>空气中混合着矿石的焦味和马匹的汗味。一个戴着银框眼镜的女性坐在公会柜台后，头也不抬地说："新来的？去填表。E级冒险者从北矿山道的清剿任务开始。"<br><br>她叫<span class="highlight">伊莎贝尔</span>——冒险者公会磐石镇分部的负责人。';
    }

    // ── 辉石城 ──────────────────────────────
    if (town === 'luminara') {
      if (flags.edmond_sacrificed) {
        return '辉石城保卫战的硝烟已经散去。城墙上还残留着暗影生物腐蚀过的痕迹，但辉石的光芒重新照亮了整座城市。<br><br><span class="highlight">艾德蒙团长</span>已经不在了。他把<span class="highlight">守誓剑</span>留给了莫德雷德，把辉石城的未来留给了你。<br><br>"他不是军衔最高的人，但他是在所有人都犹豫时，第一个站出来的人。"莫德雷德握着守誓剑说。<br><br>在辉石学院的高塔上，<span class="highlight">梅林院长</span>正在等待你的到来。关于龙之契约——他有话要说。';
      }
      if (flags.dragon_contract) {
        return '龙之契约在你心口烙下了三道完整的契印。你感受得到——<span class="highlight">银翼</span>就在云层之上，她的生命力与你的命印交织在一起。<br><br><span class="highlight">梅林院长</span>从古籍中抬起头："龙之契约已经三百年没有出现在大陆上了。你是继初代勇者塞尔瓦托之后，第一个完整缔结契约的人。"<br><br>他顿了顿，目光变得深邃："这意味着——你有资格知道暗影魔龙<span class="highlight">奈萨里奥</span>的真相。"';
      }
      if (flags.met_merlin) {
        return '<span class="highlight">辉石城</span>——王国的军事重镇，辉光石的开采与加工中心。城墙上镶嵌的辉石永夜不熄，将整座城市笼罩在温暖的琥珀色光芒中。<br><br>辉石学院的高塔直入云霄。学院图书馆里收藏着整个大陆最完整的龙族古籍。<span class="highlight">梅林院长</span>——一位须发皆白的老学者——正在等你去上课。<br><br>"关于你的父亲，"他在你进门时说，"我有一些事情必须告诉你。"';
      }
      return '你踏入了<span class="highlight">辉石城</span>的大门。城墙高耸入云，镶嵌在城垛上的辉光石将整座城市照亮如同白昼。这座军事重镇承载着王国东境的防线——也承载着你父亲的下落。<br><br>在城门口，一个穿着辉石学院法袍的年轻学者拦住了你："你就是里奥？梅林院长让我来接你。他说——你父亲当年的研究室，至今还保留着原样。"<br><br>你攥紧了手中的剑。父亲。这个你从小就在问的词。';
    }

    // ── 王都艾尔德兰 ──────────────────────────
    if (town === 'capital') {
      if (flags.shadow_council_exposed) {
        return '暗影议会的阴谋已经暴露在阳光之下。财务大臣<span class="highlight">奥托</span>被收押，宰相<span class="highlight">克劳德</span>叛国案正在最高审判所审理。<br><br><span class="highlight">艾德里安王子</span>站在你身边，望着王座厅中重新拿起权杖的老国王："父王说等你忙完了，王都有一场晚宴。不是什么授爵典礼——就请几个人的晚饭。厨师是从辉石城雇来的，听说你会来。"<br><br>但龙脊峰的方向，那道黑色的裂隙正在扩张。时间不多了。';
      }
      if (flags.met_adrian) {
        return '<span class="highlight">王都艾尔德兰</span>——王国的心脏，千年王权的所在地。白垩色的皇宫尖塔刺破云层，神殿区的钟声整点敲响，贵族区的花园里盛开着永不凋谢的魔法玫瑰。<br><br>但在这辉煌的外表下，暗流涌动。<br><br><span class="highlight">艾德里安王子</span>在偏殿接见了你："父王最近……不太对劲。政务全部交给了宰相克劳德和财务大臣奥托。我需要一个我能信任的人。"他直视着你的眼睛，"一个不属于王都任何派系的人。"';
      }
      if (flags.met_cassandra) {
        return '在神殿区的深处，<span class="highlight">卡珊德拉先知</span>的白缎蒙眼布在你进门时微微发光。她是虚空之声的孪生姐姐——也是整个王国唯一能窥见命运之线的人。<br><br>"我在预言中看到了一道金色的光，"她说，声音像从很远的地方传来，"那道光来自一把剑。剑的名字只被看到了前半截——<span style="color:#f0c060;">黎明</span>。后半截在黑暗中。但我知道——那后半截名字只有你能找到。"<br><br>然后她的声音忽然碎了："但是……在你和光之间——有一个老人。他背对着你，手里没有武器。他在为你挡住一整片黑暗。"';
      }
      return '你穿过了<span class="highlight">王都艾尔德兰</span>的城门。这是你见过的最宏伟的城市——宽阔的白石大道、高耸的尖塔、川流不息的人群。但不知为何，每个人脸上都带着一种小心翼翼的表情。<br><br>在城门公告栏上，一张通缉令引起了你的注意。被通缉的人名叫<span class="highlight">赛德</span>——原辉石城骑士团副团长，被指控叛国。悬赏金额是你从未见过的数字。<br><br>但你知道这个名字。艾德蒙团长在牺牲前提到过——赛德是被陷害的。';
    }

    return '你站在未知的土地上。传说在等待着你。';
  }

  // 为旧存档追溯授予技能/被动
  _grantRetroactiveUnlocks(hero) {
    if (!window.SkillSys) return;
    hero.passives = hero.passives || [];
    hero.skills = hero.skills || [];
    for (var lv = 1; lv <= hero.level; lv++) {
      var unlocks = window.SkillSys.getUnlocksForLevel(lv);
      for (var i = 0; i < unlocks.length; i++) {
        var key = unlocks[i];
        var def = window.SkillSys.getSkillDef(key);
        if (!def) continue;
        if (def.category === 'passive') {
          if (!hero.passives.includes(key)) hero.passives.push(key);
        } else if (def.category === 'upgrade') {
          if (def.replaces && hero.skills.includes(def.replaces)) {
            var idx = hero.skills.indexOf(def.replaces);
            hero.skills.splice(idx, 1);
          }
          if (!hero.skills.includes(key)) hero.skills.push(key);
        } else {
          if (!hero.skills.includes(key)) hero.skills.push(key);
        }
      }
    }
  }

  getLevelStory(level) {
    switch (level) {
      case 2:
        return {
          text: '一股温暖的力量在体内涌动着。<span class="highlight">艾伦长老</span>的声音在你脑海中回响：<em>"你终于感受到了……那是属于你的力量。"</em><br><br>你学会了 <span style="color:#c0a0f0;">【强力一击】</span>！',
          quest: 'quest_forest_continue'
        };
      case 3:
        return {
          text: '你的剑法越来越纯熟。在战斗中，你领悟了 <span style="color:#c0a0f0;">【旋风斩】</span>——回旋的剑刃能撕裂敌人的防御。<br><br>低语森林已经无法满足你了。暗影洞窟的入口就在前方……',
          quest: 'quest_cavern_start'
        };
      case 4:
        return {
          text: '你的气势发生了翻天覆地的变化。现在，仅仅是你的 <span style="color:#c0a0f0;">【战斗怒吼】</span> 就足以震慑敌人。<br><br><span class="highlight">艾伦长老</span>将一把残破但隐隐发光的古剑放在你手中。英雄之刃——初代勇者<span style="color:#f0c060;">塞尔瓦托</span>的佩剑。',
          quest: 'quest_cavern_deeper'
        };
      case 5:
        return {
          text: '你触碰到了力量的边缘。在最危急的时刻，你感觉到内心深处沉睡的力量——<span style="color:#f0a040;">【绝地反击】</span>。<br><br>磐石镇的商队已经抵达村口。<span class="highlight">伊莎贝尔</span>派人送来了冒险者公会的入会邀请。新的世界在等着你。',
          quest: 'quest_boulder_start'
        };
      case 6:
        return {
          text: '<span class="highlight">伊莎贝尔</span>在冒险者公会为你晋升了等级。"E级冒险者，里奥。从现在起你可以接取跨区域任务了。"<br><br><span class="highlight">艾琳娜</span>在公会门口等你，手里拿着一张北矿脉的调查委托书。"组队吗？"',
          quest: 'quest_boulder_mines'
        };
      case 7:
        return {
          text: '在暗影洞窟的深处，你遭遇了暗影议会的第一个真正成员。<span class="highlight">莫德雷德</span>——骄傲的银发剑士——向你发起了一场单挑。<br><br>这场战斗的结果将决定很多东西。<br><br>你学会了 <span style="color:#c0a0f0;">【龙气斩】</span>！',
          quest: 'quest_boulder_continue'
        };
      case 8:
        return {
          text: '英雄之刃在你手中发出了第一缕微光——不是反射的阳光，而是<span style="color:#f0c060;">它自己从剑骨深处渗出来的光</span>。剑开始觉醒了。<br><br><span class="highlight">伊莎贝尔</span>看着你的剑，摘下眼镜擦了擦："有意思。这把剑上一次亮——是三百年前。"',
          quest: 'quest_luminara_start'
        };
      case 9:
        return {
          text: '在磐石镇北矿脉的尽头，一头<span class="highlight">暗影幼龙</span>在黑暗中睁开了眼睛。它不是敌人——它是一条被暗影污染的亚龙。你放下了剑，用剑背把它体内的暗影逼了出来。<br><br>远处，云层之上——一条银白色的巨龙看到了这一切。她是<span style="color:#f0c060;">银翼</span>，奈萨里奥的妻子。她已经等了三百年。',
          quest: 'quest_luminara_road'
        };
      case 10:
        return {
          text: '<span class="highlight">辉石城</span>的大门在你面前打开。辉石的光芒照着你的脸——温暖、古老、带着某种说不清的熟悉。<br><br>在辉石学院门口，<span class="highlight">梅林院长</span>已经在等着了。"你父亲——曾经是我最好的学生。"',
          quest: 'quest_luminara_begin'
        };
      case 11:
        return {
          text: '龙之契约的第一道契印烙在了你的心口。<span class="highlight">银翼</span>的生命力开始与你的命印共鸣。你学会了 <span style="color:#f0c060;">【龙息斩】</span>！<br><br>但在辉石城的阴影里——<span class="highlight">克劳德</span>的密探正在观察你的一举一动。暗影议会已经注意到了你的存在。',
          quest: 'quest_luminara_deeper'
        };
      case 12:
        return {
          text: '在辉石学院的古籍室，你翻开了一本龙鳞装订的古书。书页上记载着三百年前那场战争的真相——<br><br><span style="color:#f0c060;">暗影魔龙奈萨里奥</span>，原本是<span style="color:#60c0f0;">世界的守护者</span>。他为了涵容世界裂隙中的暗影，主动将黑暗吸入体内。他不是恶龙——他是被暗影吞噬的英雄。',
          quest: 'quest_luminara_truth'
        };
      case 13:
        return {
          text: '<span class="highlight">艾德蒙团长</span>在城墙上将手放在你肩上。"小子，这个世界上有一些仗——不是靠一个人打的。"<br><br>辉石城保卫战即将打响。暗影议会的军队已经开始在城外集结。<br><br>你学会了 <span style="color:#c0a0f0;">【剑阵·守护】</span>！',
          quest: 'quest_luminara_defense'
        };
      case 14:
        return {
          text: '辉石城保卫战——胜利了。但代价是<span class="highlight">艾德蒙团长</span>的牺牲。他把<span class="highlight">守誓剑</span>和辉石城的未来交给了莫德雷德。<br><br>"接替我的不是军衔最高的人，是该站出来的那个人。"<br><br>辉石城教堂的钟声在为英雄送行。而你——必须继续前进。王都在等着你。',
          quest: 'quest_capital_start'
        };
      case 15:
        return {
          text: '<span class="highlight">王都艾尔德兰</span>。白垩色的皇宫尖塔在你眼前展开。但在这座千年古都的华美外表下，腐败的气味已经渗透了每一块石砖。<br><br><span class="highlight">艾德里安王子</span>在偏殿等着你。而他说的第一句话是——"我父王被架空了。"',
          quest: 'quest_capital_begin'
        };
      case 16:
        return {
          text: '在神殿区的最深处，<span class="highlight">卡珊德拉先知</span>为你打开了预言。她看到了一道金色的光——还有在光芒前面，一个没有武器的老人替你挡住了整片黑暗。<br><br>你知道那个老人是谁。你的眼眶在发烫。<br><br>你学会了 <span style="color:#f0c060;">【黎明剑光】</span>！',
          quest: 'quest_capital_conspiracy'
        };
      case 17:
        return {
          text: '暗影议会的真面目终于暴露——<span class="highlight">宰相克劳德</span>叛国，<span class="highlight">财务大臣奥托</span>私通暗影议会，国库被掏空。<br><br>而在王都地下，<span class="highlight">虚空之声</span>的真身正在等待着你。他是卡珊德拉的孪生弟弟——三百年前把自己的心脏变成了暗影容器的人。',
          quest: 'quest_capital_reckoning'
        };
      case 18:
        return {
          text: '封印崩塌的倒计时归零了。龙脊峰顶的黑色裂隙开始扩张，天穹被撕开了一道口子。<br><br>联军分三路向龙脊峰进发。莫德雷德带领骑士团从山腰突破。艾德里安坐镇后方调度。而你——必须独自登上山顶。<br><br>只有被龙之契约选中的人，才能进入<span style="color:#f0c060;">封印之间</span>。',
          quest: 'quest_peak_final'
        };
      case 19:
        return {
          text: '龙脊峰顶。虚空之声在你面前化为灰烬。深渊徽章碎裂的声音像是三百年的噩梦终于醒来。<br><br>但就在此时——山底，<span class="highlight">艾伦长老</span>倒在了暗晶潮涌中。他用尽最后一缕生命，为你的最后一剑清出了道路。他在闭眼前的最后一句话是对三百年前的祖先说的——<br><br>"塞尔瓦托——你看到了吗。那孩子做到了。"',
          quest: 'quest_peak_purify'
        };
      default:
        if (this.storyState && this.storyState.game_completed) {
          return {
            text: '<span class="highlight">奈萨里奥</span>在金色裂隙中睁开了那双恢复清澈的龙睛。三百年了。<br><br>"我不会离开裂隙，"他说，"我将在这里值守——不是作为囚徒，而是作为守护者。"<br><br>在阿什福德村，新的女神像已经被修缮。艾伦长老的石碑立在女神像旁，上面只有一行字——<br><br><span style="color:#f0c060;">"艾伦——阿什福德村长老，守护了这个村子与他能守护的一切。"</span><br><br>而你。你还差最后一件事要完成——回家。石屋密室里最后一个暗格，等了三百年的东西。<br><br><span style="color:#f0c060;">黎明守夜</span>——传说永存。',
            quest: 'quest_epilogue'
          };
        }
        return null;
    }
  }
}

window.Game = new GameCore();
