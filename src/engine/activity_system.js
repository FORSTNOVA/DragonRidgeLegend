// activity_system.js — 活动执行引擎
// 统一定义所有可执行活动，处理消耗与收益

class ActivitySystem {
  constructor() {
    this.definitions = {};
  }

  async init() {
    var self = this;
    var defs = window.Config ? window.Config.getTable('ActivityConfig') : {};
    if (defs) {
      Object.keys(defs).forEach(function(id) {
        var raw = defs[id];
        // Resolve name: prefer LocalText lookup, but detect "key returned as fallback"
        var cfgName = raw.name || id;
        if (raw.nameKey) {
          var localized = window.Config.get(raw.nameKey);
          if (localized && localized !== raw.nameKey) cfgName = localized;
        }
        // Resolve description
        var cfgDesc = raw.description || '';
        if (raw.descKey) {
          var locDesc = window.Config.get(raw.descKey);
          if (locDesc && locDesc !== raw.descKey) cfgDesc = locDesc;
        }
        self.definitions[id] = {
          id: id,
          name: cfgName,
          category: raw.category || 'rest',
          costAP: parseInt(raw.costAP || '1'),
          costPatience: parseInt(raw.costPatience || '0'),
          costGold: raw.costGold ? parseInt(raw.costGold) : 0,
          requirements: raw.requirements || {},
          rewards: raw.rewards || {},
          description: cfgDesc,
          uiAction: raw.uiAction || null,
          shopCategory: raw.shopCategory || null
        };
      });
    }
    this._ensureBuiltinActivities();
  }

