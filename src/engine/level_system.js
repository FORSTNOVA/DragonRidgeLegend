// level_system.js — 升级曲线 + 经验计算
// 参数化所有公式，从GameParams读取

class LevelSystem {
  xpNeeded(level) {
    const cfg = window.Config;
    const base = cfg ? cfg.getParamNum('baseXpNeeded', 50) : 50;
    const inc = cfg ? cfg.getParamNum('xpPerLevelIncrease', 40) : 40;
    return base + (level - 1) * inc;
  }

  getLevelCurve(level) {
    const table = window.Config ? window.Config.getById('LevelCurve', String(level)) : null;
    return table || null;
  }

  getTitleForLevel(level) {
    const curve = this.getLevelCurve(level);
    if (curve && curve.titleKey) {
      if (window.Config) return window.Config.get(curve.titleKey);
    }
    const titles = ['村庄少年', '见习战士', '勇敢冒险者', '精锐战士', '准英雄', 'D级冒险者', 'C级冒险者', 'B级冒险者', 'A级冒险者', '辉石骑士', '龙契者', '辉石守护者', '王国勇士', '王都守护者', '暗影猎手', '王国英雄', '龙脊征服者', '封印守护者', '黎明使者', '传说英雄'];
    return titles[Math.min(level - 1, titles.length - 1)];
  }

  checkLevelUp(hero) {
    var levelUps = [];
    var totalHpGain = 0, totalAtkGain = 0, totalDefGain = 0;
    while (hero.xp >= this.xpNeeded(hero.level)) {
      hero.xp -= this.xpNeeded(hero.level);
      hero.level++;

      var curve = this.getLevelCurve(hero.level);
      var hpGain = curve ? parseInt(curve.hpGain || '10') : 10;
      var atkGain = curve ? parseInt(curve.atkGain || '2') : 2;
      var defGain = curve ? parseInt(curve.defGain || '1') : 1;

      // 修复：原代码先累加曲线成长、随后 recalcCombatStats 按公式整体重算把成长覆盖丢弃。
      // 现在把曲线成长累积起来，在 recalc 之后再叠加，保证 LevelCurve 数值真实生效。
      totalHpGain += hpGain;
      totalAtkGain += atkGain;
      totalDefGain += defGain;

      var newSkills = [];
      var newPassives = [];

      // 从 LevelCurve config 获取技能
      if (curve && curve.skillsUnlocked) {
        var skillKey = curve.skillsUnlocked;
        if (skillKey && !hero.skills.includes(skillKey)) {
          hero.skills.push(skillKey);
          newSkills.push(skillKey);
        }
      }

      // 从 SkillSys 获取该等级应解锁的所有技能/被动
      if (window.SkillSys) {
        var unlocks = window.SkillSys.getUnlocksForLevel(hero.level);
        for (var i = 0; i < unlocks.length; i++) {
          var def = window.SkillSys.getSkillDef(unlocks[i]);
          if (!def) continue;

          if (def.category === 'passive') {
            if (!hero.passives) hero.passives = [];
            if (!hero.passives.includes(unlocks[i])) {
              hero.passives.push(unlocks[i]);
              newPassives.push(unlocks[i]);
            }
          } else if (def.category === 'upgrade') {
            // Upgrade: remove base skill, add upgraded version
            if (def.replaces && hero.skills.includes(def.replaces)) {
              var idx = hero.skills.indexOf(def.replaces);
              hero.skills.splice(idx, 1);
            }
            if (!hero.skills.includes(unlocks[i])) {
              hero.skills.push(unlocks[i]);
              newSkills.push(unlocks[i]);
            }
          } else {
            // Active skill
            if (!hero.skills.includes(unlocks[i])) {
              hero.skills.push(unlocks[i]);
              newSkills.push(unlocks[i]);
            }
          }
        }
      }

      levelUps.push({
        level: hero.level,
        title: this.getTitleForLevel(hero.level),
        newSkills: newSkills,
        newPassives: newPassives
      });

      // ── 关卡设计修复 P0-2：故事节点与游戏事件耦合 ──
      // 原 obtained_hero_blade 全代码库无任何赋值，导致后续 blade_awakened → dragon_contract →
      // dragon_shrine 隐藏区域 → goddess_tear 全链路死锁。
      // 现在在 Lv4 升级时（对应 getLevelStory case 4："艾伦长老将一把残破但隐隐发光的古剑放在你手中"）
      // 实际授予英雄之刃武器并设置标志，打通整条链路。
      this._checkStoryMilestone(hero, hero.level);
    }
    if (levelUps.length > 0) {
      // 曲线成长持久化，recalcCombatStats 每次重算时都会叠加，避免跨次升级丢失
      hero._curveGainHp = (hero._curveGainHp || 0) + totalHpGain;
      hero._curveGainAtk = (hero._curveGainAtk || 0) + totalAtkGain;
      hero._curveGainDef = (hero._curveGainDef || 0) + totalDefGain;
      this.recalcCombatStats(hero);
      hero.hp = hero.maxHp; // 升级回满
    }
    return levelUps;
  }

