// skill_system.js — 技能树引擎
// 9主动 + 6被动 + 4升级，Lv1→20 每级有新内容

class SkillSystem {
  constructor() {
    this.cooldowns = {};
  }

  // ── 技能定义（硬编码，config为可选覆盖） ──────

  _getBuiltinSkillDef(skillKey) {
    const defs = {
      // ═══ 基础行动（Lv1） ═══
      skill_power_strike: {
        key: 'skill_power_strike', nameKey: 'skill_name_power_strike',
        descKey: 'skill_desc_power_strike', effectKey: 'eff_power_strike',
        unlockLevel: 2, cooldown: 1, category: 'active', targetTag: 'melee',
        upgradeKey: 'skill_power_strike_ii', upgradeLevel: 7
      },
      skill_whirlwind: {
        key: 'skill_whirlwind', nameKey: 'skill_name_whirlwind',
        descKey: 'skill_desc_whirlwind', effectKey: 'eff_whirlwind',
        unlockLevel: 3, cooldown: 2, category: 'active', targetTag: 'aoe',
        upgradeKey: 'skill_whirlwind_ii', upgradeLevel: 9
      },
      skill_battle_cry: {
        key: 'skill_battle_cry', nameKey: 'skill_name_battle_cry',
        descKey: 'skill_desc_battle_cry', effectKey: 'eff_battle_cry',
        unlockLevel: 4, cooldown: 2, category: 'active', targetTag: 'self',
        upgradeKey: 'skill_battle_cry_ii', upgradeLevel: 11
      },
      skill_last_stand: {
        key: 'skill_last_stand', nameKey: 'skill_name_last_stand',
        descKey: 'skill_desc_last_stand', effectKey: 'eff_last_stand',
        unlockLevel: 5, cooldown: 3, category: 'active', targetTag: 'melee',
        upgradeKey: 'skill_last_stand_ii', upgradeLevel: 13
      },

      // ═══ 升级版（Lv7/9/11/13） ═══
      skill_power_strike_ii: {
        key: 'skill_power_strike_ii', nameKey: 'skill_name_power_strike_ii',
        descKey: 'skill_desc_power_strike_ii', effectKey: 'eff_power_strike_ii',
        unlockLevel: 7, cooldown: 1, category: 'upgrade', targetTag: 'melee', replaces: 'skill_power_strike'
      },
      skill_whirlwind_ii: {
        key: 'skill_whirlwind_ii', nameKey: 'skill_name_whirlwind_ii',
        descKey: 'skill_desc_whirlwind_ii', effectKey: 'eff_whirlwind_ii',
        unlockLevel: 9, cooldown: 1, category: 'upgrade', targetTag: 'aoe', replaces: 'skill_whirlwind'
      },
      skill_battle_cry_ii: {
        key: 'skill_battle_cry_ii', nameKey: 'skill_name_battle_cry_ii',
        descKey: 'skill_desc_battle_cry_ii', effectKey: 'eff_battle_cry_ii',
        unlockLevel: 11, cooldown: 2, category: 'upgrade', targetTag: 'self', replaces: 'skill_battle_cry'
      },
      skill_last_stand_ii: {
        key: 'skill_last_stand_ii', nameKey: 'skill_name_last_stand_ii',
        descKey: 'skill_desc_last_stand_ii', effectKey: 'eff_last_stand_ii',
        unlockLevel: 13, cooldown: 2, category: 'upgrade', targetTag: 'melee', replaces: 'skill_last_stand'
      },

      // ═══ 新增主动技能（Lv10/15/16/19/20） ═══
      skill_armor_break: {
        key: 'skill_armor_break', nameKey: 'skill_name_armor_break',
        descKey: 'skill_desc_armor_break', effectKey: 'eff_armor_break',
        unlockLevel: 10, cooldown: 2, category: 'active', targetTag: 'melee'
      },
      skill_dragon_awakening: {
        key: 'skill_dragon_awakening', nameKey: 'skill_name_dragon_awakening',
        descKey: 'skill_desc_dragon_awakening', effectKey: 'eff_dragon_awakening',
        unlockLevel: 15, cooldown: 4, category: 'active', targetTag: 'self'
      },
      skill_vital_strike: {
        key: 'skill_vital_strike', nameKey: 'skill_name_vital_strike',
        descKey: 'skill_desc_vital_strike', effectKey: 'eff_vital_strike',
        unlockLevel: 16, cooldown: 2, category: 'active', targetTag: 'melee'
      },
      skill_pre_battle_rally: {
        key: 'skill_pre_battle_rally', nameKey: 'skill_name_pre_battle_rally',
        descKey: 'skill_desc_pre_battle_rally', effectKey: 'eff_pre_battle_rally',
        unlockLevel: 19, cooldown: 3, category: 'active', targetTag: 'self'
      },
      skill_legend_strike: {
        key: 'skill_legend_strike', nameKey: 'skill_name_legend_strike',
        descKey: 'skill_desc_legend_strike', effectKey: 'eff_legend_strike',
        // 阶段3.1：改为能量制终结技（终结技 = 满能量释放的爆发技）
        unlockLevel: 12, cooldown: 0, category: 'ultimate', targetTag: 'pierce',
        oncePerBattle: true, energyCost: 100
      },

      // ═══ 被动技能（Lv6/8/12/14/17/18） ═══
      passive_shield_block: {
        key: 'passive_shield_block', nameKey: 'passive_name_shield_block',
        descKey: 'passive_desc_shield_block',
        unlockLevel: 6, category: 'passive',
        effect: 'defendExtraDef', value: 6
      },
      passive_battle_instinct: {
        key: 'passive_battle_instinct', nameKey: 'passive_name_battle_instinct',
        descKey: 'passive_desc_battle_instinct',
        unlockLevel: 8, category: 'passive',
        effect: 'dodgeBonus', value: 0.08
      },
      passive_bloodlust: {
        key: 'passive_bloodlust', nameKey: 'passive_name_bloodlust',
        descKey: 'passive_desc_bloodlust',
        unlockLevel: 12, category: 'passive',
        effect: 'healOnKill', value: 0.08
      },
      passive_dragon_heritage: {
        key: 'passive_dragon_heritage', nameKey: 'passive_name_dragon_heritage',
        descKey: 'passive_desc_dragon_heritage',
        unlockLevel: 14, category: 'passive',
        effect: 'combatShield', value: 0.10
      },
      passive_fatal_chain: {
        key: 'passive_fatal_chain', nameKey: 'passive_name_fatal_chain',
        descKey: 'passive_desc_fatal_chain',
        unlockLevel: 17, category: 'passive',
        effect: 'comboCritBoost', value: 3.0
      },
      passive_indomitable_will: {
        key: 'passive_indomitable_will', nameKey: 'passive_name_indomitable_will',
        descKey: 'passive_desc_indomitable_will',
        unlockLevel: 18, category: 'passive',
        effect: 'deathSave', value: 1
      }
    };
    return defs[skillKey] || null;
  }

