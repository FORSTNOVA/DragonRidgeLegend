// party_system.js — 队伍/同伴系统
// 管理同伴招募、被动增益、战斗援助

class PartySystem {
  constructor() {
    this.companions = {};   // { key: CompanionDef }
    this.activeParty = [];  // 当前队伍中的同伴key列表
  }

  async init() {
    // 同伴定义（基于小说人设）
    this.companions = {
      elena: {
        key: 'elena',
        name: '艾琳娜',
        title: '辉石学院法师 / E级冒险者',
        role: 'mage',
        hp: 40, maxHp: 40,
        row: 'back', def: 3,
        joinCondition: (game) => game.storyState.met_elena && game.hero.level >= 6,
        joinStory: '艾琳娜将旅袋往肩后一搭，银发在夕阳下变成了暖金色。"组队吧——北矿脉的调查我一个人忙不过来。"',
        passive: { type: 'magic_resonance', desc: '魔力共鸣：每次战斗开始时回复5%生命', healPct: 0.05 },
        combatAction: {
          name: '冰霜箭', desc: '艾琳娜释放冰箭攻击敌人', cooldown: 3, targetTag: 'ranged',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 1.2) + 5;
            enemy.hp = Math.max(0, enemy.hp - dmg);
            return { dmg, msg: '🧊 艾琳娜释放冰霜箭！造成' + dmg + '点伤害！' };
          }
        }
      },
      mordred: {
        key: 'mordred',
        name: '莫德雷德',
        title: '辉石城代理骑士团长 / 守誓剑继承者',
        role: 'knight',
        hp: 70, maxHp: 70,
        row: 'front', def: 8,
        // 修复：前排仇恨选择 _targetLowestConFront 对无 stats.CON 的同伴按 0 处理 →
        // 莫德雷德永远最先被集火。补上体质属性。
        stats: { CON: 16 },
        joinCondition: (game) => game.storyState.defeated_mordred && game.hero.level >= 10,
        joinStory: '莫德雷德将守誓剑横在膝前。"我不是要抢团长的位置——但我欠艾德蒙那家伙一个完整的交代。"他站起来，"在那之前，我跟你走一段。"',
        passive: { type: 'knight_guard', desc: '骑士守护：防御+15%', defBonusPct: 0.15 },
        combatAction: {
          name: '守誓斩', desc: '莫德雷德以守誓剑发动重斩', cooldown: 4, targetTag: 'melee',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 1.5) + 8;
            enemy.hp = Math.max(0, enemy.hp - dmg);
            enemy.stunTurns = (enemy.stunTurns || 0) + 1;
            return { dmg, msg: '⚔ 莫德雷德发动守誓斩！' + dmg + '点伤害，敌人眩晕1回合！' };
          }
        }
      },
      adrian: {
        key: 'adrian',
        name: '艾德里安',
        title: '艾尔德兰王太子',
        role: 'prince',
        hp: 55, maxHp: 55,
        row: 'back', def: 4,
        joinCondition: (game) => game.storyState.met_adrian && game.hero.level >= 15,
        joinStory: '艾德里安将王子佩剑插在身前。"我不是以王太子的身份跟你走的——是以一个想要亲手保护王国的年轻人。"',
        passive: { type: 'royal_inspire', desc: '王室鼓舞：战斗中攻击+10%', atkBonusPct: 0.10 },
        combatAction: {
          name: '辉石圣光', desc: '艾德里安释放辉石圣光治疗并攻击', cooldown: 5, targetTag: 'ranged',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 0.8);
            var heal = Math.floor(hero.maxHp * 0.15);
            enemy.hp = Math.max(0, enemy.hp - dmg);
            hero.hp = Math.min(hero.maxHp, hero.hp + heal);
            return { dmg, heal, msg: '💫 艾德里安释放辉石圣光！' + dmg + '点伤害，恢复' + heal + '点生命！' };
          }
        }
      },
      silverwing: {
        key: 'silverwing',
        name: '银翼',
        title: '远古银龙 / 龙之契约缔约者',
        role: 'dragon',
        hp: 90, maxHp: 90,
        row: 'back', def: 10,
        joinCondition: (game) => game.storyState.dragon_contract && game.hero.level >= 11,
        joinStory: '银翼在云层之上盘旋，银白色的龙翼遮住了半边天空。她在你心口的契印中轻声说——"我在。"',
        passive: { type: 'dragon_resonance', desc: '龙之共鸣：生命上限+25%，致命伤害有30%概率免死', hpBonusPct: 0.25, deathSaveChance: 0.30 },
        combatAction: {
          name: '银龙吐息', desc: '银翼从天空降下龙息', cooldown: 6, targetTag: 'ranged',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 2.5) + 15;
            enemy.hp = Math.max(0, enemy.hp - dmg);
            return { dmg, msg: '🐉 银翼降下银色龙息！造成' + dmg + '点毁灭性伤害！！' };
          }
        }
      },
      alwyn: {
        key: 'alwyn',
        name: '艾尔文',
        title: '辉石城骑士团前锋 / 盾卫',
        role: 'knight',
        hp: 80, maxHp: 80,
        row: 'front', def: 12,
        stats: { CON: 20 },
        joinCondition: (game) => {
          var unlocks = (game.scheduleState && game.scheduleState.examUnlocks) ? game.scheduleState.examUnlocks : {};
          // 修复：npcRelations[npcKey] 是对象，原 `对象 >= 2` 恒 false；应读 affinity 字段
          var elenaRel = game.npcRelations ? game.npcRelations['npc_elena'] : null;
          return unlocks.talent_t1 && elenaRel && (elenaRel.affinity || 0) >= 2 && game.hero.level >= 7;
        },
        joinStory: '艾尔文将塔盾往地上一顿，地面震了一下。"听说你要去龙脊峰？那个方向——得先过我这关。"他咧嘴一笑，"开个玩笑。我跟你去。"',
        passive: { type: 'shield_wall', desc: '盾墙：我方前排防御+10%', defBonusPct: 0.10 },
        combatAction: {
          name: '冲锋', desc: '艾尔文冲锋突刺（贯穿）', cooldown: 4, targetTag: 'pierce',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 1.5) + 5;
            enemy.hp = Math.max(0, enemy.hp - dmg);
            return { dmg, msg: '🛡⚔ 艾尔文发起冲锋！造成' + dmg + '点伤害！（贯穿）' };
          }
        }
      },
      lina: {
        key: 'lina',
        name: '莉娜',
        title: '辉石学院首席法师 / 元素使',
        role: 'mage',
        hp: 45, maxHp: 45,
        row: 'back', def: 3,
        stats: { AGI: 22 },
        joinCondition: (game) => {
          var unlocks = (game.scheduleState && game.scheduleState.examUnlocks) ? game.scheduleState.examUnlocks : {};
          var elenaRel = game.npcRelations ? game.npcRelations['npc_elena'] : null;
          return unlocks.talent_t2 && elenaRel && (elenaRel.affinity || 0) >= 3 && game.hero.level >= 10;
        },
        joinStory: '莉娜合上手中的法术书，封面上还烫着辉石学院的烫金徽章。"梅林院长说你需要一个能打后排的法师？"她推了推鼻梁上不存在的眼镜，"那就是我了。"',
        passive: { type: 'arcane_resonance', desc: '奥术共鸣：技能伤害+10%', skillDmgBonusPct: 0.10 },
        combatAction: {
          name: '火球术', desc: '莉娜释放AoE火球（敌方后排）', cooldown: 5, targetTag: 'aoe',
          execute(hero, enemy) {
            var dmg = Math.floor(hero.baseAtk * 1.8) + 8;
            enemy.hp = Math.max(0, enemy.hp - dmg);
            return { dmg, msg: '🔥 莉娜释放火球术！对' + enemy.name + '造成' + dmg + '点伤害！' };
          }
        }
      }
    };
  }

  getCompanionDef(key) {
    return this.companions[key] || null;
  }

  getAllCompanions() {
    return Object.values(this.companions);
  }

  canRecruit(key, game) {
    const def = this.companions[key];
    if (!def) return false;
    if (this.activeParty.includes(key)) return false;
    return def.joinCondition(game);
  }

  recruit(key, game) {
    if (!this.canRecruit(key, game)) return { ok: false, reason: 'not_available' };
    this.activeParty.push(key);
    const def = this.companions[key];
    // Apply passive
    this._applyPassive(def, game.hero);
    game.addLog('🤝 ' + def.name + '加入了队伍！——' + def.title, 'story');
    // Story flag
    if (key === 'elena') game.storyState.elena_joined = true;
    if (key === 'mordred') game.storyState.mordred_joined = true;
    if (key === 'adrian') game.storyState.adrian_joined = true;
    return { ok: true, companion: def };
  }

  dismiss(key, game) {
    const idx = this.activeParty.indexOf(key);
    if (idx < 0) return { ok: false };
    const def = this.companions[key];
    this.activeParty.splice(idx, 1);
    this._removePassive(def, game.hero);
    game.addLog(def.name + '离开了队伍。', '');
    return { ok: true };
  }

  _applyPassive(def, hero) {
    if (!def || !def.passive) return;
    hero._partyPassives = hero._partyPassives || {};
    hero._partyPassives[def.key] = def.passive;
    this.recalcFromBase(hero);
  }

  // 以 LevelSys 最近一次重算的纯属性为基准，重放所有同伴被动。
  // 修复三处：① 旧快照在升级后回退属性；② 解雇同伴后剩余被动丢失；③ 同类型被动互相覆盖。
  recalcFromBase(hero) {
    if (!hero) return;
    var pure = hero._partyBase || { baseAtk: hero.baseAtk, baseDef: hero.baseDef, maxHp: hero.maxHp };
    hero._baseStats = { baseAtk: pure.baseAtk, baseDef: pure.baseDef, maxHp: pure.maxHp };
    this._recalcStats(hero);
  }

  _recalcStats(hero) {
    if (!hero._baseStats) return;
    var base = hero._baseStats;
    var atkPct = 0, defPct = 0, hpPct = 0, skillDmgPct = 0;
    for (const p of Object.values(hero._partyPassives || {})) {
      if (p.atkBonusPct) atkPct += p.atkBonusPct;
      if (p.defBonusPct) defPct += p.defBonusPct;
      if (p.hpBonusPct) hpPct += p.hpBonusPct;
      if (p.skillDmgBonusPct) skillDmgPct += p.skillDmgBonusPct;
    }
    var atk = Math.floor(base.baseAtk * (1 + atkPct));
    var def = Math.floor(base.baseDef * (1 + defPct));
    var hp = base.maxHp + Math.floor(base.maxHp * hpPct);
    hero.baseAtk = atk;
    hero.baseDef = def;
    var hpDelta = hp - hero.maxHp;
    hero.maxHp = hp;
    if (hpDelta > 0) hero.hp = Math.min(hero.maxHp, hero.hp + hpDelta);
    else hero.hp = Math.min(hero.maxHp, hero.hp);
    hero._partySkillDmgPct = skillDmgPct;
  }

  _removePassive(def, hero) {
    if (!def || !def.passive || !hero._partyPassives) return;
    if (!hero._partyPassives[def.key]) return;
    delete hero._partyPassives[def.key];
    if (Object.keys(hero._partyPassives).length === 0) {
      // 无剩余被动：还原纯基准
      if (hero._baseStats) {
        hero.baseAtk = hero._baseStats.baseAtk;
        hero.baseDef = hero._baseStats.baseDef;
        var hpDelta = hero._baseStats.maxHp - hero.maxHp;
        hero.maxHp = hero._baseStats.maxHp;
        hero.hp = Math.min(hero.maxHp, hero.hp + (hpDelta > 0 ? hpDelta : 0));
      }
      hero._partySkillDmgPct = 0;
      delete hero._baseStats;
    } else {
      this._recalcStats(hero);
    }
  }

  // 战斗中使用同伴技能
  useCompanionAction(companionKey, hero, enemy, applyCooldown) {
    const def = this.companions[companionKey];
    if (!def || !this.activeParty.includes(companionKey)) return null;
    const cdKey = 'party_' + companionKey;
    const cd = (window.SkillSys && window.SkillSys.cooldowns[cdKey]) || 0;
    if (cd > 0) return { ok: false, reason: 'cooldown', remaining: cd };
    if (!def.combatAction) return { ok: false, reason: 'no_action' };

    const result = def.combatAction.execute(hero, enemy);
    if (applyCooldown !== false && window.SkillSys) {
      window.SkillSys.cooldowns[cdKey] = def.combatAction.cooldown;
    }
    return { ok: true, ...result };
  }

  getActivePartyDefs() {
    return this.activeParty.map(k => this.companions[k]).filter(Boolean);
  }

  // 死亡保护
  checkDeathSave(hero) {
    for (const key of this.activeParty) {
      const def = this.companions[key];
      if (def && def.passive && def.passive.deathSaveChance) {
        if (Math.random() < def.passive.deathSaveChance) {
          hero.hp = 1;
          return { saved: true, companion: def.name, msg: '✨ ' + def.name + '的守护之力保护了你免于死亡！' };
        }
      }
    }
    return { saved: false };
  }
}

DRL.register('PartySys', new PartySystem());
