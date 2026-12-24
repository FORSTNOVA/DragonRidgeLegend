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
    if (data.currentQuest) {
      this.currentQuest = data.currentQuest;
      if (window.Renderer && window.Renderer.updateQuest) {
        window.Renderer.updateQuest(data.currentQuest.desc || data.currentQuest.name || '');
      }
    }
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
      currentQuest: this.currentQuest || null,
      // 修复：写入累计游玩时长（分钟），存档列表不再显示 '?'
      playTime: this._playTimeMin + Math.floor((Date.now() - this._sessionStart) / 60000)
    };
    await window.SaveMgr.saveGame(slot, data);
  }

  async autoSave(slot) {
    // 自动存档始终写入 Slot 0（专属自动存档槽），禁止覆盖手动存档槽 1~4
    await this.saveGame(0);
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
    // 阶段2.3：旅行音效 + BGM/环境音切换迁至 town:entered 订阅
    // （audio_system.js 底部；原此处三处音频直调）。
    // 注意：游戏初始化/newGame+ 的 BGM 直调不走 travelTo，保持原样。
    if (window.Events) window.Events.emit('town:entered', { townId: townKey });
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
      // 阶段2.3：任务提示音迁至 quest:updated 订阅（audio_system.js 底部）
      if (window.Events) window.Events.emit('quest:updated', { questId: questKey });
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

  // 城镇叙事文本 —— 数据驱动（2026-10-14）：文本已迁移至
  // GeneratedData_Story/TownNarrative.json（由 core.js 原硬编码块程序化提取，零转录漂移）。
  // 结构：_global_completed 为通关后全城镇通用条（{townName} 运行时替换），
  //       每个城镇一个有序数组，按 requireFlags / minLevel 从上到下匹配，首条命中返回。
  // Mod 覆盖 TownNarrative.json 即可改写叙事；表缺失时回退通用文案。
  getTownStoryText() {
    const hero = this.hero;
    const flags = this.storyState;
    const table = window.Config ? window.Config.getTable('TownNarrative') : null;

    if (flags && flags.game_completed && table && table._global_completed) {
      var townName = this.getTownDef(this.currentTown).name;
      return table._global_completed.split('{townName}').join(townName);
    }

    if (table && Array.isArray(table[this.currentTown])) {
      var entries = table[this.currentTown];
      for (var i = 0; i < entries.length; i++) {
        var e = entries[i];
        if (e.requireFlags && !e.requireFlags.every(function(f) { return flags && flags[f]; })) continue;
        if (e.minLevel && (!hero || hero.level < e.minLevel)) continue;
        return e.text;
      }
    }
    return '你站在未知的土地上。传说在等待着你。';
  }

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

  // 等级叙事文本 —— 数据驱动（2026-10-14）：迁移至 GeneratedData_Story/LevelNarrative.json。
  // 结构：按等级 key 存 {text, quest}；_completed 为通关后（Lv>19）默认条。
  getLevelStory(level) {
    const table = window.Config ? window.Config.getTable('LevelNarrative') : null;
    if (!table) return null;
    var entry = table[String(level)];
    if (entry) return { text: entry.text, quest: entry.quest || null };
    if (this.storyState && this.storyState.game_completed && table._completed) {
      return { text: table._completed.text, quest: table._completed.quest || null };
    }
    return null;
  }

}

DRL.register('Game', new GameCore());