  _getBuiltinEffect(effectKey) {
    const effects = {
      eff_power_strike:       { type: 'damage', damageMultiplier: '2.0' },
      eff_power_strike_ii:    { type: 'damage', damageMultiplier: '2.5' },
      eff_whirlwind:          { type: 'damage_with_debuff', damageMultiplier: '1.5', debuff: 'bleed', debuffDuration: '3' },
      eff_whirlwind_ii:       { type: 'damage_with_debuff', damageMultiplier: '2.0', debuff: 'bleed', debuffDuration: '4' },
      eff_battle_cry:         { type: 'buff_with_heal', buffMultiplier: '0.50', buffDuration: '3', healPercent: '0.15' },
      eff_battle_cry_ii:      { type: 'buff_with_heal', buffMultiplier: '0.75', buffDuration: '3', healPercent: '0.20' },
      eff_last_stand:         { type: 'conditional_damage', damageMultiplier: '3.0', hpThresholdPercent: '0.40' },
      eff_last_stand_ii:      { type: 'conditional_damage', damageMultiplier: '3.5', hpThresholdPercent: '0.50' },
      eff_armor_break:        { type: 'armor_break', damageMultiplier: '1.0', defReducePercent: '0.30', defReduceDuration: '3' },
      eff_dragon_awakening:   { type: 'dragon_awakening', atkBuff: '0.40', defBuff: '0.20', cdAccel: '2', duration: '3' },
      eff_vital_strike:       { type: 'vital_strike', damageMultiplier: '2.0', executeMultiplier: '4.5', executeThreshold: '0.30' },
      eff_pre_battle_rally:   { type: 'rally', damageMultiplier: '1.5', rallyStacks: '3' },
      eff_legend_strike:      { type: 'legend_strike', damageMultiplier: '5.0', ignoreDefPercent: '0.50' }
    };
    return effects[effectKey] || null;
  }

  // ── 公共API ───────────────────────────────────

  getSkillDef(skillKey) {
    const cfg = window.Config;
    const configDef = cfg ? cfg.getById('SkillConfig', skillKey) : null;
    const builtinDef = this._getBuiltinSkillDef(skillKey);
    // 修复：SkillConfig 条目缺少 targetTag/category/upgradeKey/replaces 等语义字段，
    // 配置优先直接返回会把内置完整定义整体遮蔽 → 旋风斩丢失 AoE、战斗怒吼退化为无效单体。
    // 现在以配置覆盖显示/数值字段，内置补齐语义字段，两者合并。
    if (configDef && builtinDef) return { ...builtinDef, ...configDef };
    if (configDef) return configDef;
    return builtinDef;
  }

  getSkillEffect(effectKey) {
    const cfg = window.Config;
    const configEff = cfg ? cfg.getById('SkillEffects', effectKey) : null;
    if (configEff) return configEff;
    return this._getBuiltinEffect(effectKey);
  }

  /** 获取英雄当前有效的技能定义（考虑升级替换） */
  getEffectiveSkillDef(skillKey, hero) {
    var def = this.getSkillDef(skillKey);
    if (!def) return null;
    // 修复：升级技能存于 hero.skills（原查 hero.passives 恒假，此分支从未命中）
    if (def.upgradeKey && hero.skills && hero.skills.includes(def.upgradeKey)) {
      return this.getSkillDef(def.upgradeKey);
    }
    if (def.replaces && hero.skills && hero.skills.includes(def.key)) {
      return def;
    }
    // Check if any skill this one replaces is owned
    if (def.upgradeKey) {
      // This is the base — check if hero has the upgrade
      if (hero.skills && hero.skills.includes(def.upgradeKey)) {
        return this.getSkillDef(def.upgradeKey);
      }
    }
    return def;
  }

  /** 获取英雄可用的所有主动技能列表 */
  getActiveSkills(hero) {
    if (!hero || !hero.skills) return [];
    var result = [];
    var seen = {};
    for (var i = 0; i < hero.skills.length; i++) {
      var key = hero.skills[i];
      var def = this.getSkillDef(key);
      if (!def || def.category === 'passive') continue;
      // Check if this skill is replaced by an upgrade
      if (def.upgradeKey && hero.skills.includes(def.upgradeKey)) continue;
      if (seen[key]) continue;
      seen[key] = true;
      result.push(key);
    }
    return result;
  }

  /** 获取英雄已解锁的被动列表 */
  getPassives(hero) {
    if (!hero || !hero.passives) return [];
    var result = [];
    for (var i = 0; i < hero.passives.length; i++) {
      var def = this.getSkillDef(hero.passives[i]);
      if (def && def.category === 'passive') result.push(def);
    }
    return result;
  }

  /** 检查英雄是否拥有指定被动 */
  hasPassive(hero, passiveKey) {
    return hero && hero.passives && hero.passives.includes(passiveKey);
  }

  /** 获取被动数值 */
  getPassiveValue(hero, passiveKey) {
    var def = this.getSkillDef(passiveKey);
    if (!def || !this.hasPassive(hero, passiveKey)) return 0;
    return def.value || 0;
  }

  /** 获取指定等级应解锁的所有技能 */
  getUnlocksForLevel(level) {
    var allDefs = this._getAllBuiltinDefs();
    var unlocks = [];
    for (var key in allDefs) {
      var def = allDefs[key];
      if (def.unlockLevel === level) {
        unlocks.push(key);
      }
    }
    return unlocks;
  }

  _getAllBuiltinDefs() {
    var result = {};
    var builtin = this._getBuiltinSkillDef('skill_power_strike');
    // Just iterate all our known keys
    var keys = [
      'skill_power_strike', 'skill_whirlwind', 'skill_battle_cry', 'skill_last_stand',
      'skill_power_strike_ii', 'skill_whirlwind_ii', 'skill_battle_cry_ii', 'skill_last_stand_ii',
      'skill_armor_break', 'skill_dragon_awakening', 'skill_vital_strike',
      'skill_pre_battle_rally', 'skill_legend_strike',
      'passive_shield_block', 'passive_battle_instinct', 'passive_bloodlust',
      'passive_dragon_heritage', 'passive_fatal_chain', 'passive_indomitable_will'
    ];
    for (var i = 0; i < keys.length; i++) {
      var def = this._getBuiltinSkillDef(keys[i]);
      if (def) result[keys[i]] = def;
    }
    return result;
  }

  // ── 天赋树定义 ─────────────────────────────────

