// achievement_system.js — 成就追踪与奖励
// 跨存档永久成就通过Global存储

class AchievementSystem {
  constructor() {
    this.achievements = {};
    this.totalKills = 0;
    this.comboStreak = 0;
  }

  async init() {
    this.achievements = {};
    const table = window.Config ? window.Config.getTable('AchievementConfig') : {};
    for (const [id, entry] of Object.entries(table)) {
      this.achievements[id] = {
        id: id,
        key: entry.key,
        name: window.Config ? window.Config.get(entry.nameKey) : entry.key,
        desc: window.Config ? window.Config.get(entry.descKey) : '',
        conditionType: entry.conditionType,
        conditionParam: entry.conditionParam,
        earned: false
      };
    }
    // Load global achievements
    if (window.SaveMgr) {
      const saved = await window.SaveMgr.loadGlobal('achievements');
      if (saved) {
        for (const [id, data] of Object.entries(saved)) {
          if (this.achievements[id]) this.achievements[id].earned = data.earned || false;
        }
      }
    }
  }

  async earn(key) {
    const ach = this._findByKey(key);
    if (!ach || ach.earned) return;
    ach.earned = true;
    await this._persist();
    this._showToast(ach);

    // VFX成就解锁特效
    if (window.VfxSys) {
      window.VfxSys.screenFlash('rgba(240,200,60,0.15)', 400);
      const gameEl = document.getElementById('game');
      if (gameEl) window.VfxSys.emit(gameEl, 'spark', { count: 10, colors: ['#ffd700', '#f0c060', '#fff8dc'], spreadAngle: Math.PI*2 });
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_levelup');

    if (window.Game && window.Game.addLog) {
      window.Game.addLog('🏆 成就：' + ach.name + ' — ' + ach.desc, 'level');
    }
  }

  checkAll(heroState) {
    if (!heroState) return;
    var h = heroState;
    var self = this;

    // ── 通用条件分发器（从 config 的 conditionType 动态匹配） ──
    var handlers = {
      kill_count: function(p) { return self.totalKills >= parseInt(p); },
      hero_level: function(p) { return h.level >= parseInt(p); },
      gold_amount: function(p) { return h.gold >= parseInt(p); },
      own_item: function(p) {
        // 修复：conditionParam 可能是配置表 id（如 weapon_4），而装备的 key 是 inner key
        // （weapon_hero_blade）。原比较恒 false 导致 big_spender 等成就永不可达。
        if (!h.weapon) return false;
        if (h.weapon.key === p || h.weapon.key === 'weapon_' + p) return true;
        var byId = window.Config ? window.Config.getById('WeaponConfig', p) : null;
        if (byId && h.weapon.key === byId.key) return true;
        var byKey = window.Config ? window.Config.getByKey('WeaponConfig', p) : null;
        if (byKey && h.weapon.key === byKey.key) return true;
        return false;
      },
      survive_at_one_hp: function(p) { return h.hp === 1 && h.maxHp > 1; },
      combo_streak: function(p) { return self.comboStreak >= parseInt(p); },
      skills_learned: function(p) { return h.skills && h.skills.length >= parseInt(p); },
      zone_cleared: function(p) {
        // Handled by checkZoneClear() — skip in generic check
        return false;
      },
      boss_defeated: function(p) {
        var flags = window.Game ? window.Game.storyState : null;
        if (!flags) return false;
        if (p === 'enemy_dragon_boss') return flags.boss_defeated || flags.dragon_defeated || false;
        return flags['defeated_' + p] || false;
      },
      exam_passed: function(p) {
        var sche = window.Game ? window.Game.scheduleState : null;
        if (!sche || !sche.examUnlocks) return false;
        // 修复：key 与 level_system._getExamRewards 产出的解锁项对齐
        // D→woods_zone / B→companion_1+special_training / C→talent_t1 / A→talent_t2 / S→ultimate_skill
        if (p === 'D') return !!sche.examUnlocks.woods_zone || !!sche.examUnlocks.zone_woods;
        if (p === 'C') return !!sche.examUnlocks.talent_t1;
        if (p === 'B') return !!sche.examUnlocks.companion_1 || !!sche.examUnlocks.special_training || !!sche.examUnlocks.zone_cavern || !!sche.examUnlocks.cavern_zone;
        if (p === 'A') return !!sche.examUnlocks.talent_t2;
        if (p === 'S') return !!sche.examUnlocks.ultimate_skill;
        return false;
      },
      attr_threshold: function(p) {
        var parts = p.split('|');
        if (!h.stats) return false;
        return (h.stats[parts[0]] || 0) >= parseInt(parts[1]);
      },
      attr_all_threshold: function(p) {
        if (!h.stats) return false;
        var threshold = parseInt(p);
        for (var sk in h.stats) {
          if ((h.stats[sk] || 0) < threshold) return false;
        }
        return true;
      },
      attr_max_threshold: function(p) {
        if (!h.stats) return false;
        var threshold = parseInt(p);
        for (var sk in h.stats) {
          if ((h.stats[sk] || 0) >= threshold) return true;
        }
        return false;
      },
      npc_affinity: function(p) {
        var parts = p.split('|');
        var rels = window.Game ? window.Game.npcRelations : null;
        if (!rels || !rels[parts[0]]) return false;
        return (rels[parts[0]].affinity || 0) >= parseInt(parts[1]);
      },
      ending_achieved: function(p) {
        var flags = window.Game ? window.Game.storyState : null;
        return flags ? !!flags['ending_' + p] : false;
      },
      story_flag: function(p) {
        var flags = window.Game ? window.Game.storyState : null;
        return flags ? !!flags[p] : false;
      }
    };

    // ── 遍历所有成就，用通用分发器检查 ──
    for (var id in this.achievements) {
      var ach = this.achievements[id];
      if (ach.earned) continue;
      var handler = handlers[ach.conditionType];
      if (handler && handler(ach.conditionParam)) {
        this.earn(ach.key);
      }
    }
  }

  checkZoneClear(zoneKey, enemyName, clearedList) {
    if (!clearedList) return;
    // 关卡设计修复 P0-1：兼容布尔型 forest_cleared / cavern_cleared（新存档）与数组型（旧存档）
    if (Array.isArray(clearedList)) {
      if (!clearedList.includes(enemyName)) clearedList.push(enemyName);
    }
    const pool = window.Config ? window.Config.getEnemiesForZone(zoneKey) : [];
    // 当 config 池为空时（项目当前未启用 ZoneConfig），使用 battle_system 中的硬编码池
    let nonBoss = pool.filter(e => e.boss !== '1');
    if (nonBoss.length === 0 && window.BattleSys) {
      const heroLevel = window.Game && window.Game.hero ? window.Game.hero.level : 1;
      const templates = window.BattleSys._getEnemiesForZone(zoneKey, heroLevel);
      nonBoss = templates.filter(e => !e.boss);
    }
    const clearedCount = Array.isArray(clearedList) ? clearedList.length : 0;
    if (clearedCount >= nonBoss.length) {
      // 关卡设计修复 P0-1：在 storyState 上直接置布尔标志，触发隐藏区域解锁
      if (window.Game && window.Game.storyState) {
        if (zoneKey === 'woods') {
          var firstForestClear = !window.Game.storyState.forest_cleared;
          window.Game.storyState.forest_cleared = true;
          this._check('forest_clear', () => true);
          if (window.Game.addLog) {
            window.Game.addLog('🌲 低语森林的暗影生物已被清剿！东部荒野的隐藏路径浮现……', 'level');
          }
          // 修复：触发"森林清剿"叙事链（achievement|forest_clear → 洞窟提示 → unlock_zone|cavern）。
          // 此前该 triggerType 既无处理分支也无调用点，节点及其后续链全部不可达。
          if (firstForestClear && window.Game.triggerStory) {
            window.Game.triggerStory('achievement|forest_clear');
          }
        }
        if (zoneKey === 'cavern') {
          window.Game.storyState.cavern_cleared = true;
          this._check('cavern_clear', () => true);
        }
      } else {
        if (zoneKey === 'woods') this._check('forest_clear', () => true);
        if (zoneKey === 'cavern') this._check('cavern_clear', () => true);
      }
    }
  }

  _check(key, condition) {
    const ach = this._findByKey(key);
    if (!ach || ach.earned) return;
    if (condition()) this.earn(key);
  }

  _findByKey(key) {
    for (const [id, ach] of Object.entries(this.achievements)) {
      if (ach.key === key) return ach;
    }
    return null;
  }

  isEarned(key) {
    const ach = this._findByKey(key);
    return ach ? ach.earned : false;
  }

  getEarnedList() {
    return Object.values(this.achievements).filter(a => a.earned);
  }

  getTotalCount() {
    return Object.keys(this.achievements).length;
  }

  _showToast(ach) {
    if (typeof document === 'undefined') return;
    const popup = document.createElement('div');
    popup.className = 'achieve-popup';
    popup.innerHTML = '🏆 <strong>成就解锁！</strong><br>' + ach.name + ' — ' + ach.desc;
    document.body.appendChild(popup);
    // 成就解锁音效
    if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_achievement');
    setTimeout(() => popup.remove(), 3500);
  }

  async _persist() {
    const data = {};
    for (const [id, ach] of Object.entries(this.achievements)) {
      data[id] = { earned: ach.earned };
    }
    if (window.SaveMgr) {
      await window.SaveMgr.saveGlobal('achievements', data);
    }
  }
}

DRL.register('AchieveSys', new AchievementSystem());

// ── 阶段 2.2：战斗结算事件订阅（发布方见 battle_ui.js / battle_system.js）──
// 迁移自 battle_ui.handleVictory / flee / handleDeath 的直调（2026-10-15）。
// 放在消费方文件里：发布方不再引用 AchieveSys，新增订阅方不需要改发布方。
if (window.Events) {
  // battle:victory：击杀计数 + 全量成就检查
  // （原 handleVictory 内 "totalKills += enemies.length" 与 "checkAll(hero)" 两处直调）
  window.Events.on('battle:victory', function(d) {
    if (!window.AchieveSys) return;
    window.AchieveSys.totalKills += (d && d.enemyCount) || 0;
    if (window.Game && window.Game.hero) window.AchieveSys.checkAll(window.Game.hero);
  });
  // battle:ended：连击计数清零
  // （原 flee 与 handleDeath 两处重复的 comboStreak=0 直调，收敛为单点订阅）
  window.Events.on('battle:ended', function() {
    if (window.AchieveSys) window.AchieveSys.comboStreak = 0;
  });
}