  // 故事节点 — 关卡事件耦合
  // 在等级提升时触发对应关卡设计事件，确保故事文本与游戏机制同步。
  _checkStoryMilestone(hero, level) {
    if (!window.Game || !window.Game.storyState) return;
    const flags = window.Game.storyState;

    // Lv4：获得英雄之刃（来自艾伦长老）
    // 修复 P0-2：原代码全库无赋值，链路死锁
    if (level >= 4 && !flags.obtained_hero_blade) {
      flags.obtained_hero_blade = true;
      // 创建英雄之刃武器对象
      const heroBlade = {
        key: 'weapon_hero_blade',
        name: '英雄之刃',
        atkBonus: 8,
        desc: '初代勇者塞尔瓦托的佩剑——剑身残破但隐隐发光，符文在等待觉醒。',
        rarity: 'legendary'
      };
      // 优先尝试从 Config 取正式定义，失败则用上述 fallback
      if (window.Config) {
        const cfgBlade = window.Config.getByKey('WeaponConfig', 'weapon_hero_blade');
        if (cfgBlade) {
          heroBlade.atkBonus = parseInt(cfgBlade.atkBonus) || 8;
          heroBlade.name = window.Config.get(cfgBlade.nameKey) || heroBlade.name;
          heroBlade.desc = window.Config.get(cfgBlade.descKey) || heroBlade.desc;
        }
      }
      hero.weapon = heroBlade;
      if (window.Game.addLog) {
        window.Game.addLog('⚔ 获得了 <span style="color:#f0c060;">英雄之刃</span>——初代勇者塞尔瓦托的佩剑！', 'level');
      }
      // 触发故事
      if (window.Game.triggerStory) {
        window.Game.triggerStory('flag_set|obtained_hero_blade');
      }
    }

    // Lv8：英雄之刃觉醒前置条件 — 进入 cavern 时由 zone_ui 触发
    // （此处不直接设置 blade_awakened，保留 zone_ui.js:276 的位置触发逻辑）

    // Lv11：龙之契约前置条件 — 进入 luminara_ruins 时由 zone_ui 触发
    // （同上，保留位置触发逻辑）
  }

  getStatGainPreview(level) {
    const curve = this.getLevelCurve(level);
    return {
      hp: curve ? parseInt(curve.hpGain || '10') : 10,
      atk: curve ? parseInt(curve.atkGain || '2') : 2,
      def: curve ? parseInt(curve.defGain || '1') : 1
    };
  }

  // 从养成属性重新计算战斗属性
  // HP = 50 + CON×1.5 + (Lv-1)×8
  // ATK = 5 + STR×0.7（武器另加）
  // DEF = CON×0.3（防具另加）
  recalcCombatStats(hero) {
    if (!hero || !hero.stats) return;
    var s = hero.stats;
    // 天赋属性加成
    var talentStats = window.SkillSys ? window.SkillSys.getTalentStatBonus(hero) : null;
    var str = (s.STR || 0) + (talentStats ? (talentStats.STR || 0) : 0);
    var con = (s.CON || 0) + (talentStats ? (talentStats.CON || 0) : 0);
    var hpBonus = window.SkillSys ? window.SkillSys.getTalentHpBonus(hero) : 0;
    hero.maxHp = 50 + Math.floor(con * 1.5) + (hero.level - 1) * 8 + hpBonus + (hero._curveGainHp || 0);
    hero.baseAtk = 5 + Math.floor(str * 0.7) + (hero._curveGainAtk || 0);
    hero.baseDef = Math.floor(con * 0.3) + (hero._curveGainDef || 0);
    hero.hp = Math.min(hero.maxHp, hero.hp);
    // 修复：记录"纯属性基准"，供同伴被动基于此重放（避免快照陈旧/升级抹掉被动）
    hero._partyBase = { baseAtk: hero.baseAtk, baseDef: hero.baseDef, maxHp: hero.maxHp };
    if (window.PartySys && hero._partyPassives) window.PartySys.recalcFromBase(hero);
    if (window.Game) this.syncStatFlags(hero, window.Game);
  }