  _getTalentTreeDefs() {
    return {
      branches: {
        str: {
          name: '剑术之道', icon: '⚔', color: '#c06060',
          nodes: {
            str_t1_sword_mastery: {
              key: 'str_t1_sword_mastery', tier: 1, name: '剑术精进',
              cost: 120, reqLevel: 4, reqStat: {STR: 20},
              effects: {statBonus: {STR: 3}, atkBonus: 2},
              desc: '力量+3, 攻击力+2'
            },
            str_t2_power_edge: {
              key: 'str_t2_power_edge', tier: 2, name: '锋刃之力',
              cost: 350, reqLevel: 8, reqStat: {STR: 35},
              requires: 'str_t1_sword_mastery',
              effects: {statBonus: {STR: 5}, critDmgBonus: 0.10},
              desc: '力量+5, 暴击伤害+10%'
            },
            str_t3_legend_blade: {
              key: 'str_t3_legend_blade', tier: 3, name: '传说剑技',
              cost: 600, reqLevel: 14, reqStat: {STR: 50},
              requires: 'str_t2_power_edge',
              effects: {statBonus: {STR: 8}, atkBonus: 8, skillDmgBonus: 0.15},
              desc: '力量+8, 攻击力+8, 技能伤害+15%'
            }
          }
        },
        agi: {
          name: '影之舞', icon: '💨', color: '#60c0f0',
          nodes: {
            agi_t1_shadow_step: {
              key: 'agi_t1_shadow_step', tier: 1, name: '影步',
              cost: 120, reqLevel: 4, reqStat: {AGI: 20},
              effects: {statBonus: {AGI: 3}, dodgeBonus: 0.03},
              desc: '敏捷+3, 闪避率+3%'
            },
            agi_t2_keen_edge: {
              key: 'agi_t2_keen_edge', tier: 2, name: '锐眼',
              cost: 350, reqLevel: 8, reqStat: {AGI: 35},
              requires: 'agi_t1_shadow_step',
              effects: {statBonus: {AGI: 5}, critRateBonus: 0.05},
              desc: '敏捷+5, 暴击率+5%'
            },
            agi_t3_phantom: {
              key: 'agi_t3_phantom', tier: 3, name: '幻影之刃',
              cost: 600, reqLevel: 14, reqStat: {AGI: 50},
              requires: 'agi_t2_keen_edge',
              effects: {statBonus: {AGI: 8}, dodgeBonus: 0.08, firstStrikeCrit: true},
              desc: '敏捷+8, 闪避率+8%, 每场战斗首次攻击必暴击'
            }
          }
        },
        con: {
          name: '铁壁', icon: '🛡', color: '#60c060',
          nodes: {
            con_t1_iron_body: {
              key: 'con_t1_iron_body', tier: 1, name: '铁躯',
              cost: 120, reqLevel: 4, reqStat: {CON: 20},
              effects: {statBonus: {CON: 3}, hpBonus: 20},
              desc: '体质+3, 生命值+20'
            },
            con_t2_fortress: {
              key: 'con_t2_fortress', tier: 2, name: '不破之壁',
              cost: 350, reqLevel: 8, reqStat: {CON: 35},
              requires: 'con_t1_iron_body',
              effects: {statBonus: {CON: 5}, defBonus: 5},
              desc: '体质+5, 防御力+5'
            },
            con_t3_thorns: {
              key: 'con_t3_thorns', tier: 3, name: '荆棘之甲',
              cost: 600, reqLevel: 14, reqStat: {CON: 50},
              requires: 'con_t2_fortress',
              effects: {statBonus: {CON: 8}, hpBonus: 50, thorns: 0.10},
              desc: '体质+8, 生命+50, 荆棘反伤10%'
            }
          }
        },
        wil: {
          name: '血怒', icon: '🔥', color: '#c06060',
          nodes: {
            wil_t1_blood_fury: {
              key: 'wil_t1_blood_fury', tier: 1, name: '血性',
              cost: 120, reqLevel: 4, reqStat: {WIL: 20},
              effects: {statBonus: {WIL: 3}, statusResistBonus: 0.05},
              desc: '意志+3, 状态抗性+5%'
            },
            wil_t2_berserker: {
              key: 'wil_t2_berserker', tier: 2, name: '狂战士',
              cost: 350, reqLevel: 8, reqStat: {WIL: 35},
              requires: 'wil_t1_blood_fury',
              effects: {statBonus: {WIL: 5}, lowHpDmgBonus: 0.20, lowHpThreshold: 0.40},
              desc: '意志+5, HP≤40%时伤害+20%'
            },
            wil_t3_undying: {
              key: 'wil_t3_undying', tier: 3, name: '不死之魂',
              cost: 600, reqLevel: 14, reqStat: {WIL: 50},
              requires: 'wil_t2_berserker',
              effects: {statBonus: {WIL: 8}, deathSaveBonus: 1, lowHpDmgBonus: 0.10, lowHpThreshold: 0.40},
              desc: '意志+8, 免死次数+1, HP≤40%时额外增伤+10%'
            }
          }
        }
      },
      crossPassives: {
        cross_balanced: {
          key: 'cross_balanced', name: '均衡发展',
          cost: 300, reqLevel: 6,
          reqAnyStats: 3, reqAnyThreshold: 30,
          effects: {statBonus: {STR:3, INT:3, CHA:3, CON:3, WIL:3, AGI:3}},
          desc: '任意3属性≥30 → 全属性+3'
        },
        cross_warrior: {
          key: 'cross_warrior', name: '战技交融',
          cost: 400, reqLevel: 10,
          reqStat: {STR: 40, AGI: 30},
          effects: {atkBonus: 5, dodgeBonus: 0.03},
          desc: '力量≥40, 敏捷≥30 → ATK+5, 闪避+3%'
        },
        cross_paladin: {
          key: 'cross_paladin', name: '圣骑士',
          cost: 400, reqLevel: 10,
          reqStat: {STR: 40, CON: 40},
          effects: {atkBonus: 5, defBonus: 5},
          desc: '力量≥40, 体质≥40 → ATK+5, DEF+5'
        },
        cross_duelist: {
          key: 'cross_duelist', name: '决斗者',
          cost: 400, reqLevel: 10,
          reqStat: {AGI: 40, WIL: 30},
          effects: {critRateBonus: 0.03, statusResistBonus: 0.05},
          desc: '敏捷≥40, 意志≥30 → 暴击率+3%, 状态抗性+5%'
        },
        cross_warden: {
          key: 'cross_warden', name: '守望者',
          cost: 400, reqLevel: 10,
          reqStat: {CON: 40, WIL: 40},
          effects: {hpBonus: 30, deathSaveBonus: 1},
          desc: '体质≥40, 意志≥40 → HP+30, 免死次数+1'
        },
        cross_sage: {
          key: 'cross_sage', name: '贤者',
          cost: 400, reqLevel: 10,
          reqStat: {INT: 40, WIL: 40},
          effects: {skillDmgBonus: 0.10, statusResistBonus: 0.05},
          desc: '智力≥40, 意志≥40 → 技能伤害+10%, 状态抗性+5%'
        }
      },
      ultimate: {
        key: 'ult_legend_hero', name: '传说英雄',
        cost: 1000, reqLevel: 18,
        reqStat: {STR:60, INT:60, CHA:60, CON:60, WIL:60, AGI:60},
        effects: {
          statBonus: {STR:5, INT:5, CHA:5, CON:5, WIL:5, AGI:5},
          allDmgBonus: 0.10
        },
        desc: '全属性≥60 → 全属性+5, 所有伤害+10%'
      }
    };
  }

