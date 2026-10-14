// battle_boss_ai.js — 魔龙奈萨里奥三阶段 Boss AI + 召唤物 + 莫德雷德二阶段
// 2026-10-14 从 battle_system.js 原样拆分（纯搬运，方法体零改动，
// 类体语法→Object.assign 对象字面量由脚本机械转换，仅补方法间逗号）。
// 加载顺序：必须在 battle_system.js 之后（依赖 BattleSystem 类已定义）。
// 通过 window 单例取构造函数挂原型：浏览器 <script> 与 Node require（_fix_verify 桩）均可用
Object.assign(window.BattleSys.constructor.prototype, {
  // 魔龙奈萨里奥三阶段Boss战
  // ═══════════════════════════════════════════════════════════

  _getNetharion() {
    for (var i = 0; i < this.currentEnemies.length; i++) {
      if (this.currentEnemies[i].key === 'netharion' && this.currentEnemies[i].hp > 0) {
        return this.currentEnemies[i];
      }
    }
    return null;
  },

  _initNetharionBoss(hero) {
    this.bossPhase = 1;
    this._netharionTurnCounter = 0;
    this._phaseTransitionQueued = false;
    this._pendingOverflow = 0;
    this._nextPhase = 0;

    var netharion = this._getNetharion();
    if (!netharion) return;

    netharion.row = 'front';
    netharion._netharionBaseAtk = netharion.atk;

    if (Math.random() < 0.5) {
      this._spawnFireLizard();
    }

    if (hero) { hero._rowSwitchesUsed = 0; hero._talentFirstStrikeUsed = false; }

    window.Game.addLog('🐉 暗影魔龙奈萨里奥展开了遮天蔽日的双翼——战斗开始！', 'story');
  },

  _spawnFireLizard() {
    var t = this._getEnemyTemplates().fire_lizard;
    var pos = this.currentEnemies.length;
    var lizard = {
      key: 'fire_lizard_' + Date.now(),
      name: t.name,
      hp: 35, maxHp: 35,
      atk: 36, def: 22,
      xp: t.xp, gold: t.gold,
      special: '0',
      boss: false,
      attackType: 'melee',
      row: 'front',
      position: pos,
      stunTurns: 0, bleedTurns: 0, poisonTurns: 0, defBuff: 0, burnTurns: 0,
      shadowErosionStacks: 0, shadowErosionTurns: 0, fearTurns: 0, exhaustionTurns: 0,
      _summoned: true
    };
    this.currentEnemies.push(lizard);
    return lizard;
  },

  _spawnFireLizards(count) {
    for (var i = 0; i < count; i++) { this._spawnFireLizard(); }
  },

  _removeFireLizards() {
    this.currentEnemies = this.currentEnemies.filter(function(e) {
      return e.key.indexOf('fire_lizard') !== 0;
    });
  },

  _countAliveFireLizards() {
    var count = 0;
    for (var i = 0; i < this.currentEnemies.length; i++) {
      if (this.currentEnemies[i].key.indexOf('fire_lizard') === 0 && this.currentEnemies[i].hp > 0) {
        count++;
      }
    }
    return count;
  },

  // ── 溢出伤害保护 ──────────────────────────

  _checkNetharionPhaseTransition(enemy, rawDmg) {
    if (enemy.key !== 'netharion' || this.bossPhase === 0 || this.bossPhase === 3) {
      enemy.hp = Math.max(0, enemy.hp - rawDmg);
      return { actualDmg: rawDmg, transition: false };
    }

    var currentHp = enemy.hp;
    var newHp = currentHp - rawDmg;

    if (this.bossPhase === 1 && newHp <= Math.floor(enemy.maxHp * 0.5)) {
      var threshold = Math.floor(enemy.maxHp * 0.5);
      var phaseDmg = currentHp - threshold;
      enemy.hp = threshold;
      this._pendingOverflow = Math.max(0, rawDmg - phaseDmg);
      this._phaseTransitionQueued = true;
      this._nextPhase = 2;
      return { actualDmg: phaseDmg, transition: true, newPhase: 2 };
    }

    if (this.bossPhase === 2 && newHp <= Math.floor(enemy.maxHp * 0.26)) {
      var threshold2 = Math.floor(enemy.maxHp * 0.26);
      var phaseDmg2 = currentHp - threshold2;
      enemy.hp = threshold2;
      this._pendingOverflow = Math.max(0, rawDmg - phaseDmg2);
      this._phaseTransitionQueued = true;
      this._nextPhase = 3;
      return { actualDmg: phaseDmg2, transition: true, newPhase: 3 };
    }

    enemy.hp = Math.max(0, newHp);
    return { actualDmg: rawDmg, transition: false };
  },

  _executeNetharionPhaseTransition(hero) {
    this._phaseTransitionQueued = false;
    var newPhase = this._nextPhase;
    this._nextPhase = 0;

    if (newPhase === 2) return this._netharionP1toP2(hero);
    if (newPhase === 3) return this._netharionP2toP3(hero);
    return null;
  },

  _netharionP1toP2(hero) {
    var netharion = this._getNetharion();
    if (!netharion) return null;

    if (window.StatusFX) window.StatusFX.clearDebuffsOnly(netharion);
    netharion.row = 'back';
    this.bossPhase = 2;
    this._netharionTurnCounter = 0;

    this._spawnFireLizards(2);

    var overflow = this._pendingOverflow;
    this._pendingOverflow = 0;
    if (overflow > 0) {
      var p2Threshold = Math.floor(netharion.maxHp * 0.26);
      var p2Hp = netharion.hp;
      if (overflow >= (p2Hp - p2Threshold)) {
        var p2Dmg = p2Hp - p2Threshold;
        netharion.hp = p2Threshold;
        this._pendingOverflow = overflow - p2Dmg;
        this._phaseTransitionQueued = true;
        this._nextPhase = 3;
      } else {
        netharion.hp = Math.max(p2Threshold, p2Hp - overflow);
      }
    }

    return { phase: 2, messages: [
      { text: '🐉💥 奈萨里奥发出震天咆哮，展开双翼腾空而起！', cls: 'story' },
      { text: '🌑 暗影能量从火山口喷涌而出，战场被黑暗笼罩……', cls: 'story' },
      { text: '🔥 地面裂缝中爬出了火蜥蜴！', cls: 'story' },
      { text: '⚠ 龙已升至后排——近战攻击无法命中！', cls: 'dmg' }
    ]};
  },

  _netharionP2toP3(hero) {
    var netharion = this._getNetharion();
    if (!netharion) return null;

    var selfDmg = Math.floor(netharion.maxHp * 0.05);
    netharion.hp = Math.max(0, netharion.hp - selfDmg);

    this._removeFireLizards();
    netharion.row = 'front';
    netharion.atk = Math.floor((netharion._netharionBaseAtk || netharion.atk) * 1.3);

    if (window.StatusFX) window.StatusFX.clearDebuffsOnly(netharion);

    this.bossPhase = 3;
    this._netharionTurnCounter = 0;

    var overflow = this._pendingOverflow;
    this._pendingOverflow = 0;
    if (overflow > 0) {
      netharion.hp = Math.max(0, netharion.hp - overflow);
    }

    return { phase: 3, messages: [
      { text: '🐉💀 "这不可能——！！"奈萨里奥痛苦地嚎叫！', cls: 'story' },
      { text: '🌑 暗影力量开始反噬——黑色裂纹从龙翼蔓延至全身！', cls: 'story' },
      { text: '💥 龙从高空坠落，冲击波将所有火蜥蜴震飞！', cls: 'story' },
      { text: '⚡ "既然如此……让我带你一起去死！！"', cls: 'dmg' },
      { text: '⚠ 奈萨里奥陷入暴走状态！ATK×1.3！但已落回地面！', cls: 'dmg' }
    ]};
  },

  // ── Phase 1 AI ──────────────────────────────

  _netharionPhaseTurn(enemy, hero, allResults) {
    if (this.bossPhase === 1) this._netharionP1Turn(enemy, hero, allResults);
    else if (this.bossPhase === 2) this._netharionP2Turn(enemy, hero, allResults);
    else if (this.bossPhase === 3) this._netharionP3Turn(enemy, hero, allResults);
    this._netharionTurnCounter++;
  },

  _netharionP1Turn(enemy, hero, allResults) {
    var turnInPhase = this._netharionTurnCounter;
    if (turnInPhase % 3 === 0) {
      this._netharionClawRend(enemy, hero, allResults);
    } else {
      this._netharionShadowBreath(enemy, hero, allResults);
    }
  },

  _netharionClawRend(enemy, hero, allResults) {
    var target = this._targetLowestConFront(hero);
    if (!target) return;

    var targetDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var effectiveDef = Math.floor(targetDef * 0.8);
    var rawDmg = Math.max(1, Math.floor(enemy.atk * 2.0) + Math.floor(Math.random() * 4) - effectiveDef);

    if (target.ref === hero && hero._combatShield > 0) {
      var absorbed = Math.min(hero._combatShield, rawDmg);
      hero._combatShield -= absorbed;
      rawDmg -= absorbed;
      if (absorbed > 0) allResults.messages.push({ text: '🛡 护盾吸收了' + absorbed + '点伤害！', cls: 'heal' });
    }

    if (target.ref === hero) {
      hero.hp = Math.max(0, hero.hp - rawDmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - rawDmg);
    }

    var targetName = target.ref === hero ? '你' : (target.ref.name || '同伴');
    allResults.messages.push({ text: '🐉🦴 奈萨里奥发动【龙爪撕裂】！对' + targetName + '造成' + rawDmg + '点伤害！（无视20%护甲）', cls: 'dmg' });
    allResults.totalDmg += rawDmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  _netharionShadowBreath(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var frontTargets = [];
    if ((hero.row || 'front') === 'front' && hero.hp > 0) frontTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].row === 'front' && companions[i].hp > 0) {
        frontTargets.push({ ref: companions[i], name: companions[i].name });
      }
    }

    for (var j = 0; j < frontTargets.length; j++) {
      var t = frontTargets[j];
      var tDef = t.ref === hero ? this.getHeroDef(hero) : (t.ref.def || 0);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.5) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) {
          var a2 = Math.min(hero._combatShield, dmg);
          hero._combatShield -= a2;
          dmg -= a2;
        }
        hero.hp = Math.max(0, hero.hp - dmg);
        if (window.StatusFX) window.StatusFX.applyShadowErosion(hero, 1, 3);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
        if (window.StatusFX) window.StatusFX.applyShadowErosion(t.ref, 1, 3);
      }

      allResults.messages.push({ text: '🌑🔥 暗影吐息灼烧' + t.name + '！造成' + dmg + '点伤害，[暗影侵蚀]层数+1！', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }

    if (frontTargets.length === 0) {
      var d2 = Math.max(1, Math.floor(enemy.atk * 1.5) - this.getHeroDef(hero));
      hero.hp = Math.max(0, hero.hp - d2);
      if (window.StatusFX) window.StatusFX.applyShadowErosion(hero, 1, 3);
      allResults.messages.push({ text: '🌑🔥 暗影吐息命中了你！造成' + d2 + '点伤害，[暗影侵蚀]+1！', cls: 'dmg' });
      allResults.totalDmg += d2;
    }

    if (hero.hp <= 0) allResults.heroDead = true;
  },

  // ── Phase 2 AI ──────────────────────────────

  _netharionP2Turn(enemy, hero, allResults) {
    var targetCount = (this._netharionTurnCounter % 2 === 0) ? 2 : 1;
    var lizardCount = this._countAliveFireLizards();
    if (lizardCount < targetCount) {
      this._spawnFireLizards(targetCount - lizardCount);
      allResults.messages.push({ text: '🔥 奈萨里奥召唤了火蜥蜴！（当前' + targetCount + '只）', cls: '' });
    }

    var turnInPhase = this._netharionTurnCounter;
    if (turnInPhase % 2 === 0) {
      this._netharionFallingFire(enemy, hero, allResults);
    } else {
      this._netharionShadowBarrage(enemy, hero, allResults);
    }
  },

  _netharionFallingFire(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [];
    if (hero.hp > 0) allTargets.push({ ref: hero, row: hero.row || 'front', name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], row: companions[i].row || 'front', name: companions[i].name });
    }
    if (allTargets.length === 0) return;

    var target;
    var roll = Math.random();
    if (roll < 0.4) {
      var fronts = allTargets.filter(function(t) { return t.row === 'front'; });
      target = fronts.length > 0 ? fronts[Math.floor(Math.random() * fronts.length)] : allTargets[Math.floor(Math.random() * allTargets.length)];
    } else {
      var backs = allTargets.filter(function(t) { return t.row === 'back'; });
      target = backs.length > 0 ? backs[Math.floor(Math.random() * backs.length)] : allTargets[Math.floor(Math.random() * allTargets.length)];
    }

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var dmg = Math.max(1, Math.floor(enemy.atk * 2.0) + Math.floor(Math.random() * 5) - tDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var ab = Math.min(hero._combatShield, dmg); hero._combatShield -= ab; dmg -= ab; }
      hero.hp = Math.max(0, hero.hp - dmg);
      if (window.StatusFX) window.StatusFX.applyBurn(hero, 3);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - dmg);
    }

    allResults.messages.push({ text: '☄🔥 陨落之火砸向' + target.name + '！造成' + dmg + '点伤害，[灼烧]3回合！', cls: 'dmg' });
    allResults.totalDmg += dmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  _netharionShadowBarrage(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var backTargets = [];
    if ((hero.row || 'front') === 'back' && hero.hp > 0) backTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].row === 'back' && companions[i].hp > 0) {
        backTargets.push({ ref: companions[i], name: companions[i].name });
      }
    }

    if (backTargets.length === 0) {
      backTargets.push({ ref: hero, name: '你' });
    }

    for (var j = 0; j < backTargets.length; j++) {
      var t = backTargets[j];
      var tDef = t.ref === hero ? Math.floor(this.getHeroDef(hero) * 0.7) : Math.floor((t.ref.def || 0) * 0.7);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.2) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) { var a3 = Math.min(hero._combatShield, dmg); hero._combatShield -= a3; dmg -= a3; }
        hero.hp = Math.max(0, hero.hp - dmg);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
      }

      allResults.messages.push({ text: '🌑💥 暗影弹幕轰炸' + t.name + '！造成' + dmg + '点伤害！（无视30%护甲）', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  // ── Phase 3 AI ──────────────────────────────

  _netharionP3Turn(enemy, hero, allResults) {
    var turnInPhase = this._netharionTurnCounter;
    var cycle = turnInPhase % 3;

    if (cycle === 0) {
      this._netharionFinalRoar(enemy, hero, allResults);
    } else if (cycle === 1) {
      allResults.messages.push({ text: '💤 奈萨里奥力竭了！暗影能量从裂纹中泄出——"就是现在！！！"', cls: 'heal' });
      if (window.StatusFX) window.StatusFX.applyExhaustion(enemy, 1);
    } else {
      this._netharionShadowFrenzy(enemy, hero, allResults);
    }
  },

  _netharionFinalRoar(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [{ ref: hero, hp: hero.hp, name: '你' }];
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], hp: companions[i].hp, name: companions[i].name });
    }
    allTargets.sort(function(a, b) { return b.hp - a.hp; });
    var target = allTargets[0];
    if (!target) return;

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var effectiveDef = Math.floor(tDef * 0.5);
    var rawDmg = Math.max(1, Math.floor(enemy.atk * 4.0) + Math.floor(Math.random() * 8) - effectiveDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var ab = Math.min(hero._combatShield, rawDmg); hero._combatShield -= ab; rawDmg -= ab; }
      hero.hp = Math.max(0, hero.hp - rawDmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - rawDmg);
    }

    allResults.messages.push({ text: '🐉💀⚡ 奈萨里奥深吸一口气——"终·焉·咆·哮——！！！"对' + target.name + '造成' + rawDmg + '点毁灭性伤害！！（无视50%护甲）', cls: 'dmg' });
    allResults.totalDmg += rawDmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  _netharionShadowFrenzy(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [];
    if (hero.hp > 0) allTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], name: companions[i].name });
    }

    for (var j = 0; j < allTargets.length; j++) {
      var t = allTargets[j];
      var tDef = t.ref === hero ? this.getHeroDef(hero) : (t.ref.def || 0);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.5) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) { var a4 = Math.min(hero._combatShield, dmg); hero._combatShield -= a4; dmg -= a4; }
        hero.hp = Math.max(0, hero.hp - dmg);
        if (window.StatusFX) window.StatusFX.applyFear(hero, 1);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
      }

      allResults.messages.push({ text: '🌑🌀 暗影狂乱席卷' + t.name + '！造成' + dmg + '点伤害，[恐惧]！', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  _fireLizardTurn(enemy, hero, allResults) {
    var target = this._targetLowestConFront(hero);
    if (!target) return;

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var dmg = Math.max(1, enemy.atk + Math.floor(Math.random() * 3) - tDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var a = Math.min(hero._combatShield, dmg); hero._combatShield -= a; dmg -= a; }
      hero.hp = Math.max(0, hero.hp - dmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - dmg);
    }

    var targetName = target.ref === hero ? '你' : (target.ref.name || '同伴');
    allResults.messages.push({ text: '🦎 ' + enemy.name + '向' + targetName + '发动攻击，造成' + dmg + '点伤害', cls: 'dmg' });
    allResults.totalDmg += dmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  },

  // ═══════════════════════════════════════════════════════════
  // 莫德雷德 2阶段 Boss 战

  _checkMordredPhaseTransition(enemy, rawDmg, hero) {
    if (!enemy || enemy.key !== 'shadow_knight') return { transition: false };
    if (enemy._mordredPhase >= 2) return { transition: false };

    var p2Threshold = Math.floor(enemy.maxHp * 0.51);
    var newHp = enemy.hp - rawDmg;

    if (enemy._mordredPhase === 0 && newHp <= p2Threshold) {
      var overflow = Math.max(0, p2Threshold - newHp);
      enemy._mordredPhase = 2;
      enemy._mordredFrenzyTurns = 0;
      enemy.def = Math.max(0, enemy.def - Math.floor(enemy.def * 0.20));
      // 溢出伤害不清零（不像魔龙那样保护阈值）
      var actualDmg = rawDmg;
      return { transition: true, phase: 2, actualDmg: actualDmg, overflow: overflow };
    }
    return { transition: false, actualDmg: rawDmg };
  },

  _mordredP2Turn(enemy, hero, allResults) {
    enemy._mordredFrenzyTurns = (enemy._mordredFrenzyTurns || 0) + 1;
    var turnInFrenzy = enemy._mordredFrenzyTurns;

    // 暗影狂化：每回合ATK+10%（可叠加），DEF-20%
    enemy.atk = Math.floor(enemy.atk * 1.10);
    enemy.def = Math.max(0, enemy.def - Math.floor(enemy._baseDef || enemy.def) * 0.20);

    // 5回合后自毁
    if (turnInFrenzy >= 5) {
      enemy.hp = 0;
      allResults.messages.push({ text: '💀💬 莫德雷德的暗影诅咒吞噬了他自己……"这诅咒……终于要结束了……"', cls: 'dmg' });
      return;
    }

    // 修复：走了莫德雷德个人线时 40% 概率跳过本回合攻击。原判定位于伤害结算之后，
    // "跳过"只是空文案，伤害已经打出。
    if (window.Game && window.Game.storyState.trusted_mordred && Math.random() < 0.40) {
      allResults.messages.push({ text: '💬 莫德雷德犹豫了一瞬……（本回合未攻击）', cls: '' });
      return;
    }

    // Phase 2 攻击模式：奇数回合狂乱斩，偶数回合暗影爆发
    if (turnInFrenzy % 2 === 0) {
      var rawDmg = Math.max(1, Math.floor(enemy.atk * 1.8) - this.getHeroDef(hero));
      // 修复：P2 攻击此前无视龙裔护盾（与普攻路径不一致）
      if (hero._combatShield > 0) {
        var ab = Math.min(hero._combatShield, rawDmg);
        hero._combatShield -= ab;
        rawDmg -= ab;
        if (ab > 0) allResults.messages.push({ text: '🛡 龙裔护盾吸收了' + ab + '点伤害！', cls: 'heal' });
      }
      hero.hp = Math.max(0, hero.hp - rawDmg);
      allResults.totalDmg = (allResults.totalDmg || 0) + rawDmg;
      allResults.messages.push({ text: '💀⚔ 莫德雷德发动【暗影狂乱斩】！' + rawDmg + '点伤害！', cls: 'dmg' });
    } else {
      var rawDmg2 = Math.max(1, Math.floor(enemy.atk * 1.3) - this.getHeroDef(hero));
      if (hero._combatShield > 0) {
        var ab2 = Math.min(hero._combatShield, rawDmg2);
        hero._combatShield -= ab2;
        rawDmg2 -= ab2;
        if (ab2 > 0) allResults.messages.push({ text: '🛡 龙裔护盾吸收了' + ab2 + '点伤害！', cls: 'heal' });
      }
      hero.hp = Math.max(0, hero.hp - rawDmg2);
      allResults.totalDmg = (allResults.totalDmg || 0) + rawDmg2;
      allResults.messages.push({ text: '💀🌑 莫德雷德释放【暗影爆发】！' + rawDmg2 + '点伤害！', cls: 'dmg' });
      // 自损：自身HP-3%
      var selfDmg = Math.floor(enemy.maxHp * 0.03);
      enemy.hp = Math.max(0, enemy.hp - selfDmg);
      allResults.messages.push({ text: '💬 "每一击都在消耗我自己……但不重要了。"（自损' + selfDmg + '点）', cls: '' });
    }

    // 叙事台词随回合变化
    var frenzyLines = [
      '💬 "你还不明白吗——这诅咒一旦启动，不是你死就是我亡！！"',
      '💬 "我没有选择——从来都没有！！"',
      '💬 "如果你失败了——至少证明我当初没看错你。"',
      '💬 "这把剑……太重了……我举不起来了……"'
    ];
    if (turnInFrenzy <= frenzyLines.length) {
      allResults.messages.push({ text: frenzyLines[turnInFrenzy - 1], cls: '' });
    }
  }

  // ═══════════════════════════════════════════════════════════
});
