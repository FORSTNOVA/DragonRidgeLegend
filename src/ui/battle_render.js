// battle_render.js — 战斗敌人/同伴卡片渲染辅助（阶段 2.6 从 battle_ui.js 拆出）
Object.assign(BattleUI, {
  _buildCompanionActions() {
    const partySys = window.PartySys;
    if (!partySys) return '';
    const active = partySys.getActivePartyDefs();
    if (active.length === 0) return '';

    let html = '<div class="panel-deep mt-8">';
    html += '<div class="text-sm text-gold mb-4">👥 队伍技能</div>';
    html += '<div class="btn-row flex-wrap">';

    active.forEach(c => {
      if (c.combatAction) {
        const cdKey = 'party_' + c.key;
        const cd = (window.SkillSys && window.SkillSys.cooldowns[cdKey]) || 0;
        const onCd = cd > 0;
        html += '<button ' +
          (onCd ? 'disabled class="opacity-50 text-xs"' : 'onclick="window.UI.useCompanionAction(\'' + c.key + '\')" class="text-11"') + '>' +
          c.combatAction.name +
          (onCd ? ' (冷却:' + cd + ')' : '') +
          '<br><small class="text-xs text-warm-dim">' + c.combatAction.desc + '</small>' +
          '</button>';
      }
    });

    html += '</div></div>';
    return html;
  },

  _renderEnemySceneCard(enemy, frontDead) {
    var isDead = enemy.hp <= 0;
    var hpPct = isDead ? 0 : Math.round(enemy.hp / enemy.maxHp * 100);
    var bossClass = enemy.boss ? ' enemy-boss' : '';
    var deadClass = isDead ? ' enemy-dead' : '';
    var exposedNote = frontDead && enemy.row === 'back' && !isDead ? ' ⚠暴露' : '';
    var idx = window.BattleSys ? window.BattleSys.currentEnemies.indexOf(enemy) : -1;

    // 敌人立绘（优先真实图片——直接用img标签方便调试）
    var spriteHtml = '';
    var eKey = enemy.key || '';
    var hasImg = window.SpriteSys ? window.SpriteSys._hasEnemyImage(eKey) : false;
    if (hasImg) {
      var url = this._enemyImgRoot + eKey + '.png';
      var bSize = enemy.boss ? 64 : 48;
      spriteHtml = '<img src="' + url + '" width="' + bSize + '" height="' + bSize + '" style="border-radius:50%;border:2px solid ' + (enemy.boss ? '#f0c060' : '#5a4a30') + ';box-shadow:0 0 ' + (enemy.boss ? '12px rgba(240,192,96,0.3)' : '6px rgba(0,0,0,0.3)') + ';object-fit:cover;display:block;margin:0 auto 4px;" onerror="this.style.display=\'none\'">';
    } else if (window.SpriteSys) {
      var sprite = window.SpriteSys.getEnemySprite(eKey);
      var sprSize = enemy.boss ? (parseInt(sprite.size) + 12) + 'px' : sprite.size;
      var animClass = sprite.anim || '';
      spriteHtml = '<span class="scene-enemy-icon sprite-enemy ' + animClass + '" style="font-size:' + sprSize + ';' + (sprite.css || '') + '">' + sprite.emoji + '</span>';
    }

    // ── 敌人意图预告（阶段3.1）──
    // 显示敌人下回合要做什么，让「防御/抢攻/打断」成为有效决策
    var intentHtml = '';
    if (!isDead && window.BattleSys && window.BattleSys.getEnemyIntent) {
      var intent = window.BattleSys.getEnemyIntent(enemy);
      if (intent) {
        var iCls = 'intent-' + (intent.type || 'attack');
        var iDmg = intent.dmg > 0 ? ' <span class="intent-dmg">~' + intent.dmg + '</span>' : '';
        intentHtml = '<div class="enemy-intent ' + iCls + '"><span class="intent-icon">' + (intent.icon || '⚔') + '</span>'
          + '<span class="intent-label">' + (intent.label || '行动') + iDmg + '</span></div>';
      }
    }

    return '<div class="enemy-scene-card' + bossClass + deadClass + '" data-enemy-idx="' + idx + '" style="display:inline-block;margin:4px;padding:8px 12px;background:#1a1410;border:1px solid ' + (enemy.boss ? '#5a4a20' : '#3a2820') + ';border-radius:6px;text-align:center;min-width:90px;' + (isDead ? 'opacity:0.4;' : '') + '">'
      + spriteHtml
      + intentHtml
      + '<div style="font-size:13px;font-weight:bold;color:' + (enemy.boss ? '#f0c060' : '#c0a0a0') + ';">' + enemy.name + exposedNote + '</div>'
      + '<div class="hp-bar-outer" style="height:5px;margin:4px 0;background:#1a1418;border-radius:3px;"><div class="hp-bar-inner" style="width:' + hpPct + '%;height:5px;border-radius:3px;' + (enemy.boss ? 'background:#c08040;' : '') + '"></div></div>'
      + '<div style="font-size:10px;color:#6a5a4a;">' + (isDead ? '已击败' : '生命 ' + enemy.hp + '/' + enemy.maxHp) + '</div>'
      + '</div>';
  },

  _renderEnemyPanelCard(enemy, index) {
    var isDead = enemy.hp <= 0;
    var rowLabel = enemy.row === 'front' ? '🛡前排' : '🎯后排';
    var bossClass = enemy.boss ? ' enemy-boss' : '';

    var isTargetable = false;
    if (this._pendingAction && !isDead) {
      if (this._pendingAction.action === 'attack') {
        isTargetable = window.BattleSys.canTarget('melee', enemy);
      } else if (this._pendingAction.action === 'skill') {
        var skillDef = window.SkillSys.getSkillDef(this._pendingAction.key);
        var tag = skillDef ? skillDef.targetTag : 'melee';
        if (tag === 'self' || tag === 'aoe') {
          isTargetable = false;
        } else {
          isTargetable = window.BattleSys.canTarget(tag, enemy);
        }
      } else if (this._pendingAction.action === 'companion') {
        var compDef = window.PartySys ? window.PartySys.getCompanionDef(this._pendingAction.key) : null;
        var cTag = compDef && compDef.combatAction ? compDef.combatAction.targetTag : 'melee';
        isTargetable = window.BattleSys.canTarget(cTag, enemy);
      }
    }

    var targetClass = isTargetable ? ' targetable' : '';
    var onclick = isTargetable ? 'onclick="window.UI.selectTarget(' + index + ')"' : '';

    var statusBadges = window.StatusFX ? window.StatusFX.getStatusBadges(enemy) : [];
    var statusHtml = '';
    if (statusBadges && statusBadges.length > 0) {
      statusHtml = '<div class="status-badge-row">' + statusBadges.map(function(b) {
        return '<span class="status-badge">' + b.key + '</span>';
      }).join('') + '</div>';
    }

    // 面板卡敌人立绘（小缩略图——img标签）
    var panelSpriteHtml = '';
    if (!isDead && window.SpriteSys && window.SpriteSys._hasEnemyImage(enemy.key)) {
      var pUrl = this._enemyImgRoot + enemy.key + '.png';
      panelSpriteHtml = '<img src="' + pUrl + '" width="28" height="28" style="border-radius:50%;border:1.5px solid ' + (enemy.boss ? '#f0c060' : '#5a4a30') + ';object-fit:cover;margin-right:6px;flex-shrink:0;" onerror="this.style.display=\'none\'">';
    }

    return '<div ' + onclick + ' class="enemy-panel-card' + bossClass + targetClass + '"' + (isDead ? ' style="opacity:0.4;"' : '') + '>'
      + '<div class="enemy-panel-header">'
      + panelSpriteHtml
      + '<span class="enemy-panel-name">' + enemy.name + (enemy.boss ? ' 💀' : '') + '</span>'
      + '<span class="enemy-panel-row">' + rowLabel + '</span>'
      + '</div>'
      + window.Components.buildHpBar(enemy.hp, enemy.maxHp)
      + '<div class="enemy-panel-hp-text">生命: ' + Math.max(0, enemy.hp) + '/' + enemy.maxHp + '</div>'
      + statusHtml
      + (isTargetable ? '<div class="target-hint">👆 点击攻击</div>' : '')
      + '</div>';
  },
});