  // ── 天赋查询方法 ─────────────────────────────

  getAllTalentNodes() {
    var tree = this._getTalentTreeDefs();
    var nodes = [];
    for (var bk in tree.branches) {
      var branch = tree.branches[bk];
      for (var nk in branch.nodes) {
        var n = branch.nodes[nk];
        n._branch = bk;
        n._branchName = branch.name;
        n._branchColor = branch.color;
        n._branchIcon = branch.icon;
        nodes.push(n);
      }
    }
    for (var ck in tree.crossPassives) {
      var cn = tree.crossPassives[ck];
      cn._branch = 'cross';
      cn._branchName = '跨分支';
      cn._branchColor = '#f0c060';
      cn._branchIcon = '🔗';
      nodes.push(cn);
    }
    if (tree.ultimate) {
      var u = tree.ultimate;
      u._branch = 'ultimate';
      u._branchName = '终极';
      u._branchColor = '#f0a040';
      u._branchIcon = '⭐';
      nodes.push(u);
    }
    return nodes;
  }

  getTalentNode(key) {
    var nodes = this.getAllTalentNodes();
    for (var i = 0; i < nodes.length; i++) {
      if (nodes[i].key === key) return nodes[i];
    }
    return null;
  }

  // ── 天赋购买逻辑 ─────────────────────────────

  canPurchaseTalent(hero, nodeKey, game) {
    var node = this.getTalentNode(nodeKey);
    if (!node) return { ok: false, reason: 'not_found' };
    hero.talents = hero.talents || [];
    if (hero.talents.includes(nodeKey)) return { ok: false, reason: 'already_purchased' };
    if (hero.level < node.reqLevel) return { ok: false, reason: 'level_too_low', required: node.reqLevel };
    if (hero.gold < node.cost) return { ok: false, reason: 'not_enough_gold', required: node.cost };

    // 前置节点检查
    if (node.requires && !hero.talents.includes(node.requires)) {
      var reqNode = this.getTalentNode(node.requires);
      return { ok: false, reason: 'requires_node', requiredName: reqNode ? reqNode.name : node.requires };
    }

    // 属性检查
    if (node.reqStat) {
      for (var stat in node.reqStat) {
        var val = hero.stats ? (hero.stats[stat] || 0) : 0;
        if (val < node.reqStat[stat]) {
          return { ok: false, reason: 'stat_too_low', stat: stat, required: node.reqStat[stat], current: val };
        }
      }
    }

    // reqAnyStats: 任意N个属性达到阈值
    if (node.reqAnyStats) {
      var count = 0;
      var stats = hero.stats || {};
      for (var sk in stats) {
        if (stats[sk] >= node.reqAnyThreshold) count++;
      }
      if (count < node.reqAnyStats) {
        return { ok: false, reason: 'not_enough_any_stats', required: node.reqAnyStats, threshold: node.reqAnyThreshold, current: count };
      }
    }

    // Tier 门控
    var tier = node.tier || 0;
    var examUnlocks = (game && game.scheduleState) ? (game.scheduleState.examUnlocks || {}) : {};
    if (tier >= 1 && !examUnlocks.talent_t1) return { ok: false, reason: 'exam_tier_locked', tier: 1 };
    if (tier >= 2 && !examUnlocks.talent_t2) return { ok: false, reason: 'exam_tier_locked', tier: 2 };
    // Ultimate: needs S exam
    if (nodeKey === 'ult_legend_hero' && !examUnlocks.ultimate_skill) {
      return { ok: false, reason: 'exam_tier_locked', tier: 'S' };
    }

    return { ok: true, cost: node.cost };
  }

  purchaseTalent(hero, nodeKey, game) {
    var check = this.canPurchaseTalent(hero, nodeKey, game);
    if (!check.ok) return check;
    var node = this.getTalentNode(nodeKey);
    hero.talents = hero.talents || [];
    hero.gold -= check.cost;
    hero._talentGoldSpent = (hero._talentGoldSpent || 0) + check.cost;
    hero.talents.push(nodeKey);
    if (window.LevelSys) window.LevelSys.recalcCombatStats(hero);
    return { ok: true, cost: check.cost, node: node };
  }

  // ── 天赋加成查询 ─────────────────────────────

  getTalentStatBonus(hero) {
    var bonus = { STR: 0, INT: 0, CHA: 0, CON: 0, WIL: 0, AGI: 0 };
    if (!hero || !hero.talents) return bonus;
    for (var i = 0; i < hero.talents.length; i++) {
      var node = this.getTalentNode(hero.talents[i]);
      if (!node || !node.effects || !node.effects.statBonus) continue;
      var sb = node.effects.statBonus;
      for (var stat in sb) {
        bonus[stat] = (bonus[stat] || 0) + sb[stat];
      }
    }
    return bonus;
  }

  _sumTalentEffect(hero, effectKey) {
    if (!hero || !hero.talents) return 0;
    var total = 0;
    for (var i = 0; i < hero.talents.length; i++) {
      var node = this.getTalentNode(hero.talents[i]);
      if (!node || !node.effects) continue;
      if (node.effects[effectKey] !== undefined) {
        total += node.effects[effectKey];
      }
    }
    return total;
  }

  _hasTalentEffect(hero, effectKey) {
    if (!hero || !hero.talents) return false;
    for (var i = 0; i < hero.talents.length; i++) {
      var node = this.getTalentNode(hero.talents[i]);
      if (node && node.effects && node.effects[effectKey]) return true;
    }
    return false;
  }

  getTalentAtkBonus(hero) { return this._sumTalentEffect(hero, 'atkBonus'); }
  getTalentDefBonus(hero) { return this._sumTalentEffect(hero, 'defBonus'); }
  getTalentHpBonus(hero) { return this._sumTalentEffect(hero, 'hpBonus'); }
  getTalentCritDmgBonus(hero) { return this._sumTalentEffect(hero, 'critDmgBonus'); }
  getTalentDodgeBonus(hero) { return this._sumTalentEffect(hero, 'dodgeBonus'); }
  getTalentCritRateBonus(hero) { return this._sumTalentEffect(hero, 'critRateBonus'); }
  getTalentSkillDmgBonus(hero) { return this._sumTalentEffect(hero, 'skillDmgBonus'); }
  getTalentStatusResistBonus(hero) { return this._sumTalentEffect(hero, 'statusResistBonus'); }
  getTalentAllDmgBonus(hero) { return this._sumTalentEffect(hero, 'allDmgBonus'); }
  getTalentThorns(hero) { return this._sumTalentEffect(hero, 'thorns'); }
  getTalentDeathSaveBonus(hero) { return this._sumTalentEffect(hero, 'deathSaveBonus'); }

