// status_effects.js — 状态效果处理
// 管理毒、流血、眩晕、Buff、减防等状态效果的施加与结算

class StatusEffects {
  // WIL 状态抗性：概率减少状态持续回合
  getEffectiveStatusDuration(target, baseDuration) {
    // 仅对英雄生效（有stats的）
    if (!target || !target.stats) return baseDuration;
    var resist = window.LevelSys ? window.LevelSys.getStatusResist(target) : 0;
    if (resist <= 0) return baseDuration;
    var duration = baseDuration;
    // 每层抗性独立判定，每次成功减1回合，最低1回合
    while (resist > 0 && duration > 1) {
      if (Math.random() < resist) duration--;
      resist -= 0.2; // 每次判定后抗性等效降低
    }
    return Math.max(1, duration);
  }

  applyStun(target, duration) {
    if (!target) return;
    var effective = this.getEffectiveStatusDuration(target, duration);
    target.stunTurns = (target.stunTurns || 0) + effective;
    if (window.AudioSys) window.AudioSys.playSfx('sfx_status_stun');
  }

  applyPoison(target, duration) {
    if (!target) return;
    var effective = this.getEffectiveStatusDuration(target, duration);
    target.poisonTurns = (target.poisonTurns || 0) + effective;
    if (window.AudioSys) window.AudioSys.playSfx('sfx_status_poison');
  }

  applyBleed(target, duration) {
    if (!target) return;
    var effective = this.getEffectiveStatusDuration(target, duration);
    target.bleedTurns = (target.bleedTurns || 0) + effective;
    if (window.AudioSys) window.AudioSys.playSfx('sfx_status_bleed');
  }

  applyDefBuff(target, duration) {
    if (!target) return;
    target.defBuff = (target.defBuff || 0) + duration;
  }

  applyAtkBuff(target, duration, mult) {
    if (!target) return;
    target.atkBuff = (target.atkBuff || 0) + duration;
    // 修复：记录增益倍率（战斗怒吼 I=0.50 / II=0.75），供伤害计算读取
    if (mult !== undefined && mult !== null) {
      target.atkBuffMult = Math.max(parseFloat(target.atkBuffMult || 0), parseFloat(mult));
    }
  }

  /** 施加减防debuff（破甲一击） */
  applyDefDebuff(target, reducePercent, duration) {
    if (!target) return;
    target.defDebuff = (target.defDebuff || 0);
    target.defDebuffPct = Math.max(target.defDebuffPct || 0, reducePercent); // 取最大减益
    target.defDebuffTurns = Math.max(target.defDebuffTurns || 0, duration);
  }

  /** 计算目标当前有效DEF（考虑减防debuff） */
  getEffectiveDef(target) {
    if (!target) return 0;
    var base = target.def || 0;
    if (target.exhaustionTurns > 0) {
      base = Math.floor(base * 0.5);
    }
    if (target.defDebuffTurns > 0) {
      base = Math.floor(base * (1 - (target.defDebuffPct || 0)));
    }
    return base;
  }

  processPlayerTurn(hero) {
    var cfg = window.Config;
    var dead = false;

    // Tick buffs
    if (hero.atkBuff > 0) {
      hero.atkBuff--;
      if (hero.atkBuff <= 0) hero.atkBuffMult = 0; // 修复：BUFF 结束后清除倍率
    }

    // Process poison
    if (hero.poisonTurns && hero.poisonTurns > 0) {
      var pct = cfg ? cfg.getParamNum('playerPoisonDmgPercent', 0.04) : 0.04;
      var dmg = Math.floor(hero.maxHp * pct);
      hero.hp = Math.max(0, hero.hp - dmg);
      hero.poisonTurns--;
      if (window.AudioSys) window.AudioSys.playSfx('sfx_tick_poison');
      if (window.Game && window.Game.addLog) {
        window.Game.addLog('☠ 毒素在你体内蔓延，受到' + dmg + '点伤害！', 'dmg');
      }
      if (hero.hp <= 0) dead = true;
    }

    // Process burn
    if (!dead && hero.burnTurns > 0) {
      var burnDmg = Math.floor(hero.maxHp * 0.05);
      hero.hp = Math.max(0, hero.hp - burnDmg);
      hero.burnTurns--;
      if (window.AudioSys) window.AudioSys.playSfx('sfx_tick_burn');
      if (window.Game && window.Game.addLog) {
        window.Game.addLog('🔥 灼烧造成' + burnDmg + '点伤害！', 'dmg');
      }
      if (hero.hp <= 0) dead = true;
    }

    // Tick shadow erosion
    if (hero.shadowErosionTurns > 0) {
      hero.shadowErosionTurns--;
      if (hero.shadowErosionTurns <= 0) hero.shadowErosionStacks = 0;
    }

    // Tick fear
    if (hero.fearTurns > 0) hero.fearTurns--;

    return dead;
  }

  // 恐惧检定：返回true表示跳过回合
  checkFearSkip(target) {
    if (!target || !target.fearTurns || target.fearTurns <= 0) return false;
    return Math.random() < this.getFearSkipChance(target);
  }

