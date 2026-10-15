// battle_ui.js — 战斗界面渲染 + 玩家行动处理（扩展版：队伍技能）

const BattleUI = {
  _pendingAction: null,
  // 敌人立绘根路径——修复：不再硬编码开发者本机绝对路径（其它机器必 404）。
  // 初始为空（相对路径首帧可能 404，靠 onerror 隐藏），异步解析到运行时根目录后自动重渲染。
  _enemyImgRoot: '',
  _imgRootReady: false,
  _imgRootPromise: null,

  /** 尝试从 Electron API 获取运行时路径（覆盖硬编码） */
  _initImgRoot() {
    if (this._imgRootReady) return;
    if (!this._imgRootPromise) {
      var self = this;
      this._imgRootPromise = new Promise(function(resolve) {
        if (window.gameAPI && window.gameAPI.getRootDir) {
          window.gameAPI.getRootDir().then(function(root) {
            self._enemyImgRoot = 'file:///' + String(root).replace(/\\/g, '/') + '/DragonRidgeLegend_Data/StreamingAssets/assets/images/enemies/';
            self._imgRootReady = true;
            resolve(true);
          }).catch(function() { resolve(false); });
        } else {
          // 纯浏览器环境：相对于页面（src/ 目录）的 assets 不可用，保持空
          resolve(false);
        }
      });
    }
    // 路径解析完成后刷新一次，让立绘首帧加载失败的情况自动恢复
    self = this;
    this._imgRootPromise.then(function(ok) {
      if (ok && window.BattleSys && window.BattleSys.inBattle) self.render();
    });
  },

  render() {
    const bs = window.BattleSys;
    const enemies = bs.currentEnemies;
    if (!enemies || enemies.length === 0 || !bs.inBattle) return;

    // 后台异步更新为运行时绝对路径
    this._initImgRoot();

    const hero = window.Game.hero;
    var hasBoss = enemies.some(function(e) { return e.boss; });

    // 音频参数
    if (window.AudioSys && hero) {
      window.AudioSys.setParam('playerHealth', Math.max(0, hero.hp / hero.maxHp));
      if (hasBoss) {
        var bossEnemy = enemies.find(function(e) { return e.boss; });
        if (bossEnemy) window.AudioSys.setParam('bossPhase', 1 - (bossEnemy.hp / bossEnemy.maxHp));
      }
    }

    // 场景氛围
    if (hasBoss) {
      window.Renderer.setScene('boss');
      if (window.VfxSys && !bs._bossVfxTriggered) {
        window.VfxSys.bossAppear();
        bs._bossVfxTriggered = true;
        // BOSS 出场镜头沉重推进
        var bossCam = document.getElementById('scene-area');
        if (bossCam) {
          bossCam.classList.remove('cam-boss');
          void bossCam.offsetWidth;
          bossCam.classList.add('cam-boss');
        }
      }
    } else {
      window.Renderer.setScene('battle');
      bs._bossVfxTriggered = false;
    }

    // 场景区：分前后排渲染敌人
    var sceneHTML = '<div class="scene-formation">';
    var frontEnemies = bs.getFrontEnemies();
    var backEnemies = bs.getBackEnemies();
    var frontDead = bs.isFrontLineDead();

    if (backEnemies.length > 0) {
      sceneHTML += '<div class="formation-row formation-back">';
      for (var bi = 0; bi < backEnemies.length; bi++) {
        sceneHTML += this._renderEnemySceneCard(backEnemies[bi], frontDead);
      }
      sceneHTML += '</div>';
    }
    if (frontEnemies.length > 0) {
      sceneHTML += '<div class="formation-row formation-front">';
      for (var fi = 0; fi < frontEnemies.length; fi++) {
        sceneHTML += this._renderEnemySceneCard(frontEnemies[fi], false);
      }
      sceneHTML += '</div>';
    }
    if (frontEnemies.length === 0 && backEnemies.length === 0) {
      // Show dead enemies as faded
      for (var di = 0; di < enemies.length; di++) {
        if (enemies[di].hp <= 0) {
          sceneHTML += this._renderEnemySceneCard(enemies[di], false);
        }
      }
    }
    sceneHTML += '</div>';
    window.Renderer.updateSceneContent(sceneHTML);

    // 状态HTML
    var statusHtml = '';
    for (var ei = 0; ei < enemies.length; ei++) {
      if (enemies[ei].hp <= 0) continue;
      var eBadges = window.StatusFX.getStatusBadges(enemies[ei]);
      statusHtml += window.Components.buildStatusBadges(eBadges);
    }
    var hBadges = window.StatusFX.getStatusBadges(hero);
    statusHtml += window.Components.buildStatusBadges(hBadges);

    if (bs.comboCount >= 3) {
      statusHtml += '<div class="vfx-combo-indicator">🔥 ' + bs.comboCount + '连击！暴击率+' + (bs.comboCount * 3) + '%</div>';
    }

    if (hero.rallyStacks > 0) {
      statusHtml += '<div class="vfx-rally-indicator" style="background:#1a1218;color:#f0a040;padding:4px 8px;border-radius:4px;margin:4px 0;font-size:12px;border:1px solid #604020;">⚔ 战前集结 ×' + hero.rallyStacks + '（下次攻击伤害×1.5）</div>';
    }

    if (hero._combatShield > 0) {
      statusHtml += '<div class="vfx-shield-indicator" style="background:#0f1a1a;color:#60c0f0;padding:4px 8px;border-radius:4px;margin:4px 0;font-size:12px;border:1px solid #204060;">🛡 龙血护盾：' + hero._combatShield + '</div>';
    }

    if (window.SkillSys && window.SkillSys.isAwakened(hero)) {
      statusHtml += '<div class="vfx-awakening-indicator" style="background:#1a1018;color:#c080f0;padding:4px 8px;border-radius:4px;margin:4px 0;font-size:12px;border:1px solid #403060;animation:pulse 1.5s infinite;">🐉 龙血觉醒！剩余' + hero._awakeningTurns + '回合</div>';
    }

    // 站位指示器
    var rowLabel = hero.row === 'front' ? '⚔ 前排' : '🏹 后排';
    var rowClass = hero.row === 'front' ? 'color:#c0a060;' : 'color:#60c0a0;';
    var switchLeft = 2 - (hero._rowSwitchesUsed || 0);
    var canSwitch = switchLeft > 0 && bs.inBattle;

    var formationHtml = '<div class="formation-indicator" style="text-align:center;padding:6px;margin:4px 0;font-size:11px;border:1px solid #3a3028;border-radius:4px;">';
    formationHtml += '<span style="' + rowClass + '">' + rowLabel + '</span>';
    if (canSwitch) {
      formationHtml += ' <button onclick="window.UI.switchRow()" style="font-size:10px;padding:2px 6px;margin-left:6px;background:#252520;color:#c0a060;border:1px solid #5a4a20;border-radius:3px;cursor:pointer;">⇅ 换位(' + switchLeft + ')</button>';
    }
    // Show companions
    if (window.PartySys) {
      var activeComps = window.PartySys.getActivePartyDefs();
      for (var ci = 0; ci < activeComps.length; ci++) {
        var comp = activeComps[ci];
        if (comp.hp > 0) {
          var compRow = comp.row === 'front' ? '⚔' : '🏹';
          formationHtml += ' <span style="font-size:10px;color:#8a7a5a;">' + compRow + comp.name + '(' + comp.hp + '/' + comp.maxHp + ')</span>';
        }
      }
    }
    formationHtml += '</div>';

    // ── 魔龙Boss阶段指示器 ──
    if (bs.bossPhase > 0) {
      var phaseNames = ['', '🐉 第一阶段·龙形态', '🐉 第二阶段·升空形态', '🐉💀 第三阶段·暴走形态'];
      var phaseColor = ['', '#c0a060', '#c080f0', '#f06040'];
      formationHtml += '<div class="boss-phase-indicator" style="text-align:center;padding:6px;margin:4px 0;font-size:12px;font-weight:bold;border:2px solid ' + (phaseColor[bs.bossPhase] || '#c0a060') + ';border-radius:4px;color:' + (phaseColor[bs.bossPhase] || '#c0a060') + ';background:#1a1018;">'
        + (phaseNames[bs.bossPhase] || '')
        + ' — 第' + (bs._netharionTurnCounter + 1) + '回合'
        + '</div>';

      // P3 力竭回合提示
      var netharion = bs._getNetharion();
      if (netharion && netharion.exhaustionTurns > 0) {
        formationHtml += '<div class="vfx-rally-indicator" style="text-align:center;padding:8px;margin:4px 0;font-size:16px;font-weight:bold;color:#ff4040;background:#1a0808;border:2px solid #ff2020;border-radius:4px;animation:pulse 0.5s infinite;">⚡ 就是现在！！！力竭窗口——全力输出！⚡</div>';
      }
    }

    // 敌方编队显示
    var enemyCardsHtml = '';
    if (frontEnemies.length > 0) {
      enemyCardsHtml += '<div class="text-sm text-warm mb-4">🛡 前排</div>';
      for (var fii = 0; fii < frontEnemies.length; fii++) {
        // 修复：目标索引必须是 currentEnemies 全局索引（原行内序号导致点击后排打错敌人）
        enemyCardsHtml += this._renderEnemyPanelCard(frontEnemies[fii], window.BattleSys.currentEnemies.indexOf(frontEnemies[fii]));
      }
    }
    if (backEnemies.length > 0) {
      enemyCardsHtml += '<div class="text-sm text-dim mb-4">🎯 后排' + (frontDead ? ' <span class="text-red">(前排已灭，后排暴露！)</span>' : '') + '</div>';
      for (var bii = 0; bii < backEnemies.length; bii++) {
        enemyCardsHtml += this._renderEnemyPanelCard(backEnemies[bii], window.BattleSys.currentEnemies.indexOf(backEnemies[bii]));
      }
    }

    // 目标选择模式提示
    if (this._pendingAction) {
      enemyCardsHtml += '<div class="text-gold text-sm text-center mt-4">👆 点击敌人选择目标</div>';
      enemyCardsHtml += '<button onclick="window.UI.cancelTargeting()" style="display:block;margin:6px auto;font-size:11px;padding:4px 12px;background:#302020;color:#a08080;border:1px solid #503030;border-radius:3px;cursor:pointer;">取消选择</button>';
    }

    // ── 主动技能按钮（修复：此前除"绝地反击"外所有主动技能无任何 UI 入口，
    //    buildSkillTags 全项目零调用，power_strike/whirlwind/battle_cry 等永远无法释放）──
    var skillButtonsHtml = '';
    var activeSkillKeys = window.SkillSys ? window.SkillSys.getActiveSkills(hero) : [];
    activeSkillKeys.forEach(function(sk) {
      // 绝地反击保留专属的"低血量高亮"按钮，避免重复渲染
      if (sk === 'skill_last_stand' || sk === 'skill_last_stand_ii') return;
      var sDef = window.SkillSys.getSkillDef(sk);
      if (!sDef) return;
      var sState = window.SkillSys.getSkillState(sk, hero);
      var sCd = window.SkillSys.getCooldown(sk) || 0;
      var sName = window.Config ? window.Config.get(sDef.nameKey) : sk;
      var sDisabled = !sState.ready;
      skillButtonsHtml += '<button ' + (sDisabled ? 'disabled class="opacity-50"' : 'onclick="window.UI.useSkill(\'' + sk + '\')"') + ' style="font-size:12px;">' + sName + (sCd > 0 ? ' (冷却:' + sCd + ')' : '') + '</button>';
    });
    if (skillButtonsHtml) {
      skillButtonsHtml = '<div class="panel-deep mt-8"><div class="text-sm text-gold mb-4">⚡ 主动技能</div><div class="btn-row flex-wrap">' + skillButtonsHtml + '</div></div>';
    }

    // ── 绝地反击（修复：升级到 II 后基础 key 已从 hero.skills 移除，原按基础 key 查询恒 false 导致按钮永久消失）──
    var lsKey = hero.skills.indexOf('skill_last_stand_ii') >= 0 ? 'skill_last_stand_ii' : 'skill_last_stand';
    var lastStandState = window.SkillSys.getSkillState(lsKey, hero);
    var lsDef = window.SkillSys.getSkillDef(lsKey);
    var lsName = (lsDef && window.Config) ? window.Config.get(lsDef.nameKey) : '绝地反击';
    var canLastStand = lastStandState.ready && hero.hp < hero.maxHp * 0.4;
    var companionActions = this._buildCompanionActions();

    var panelTitle = '⚔ 战斗';
    if (hasBoss) panelTitle += ' — 💀 BOSS战';
    if (this._pendingAction) panelTitle += ' — 👆 选择目标';

    window.Renderer.setPanel(panelTitle, `
      <div id="battle-area">
        ${formationHtml}
        ${enemyCardsHtml}
        ${statusHtml}
      </div>
      <div class="btn-row">
        <button class="primary" onclick="window.UI.playerAttack()">⚔ 攻击</button>
        <button onclick="window.UI.playerDefend()">🛡 防御</button>
        <button onclick="window.UI.usePotion()">🧪 喝药水 (${hero.potions})</button>
        <button class="danger" onclick="window.UI.flee()">🏃 逃跑</button>
      </div>
      ${skillButtonsHtml}
      ${companionActions}
      ${canLastStand ? '<div class="text-center mt-8"><button class="danger" onclick="window.UI.useSkill(\'' + lsKey + '\')" style="animation:pulse 0.8s infinite;font-size:15px;">💀 ' + lsName + '！</button></div>' : ''}
    `);
  },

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

    return '<div class="enemy-scene-card' + bossClass + deadClass + '" data-enemy-idx="' + idx + '" style="display:inline-block;margin:4px;padding:8px 12px;background:#1a1410;border:1px solid ' + (enemy.boss ? '#5a4a20' : '#3a2820') + ';border-radius:6px;text-align:center;min-width:90px;' + (isDead ? 'opacity:0.4;' : '') + '">'
      + spriteHtml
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

  startTurn() {
    window.SkillSys.tickCooldowns();
    if (window.SkillSys.processAwakeningTick) {
      window.SkillSys.processAwakeningTick(window.Game.hero);
    }
    if (window.StatusFX.processPlayerTurn(window.Game.hero)) {
      this.handleDeath();
      return false;
    }
    return true;
  },

  checkDisabled() {
    var hero = window.Game.hero;
    // 恐惧检定
    if (hero.fearTurns > 0 && window.StatusFX && window.StatusFX.checkFearSkip(hero)) {
      window.Game.addLog('😱 恐惧使你无法行动！', 'dmg');
      this.startTurn();
      this.executeEnemyTurn();
      this.render();
      window.Renderer.renderStats();
      return true;
    }
    if (hero.stunTurns && hero.stunTurns > 0) {
      hero.stunTurns--;
      window.Game.addLog('💫 你被眩晕了，无法行动！', '');
      this.startTurn();
      this.executeEnemyTurn();
      this.render();
      window.Renderer.renderStats();
      return true;
    }
    return false;
  },

  playerAttack() {
    if (!window.BattleSys.inBattle || window.Game.hero.hp <= 0) return;
    if (this.checkDisabled()) return;
    if (this._pendingAction) { this.cancelTargeting(); return; }

    var validTargets = window.BattleSys.getValidTargets('melee');
    if (validTargets.length === 0) return;

    // 快速攻击：只有1个可选目标时直接攻击
    if (validTargets.length === 1) {
      this._executePlayerAttack(window.BattleSys.currentEnemies.indexOf(validTargets[0]));
      return;
    }

    // 进入目标选择模式
    this._pendingAction = { action: 'attack' };
    this.render();
  },

  _executePlayerAttack(targetIndex) {
    if (!this.startTurn()) { this._pendingAction = null; return; }
    this._pendingAction = null;

    var result = window.BattleSys.playerAttack(window.Game.hero, targetIndex);
    if (!result) return;

    if (!result.hit) {
      window.Components.showFloat(document.getElementById('battle-area'), '未命中', 'float-miss');
      if (window.AchieveSys) window.AchieveSys.comboStreak = 0;
      this.executeEnemyTurn();
      this.render();
      window.Renderer.renderStats();
      return;
    }

    result.messages.forEach(function(m) { window.Game.addLog(m.text, m.cls); });

    // ── 魔龙阶段转换 ──
    if (result.phaseTransition) {
      this._handleBossPhaseTransition(result.phaseTransition);
      return;
    }

    var enemyEl = document.getElementById('battle-area') || document.getElementById('scene-area');

    // 镜头运镜：玩家攻击轻推 + 目标受击闪白
    var sceneEl = document.getElementById('scene-area');
    if (sceneEl) {
      sceneEl.classList.remove('cam-attack');
      void sceneEl.offsetWidth;
      sceneEl.classList.add('cam-attack');
    }

    // 玩家前冲动画（头像卡）
    var avatarEl = document.querySelector('#char-card .avatar-frame');
    if (avatarEl) {
      avatarEl.classList.remove('vfx-player-lunge');
      void avatarEl.offsetWidth;
      avatarEl.classList.add('vfx-player-lunge');
    }

    // 目标敌人受击闪白
    var targetCard = document.querySelector('.enemy-scene-card[data-enemy-idx="' + targetIndex + '"]');
    if (targetCard) {
      targetCard.classList.remove('enemy-hit-flash');
      void targetCard.offsetWidth;
      targetCard.classList.add('enemy-hit-flash');
    }

    if (result.crit) {
      // 暴击：镜头放大冲击
      if (sceneEl) {
        sceneEl.classList.remove('cam-crit');
        void sceneEl.offsetWidth;
        sceneEl.classList.add('cam-crit');
      }
      window.Components.showFloat(enemyEl, '-' + result.dmg + ' 暴击！', 'float-crit');
      window.Components.shake(document.getElementById('game'));
      if (window.VfxSys) window.VfxSys.hitCrit(enemyEl);
      if (window.AchieveSys) window.AchieveSys.comboStreak = window.BattleSys.comboCount;
    } else {
      window.Components.showFloat(enemyEl, '-' + result.dmg, 'float-dmg');
      if (window.VfxSys) window.VfxSys.hitSlash(enemyEl);
      if (window.AchieveSys) window.AchieveSys.comboStreak = 0;
    }

    if (result.enemyDead) {
      this.handleVictory();
      return;
    }

    this.executeEnemyTurn();
    this.render();
    window.Renderer.renderStats();
    if (window.AchieveSys) window.AchieveSys.checkAll(window.Game.hero);
    window.Game.saveGame(0);
  },

  playerDefend() {
    if (!window.BattleSys.inBattle || window.Game.hero.hp <= 0) return;
    if (this.checkDisabled()) return;
    if (!this.startTurn()) return;

    const result = window.BattleSys.playerDefend(window.Game.hero);
    result.messages.forEach(m => window.Game.addLog(m.text, m.cls));
    if (result.blocked) {
      const sceneEl = document.getElementById('scene-area');
      window.Components.showFloat(sceneEl, '格挡！', 'float-heal');
      if (window.VfxSys) window.VfxSys.blockEffect(sceneEl);
    }
    if (result.heroDead) {
      this.handleDeath();
      return;
    }
    if (window.AchieveSys) window.AchieveSys.comboStreak = 0;
    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  usePotion() {
    const hero = window.Game.hero;
    if (!window.BattleSys.inBattle || hero.potions <= 0) return;
    if (hero.hp <= 0) return;
    if (this.checkDisabled()) return;
    if (!this.startTurn()) return;

    const result = window.BattleSys.usePotion(hero);
    result.messages.forEach(m => window.Game.addLog(m.text, m.cls));
    const sceneEl = document.getElementById('scene-area');
    window.Components.showFloat(sceneEl, '+' + result.heal + ' HP', 'float-heal');
    if (window.VfxSys) window.VfxSys.healEffect(sceneEl);
    this.executeEnemyTurn();
    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  useSkill(key) {
    if (!window.BattleSys.inBattle) return;
    var hero = window.Game.hero;
    if (hero.hp <= 0) return;
    // 修复：技能此前绕过硬控（眩晕/恐惧）检定
    if (this.checkDisabled()) return;
    if (this._pendingAction) { this.cancelTargeting(); return; }

    var skillDef = window.SkillSys.getSkillDef(key);
    if (!skillDef) return;
    var tag = skillDef.targetTag || 'melee';

    // Self/AoE 技能无需选择目标
    if (tag === 'self' || tag === 'aoe') {
      this._executeSkill(key, -1);
      return;
    }

    // 检查技能可用性（先用currentEnemy做可用性检查）
    var check = window.SkillSys.canUse(key, hero, window.BattleSys.currentEnemy);
    if (!check.ok) return;

    // 检查是否有可选目标
    var validTargets = window.BattleSys.getValidTargets(tag);
    if (validTargets.length === 0) return;

    // 只有1个可选目标时直接执行
    if (validTargets.length === 1) {
      this._executeSkill(key, window.BattleSys.currentEnemies.indexOf(validTargets[0]));
      return;
    }

    // 进入目标选择模式
    this._pendingAction = { action: 'skill', key: key };
    this.render();
  },

  _executeSkill(key, targetIndex) {
    if (!this.startTurn()) { this._pendingAction = null; return; }
    this._pendingAction = null;

    var hero = window.Game.hero;
    var targetEnemy = targetIndex >= 0 ? window.BattleSys.currentEnemies[targetIndex] : window.BattleSys.currentEnemy;
    var result = window.SkillSys.execute(key, hero, targetEnemy, targetIndex);
    if (!result || !result.success) return;

    result.messages.forEach(function(m) {
      window.Game.addLog(m.text, m.cls);
      if (m.floatText) {
        var target = document.getElementById('battle-area') || document.getElementById('scene-area');
        window.Components.showFloat(target, m.floatText, m.floatCls || 'float-crit');
      }
    });

    // ── 魔龙阶段转换 ──
    if (result.phaseTransition) {
      this._handleBossPhaseTransition(result.phaseTransition);
      return;
    }

    if (result.success && window.VfxSys) {
      var skillTarget = document.getElementById('battle-area') || document.getElementById('scene-area');
      window.VfxSys.hitSkill(skillTarget, key);
      // 技能镜头推近
      var camEl = document.getElementById('scene-area');
      if (camEl) {
        camEl.classList.remove('cam-skill');
        void camEl.offsetWidth;
        camEl.classList.add('cam-skill');
      }
    }

    if (result.enemyDead) {
      this.handleVictory();
      return;
    }
    this.executeEnemyTurn();
    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  // 同伴战斗技能
  useCompanionAction(key) {
    if (!window.BattleSys.inBattle) return;
    var hero = window.Game.hero;
    if (hero.hp <= 0) return;
    // 修复：同伴行动此前绕过硬控（眩晕/恐惧）检定
    if (this.checkDisabled()) return;
    if (this._pendingAction) { this.cancelTargeting(); return; }

    var compDef = window.PartySys ? window.PartySys.getCompanionDef(key) : null;
    if (!compDef || !compDef.combatAction) return;

    var tag = compDef.combatAction.targetTag || 'melee';
    if (tag === 'aoe') {
      this._executeCompanionAction(key, -1);
      return;
    }

    var validTargets = window.BattleSys.getValidTargets(tag);
    if (validTargets.length === 0) return;

    if (validTargets.length === 1) {
      this._executeCompanionAction(key, window.BattleSys.currentEnemies.indexOf(validTargets[0]));
      return;
    }

    this._pendingAction = { action: 'companion', key: key };
    this.render();
  },

  _executeCompanionAction(key, targetIndex) {
    this._pendingAction = null;
    // 修复：同伴行动此前不调用 startTurn() → 玩家 DoT/技能冷却/觉醒回合数不结算
    if (!this.startTurn()) return;
    var hero = window.Game.hero;
    var compDef = window.PartySys ? window.PartySys.getCompanionDef(key) : null;
    if (!compDef || !compDef.combatAction) return;

    // 修复：AoE 同伴技能（莉娜·火球术）此前只打 currentEnemy，实际为单体
    if (compDef.combatAction.targetTag === 'aoe') {
      var aoeTargets = window.BattleSys.getAllAlive();
      var aoeTotal = 0;
      for (var ai = 0; ai < aoeTargets.length; ai++) {
        var aoeRes = window.PartySys.useCompanionAction(key, hero, aoeTargets[ai]);
        if (aoeRes && aoeRes.ok) {
          aoeTotal += aoeRes.dmg || 0;
          if (aoeRes.msg) window.Game.addLog(aoeRes.msg, 'story');
        }
      }
      window.Components.showFloat(document.getElementById('battle-area'), '-' + aoeTotal, 'float-crit');
      if (window.BattleSys.getAllAlive().length === 0) {
        this.handleVictory();
        return;
      }
      this.executeEnemyTurn();
      this.render();
      window.Renderer.renderStats();
      window.Game.saveGame(0);
      return;
    }

    var enemy = targetIndex >= 0 ? window.BattleSys.currentEnemies[targetIndex] : window.BattleSys.currentEnemy;
    if (!enemy) return;

    var result = window.PartySys.useCompanionAction(key, hero, enemy);
    if (!result || !result.ok) return;

    window.Game.addLog(result.msg, 'story');
    window.Components.showFloat(document.getElementById('battle-area'), '-' + result.dmg, 'float-crit');

    if (enemy.hp <= 0) {
      // Check if all enemies are dead
      var allDead = window.BattleSys.getAllAlive().length === 0;
      if (allDead) {
        this.handleVictory();
        return;
      }
    }

    this.executeEnemyTurn();
    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  // ── 魔龙Boss阶段转换 ──
  _handleBossPhaseTransition(newPhase) {
    var bs = window.BattleSys;
    var hero = window.Game.hero;

    // 修复：原代码无条件调用奈萨里奥专用处理器——莫德雷德 P2 等其它 BOSS 转阶段时
    // _getNetharion() 为空直接 return，导致该回合跳过敌方回合/不刷新/不判胜。
    if (!bs._getNetharion()) {
      // 通用转阶段（如莫德雷德 P2）：提示 + 特效 + 判定胜负
      var bossName = bs.currentEnemies && bs.currentEnemies.length ? bs.currentEnemies[0].name : '敌人';
      window.Game.addLog('⚡ ' + bossName + '进入了新的阶段！', 'dmg');
      if (window.VfxSys) {
        window.VfxSys.screenFlash('rgba(80,20,100,0.4)', 600);
        window.VfxSys.screenShake(4);
      }
      if (window.AudioSys) window.AudioSys.playSfx('sfx_boss_death');
      if (bs.getAllAlive().length === 0) {
        this.handleVictory();
        return;
      }
      this.render();
      window.Renderer.renderStats();
      window.Game.saveGame(0);
      return;
    }

    var result = bs._executeNetharionPhaseTransition(hero);
    if (!result) return;

    // 播放阶段转换消息
    if (result.messages) {
      result.messages.forEach(function(m) { window.Game.addLog(m.text, m.cls); });
    }

    // VFX：暗影闪屏 + 震屏
    if (window.VfxSys) {
      window.VfxSys.screenFlash('rgba(80,20,100,0.4)', 800);
      window.VfxSys.screenShake(6);
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_boss_death');

    var netharion = bs._getNetharion();
    // 检查龙是否在转换中死亡（溢出伤害清空所有阶段）
    if (netharion && netharion.hp <= 0) {
      window.Game.addLog('🐉✨ 奈萨里奥被彻底击败——暗影在光芒中消散！', 'level');
      this.handleVictory();
      return;
    }

    // 检查是否还有连锁转换
    if (bs._phaseTransitionQueued) {
      // 连锁触发下一阶段
      var nextPhase = bs._nextPhase;
      window.Game.addLog('⚡ 伤害溢出——直接贯穿到阶段' + nextPhase + '！', 'dmg');
      this._handleBossPhaseTransition(nextPhase);
      return;
    }

    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  // 目标选择 / 换位
  selectTarget(index) {
    if (!this._pendingAction) return;
    var action = this._pendingAction;
    if (action.action === 'attack') {
      this._executePlayerAttack(index);
    } else if (action.action === 'skill') {
      this._executeSkill(action.key, index);
    } else if (action.action === 'companion') {
      this._executeCompanionAction(action.key, index);
    }
  },

  cancelTargeting() {
    this._pendingAction = null;
    this.render();
  },

  switchRow() {
    if (!window.BattleSys.inBattle) return;
    var hero = window.Game.hero;
    var result = window.BattleSys.switchRow(hero);
    if (!result.ok) {
      var reasonMap = { no_switches_left: '本场战斗换位次数已用完', front_full: '前排已满，无法切换到前排', not_in_battle: '不在战斗中' };
      window.Game.addLog('⚠ ' + (reasonMap[result.reason] || result.reason), '');
    } else {
      window.Game.addLog('⇅ 切换到了' + (result.newRow === 'front' ? '前排' : '后排'), '');
    }
    this.render();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  flee() {
    if (!window.BattleSys.inBattle) return;
    if (this.checkDisabled()) return;
    if (!this.startTurn()) return;

    const result = window.BattleSys.flee(window.Game.hero);
    result.messages.forEach(m => window.Game.addLog(m.text, m.cls));
    if (result.success) {
      window.BattleSys.comboCount = 0;
      window.BattleSys.endBattle();
      // 阶段2.2：AchieveSys.comboStreak 清零已迁至 battle:ended 订阅（achievement_system.js）
      if (window.Events) window.Events.emit('battle:ended', { victory: false, fled: true, zoneId: window.BattleSys.currentZone });
      // 逃跑成功后恢复区域BGM
      if (window.AudioSys) window.AudioSys.setParam('combatIntensity', 0);
      this._restoreBGM();
      window.Renderer.setStory('你从战斗中抽身而退，大口喘着气。活着才有继续变强的机会。');
      TownUI.show();
      // 修复：逃跑后清空故事队列（原 flushQueue 会把"莫德雷德宣言→脚本战"等节点
      // 立刻播放，玩家刚逃出战斗又被强制拖进一场脚本战）
      if (window.StoryUI) window.StoryUI.clearQueue();
    } else {
      this.executeEnemyTurn();
      this.render();
    }
    window.Renderer.renderStats();
    window.Game.saveGame(0);
  },

  executeEnemyTurn() {
    var result = window.BattleSys.enemyTurn(window.Game.hero);
    if (!result) return;

    // 敌人攻击前倾动画（对存活敌人卡统一触发）
    document.querySelectorAll('.enemy-scene-card:not(.enemy-dead)').forEach(function(card) {
      card.classList.remove('enemy-lunge');
      void card.offsetWidth;
      card.classList.add('enemy-lunge');
    });

    // 处理多敌人消息格式
    if (result.messages) {
      result.messages.forEach(function(m) { window.Game.addLog(m.text, m.cls); });
    }

    // 显示浮动伤害（汇总）
    if (result.totalDmg > 0) {
      window.Components.showFloat(document.getElementById('scene-area'), '-' + result.totalDmg, 'float-dmg');
      // 玩家受击镜头后拉
      var camEl2 = document.getElementById('scene-area');
      if (camEl2) {
        camEl2.classList.remove('cam-hurt');
        void camEl2.offsetWidth;
        camEl2.classList.add('cam-hurt');
      }
      if (window.VfxSys) {
        var hasBoss = window.BattleSys.currentEnemies.some(function(e) { return e.boss; });
        if (hasBoss) {
          window.VfxSys.hitPlayerCrit();
        } else {
          window.VfxSys.hitPlayer();
        }
      }
    }

    if (result.heroDead) {
      // 先检查死亡保护（Indomitable Will + Party）
      if (window.SkillSys && window.SkillSys.checkDeathSave(window.Game.hero)) {
        window.Game.addLog('💪 不屈意志！你拒绝倒下，HP锁定为1！', 'heal');
        window.Components.showFloat(document.getElementById('scene-area'), '不屈!', 'float-heal');
        this.render();
        window.Renderer.renderStats();
        return;
      }
      if (window.PartySys) {
        var save = window.PartySys.checkDeathSave(window.Game.hero);
        if (save.saved) {
          window.Game.addLog(save.msg, 'heal');
          window.Components.showFloat(document.getElementById('scene-area'), '守护！', 'float-heal');
          this.render();
          window.Renderer.renderStats();
          return;
        }
      }
      this.handleDeath();
      return;
    }
    // 修复：enemyTurn 恒返回 type:'multi'，原 'enemy_dead_from_status' 分支永不命中 →
    // 敌人流血/中毒致死最后一名敌人时战斗不结束。改为通用"全灭判胜"。
    if (window.BattleSys.getAllAlive().length === 0) {
      this.handleVictory();
    }
  },

  handleVictory() {
    var bs = window.BattleSys;
    var enemies = bs.currentEnemies;
    var hero = window.Game.hero;

    // 检查是否所有敌人已死 — 若有存活则继续战斗
    var aliveEnemies = bs.getAllAlive();
    if (aliveEnemies.length > 0) {
      this.render();
      window.Renderer.renderStats();
      return;
    }

    // 修复：记录本场击败的敌人 key，供故事 battle 节点判断"该战斗已经发生"——
    // 避免莫德雷德/奈萨里奥在普通遭遇获胜后又被迫打一场重复的脚本战。
    if (window.StoryUI) {
      window.StoryUI._lastDefeatedKeys = enemies.map(function(e) { return e.key; });
    }

    // 敌人死亡消散动画
    document.querySelectorAll('.enemy-scene-card:not(.enemy-dead)').forEach(function(card) {
      card.classList.add('enemy-die');
    });

    var rewards = bs.getVictoryRewards();
    hero.gold += rewards.gold;
    hero.xp += rewards.xp;
    // 阶段2.2：totalKills 计数已迁至 battle:victory 订阅（achievement_system.js），随下方事件一并结算

    // 汇总击败敌人名称
    var enemyNames = enemies.map(function(e) { return e.name; }).join('、');
    window.Game.addLog('💀 击败了' + enemyNames + '！获得 ' + rewards.xp + ' 经验，' + rewards.gold + ' 金币', 'gold');

    // Bloodlust passive: heal on kill
    var bloodHeal = bs.processPostVictoryPassives(hero);
    if (bloodHeal > 0) {
      window.Game.addLog('🩸 嗜血！击杀回复了' + bloodHeal + '点生命！', 'heal');
    }

    // 记录击败的敌人（用于区域清理追踪）
    if (bs.currentZone && window.Game.storyState) {
      if (bs.currentZone === 'woods' || bs.currentZone === 'cavern') {
        if (!window.Game.storyState._zoneClearedEnemies) {
          window.Game.storyState._zoneClearedEnemies = {};
        }
        var list = window.Game.storyState._zoneClearedEnemies[bs.currentZone] || [];
        var legacy = bs.currentZone === 'woods' ? window.Game.storyState.forest_cleared : window.Game.storyState.cavern_cleared;
        if (Array.isArray(legacy) && legacy.length > 0) {
          legacy.forEach(function(n) { if (!list.includes(n)) list.push(n); });
        }
        for (var ei = 0; ei < enemies.length; ei++) {
          window.AchieveSys.checkZoneClear(bs.currentZone, enemies[ei].name, list);
          if (!list.includes(enemies[ei].name)) list.push(enemies[ei].name);
        }
        window.Game.storyState._zoneClearedEnemies[bs.currentZone] = list;
      }
    }

    // 触发所有敌人的击败故事事件
    for (var ej = 0; ej < enemies.length; ej++) {
      window.Game.triggerStory('enemy_defeated|' + enemies[ej].key);
    }

    var drops = bs.rollLootDrop(hero);
    drops.forEach(function(d) { window.Game.addLog('🎁 ' + d.text, 'loot'); });

    // 阶段2.2：checkAll(hero) 直调已迁至 battle:victory 订阅（achievement_system.js）。
    // 发射点放在原 checkAll 位置（战利品结算后、BOSS 分支前），普通胜利与所有 BOSS 胜利路径都经过此处，
    // 保证击杀计数与成就检查的触发时机与原实现一致。
    if (window.Events) window.Events.emit('battle:victory', {
      zoneId: bs.currentZone,
      enemyKeys: enemies.map(function(e) { return e.key; }),
      enemyCount: enemies.length
    });

    // 检查是否有BOSS在场（从所有敌人中检测）
    var bossEnemy = enemies.find(function(e) { return e.boss; });

    // BOSS战斗特殊处理
    if (bossEnemy) {
      if (window.VfxSys) {
        window.VfxSys.bossDefeat(document.getElementById('battle-area') || document.getElementById('scene-area'));
      }
      this._handleBossVictory(bossEnemy, hero);
      return;
    }

    // 普通胜利 — 敌人击败特效
    if (window.VfxSys) {
      window.VfxSys.enemyDefeat(document.getElementById('battle-area') || document.getElementById('scene-area'));
    }
    var levelUps = window.LevelSys.checkLevelUp(hero);
    if (levelUps.length > 0) {
      this._applyLevelUps(levelUps);
    }

    bs.endBattle();
    // StatusFX.clearAll 已收口进 endBattle（2026-10-10），此处不再重复调用
    // 阶段2.2：战斗结束通知（订阅：AchieveSys 连击清零等）
    if (window.Events) window.Events.emit('battle:ended', { victory: true, zoneId: bs.currentZone });
    if (window.GameAudio) {
      window.GameAudio.sfx('sfx_victory');
      window.GameAudio.win();
      this._restoreBGM();
    }

    if (hero.blessingStacks > 0) {
      hero.blessingStacks--;
      if (hero.blessingStacks === 0) {
        window.Game.addLog('✨ 女神祝福的光芒消散了……', '');
        if (window.AudioSys) window.AudioSys.playSfx('sfx_blessing_fade');
      }
    }

    window.Renderer.setScene('town');
    window.Renderer.renderStats();
    window.Game.saveGame(0);
    window.Components.showSaveIndicator();
    TownUI.show();
    // 修复：战斗期间排队的故事节点在战斗结束后播放
    if (window.StoryUI) window.StoryUI.flushQueue();
  },

  // 统一升级结算：VFX/音效/日志/升级剧情（普通胜利与 BOSS 胜利共用）
  _applyLevelUps(levelUps) {
    if (!levelUps || levelUps.length === 0) return;
    if (window.VfxSys) {
      window.VfxSys.screenFlash('rgba(255,240,180,0.2)', 500);
      var gameEl = document.getElementById('game');
      if (gameEl) window.VfxSys.emit(gameEl, 'spark', { count: 15, colors: ['#ffd700', '#ffec8b', '#fff8dc', '#ffffff'], distMin: 20, distMax: 80 });
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_levelup');
    levelUps.forEach(function(lu) {
      // 技能学习特殊音效
      if ((lu.newSkills && lu.newSkills.length > 0) || (lu.newPassives && lu.newPassives.length > 0)) {
        if (window.AudioSys) window.AudioSys.playSfx('sfx_skill_learn');
      }
      var skillNames = (lu.newSkills || []).map(function(k) {
        var def = window.SkillSys.getSkillDef(k);
        return def ? (window.Config ? window.Config.get(def.nameKey) : k) : k;
      }).join('、');
      var passiveNames = (lu.newPassives || []).map(function(k) {
        var def = window.SkillSys.getSkillDef(k);
        return def ? (window.Config ? window.Config.get(def.nameKey) : k) : k;
      }).join('、');
      var msg = '🎉 等级提升！Lv.' + lu.level + ' ' + lu.title + '！';
      if (skillNames) msg += ' 学会了新技能：' + skillNames + '！';
      if (passiveNames) msg += ' 获得被动：' + passiveNames + '！';
      window.Game.addLog(msg, 'level');

      var story = window.Game.getLevelStory(lu.level);
      window.Renderer.setStory(story.text);
      if (story.quest) window.Game.updateQuest(story.quest);
      window.Game.triggerStory('level_up|' + lu.level);
    });
  },

  _handleBossVictory(enemy, hero) {
    const bs = window.BattleSys;
    const flags = window.Game.storyState;

    // 修复：BOSS 战胜利此前不结算升级（checkLevelUp 只在普通胜利路径调用）→
    // BOSS 大额经验要等下一场普通战斗/活动才结算，最终 BOSS 的经验则永远丢失。
    // 此时 inBattle 仍为 true，level_up 剧情节点会入队，战斗结束后统一 flush。
    var bossLevelUps = window.LevelSys ? window.LevelSys.checkLevelUp(hero) : [];
    if (bossLevelUps.length > 0) {
      this._applyLevelUps(bossLevelUps);
    }

    // 关卡设计修复 P0-3：BOSS 击败后清零对应区域的保证出现计数器
    // （原调用 bs.resetBossCounter 不存在，现改为新增的 _resetBossCounter）
    if (bs.currentZone && bs._resetBossCounter) {
      bs._resetBossCounter(bs.currentZone, hero);
    }

    // 暗影幼龙BOSS
    if (enemy.key === 'shadow_whelp') {
      flags.defeated_shadow_whelp = true;
      if (!flags.met_elena) flags.met_elena = true;
      window.Game.addLog('🐉 暗影幼龙被净化了！你放下了剑——用剑背把暗影从它体内逼了出来。', 'level');
      window.Renderer.setStory('暗影幼龙倒在地上，眼底那圈几乎被暗影完全覆盖的金色——在你收回剑背的瞬间——终于完整地亮了。<br><br>它不是敌人。它是一条被暗影污染的亚龙——一条还保留着本性、但在黑暗中困了太久的生命。<br><br>在远处的云层之上，一条银白色的巨龙看到了这一切。她看到了一个在能杀时选择不杀的人。<br><br><span class="text-gold">银翼</span>——她已经等了三百年。');
    }

    // 荒野守护者BOSS（隐藏区域：东部荒野）
    if (enemy.key === 'wild_guardian') {
      flags.defeated_wild_guardian = true;
      flags.eastern_wilds_entered = true;
      window.Game.addLog('🏜 荒野守护者被击败了！石巨人体内的暗晶核心碎裂——辉光石的光芒重新亮起。', 'level');
      window.Renderer.setStory('石巨人的左眼里——那块暗晶——在你最后一击时碎了。但暗晶碎裂后露出的不是空洞——是一块还在发光的、纯蓝色的辉光石核心。<br><br>三百年前，辉石匠人在守护者体内嵌入了两块核心——一块辉光，一块暗晶——让它永续运转。但当暗影议会用外力激活暗晶时，辉光核心被压制了。<br><br>你拔出了暗晶。辉光核心重新接管了石巨人的身体。它缓缓站起——这次不再攻击你，而是面向东方行了一个古老的军礼。<br><br>然后散成一地碎石。只留下那块纯净的辉光石核心——在荒野的暮色中微微发光。');
    }

    // 古代守护龙像BOSS（隐藏区域：古代龙神殿）
    if (enemy.key === 'ancient_dragon_golem') {
      flags.hidden_boss_defeated = Math.min(3, (flags.hidden_boss_defeated || 0) + 1);
      flags.defeated_ancient_dragon_golem = true; // 关卡设计修复 P0-3：补全标志，用于 BOSS 保证出现机制
      flags.dragon_shrine_entered = true;
      window.Game.addLog('🐉 古代守护龙像被击败了！暗晶外壳碎裂——辉光核心完好无损！', 'level');
      window.Renderer.setStory('守护龙像胸腔里的辉光核心——那块拳头大的、还在发光的纯净辉光石——在你击碎暗晶外壳后完整地露了出来。<br><br>它没有爆炸。它只是静静地悬浮在空中——像一个等待了三百年的答案。<br><br>龙像是守护者，不是敌人。那些暗影议会留下的禁术只是暂时夺走了它的自由意志。你听到了——在核心深处——一声极淡的龙鸣。不是痛苦，是<span class="text-gold">感谢</span>。<br><br>辉光石核心缓缓落入你的手中。它和英雄之刃上的符文——产生了共鸣。');
    }

    // 塞尔瓦托之影BOSS（隐藏区域：古代龙神殿）
    if (enemy.key === 'memory_of_selvator') {
      flags.hidden_boss_defeated = Math.min(3, (flags.hidden_boss_defeated || 0) + 1);
      window.Game.addLog('✨ 塞尔瓦托的幻影认可了你！"你合格了——比我强。"', 'level');
      window.Renderer.setStory('塞尔瓦托的幻影收起了剑。<br><br>"你握剑的方式和我不同——这很好。"他在消散前最后看了你一眼——然后看了一眼你腰间的英雄之刃。<br><br>"那把剑在你手里比在我手里更亮。因为你不是在复仇——你是在<span class="text-gold">拯救</span>。这比复仇更难。也更重要。"<br><br>他伸出手。你碰了一下——是实的。不只是幻影。是初代勇者把最后一点真实的力量留在了这里，留给了三百年后那个会用这把剑完成他未竟之事的人。<br><br>"帮我告诉艾伦——他很勇敢。我在另一边等他。"然后他消失了。');
    }

    // 虚空之声BOSS
    if (enemy.key === 'void_voice' || enemy.key === 'void_voice_peak') {
      flags.defeated_void_voice = true;
      flags.shadow_council_exposed = true;
      window.Game.addLog('💀 虚空之声被击败了！深渊徽章碎裂——三百年的暗影终于消散！', 'level');
      window.Renderer.setStory('深渊徽章——碎了。<br><br>虚空之声的面容在一瞬间老去了三百年。他没有诅咒，没有咒骂——只是看了一眼山顶上空的方向。那是他姐姐卡珊德拉所在的地方。然后闭上了眼睛。<br><br><span class="text-gold">虚空之声消逝。</span><br><br>暗影领域崩溃了。所有困住山顶的暗晶在同一时刻全部碎成粉末。月光重新照了下来。');
    }

    // 奈萨里奥BOSS——最终BOSS
    if (enemy.key === 'netharion') {
      flags.boss_defeated = true;
      flags.dragon_defeated = true;
      flags.netharion_purified = true;
      flags.game_completed = true;
      if (!flags.allen_sacrificed) flags.allen_sacrificed = true;

      // 修复：清空遇敌时排队的"魔龙宣言→脚本战"故事节点——此前该节点残留在队列里，
      // 通关后再胜任意一场战斗会强制再打一次奈萨里奥并再次弹出最终抉择。
      if (window.StoryUI) window.StoryUI.clearQueue();

      bs.endBattle();
      // 阶段2.2 注意：此路径【不】发射 battle:ended——最终抉择（chooseFinalEnding）之后
      // 才会存档结算，提前发射会让"自动存盘"类订阅存到未含结局 flag 的档。
      // battle:victory 已在 handleVictory 公共段发射，击杀计数不受影响。
      hero.hp = hero.maxHp;
      hero.blessingStacks = 0;
      window.Game.addLog('✨ 暗影魔龙奈萨里奥被击败了！三百年的黑暗——终结了！', 'level');
      if (window.AchieveSys) window.AchieveSys.earn('first_boss');
      // 结局音乐
      if (window.AudioSys) {
        window.AudioSys.playSfx('sfx_boss_death');
        window.AudioSys.playBGM('bgm_story_sacrifice', 2.0);
      }
      window.Game.triggerStory('flag_set|game_completed');
      // 修复：原代码在此直接 resolveEnding，但最终选择 flag 全项目无写入点 → 恒 ending_mortal。
      // 现在先弹出最终抉择面板，玩家选择后再判定结局（净化/毁灭/吞噬三条路线全部可达）。
      this._showFinalChoice(flags, hero);
      return;
    }

    // 通用BOSS处理
    bs.endBattle();
    // StatusFX.clearAll 已收口进 endBattle（2026-10-10），此处不再重复调用
    // 阶段2.2：战斗结束通知（订阅：AchieveSys 连击清零等）
    if (window.Events) window.Events.emit('battle:ended', { victory: true, zoneId: bs.currentZone, boss: true });
    // BOSS胜利音效 + 恢复BGM
    if (window.AudioSys) {
      window.AudioSys.playSfx('sfx_boss_victory');
    }
    this._restoreBGM();
    if (hero.blessingStacks > 0) {
      hero.blessingStacks--;
    }
    window.Renderer.setScene('town');
    window.Renderer.renderStats();
    window.Game.saveGame(0);
    window.Components.showSaveIndicator();
    TownUI.show();
    // 修复：战斗期间排队的故事节点在战斗结束后播放；故事战斗节点之后续播剩余链路
    if (window.StoryUI) {
      window.StoryUI.flushQueue();
      window.StoryUI.resumeAfterBattle();
    }
  },

  // ── 最终抉择（修复结局判定无写入方 → 恒 ending_mortal） ──
  _showFinalChoice(flags, hero) {
    window.Renderer.setStory('奈萨里奥倒下了……但真正的选择才刚刚开始。<br><br>深渊裂隙在他身后缓缓旋转——那是三百年前留下的伤口，至今仍在扩张。此刻，它就在你掌心之前。<br><br><span class="text-gold">你握紧了英雄之刃。</span>');
    window.Renderer.setPanel('⚖ 最终抉择', '<div class="text-center p-20">'
      + '<h2 class="text-gold" style="font-size:20px;">⚖ 深渊裂隙前——你的选择</h2>'
      + '<p class="mt-8 text-md lh-18 text-warm">裂隙仍在扩张。奈萨里奥已经倒下，但三百年的暗影需要一个答案。</p>'
      + '<div class="mt-12" style="display:flex;flex-direction:column;gap:8px;">'
      + '<button class="primary" onclick="window.UI.chooseFinalEnding(\'purify\')" style="padding:12px;font-size:15px;">✨ 净化——以英雄之刃与女神之泪净化奈萨里奥</button>'
      + '<button class="danger" onclick="window.UI.chooseFinalEnding(\'destroy\')" style="padding:12px;font-size:15px;">💥 毁灭——连同裂隙一起摧毁</button>'
      + '<button class="danger" onclick="window.UI.chooseFinalEnding(\'absorb\')" style="padding:12px;font-size:15px;">🌑 吞噬——接纳暗影的力量</button>'
      + '</div></div>');
  },

  chooseFinalEnding(choice) {
    var game = window.Game;
    var flags = game ? game.storyState : null;
    var hero = game ? game.hero : null;
    var endingSys = window.EndingSys;
    if (!flags || !hero || !endingSys) return;
    if (choice === 'purify') {
      flags.final_purify = true; flags.final_destroy = false; flags.final_absorb = false; flags.corruption_final = false;
    } else if (choice === 'destroy') {
      flags.final_destroy = true; flags.final_purify = false; flags.final_absorb = false; flags.corruption_final = false;
    } else if (choice === 'absorb') {
      // 吞噬路线：既是"接纳暗影"的最终选择，也计入暗蚀（达成暗影龙王结局）
      flags.final_absorb = true; flags.corruption_final = true; flags.final_purify = false; flags.final_destroy = false;
    } else {
      return;
    }

    var ending = endingSys.resolveEnding(flags, hero);
    var cg = endingSys.getEndingContent(ending.key);
    if (cg && cg.sceneText) window.Renderer.setStory(cg.sceneText);

    // 结局 VFX
    if (window.VfxSys && cg && cg.vfx) {
      window.VfxSys.screenFlash(cg.vfx.flash || 'rgba(240,200,100,0.3)', 1000);
      var gameEl = document.getElementById('game');
      if (gameEl && cg.vfx.particles) {
        var pColors = cg.vfx.particles === 'shadow' ? ['#6040a0', '#302060', '#8060c0', '#402080']
          : cg.vfx.particles === 'golden' ? ['#ffd700', '#f0c060', '#fff8dc', '#ffffff']
          : ['#ffd700', '#f0c060', '#fff8dc', '#ffffff'];
        window.VfxSys.emit(gameEl, 'spark', { count: 20, colors: pColors, spreadAngle: Math.PI * 2, distMin: 30, distMax: 120, durMin: 600, durMax: 1200 });
      }
      if (cg.vfx.shake) window.VfxSys.screenShake(cg.vfx.shake);
    }

    window.Renderer.renderStats();
    window.Game.saveGame(0);
    window.Components.showSaveIndicator();

    var tierLabel = ending.tier === 'golden' ? '🌟 金色传说' : ending.tier === 'dark' ? '🌑 暗影终章' : '📖 故事完结';
    var tierTitle = ending.tier === 'dark' ? 'text-red' : 'text-gold';
    window.Renderer.setPanel('🏆 ' + ending.name, '<div class="text-center p-20">' +
      '<h2 class="' + tierTitle + ' text-lg" style="font-size:22px;">⚔ 龙脊传说 — 终章 ⚔</h2>' +
      '<p class="mt-8 text-gold" style="font-size:16px;">' + tierLabel + '</p>' +
      '<p class="mt-12 text-md lh-18">' + ending.desc + '</p>' +
      '<p class="mt-8 text-gold">最终等级：' + hero.level + ' | 金币：' + hero.gold + '</p>' +
      '<p class="mt-8 text-orange">击杀敌人：' + (window.AchieveSys ? window.AchieveSys.totalKills : 0) + '</p>' +
      '<button class="primary" onclick="window.UI.newGamePlus()" style="margin-top:12px;font-size:16px;">🔄 新游戏+（继承成就）</button>' +
      '<button onclick="window.UI.travelTo(\'ashford\')" style="margin-top:8px;">🏘 回到阿什福德村</button>' +
      '</div>');
  },

  handleDeath() {
    const result = window.BattleSys.handleDeath(window.Game.hero);
    if (result.saved) {
      window.Game.addLog(result.msg, 'heal');
      this.render();
      window.Renderer.renderStats();
      return;
    }
    window.BattleSys.endBattle();
    // 阶段2.2：战败通知 + 战斗结束通知（AchieveSys.comboStreak 清零已迁至 battle:ended 订阅）
    if (window.Events) {
      window.Events.emit('battle:defeat', { zoneId: window.BattleSys.currentZone });
      window.Events.emit('battle:ended', { victory: false, zoneId: window.BattleSys.currentZone });
    }
    // 播放战败音效 + 死亡BGM
    if (window.AudioSys) {
      window.AudioSys.playSfx('sfx_defeat');
      window.AudioSys.playBGM('bgm_story_sacrifice', 1.0);
    }

    // VFX 战败特效：红色闪屏 + 强烈震屏
    if (window.VfxSys) {
      window.VfxSys.screenFlash('rgba(180,20,20,0.4)', 800);
      window.VfxSys.screenShake(4);
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_death');

    let lostItemsText = '';
    if (result.lostGold > 0) lostItemsText += '失去了全部 <span class="gold">' + result.lostGold + ' 金币</span>';
    if (result.lostWeapon || result.lostArmor) {
      if (lostItemsText) lostItemsText += '，';
      const lostEquip = [];
      if (result.lostWeapon) {
        const wName = window.Config ? window.Config.get(result.lostWeapon.nameKey) : (result.lostWeapon.name || '武器');
        lostEquip.push(wName);
      }
      if (result.lostArmor) {
        const aName = window.Config ? window.Config.get(result.lostArmor.nameKey) : (result.lostArmor.name || '防具');
        lostEquip.push(aName);
      }
      lostItemsText += '以及 <span class="text-danger">' + lostEquip.join('、') + '</span>';
    }

    window.Game.addLog('💀 你被击败了……' + (result.lostGold > 0 ? '损失了全部' + result.lostGold + '金币' : '') + (result.lostWeapon || result.lostArmor ? '和所有装备' : '') + '。', 'dmg');
    window.Renderer.setStory('<span class="danger">你倒在了战场上，眼前一片黑暗……</span><br><br>当你再次睁开眼时，发现自己躺在<span class="text-gold">女神像</span>下。柔和的光芒从石像中散发出来，温暖地包裹着你。<br><br>"女神艾瑟琳又一次眷顾了你，"一个声音从身后传来，"但她的恩赐并非没有代价……你在战斗中获得的一切都已经消散了。"<br><br>' + (lostItemsText ? '你 ' + lostItemsText + '。<br><br>' : '') + '<span style="color:#c0a0f0;">但你的力量与经验——那些真正属于你的东西——永远不会被夺走。</span>');

    window.Renderer.setScene('town');
    window.Renderer.renderStats();
    window.Game.saveGame(0);
    window.Components.showSaveIndicator();

    // 战败转场——缓慢压暗后在女神像前醒来
    if (window.VfxSys) {
      window.VfxSys.sceneTransition('fade', 800);
      window.VfxSys.screenFlash('rgba(200,180,120,0.15)', 600);
    }

    TownUI.show();
    // 修复：战败后清空故事队列（原 flushQueue 会在玩家刚倒下时立刻播放
    // "莫德雷德宣言→脚本战"等节点，导致战败后被强制拖进一场脚本战）
    if (window.StoryUI) window.StoryUI.clearQueue();
  },

  /** 战斗结束后恢复区域 BGM + 环境音 */
  _restoreBGM() {
    if (!window.GameAudio) return;
    const bs = window.BattleSys;
    // 优先恢复城镇 BGM（如果是从城镇进入的）
    if (bs.currentTown && window.Game.getTownDef(bs.currentTown)) {
      window.GameAudio.switchTownBGM(bs.currentTown);
      window.GameAudio.switchAmbience(bs.currentTown);
    } else if (bs.currentZone) {
      window.GameAudio.switchZoneBGM(bs.currentZone);
      window.GameAudio.switchAmbience(bs.currentZone);
    }
  }
};

// ── 阶段 2.2：战斗域事件接线 ──
// battle:defeat / hero:died 已在各结束路径发射，但订阅方要等工作项 2.3
// （败北剧情钩子 / UI 层）才接入；先声明为可选事件，避免无监听器告警噪音。
if (window.Events) {
  window.Events.markOptional('battle:defeat');
  window.Events.markOptional('hero:died');
}