  getTalentLowHpDmgBonus(hero) {
    if (!hero || !hero.talents) return { bonus: 0, threshold: 0 };
    var totalBonus = 0;
    var threshold = 0;
    for (var i = 0; i < hero.talents.length; i++) {
      var node = this.getTalentNode(hero.talents[i]);
      if (!node || !node.effects) continue;
      if (node.effects.lowHpDmgBonus) {
        totalBonus += node.effects.lowHpDmgBonus;
        threshold = Math.max(threshold, node.effects.lowHpThreshold || 0);
      }
    }
    return { bonus: totalBonus, threshold: threshold };
  }

  hasTalentFirstStrikeCrit(hero) {
    return this._hasTalentEffect(hero, 'firstStrikeCrit');
  }

  // ── 使用检查 ───────────────────────────────────

  /**
   * 技能能量消耗（阶段3.1）
   * - 终结技（category 'ultimate'）：默认 100（满能量）
   * - 普通主动技能：默认 energyCostActive（10）
   * - 被动/天赋：不消耗
   */
  _getEnergyCost(def) {
    if (!def) return 0;
    if (def.category === 'passive' || def.category === 'upgrade') return 0;
    if (def.energyCost !== undefined && def.energyCost !== null) return parseInt(def.energyCost) || 0;
    if (def.category === 'ultimate') return 100;
    if (def.category === 'active') {
      var v = window.Config && window.Config.getParamNum ? window.Config.getParamNum('energyCostActive', 10) : 10;
      return parseInt(v) || 0;
    }
    return 0;
  }

  canUse(skillKey, hero, enemy) {
    var def = this.getEffectiveSkillDef(skillKey, hero);
    if (!def) return { ok: false, reason: 'not_found' };
    if (!hero.skills.includes(skillKey) && !hero.skills.includes(def.key)) {
      return { ok: false, reason: 'not_learned' };
    }

    // 每场一次限制
    if (def.oncePerBattle && hero['_used_' + skillKey]) {
      return { ok: false, reason: 'already_used_this_battle' };
    }

    var cd = this.cooldowns[skillKey] || 0;
    if (cd > 0) return { ok: false, reason: 'cooldown', remaining: cd };

    // ── 能量检查（阶段3.1）──
    // 终结技需满能量；普通主动技能消耗少量能量（由普攻/受击回复），
    // 让「何时用技能」成为资源管理决策，而不是纯等冷却。
    var energyCost = this._getEnergyCost(def);
    if (energyCost > 0) {
      var cur = window.BattleSys && window.BattleSys.getEnergy ? window.BattleSys.getEnergy() : 0;
      if (cur < energyCost) {
        return { ok: false, reason: 'not_enough_energy', required: energyCost, current: cur };
      }
    }

    var effect = this.getSkillEffect(def.effectKey);
    if (!effect) return { ok: true };

    // Conditional damage: HP threshold check
    if (effect.type === 'conditional_damage') {
      var threshold = parseFloat(effect.hpThresholdPercent || '0.40');
      if (hero.hp >= hero.maxHp * threshold) {
        return { ok: false, reason: 'hp_too_high', required: Math.floor(hero.maxHp * threshold) };
      }
    }

    // Vital strike: always usable (execute bonus is conditional)
    // Legend strike: always usable (once per battle)

    return { ok: true };
  }

  // ── 技能执行 ───────────────────────────────────

  execute(skillKey, hero, enemy, targetIndex) {
    var effectiveDef = this.getEffectiveSkillDef(skillKey, hero);
    if (!effectiveDef) return { success: false };

    var effect = this.getSkillEffect(effectiveDef.effectKey);
    if (!effect) return { success: false };

    var targetTag = effectiveDef.targetTag || 'melee';
    var result = { success: true, messages: [], enemyDead: false, heroDead: false };

    // Set cooldown
    var cd = parseInt(effectiveDef.cooldown || '0');
    if (cd > 0) this.cooldowns[skillKey] = cd;

    // ── 扣除能量（阶段3.1）──
    var energyCost = this._getEnergyCost(effectiveDef);
    if (energyCost > 0 && window.BattleSys && window.BattleSys.spendEnergy) {
      window.BattleSys.spendEnergy(energyCost);
      if (effectiveDef.category === 'ultimate') {
        result.messages.push({ text: '⚡ 终结技发动！能量 -' + energyCost, cls: 'level' });
        if (window.AudioSys) window.AudioSys.playSfx('sfx_dragon_roar');
        if (window.VfxSys) window.VfxSys.screenFlash('rgba(240,192,96,0.35)', 500);
      }
    }

    // Mark once-per-battle
    if (effectiveDef.oncePerBattle) {
      hero['_used_' + skillKey] = true;
    }

    // Self-target skills don't need enemy
    if (targetTag === 'self') {
      switch (effect.type) {
        case 'buff_with_heal': return this._execBuffWithHeal(effect, hero, result);
        case 'dragon_awakening': return this._execDragonAwakening(effect, hero, result);
        case 'rally': return this._execRally(effect, hero, result);
        default: return result;
      }
    }

    // AoE skills: hit all valid targets
    if (targetTag === 'aoe') {
      var bs = window.BattleSys;
      if (!bs || !bs.inBattle) return { success: true, messages: [{ text: 'AoE技能只能在战斗中使用！', cls: '' }] };
      var allTargets = bs.getValidTargets ? bs.getValidTargets(targetTag) : bs.getAllAlive();
      var aoeResult = { success: true, messages: [], enemyDead: false };
      for (var ai = 0; ai < allTargets.length; ai++) {
        var aoeEnemy = allTargets[ai];
        if (aoeEnemy.hp <= 0) continue;
        var subResult = { success: true, messages: [], enemyDead: false };
        switch (effect.type) {
          case 'damage':
          case 'conditional_damage':
            this._execDamageWithPosition(effect, hero, aoeEnemy, subResult, targetTag);
            break;
          case 'damage_with_debuff':
            this._execDamageWithPosition(effect, hero, aoeEnemy, subResult, targetTag);
            // Apply debuff to each target
            var debuffType = effect.debuff;
            var duration = parseInt(effect.debuffDuration || '3');
            if (window.StatusFX && debuffType === 'bleed') {
              window.StatusFX.applyBleed(aoeEnemy, duration);
              subResult.messages.push({ text: '🩸 ' + aoeEnemy.name + '开始流血！', cls: 'dmg' });
            }
            break;
        }
        aoeResult.messages = aoeResult.messages.concat(subResult.messages);
        if (subResult.enemyDead) aoeResult.enemyDead = true;
        if (subResult.phaseTransition) aoeResult.phaseTransition = subResult.phaseTransition;
      }
      if (aoeResult.messages.length === 0) {
        aoeResult.messages.push({ text: '⚔ 旋风斩席卷全场！但没有击中任何敌人。', cls: 'dmg' });
      }
      return aoeResult;
    }

    // Single-target skills: use position rules
    if (!enemy && window.BattleSys && window.BattleSys.inBattle) {
      var targets = window.BattleSys.getValidTargets(targetTag);
      if (targets.length > 0) enemy = targets[0];
    }
    if (!enemy) {
      // Fallback: use first enemy from BattleSys
      if (window.BattleSys && window.BattleSys.inBattle) {
        enemy = window.BattleSys.currentEnemy;
      }
    }
    if (!enemy) return { success: false, messages: [{ text: '没有可攻击的目标！', cls: '' }] };

    switch (effect.type) {
      case 'damage':
      case 'conditional_damage':
        return this._execDamageWithPosition(effect, hero, enemy, result, targetTag);
      case 'damage_with_debuff':
        var r = this._execDamageWithPosition(effect, hero, enemy, result, targetTag);
        var debT = effect.debuff;
        var debD = parseInt(effect.debuffDuration || '3');
        if (window.StatusFX && debT === 'bleed') {
          window.StatusFX.applyBleed(enemy, debD);
          r.messages.push({ text: '🩸 敌人开始流血！（' + debD + '回合）', cls: 'dmg' });
        }
        return r;
      case 'armor_break':
        return this._execArmorBreakWithPosition(effect, hero, enemy, result, targetTag);
      case 'vital_strike':
        return this._execVitalStrikeWithPosition(effect, hero, enemy, result, targetTag);
      case 'legend_strike':
        return this._execLegendStrikeWithPosition(effect, hero, enemy, result, targetTag);
      default:
        return result;
    }
  }