  applyAllDerived(hero) {
    this.recalcCombatStats(hero);
  }

  // ── 属性→Flag 桥接（供活动系统/升级后调用） ──
  // 当属性跨越阈值时，自动设置对应flag（供对话/故事条件使用）
  syncStatFlags(hero, game) {
    if (!hero || !hero.stats || !game || !game.storyState) return;
    var thresholds = [20, 30, 35, 40, 45, 50, 55, 60, 65, 70];
    var statNames = ['STR', 'AGI', 'CON', 'INT', 'CHA', 'WIL'];
    var flagPrefix = { STR: 'str', AGI: 'agi', CON: 'con', INT: 'int', CHA: 'cha', WIL: 'wil' };
    for (var s = 0; s < statNames.length; s++) {
      var stat = statNames[s];
      var val = hero.stats[stat] || 0;
      var prefix = flagPrefix[stat];
      for (var t = 0; t < thresholds.length; t++) {
        var thresh = thresholds[t];
        if (val >= thresh) {
          game.storyState[prefix + '_above_' + thresh] = true;
        }
      }
    }
  }

  // ── 派生属性 ──

  getCritRate(hero) {
    if (!hero || !hero.stats) return 0.10;
    return 0.10 + (hero.stats.AGI || 0) * 0.001;
  }

  getDodgeRate(hero) {
    if (!hero || !hero.stats) return 0.05;
    return 0.05 + (hero.stats.AGI || 0) * 0.0008;
  }

  getSkillMultiplier(hero) {
    if (!hero || !hero.stats) return 1.0;
    return 1.0 + (hero.stats.INT || 0) * 0.005;
  }

  getShopDiscount(hero) {
    if (!hero || !hero.stats) return 0;
    return (hero.stats.CHA || 0) * 0.003;
  }

  getStatusResist(hero) {
    if (!hero || !hero.stats) return 0;
    return (hero.stats.WIL || 0) * 0.008;
  }

  // ── 考核系统 ──

  evaluateExam(hero, grade) {
    var s = hero.stats || {};
    var stats = [s.STR||0, s.INT||0, s.CHA||0,
                 s.CON||0, s.WIL||0, s.AGI||0];
    var thresholds = { D: 18, C: 35, B: 45, A: 55, S: 65 };
    var countNeeded = { D: 1, C: 2, B: 3, A: 4, S: 6 };
    var threshold = thresholds[grade] || 0;
    var need = countNeeded[grade] || 1;
    var passed = stats.filter(function(v) { return v >= threshold; }).length >= need;
    var result = { grade: grade, passed: passed };
    if (passed) result.rewards = this._getExamRewards(grade);
    return result;
  }

  _getExamRewards(grade) {
    var rewards = {
      D: { unlocks: ['woods_zone'], trainingBonus: 0.10, messages: ['低语森林解锁！', '训练效果永久+10%'] },
      C: { unlocks: ['cavern_zone', 'talent_t1'], trainingBonus: 0.10, messages: ['暗影洞窟解锁！', '天赋树Tier1解锁！', '训练效果永久+10%'] },
      B: { unlocks: ['companion_1', 'special_training'], trainingBonus: 0.10, messages: ['解锁第一位同伴招募！', '特殊训练已开放！', '训练效果永久+10%'] },
      A: { unlocks: ['peak_zone', 'talent_t2', 'companion_2'], trainingBonus: 0.10, messages: ['龙脊峰解锁！', '天赋树Tier2解锁！', '第二位同伴可招募！', '训练效果永久+10%'] },
      S: { unlocks: ['ultimate_skill', 's_ending'], trainingBonus: 0.10, messages: ['传说一击已解锁！', 'S级结局路线开放！'] }
    };
    return rewards[grade] || null;
  }
}

DRL.register('LevelSys', new LevelSystem());