  _ensureBuiltinActivities() {
    var self = this;
    var builtins = [
      {
        id: 'act_explore_woods', name: '低语森林探险',
        category: 'combat', costAP: 2, costPatience: 0,
        requirements: { minLevel: 1 },
        rewards: { xp: 25, gold: [10, 25], fatigue: 5, mood: -2 },
        description: '前往低语森林战斗探险（约3场战斗），获得经验和战利品。'
      },
      {
        id: 'act_explore_cavern', name: '暗影洞窟探索',
        category: 'combat', costAP: 2, costPatience: 0,
        requirements: { minLevel: 3 },
        rewards: { xp: 50, gold: [15, 35], fatigue: 8, mood: -3 },
        description: '深入暗影洞窟（约4场战斗），面对更强大的敌人。'
      },
      {
        id: 'act_explore_peak', name: '龙脊峰攀登',
        category: 'combat', costAP: 3, costPatience: 0,
        requirements: { minLevel: 10 },
        rewards: { xp: 80, gold: [25, 60], fatigue: 12, mood: -5 },
        description: '攀登龙脊峰（约5场战斗）——最终决战之地，奖励丰厚但极其危险。'
      },
      {
        id: 'act_study_combat', name: '战斗课程',
        category: 'study', costAP: 2, costPatience: 0,
        requirements: {},
        rewards: { stats: { STR: 1, CON: 0.5 }, courseScore: 10, fatigue: 3 },
        description: '在骑士学院学习战斗技巧，提升力量和体魄。'
      },
      {
        id: 'act_study_magic', name: '魔法课程',
        category: 'study', costAP: 2, costPatience: 0,
        requirements: {},
        rewards: { stats: { INT: 1, WIL: 0.5 }, courseScore: 10, fatigue: 3 },
        description: '在辉石学院研习魔法理论，提升智力和情感。'
      },
      {
        id: 'act_work_blacksmith', name: '铁匠铺打工',
        category: 'work', costAP: 2, costPatience: 0,
        requirements: { minStats: { STR: 3 } },
        rewards: { gold: [20, 40], stats: { STR: [0, 1] }, fatigue: 4, mood: -3 },
        description: '在汉斯的铁匠铺帮忙，获得金币和力量经验。'
      },
      {
        id: 'act_work_inn', name: '旅店帮工',
        category: 'work', costAP: 2, costPatience: 0,
        requirements: { minStats: { CHA: 3 } },
        rewards: { gold: [15, 35], stats: { CHA: [0, 1] }, fatigue: 3, mood: -1 },
        description: '在旅店帮忙接待客人，获得金币和魅力经验。'
      },
      {
        id: 'act_social_chat', name: '闲聊',
        category: 'social', costAP: 1, costPatience: 1,
        requirements: {},
        rewards: { affection: 1, mood: 2, fatigue: 1 },
        description: '与NPC闲聊，增进感情，放松心情。'
      },
      {
        id: 'act_social_date', name: '邀约',
        category: 'social', costAP: 2, costPatience: 2,
        requirements: { minAffection: 20 },
        rewards: { affection: 8, mood: 5, fatigue: 2, affinity: 0.2 },
        description: '邀请NPC进行特别活动，大幅提升好感度。'
      },
      {
        id: 'act_social_gift', name: '送礼',
        category: 'social', costAP: 1, costPatience: 1,
        requirements: { minAffection: 10 },
        rewards: { affection: 5, mood: 2, fatigue: 1 },
        description: '送一份小礼物，表达你的心意。'
      },
      {
        id: 'act_social_confide', name: '倾诉心事',
        category: 'social', costAP: 1, costPatience: 2,
        requirements: { minAffection: 35 },
        rewards: { affection: 6, mood: 4, fatigue: 1, affinity: 0.3 },
        description: '与亲近的人分享心事，加深羁绊。'
      },
      {
        id: 'act_social_adventure', name: '共同冒险',
        category: 'social', costAP: 3, costPatience: 1,
        requirements: { minAffection: 50 },
        rewards: { xp: 30, affection: 10, mood: 8, fatigue: 5, affinity: 0.5 },
        description: '邀请同伴一起外出冒险。'
      },
      {
        id: 'act_rest_inn', name: '旅店休息',
        category: 'rest', costAP: 1, costPatience: 0, costGold: 30,
        requirements: {},
        rewards: { fatigue: -20, mood: 5, hp: 'full' },
        description: '在旅店好好休息，大幅恢复疲劳和心情。'
      },
      {
        id: 'act_rest_home', name: '在家休息',
        category: 'rest', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { fatigue: -10, mood: 3 },
        description: '在家简单休息，恢复少量疲劳。'
      },
      {
        id: 'act_read_book', name: '阅读古籍',
        category: 'rest', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { INT: 0.5, AGI: 0.3 }, mood: 2, fatigue: 1 },
        description: '在图书馆阅读古籍，提升智力和想象力。'
      },
      {
        id: 'act_train_str', name: '力量训练',
        category: 'special', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { STR: [2, 4] }, fatigue: 4 },
        description: '在训练场进行力量训练。'
      },
      {
        id: 'act_meditate', name: '冥想',
        category: 'special', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { WIL: [2, 4], AGI: [1, 2] }, mood: 3, fatigue: -3 },
        description: '在女神像前冥想，提升意志和智力。'
      },
      {
        id: 'act_train_agi', name: '敏捷训练',
        category: 'special', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { AGI: [2, 4] }, fatigue: 4 },
        description: '在训练场进行敏捷和闪避专项训练。'
      },
      {
        id: 'act_train_wil', name: '意志冥想',
        category: 'special', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { WIL: [2, 4] }, mood: 2, fatigue: 3 },
        description: '在女神像前深度冥想，锤炼意志。'
      },
      {
        id: 'act_train_cha', name: '社交练习',
        category: 'social', costAP: 1, costPatience: 0,
        requirements: {},
        rewards: { stats: { CHA: [2, 4] }, mood: 3, fatigue: 2 },
        description: '在酒馆和人攀谈，锻炼社交魅力。'
      },
      {
        id: 'act_special_train_str', name: '高强度力量训练',
        category: 'special', costAP: 2, costPatience: 0, costGold: 50,
        requirements: { minLevel: 8, minTotalWeeks: 12 },
        rewards: { stats: { STR: [5, 8] }, fatigue: 6, mood: -2 },
        description: '支付训练费，在高级教官指导下进行极限力量训练。'
      },
      {
        id: 'act_special_train_agi', name: '高强度敏捷训练',
        category: 'special', costAP: 2, costPatience: 0, costGold: 50,
        requirements: { minLevel: 8, minTotalWeeks: 12 },
        rewards: { stats: { AGI: [5, 8] }, fatigue: 6, mood: -2 },
        description: '支付训练费，在高级教官指导下进行极限敏捷训练。'
      },
      {
        id: 'act_special_train_wil', name: '高强度意志训练',
        category: 'special', costAP: 2, costPatience: 0, costGold: 50,
        requirements: { minLevel: 8, minTotalWeeks: 12 },
        rewards: { stats: { WIL: [5, 8] }, fatigue: 5, mood: -1 },
        description: '支付费用，进行极限意志锤炼。'
      },
      {
        id: 'act_special_train_cha', name: '高强度社交训练',
        category: 'special', costAP: 2, costPatience: 0, costGold: 50,
        requirements: { minLevel: 8, minTotalWeeks: 12 },
        rewards: { stats: { CHA: [5, 8] }, fatigue: 5, mood: -1 },
        description: '支付费用，在高级社交场合锻炼魅力。'
      },
      {
        id: 'act_respec', name: '重新规划天赋',
        category: 'special', costAP: 0, costPatience: 0,
        requirements: { minTotalWeeks: 10 },
        rewards: {},
        description: '艾伦长老："你对自己的成长还满意吗？"——重置天赋树，返还50%已花费金币。仅限一次。'
      },
      {
        id: 'act_boost_training', name: '启发特训',
        category: 'special', costAP: 2, costPatience: 0, costGold: 200,
        requirements: { minTotalWeeks: 15 },
        rewards: { stats: { STR: [8, 12] }, fatigue: 6, mood: -1 },
        description: '艾伦长老的特训——指定一项属性，获得大幅提升。每周限1次，共3次。'
      }
    ];

    builtins.forEach(function(def) {
      if (!self.definitions[def.id]) {
        self.definitions[def.id] = def;
      }
    });
  }

  getAvailableActivities(game) {
    var self = this;
    var schedule = game.scheduleState;
    var result = [];

    Object.keys(this.definitions).forEach(function(id) {
      var def = self.definitions[id];
      var check = self._checkRequirements(def, game);
      if (check.ok) {
        result.push(Object.assign({}, def, { canAfford: self._canAfford(def, schedule) }));
      }
    });
    return result;
  }

  _checkRequirements(def, game) {
    var req = def.requirements || {};
    var hero = game.hero;

    if (req.minLevel && hero.level < parseInt(req.minLevel))
      return { ok: false, reason: 'level' };
    if (req.minTotalWeeks && game.scheduleState.totalWeeks < parseInt(req.minTotalWeeks))
      return { ok: false, reason: 'too_early' };
    if (req.season && req.season !== game.scheduleState.season)
      return { ok: false, reason: 'season' };
    if (req.careerPath !== undefined && req.careerPath !== game.scheduleState.careerPath)
      return { ok: false, reason: 'career' };
    if (req.minStats) {
      var stats = hero.stats || {};
      for (var stat in req.minStats) {
        if ((stats[stat] || 0) < parseInt(req.minStats[stat])) return { ok: false, reason: 'stat' };
      }
    }
    if (req.minAffection && req.npcKey === undefined) {
      return { ok: false, reason: 'needs_npc_context' };
    }

    // ── 天赋重置：仅Wk10，仅一次 ──
    if (def.id === 'act_respec' && hero._respecUsed)
      return { ok: false, reason: 'already_used' };
    // ── 启发特训：每周1次，共3次 ──
    if (def.id === 'act_boost_training') {
      var used = hero._boostTrainUsed || 0;
      if (used >= 3) return { ok: false, reason: 'max_used' };
      if (hero._boostTrainWeek === game.scheduleState.totalWeeks) return { ok: false, reason: 'once_per_week' };
    }
    return { ok: true };
  }

  _canAfford(def, schedule) {
    if (schedule.actionPoints < (def.costAP || 0)) return false;
    if (schedule.patiencePoints < (def.costPatience || 0)) return false;
    if (def.costGold && window.Game.hero.gold < def.costGold) return false;
    return true;
  }

  execute(activityId, context, game) {
    var def = this.definitions[activityId];
    if (!def) return { success: false, reason: 'not_found' };

    var schedule = game.scheduleState;
    var hero = game.hero;

    // 修复：原 execute 无负担校验，NPC 互动等入口可绕过 UI 门槛无限扣减
    // → AP/耐心可为负、可 0 AP 刷好感。这里做最后一道防线。
    if (schedule.actionPoints < (def.costAP || 0)) return { success: false, reason: 'not_enough_ap' };
    if (schedule.patiencePoints < (def.costPatience || 0)) return { success: false, reason: 'not_enough_patience' };
    if (def.costGold && hero.gold < def.costGold) return { success: false, reason: 'not_enough_gold' };

    schedule.actionPoints -= (def.costAP || 0);
    schedule.patiencePoints -= (def.costPatience || 0);
    if (def.costGold) hero.gold -= def.costGold;
    schedule.activitiesDone.push(activityId);

    // ── 特殊活动：天赋重置 ──
    if (activityId === 'act_respec') {
      var refund = Math.floor((hero._talentGoldSpent || 0) * 0.5);
      hero.gold += refund;
      hero.talents = [];
      hero._talentGoldSpent = 0;
      if (window.LevelSys) window.LevelSys.recalcCombatStats(hero);
      hero._respecUsed = true;
      return { success: true, messages: [
        { text: '🔄 天赋树已重置！保留了已解锁技能。', cls: 'heal' },
        { text: '💰 返还了' + refund + '金币（50%已花费天赋金币）', cls: 'gold' }
      ], statChanges: {}, triggeredEvents: [] };
    }

    // ── 特殊活动：启发特训 ──
    if (activityId === 'act_boost_training') {
      hero._boostTrainUsed = (hero._boostTrainUsed || 0) + 1;
      hero._boostTrainWeek = schedule.totalWeeks;
      // 由UI选择目标属性；此处context.stat指定
      var targetStat = (context && context.stat) || 'STR';
      var boostAmount = 8 + Math.floor(Math.random() * 5); // 8-12
      hero.stats = hero.stats || {};
      hero.stats[targetStat] = Math.min(100, (hero.stats[targetStat] || 0) + boostAmount);
      if (window.LevelSys) window.LevelSys.recalcCombatStats(hero);
      if (window.LevelSys && window.Game) window.LevelSys.syncStatFlags(hero, window.Game);
      return { success: true, messages: [
        { text: '💪 启发特训完成！' + targetStat + ' +' + boostAmount + '！', cls: 'level' }
      ], statChanges: { [targetStat]: boostAmount }, triggeredEvents: [] };
    }

    var result = { success: true, messages: [], statChanges: {}, triggeredEvents: [] };
    var rewards = def.rewards || {};

    if (rewards.stats) {
      hero.stats = hero.stats || {};
      var trainingBonus = 1.0 + (schedule.examTrainingBonus || 0);
      for (var stat in rewards.stats) {
        var rawVal = rewards.stats[stat];
        var val;
        if (Array.isArray(rawVal)) {
          val = rawVal[0] + Math.random() * (rawVal[1] - rawVal[0]);
        } else {
          val = parseFloat(rawVal);
        }
        val = val * trainingBonus;
        var fatigueMoodMult = window.MoodSys ? window.MoodSys.getStatGainMultiplier(schedule) : 1.0;
        val = val * fatigueMoodMult;
        var before = hero.stats[stat] || 0;
        hero.stats[stat] = Math.min(100, before + val);
        result.statChanges[stat] = val;
        if (window.Events) window.Events.emit('stat_changed', { stat: stat, before: before, after: hero.stats[stat], delta: val });
      }
      if (window.LevelSys && window.Game) window.LevelSys.syncStatFlags(hero, window.Game);
    }

    if (rewards.gold) {
      if (Array.isArray(rewards.gold)) {
        var min = parseInt(rewards.gold[0]);
        var max = parseInt(rewards.gold[1]);
        var amount = min + Math.floor(Math.random() * (max - min + 1));
        hero.gold += amount;
        result.goldEarned = amount;
      } else {
        var amt = parseInt(rewards.gold);
        hero.gold += amt;
        result.goldEarned = amt;
      }
    } else if (rewards.goldMin !== undefined) {
      var gMin = parseInt(rewards.goldMin) || 0;
      var gMax = parseInt(rewards.goldMax) || gMin;
      // 修复：与上方 rewards.gold 分支的 var amount 同名重复声明（ESLint no-redeclare），
      // 改名 goldAmount 消除混淆。原两分支互斥，行为不变。
      var goldAmount = gMin + Math.floor(Math.random() * (gMax - gMin + 1));
      hero.gold += goldAmount;
      result.goldEarned = goldAmount;
    }

    if (rewards.xp) {
      var moodMult = window.MoodSys ? window.MoodSys.getMoodEffects(schedule).xpMultiplier : 1.0;
      var xpGain = Math.floor(parseFloat(rewards.xp) * moodMult);
      hero.xp += xpGain;
      result.xpEarned = xpGain;
    }

    if (rewards.fatigue) {
      schedule.fatigue = Math.min(100, Math.max(0, schedule.fatigue + parseFloat(rewards.fatigue)));
    }
    if (rewards.mood) {
      schedule.mood = Math.min(100, Math.max(0, schedule.mood + parseFloat(rewards.mood)));
    }

    if (rewards.hp === 'full') {
      hero.hp = hero.maxHp;
    }

    if (rewards.courseScore) {
      var courseId = activityId.replace('act_study_', '');
      schedule.courseScores = schedule.courseScores || {};
      schedule.courseScores[courseId] = (schedule.courseScores[courseId] || 0) + parseInt(rewards.courseScore);
    }

    if (context && context.npcKey && rewards.affection) {
      var rel = game.npcRelations[context.npcKey];
      if (rel) {
        rel.affection = Math.min(200, rel.affection + parseFloat(rewards.affection));
        rel.lastInteractWeek = schedule.totalWeeks;
        if (rewards.affinity) {
          rel.affinity = Math.min(5.0, rel.affinity + parseFloat(rewards.affinity));
        }
        result.npcKey = context.npcKey;
        result.affectionGained = parseFloat(rewards.affection);
      }
    }

    if (schedule.mood < 30) {
      result.messages.push({ text: '心情低落……属性获取效率下降了。', cls: 'dmg' });
    }

    return result;
  }

  endWeek(game) {
    var schedule = game.scheduleState;
    if (game.hero) game.hero._marketDiscountWeek = false;
    var events = window.TimeSys.advanceWeek(schedule);

    // 随机事件（30%+CHA×0.002 触发率）
    var randomEvent = null;
    if (window.RandomEvents) {
      randomEvent = window.RandomEvents.tryTrigger(game);
    }

    if (window.MoodSys) window.MoodSys.applyWeeklyDecay(schedule);

    var lvlSys = window.LevelSys;
    var levelUps = lvlSys ? lvlSys.checkLevelUp(game.hero) : [];

    // 处理考核事件
    var examResults = null;
    for (var i = 0; i < events.length; i++) {
      if (events[i].indexOf('exam_') === 0 && lvlSys && lvlSys.evaluateExam) {
        var grade = events[i].replace('exam_', '');
        var examResult = lvlSys.evaluateExam(game.hero, grade);
        schedule.examResults = schedule.examResults || {};
        schedule.examResults[schedule.totalWeeks] = examResult;
        if (examResult.passed && examResult.rewards) {
          schedule.examTrainingBonus = (schedule.examTrainingBonus || 0) + examResult.rewards.trainingBonus;
          // 修复：考核解锁应写入 scheduleState.examUnlocks（所有读取方读这里），
          // 原代码误写入 storyState 导致天赋树/同伴招募/考核成就全链路锁死
          schedule.examUnlocks = schedule.examUnlocks || {};
          examResult.rewards.unlocks.forEach(function(u) {
            schedule.examUnlocks[u] = true;
          });
        }
        if (!examResults) examResults = {};
        examResults[schedule.totalWeeks] = examResult;
      }
    }

    return { events: events, levelUps: levelUps, nextWeek: window.TimeSys.getWeekDisplay(schedule), examResults: examResults, randomEvent: randomEvent };
  }
}

DRL.register('ActivitySys', new ActivitySystem());