  _execDamageWithPosition(effect, hero, enemy, result, targetTag) {
    var mult = parseFloat(effect.damageMultiplier || '1.0');
    var atk = this._getHeroAtk(hero);
    if (hero.rallyStacks > 0) { mult *= 1.5; hero.rallyStacks--; }
    var rawDmg = Math.max(1, Math.floor(atk * mult) - this._targetDef(enemy));
    if (window.LevelSys && hero.stats) {
      rawDmg = Math.floor(rawDmg * window.LevelSys.getSkillMultiplier(hero));
    }
    rawDmg = Math.floor(rawDmg * (1 + this.getTalentSkillDmgBonus(hero)));
    // 同伴被动：技能伤害加成（莉娜·奥术共鸣）
    if (hero._partySkillDmgPct > 0) rawDmg = Math.floor(rawDmg * (1 + hero._partySkillDmgPct));
    var lowHp = this.getTalentLowHpDmgBonus(hero);
    if (lowHp.bonus > 0 && lowHp.threshold > 0 && hero.hp <= hero.maxHp * lowHp.threshold) {
      rawDmg = Math.floor(rawDmg * (1 + lowHp.bonus));
    }
    rawDmg = Math.floor(rawDmg * (1 + this.getTalentAllDmgBonus(hero)));

    // 站位伤害修正
    if (window.BattleSys && window.BattleSys.calcDamageModifier) {
      var dmgMod = window.BattleSys.calcDamageModifier(enemy, targetTag);
      if (dmgMod === 0) {
        result.success = false;
        result.messages.push({ text: '无法攻击后排的' + enemy.name + '！（需先击败前排敌人）', cls: '' });
        return result;
      }
      rawDmg = Math.floor(rawDmg * dmgMod);
      if (dmgMod < 1.0 && enemy.row === 'back') {
        result.messages.push({ text: '后排减伤：伤害降低' + ((1-dmgMod)*100).toFixed(0) + '%', cls: '' });
      }
    }

    var dmg = rawDmg + Math.floor(Math.random() * 5);
    dmg = this._commitSkillDamage(enemy, hero, dmg, result);

    var posTag = enemy.row === 'back' ? '后排' : '';
    result.messages.push({
      text: '⚡ 对' + posTag + enemy.name + '造成' + dmg + '点伤害！',
      cls: 'dmg', floatText: '-' + dmg + (mult >= 2.5 ? '!!' : mult >= 2 ? '!' : ''), floatCls: mult >= 2.5 ? 'float-crit' : 'float-dmg'
    });
    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return result;
  }

  _commitSkillDamage(enemy, hero, dmg, result) {
    if (!enemy) return 0;
    if (window.BattleSys && enemy.key === 'shadow_knight' && window.BattleSys._checkMordredPhaseTransition) {
      var mordredCheck = window.BattleSys._checkMordredPhaseTransition(enemy, dmg, hero);
      if (mordredCheck && mordredCheck.actualDmg != null) dmg = mordredCheck.actualDmg;
      if (mordredCheck && mordredCheck.transition) {
        result.phaseTransition = 2;
        result.messages.push({ text: '💀🌑 暗影纹路在莫德雷德的铠甲上蔓延——诅咒爆发了！！', cls: 'dmg' });
      }
    }
    if (window.BattleSys && enemy.key === 'netharion' && window.BattleSys.bossPhase > 0 && window.BattleSys._checkNetharionPhaseTransition) {
      var phaseCheck = window.BattleSys._checkNetharionPhaseTransition(enemy, dmg);
      if (phaseCheck.transition) result.phaseTransition = phaseCheck.newPhase;
      result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
      return phaseCheck.actualDmg;
    }
    enemy.hp = Math.max(0, enemy.hp - dmg);
    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return dmg;
  }

  // ── 伤害类技能 ─────────────────────────────────

  _execDamage(effect, hero, enemy, result) {
    var mult = parseFloat(effect.damageMultiplier || '1.0');
    var atk = this._getHeroAtk(hero);
    // Rally stacks amplifier
    if (hero.rallyStacks > 0) {
      mult *= 1.5;
      hero.rallyStacks--;
    }
    var rawDmg = Math.max(1, Math.floor(atk * mult) - this._targetDef(enemy));
    // INT (imagination) 技能伤害倍率
    if (window.LevelSys && hero.stats) {
      rawDmg = Math.floor(rawDmg * window.LevelSys.getSkillMultiplier(hero));
    }
    // 天赋技能伤害加成
    rawDmg = Math.floor(rawDmg * (1 + this.getTalentSkillDmgBonus(hero)));
    // 同伴被动：技能伤害加成（莉娜·奥术共鸣）
    if (hero._partySkillDmgPct > 0) rawDmg = Math.floor(rawDmg * (1 + hero._partySkillDmgPct));
    // 天赋低血量增伤
    var lowHp = this.getTalentLowHpDmgBonus(hero);
    if (lowHp.bonus > 0 && lowHp.threshold > 0 && hero.hp <= hero.maxHp * lowHp.threshold) {
      rawDmg = Math.floor(rawDmg * (1 + lowHp.bonus));
    }
    // 天赋全伤害加成
    rawDmg = Math.floor(rawDmg * (1 + this.getTalentAllDmgBonus(hero)));
    var dmg = rawDmg + Math.floor(Math.random() * 5);

    enemy.hp = Math.max(0, enemy.hp - dmg);
    result.messages.push({
      text: '⚡ 对' + enemy.name + '造成' + dmg + '点伤害！',
      cls: 'dmg', floatText: '-' + dmg + (mult >= 2.5 ? '!!' : mult >= 2 ? '!' : ''), floatCls: mult >= 2.5 ? 'float-crit' : 'float-dmg'
    });
    result.enemyDead = enemy.hp <= 0;
    return result;
  }