  processEnemyTurn(enemy) {
    if (!enemy) return { dead: false, messages: [] };
    var cfg = window.Config;
    var msgs = [];
    var dead = false;

    // Exhaustion check first
    if (enemy.exhaustionTurns > 0) {
      enemy.exhaustionTurns--;
      msgs.push({ text: '💤 ' + enemy.name + '处于力竭状态，无法行动！', cls: '' });
      return { dead: false, messages: msgs, stunned: true };
    }

    // Stun check
    if (enemy.stunTurns > 0) {
      enemy.stunTurns--;
      msgs.push({ text: enemy.name + '处于眩晕状态，无法行动！', cls: '' });
      return { dead: false, messages: msgs, stunned: true };
    }

    // Bleed
    if (enemy.bleedTurns > 0) {
      var pct = cfg ? cfg.getParamNum('enemyBleedDmgPercent', 0.05) : 0.05;
      var dmg = Math.floor(enemy.maxHp * pct);
      enemy.hp = Math.max(0, enemy.hp - dmg);
      enemy.bleedTurns--;
      if (window.AudioSys) window.AudioSys.playSfx('sfx_tick_bleed');
      msgs.push({ text: '🩸 ' + enemy.name + '流血不止，受到' + dmg + '点伤害！', cls: 'dmg' });
      if (enemy.hp <= 0) dead = true;
    }

    // Poison
    if (!dead && enemy.poisonTurns > 0) {
      var pct2 = cfg ? cfg.getParamNum('enemyPoisonDmgPercent', 0.04) : 0.04;
      var dmg2 = Math.floor(enemy.maxHp * pct2);
      enemy.hp = Math.max(0, enemy.hp - dmg2);
      enemy.poisonTurns--;
      msgs.push({ text: '☠ ' + enemy.name + '中毒发作，受到' + dmg2 + '点伤害！', cls: 'dmg' });
      if (enemy.hp <= 0) dead = true;
    }

    // Tick shadow erosion
    if (enemy.shadowErosionTurns > 0) {
      enemy.shadowErosionTurns--;
      if (enemy.shadowErosionTurns <= 0) enemy.shadowErosionStacks = 0;
    }

    // Def buff tick
    if (enemy.defBuff > 0) enemy.defBuff--;

    // Def debuff tick
    if (enemy.defDebuffTurns > 0) {
      enemy.defDebuffTurns--;
      if (enemy.defDebuffTurns <= 0) {
        enemy.defDebuffPct = 0;
      }
    }

    return { dead, messages: msgs, stunned: false };
  }

  // ── 暗影侵蚀：受到伤害+N%，可叠加 ──────
  applyShadowErosion(target, stacks, duration) {
    if (!target) return;
    target.shadowErosionStacks = Math.min(3, (target.shadowErosionStacks || 0) + (stacks || 1));
    target.shadowErosionTurns = Math.max(target.shadowErosionTurns || 0, this.getEffectiveStatusDuration(target, duration || 3));
  }

  getShadowErosionBonus(target) {
    if (!target || !target.shadowErosionTurns || target.shadowErosionTurns <= 0) return 0;
    return (target.shadowErosionStacks || 0) * 0.10;
  }

  // ── 灼烧：每回合损失5%最大HP ──────
  applyBurn(target, duration) {
    if (!target) return;
    target.burnTurns = Math.max(target.burnTurns || 0, this.getEffectiveStatusDuration(target, duration || 3));
  }

  // ── 恐惧：概率跳过回合 ──────
  applyFear(target, duration) {
    if (!target) return;
    target.fearTurns = Math.max(target.fearTurns || 0, this.getEffectiveStatusDuration(target, duration || 1));
  }

  getFearSkipChance(target) {
    if (!target || !target.fearTurns || target.fearTurns <= 0) return 0;
    var wil = target.stats ? target.stats.WIL : 0;
    return Math.max(0, 1 - wil * 0.008);
  }

  // ── 力竭：无法行动 + 承伤+50% + DEF-50% ──────
  applyExhaustion(target, duration) {
    if (!target) return;
    target.exhaustionTurns = (target.exhaustionTurns || 0) + (duration || 1);
  }

  getStatusBadges(target) {
    var badges = [];
    if (target.stunTurns > 0) badges.push({ type: 'stun', key: '眩晕' });
    if (target.bleedTurns > 0) badges.push({ type: 'bleed', key: '流血' });
    if (target.poisonTurns > 0) badges.push({ type: 'poison', key: '中毒' });
    if (target.burnTurns > 0) badges.push({ type: 'burn', key: '灼烧' });
    if (target.shadowErosionTurns > 0) badges.push({ type: 'shadow', key: '暗影侵蚀×' + (target.shadowErosionStacks || 1) });
    if (target.fearTurns > 0) badges.push({ type: 'fear', key: '恐惧' });
    if (target.exhaustionTurns > 0) badges.push({ type: 'exhaust', key: '力竭' });
    if (target.atkBuff > 0) badges.push({ type: 'atkUp', key: '攻击↑' });
    if (target.defBuff > 0) badges.push({ type: 'defUp', key: '防御↑' });
    if (target.defDebuffTurns > 0) badges.push({ type: 'defDown', key: '防御↓' + Math.floor((target.defDebuffPct || 0) * 100) + '%' });
    return badges;
  }

  clearAll(target) {
    if (!target) return;
    target.stunTurns = 0;
    target.bleedTurns = 0;
    target.poisonTurns = 0;
    target.burnTurns = 0;
    target.shadowErosionStacks = 0;
    target.shadowErosionTurns = 0;
    target.fearTurns = 0;
    target.exhaustionTurns = 0;
    target.atkBuff = 0;
    target.defBuff = 0;
    target.defDebuffTurns = 0;
    target.defDebuffPct = 0;
  }

  clearDebuffsOnly(target) {
    if (!target) return;
    target.stunTurns = 0;
    target.bleedTurns = 0;
    target.poisonTurns = 0;
    target.burnTurns = 0;
    target.shadowErosionStacks = 0;
    target.shadowErosionTurns = 0;
    target.fearTurns = 0;
    target.exhaustionTurns = 0;
    target.defDebuffTurns = 0;
    target.defDebuffPct = 0;
  }
}

DRL.register('StatusFX', new StatusEffects());