  _execDamageWithDebuff(effect, hero, enemy, result) {
    var baseResult = this._execDamage(effect, hero, enemy, result);
    var debuffType = effect.debuff;
    var duration = parseInt(effect.debuffDuration || '3');
    if (window.StatusFX && debuffType === 'bleed') {
      window.StatusFX.applyBleed(enemy, duration);
      baseResult.messages.push({
        text: '🩸 敌人开始流血！（' + duration + '回合）', cls: 'dmg'
      });
    }
    return baseResult;
  }

  _execBuffWithHeal(effect, hero, result) {
    var buffMult = parseFloat(effect.buffMultiplier || '0.50');
    var buffDuration = parseInt(effect.buffDuration || '3');
    var healPct = parseFloat(effect.healPercent || '0.15');

    // 修复：buffMult 原解析后从未使用，导致 II 级强化（0.75 vs 0.50）无效
    window.StatusFX.applyAtkBuff(hero, buffDuration, buffMult);
    var heal = Math.floor(hero.maxHp * healPct);
    hero.hp = Math.min(hero.maxHp, hero.hp + heal);

    result.messages.push({
      text: '📢 攻击力大幅提升，恢复' + heal + '点生命！',
      cls: 'heal', floatText: '攻击力↑', floatCls: 'float-heal'
    });
    return result;
  }

  // ── 新技能执行 ─────────────────────────────────

  _execArmorBreakWithPosition(effect, hero, enemy, result, targetTag) {
    var mult = parseFloat(effect.damageMultiplier || '1.0');
    var defReduce = parseFloat(effect.defReducePercent || '0.30');
    var duration = parseInt(effect.defReduceDuration || '3');

    var atk = this._getHeroAtk(hero);
    if (hero.rallyStacks > 0) { mult *= 1.5; hero.rallyStacks--; }
    var dmg = Math.max(1, Math.floor(atk * mult) - this._targetDef(enemy));
    // 天赋加成
    dmg = Math.floor(dmg * (1 + this.getTalentSkillDmgBonus(hero)));
    var lowHp2 = this.getTalentLowHpDmgBonus(hero);
    if (lowHp2.bonus > 0 && lowHp2.threshold > 0 && hero.hp <= hero.maxHp * lowHp2.threshold) {
      dmg = Math.floor(dmg * (1 + lowHp2.bonus));
    }
    dmg = Math.floor(dmg * (1 + this.getTalentAllDmgBonus(hero)));

    // 站位伤害修正
    if (window.BattleSys && window.BattleSys.calcDamageModifier) {
      dmg = Math.floor(dmg * window.BattleSys.calcDamageModifier(enemy, targetTag || 'melee'));
    }

    // Apply defense debuff
    if (window.StatusFX) {
      window.StatusFX.applyDefDebuff(enemy, defReduce, duration);
    }

    dmg = this._commitSkillDamage(enemy, hero, dmg, result);
    result.messages.push({
      text: '🛡💥 破甲一击！' + dmg + '点伤害，敌人防御降低30%！（' + duration + '回合）',
      cls: 'dmg', floatText: '破甲! -' + dmg, floatCls: 'float-crit'
    });
    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return result;
  }

  _execDragonAwakening(effect, hero, result) {
    var atkBuff = parseFloat(effect.atkBuff || '0.40');
    var defBuff = parseFloat(effect.defBuff || '0.20');
    var cdAccel = parseInt(effect.cdAccel || '2');
    var duration = parseInt(effect.duration || '3');

    // Apply awakening state
    hero._awakeningTurns = duration;
    hero._awakeningAtkBuff = atkBuff;
    hero._awakeningDefBuff = defBuff;
    hero._awakeningCdAccel = cdAccel;

    result.messages.push({
      text: '🐉🔥 龙血觉醒！ATK+40% DEF+20% CD加速×2！持续' + duration + '回合！！',
      cls: 'level', floatText: '龙血觉醒!!', floatCls: 'float-crit'
    });
    return result;
  }

  _execVitalStrikeWithPosition(effect, hero, enemy, result, targetTag) {
    var baseMult = parseFloat(effect.damageMultiplier || '2.0');
    var executeMult = parseFloat(effect.executeMultiplier || '4.5');
    var threshold = parseFloat(effect.executeThreshold || '0.30');
    var isExecute = enemy.hp < enemy.maxHp * threshold;
    var mult = isExecute ? executeMult : baseMult;

    var atk = this._getHeroAtk(hero);
    if (hero.rallyStacks > 0) { mult *= 1.5; hero.rallyStacks--; }
    var dmg = Math.max(1, Math.floor(atk * mult) - this._targetDef(enemy));
    // 天赋加成
    dmg = Math.floor(dmg * (1 + this.getTalentSkillDmgBonus(hero)));
    var lowHp3 = this.getTalentLowHpDmgBonus(hero);
    if (lowHp3.bonus > 0 && lowHp3.threshold > 0 && hero.hp <= hero.maxHp * lowHp3.threshold) {
      dmg = Math.floor(dmg * (1 + lowHp3.bonus));
    }
    dmg = Math.floor(dmg * (1 + this.getTalentAllDmgBonus(hero)));

    // 站位伤害修正
    if (window.BattleSys && window.BattleSys.calcDamageModifier) {
      dmg = Math.floor(dmg * window.BattleSys.calcDamageModifier(enemy, targetTag || 'melee'));
    }

    dmg = this._commitSkillDamage(enemy, hero, dmg, result);
    result.messages.push({
      text: isExecute ?
        '🎯💀 要害打击（处决）！！造成' + dmg + '点致命伤害！！' :
        '🎯 要害打击！造成' + dmg + '点伤害',
      cls: isExecute ? 'dmg' : 'dmg',
      floatText: isExecute ? '处决!! -' + dmg : '-' + dmg,
      floatCls: isExecute ? 'float-crit' : 'float-dmg'
    });
    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return result;
  }

  _execRally(effect, hero, result) {
    var stacks = parseInt(effect.rallyStacks || '3');
    hero.rallyStacks = (hero.rallyStacks || 0) + stacks;
    result.messages.push({
      text: '⚔🔥 战前鼓舞！接下来' + hero.rallyStacks + '次攻击造成1.5倍伤害！！',
      cls: 'level', floatText: '伤害×1.5!', floatCls: 'float-crit'
    });
    return result;
  }

  _execLegendStrikeWithPosition(effect, hero, enemy, result, targetTag) {
    var mult = parseFloat(effect.damageMultiplier || '5.0');
    var ignoreDefPct = parseFloat(effect.ignoreDefPercent || '0.50');

    var atk = this._getHeroAtk(hero);
    if (hero.rallyStacks > 0) { mult *= 1.5; hero.rallyStacks--; }
    var effectiveDef = this._targetDef(enemy, ignoreDefPct);
    var dmg = Math.max(1, Math.floor(atk * mult) - effectiveDef);
    // 天赋加成
    dmg = Math.floor(dmg * (1 + this.getTalentSkillDmgBonus(hero)));
    var lowHp4 = this.getTalentLowHpDmgBonus(hero);
    if (lowHp4.bonus > 0 && lowHp4.threshold > 0 && hero.hp <= hero.maxHp * lowHp4.threshold) {
      dmg = Math.floor(dmg * (1 + lowHp4.bonus));
    }
    dmg = Math.floor(dmg * (1 + this.getTalentAllDmgBonus(hero)));

    // 传说一击：穿刺标签，无位置惩罚，全额伤害
    // (无站位减伤，属于 pierce 标签豁免)

    dmg = this._commitSkillDamage(enemy, hero, dmg, result);
    result.messages.push({
      text: '⚔✨🔥 传说一击！！！' + dmg + '点毁灭性伤害！！！',
      cls: 'level', floatText: '传说!! -' + dmg, floatCls: 'float-crit'
    });
    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return result;
  }

  // ── 被动效果（战斗系统调用） ──────────────────

  /** 获取英雄的总闪避加成 */
  getDodgeBonus(hero) {
    var bonus = 0;
    if (this.hasPassive(hero, 'passive_battle_instinct')) {
      bonus += this.getPassiveValue(hero, 'passive_battle_instinct');
    }
    return bonus;
  }

  /** 获取Combo暴击倍率加成 */
  getComboCritMultiplier(hero, comboCount) {
    if (this.hasPassive(hero, 'passive_fatal_chain') && comboCount >= 5) {
      return this.getPassiveValue(hero, 'passive_fatal_chain'); // 3.0
    }
    return 2.0; // default
  }

  /** 防御指令额外DEF加成 */
  getDefendExtraDef(hero) {
    var base = 4;
    if (this.hasPassive(hero, 'passive_shield_block')) {
      base += this.getPassiveValue(hero, 'passive_shield_block');
    }
    return base;
  }

  /** 击杀回血（返回回血量） */
  getHealOnKill(hero) {
    if (!this.hasPassive(hero, 'passive_bloodlust')) return 0;
    return Math.floor(hero.maxHp * this.getPassiveValue(hero, 'passive_bloodlust'));
  }

  /** 开场护盾值 */
  getCombatShield(hero) {
    if (!this.hasPassive(hero, 'passive_dragon_heritage')) return 0;
    return Math.floor(hero.maxHp * this.getPassiveValue(hero, 'passive_dragon_heritage'));
  }

  /** 免死保护：检查并消耗免死次数 */
  checkDeathSave(hero) {
    if (!this.hasPassive(hero, 'passive_indomitable_will')) return false;
    if (hero._deathSaveUsed) return false;
    hero._deathSaveUsed = true;
    hero.hp = 1;
    return true;
  }

  /** 重置每场战斗的状态 */
  resetBattleState(hero) {
    hero._deathSaveUsed = false;
    hero.rallyStacks = 0;
    hero._combatShield = 0;
    hero._awakeningTurns = 0;
    hero._awakeningAtkBuff = 0;
    hero._awakeningDefBuff = 0;
    hero._awakeningCdAccel = 0;
    // 修复：oncePerBattle 技能的"本场已用"标记此前从不清理 → legend_strike 实际每会话只能用一次
    if (hero.skills) {
      for (var i = 0; i < hero.skills.length; i++) {
        delete hero['_used_' + hero.skills[i]];
      }
    }
  }

  // ── 觉醒回合管理（每回合开始时调用） ──────────

  processAwakeningTick(hero) {
    if (!hero._awakeningTurns || hero._awakeningTurns <= 0) return false;
    hero._awakeningTurns--;
    // Accelerate cooldowns
    if (hero._awakeningCdAccel > 0) {
      for (var key in this.cooldowns) {
        if (this.cooldowns[key] > 0) {
          this.cooldowns[key] = Math.max(0, this.cooldowns[key] - hero._awakeningCdAccel);
        }
      }
    }
    if (hero._awakeningTurns <= 0) {
      hero._awakeningAtkBuff = 0;
      hero._awakeningDefBuff = 0;
      hero._awakeningCdAccel = 0;
      return false; // awakening ended
    }
    return true; // still active
  }

  isAwakened(hero) {
    return hero._awakeningTurns > 0;
  }

  // ── CD管理 ─────────────────────────────────────

  tickCooldowns() {
    for (var key in this.cooldowns) {
      if (this.cooldowns[key] > 0) this.cooldowns[key]--;
    }
  }

  getCooldown(skillKey) {
    return this.cooldowns[skillKey] || 0;
  }

  resetAllCooldowns() {
    this.cooldowns = {};
  }

  getSkillState(skillKey, hero) {
    var def = this.getEffectiveSkillDef(skillKey, hero);
    if (!def) {
      var baseDef = this.getSkillDef(skillKey);
      if (!baseDef) return { unlocked: false, reason: 'unknown' };
      def = baseDef;
    }
    var unlockLvl = parseInt(def.unlockLevel || '99');
    var learned = hero.skills.includes(skillKey);
    var cd = this.getCooldown(skillKey);
    var cooldownTotal = parseInt(def.cooldown || '0');

    if (hero.level < unlockLvl) return { unlocked: false, reason: 'level', required: unlockLvl };
    if (!learned) return { unlocked: true, learned: false, reason: 'not_learned' };
    if (def.oncePerBattle && hero['_used_' + skillKey]) return { unlocked: true, learned: true, used: true };
    if (cd > 0) return { unlocked: true, learned: true, onCooldown: true, remaining: cd, total: cooldownTotal };
    return { unlocked: true, learned: true, ready: true };
  }

  // ── 攻击计算（考虑觉醒BUFF） ───────────────────

  _targetDef(enemy, ignorePct) {
    if (!enemy) return 0;
    var def = window.StatusFX && window.StatusFX.getEffectiveDef ? window.StatusFX.getEffectiveDef(enemy) : (enemy.def || 0);
    def = Math.max(0, def + (enemy.defBuff || 0));
    if (ignorePct) def = Math.floor(def * (1 - ignorePct));
    return def;
  }

  _getHeroAtk(hero) {
    var atk = hero.baseAtk;
    if (hero.weapon) atk += (hero.weapon.atkBonus || hero.weapon.atk || 0);
    // 天赋 ATK 加成
    atk += this.getTalentAtkBonus(hero);
    // Standard ATK buff (battle cry) —— 倍率由 applyAtkBuff 记录（修复 II 级强化失效）
    if (hero.atkBuff > 0) atk = Math.floor(atk * (1 + parseFloat(hero.atkBuffMult || 0.5)));
    // Dragon awakening buff
    if (this.isAwakened(hero)) atk = Math.floor(atk * (1 + (hero._awakeningAtkBuff || 0)));
    // Blessing
    if (hero.blessingStacks > 0) atk = Math.floor(atk * 1.1);
    return atk;
  }

  getHeroAtk(hero) {
    return this._getHeroAtk(hero);
  }
}

DRL.register('SkillSys', new SkillSystem());
