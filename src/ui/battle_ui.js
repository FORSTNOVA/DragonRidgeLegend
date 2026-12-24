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

    // ── 意图兜底（阶段3.1）──
    // 意图在 startTurn() 时刷新，但战斗刚开始（玩家尚未行动）时玩家也应看到
    // 敌人意图，否则第 1 回合是"盲打"。此处保证渲染时意图已就绪。
    if (bs.refreshEnemyIntents && bs.getAllAlive().length > 0) {
      var needIntent = false;
      for (var ie = 0; ie < enemies.length; ie++) {
        if (enemies[ie].hp > 0 && !enemies[ie]._intent) { needIntent = true; break; }
      }
      if (needIntent) bs.refreshEnemyIntents();
    }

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

    // ══════════════════════════════════════════════
    // 能量条 + 回合计数（阶段3.1 · 星铁式充能节奏）
    // ══════════════════════════════════════════════
    var energy = bs.getEnergy ? bs.getEnergy() : 0;
    var energyMax = bs.getEnergyMax ? bs.getEnergyMax() : 100;
    var energyPct = Math.max(0, Math.min(100, (energy / energyMax) * 100));
    var energyFull = energy >= energyMax;
    statusHtml += '<div class="battle-energy-bar' + (energyFull ? ' is-full' : '') + '">'
      + '<div class="battle-energy-head">'
      + '<span class="battle-turn-count">回合 ' + (bs.turnCount || 1) + '</span>'
      + '<span class="battle-energy-label">⚡ 能量 ' + energy + '/' + energyMax + '</span>'
      + '</div>'
      + '<div class="battle-energy-track"><div class="battle-energy-fill" style="width:' + energyPct + '%"></div></div>'
      + (energyFull ? '<div class="battle-energy-ready">✨ 终结技就绪！</div>' : '')
      + '</div>';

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
    var curEnergy = window.BattleSys && window.BattleSys.getEnergy ? window.BattleSys.getEnergy() : 0;
    activeSkillKeys.forEach(function(sk) {
      // 绝地反击保留专属的"低血量高亮"按钮，避免重复渲染
      if (sk === 'skill_last_stand' || sk === 'skill_last_stand_ii') return;
      var sDef = window.SkillSys.getSkillDef(sk);
      if (!sDef) return;
      var sState = window.SkillSys.getSkillState(sk, hero);
      var sCd = window.SkillSys.getCooldown(sk) || 0;
      var sName = window.Config ? window.Config.get(sDef.nameKey) : sk;
      // ── 能量消耗与可用性（阶段3.1）──
      var eCost = window.SkillSys._getEnergyCost ? window.SkillSys._getEnergyCost(sDef) : 0;
      var isUlt = sDef.category === 'ultimate';
      var noEnergy = eCost > 0 && curEnergy < eCost;
      var sDisabled = !sState.ready || noEnergy;
      // class 组合：skill-btn（基础） + 终结技标记 + 禁用态
      // 注意不可覆盖 skill-btn——CSS 选择器 .skill-btn.is-ultimate 依赖它
      var sClass = 'skill-btn';
      if (isUlt) sClass += ' is-ultimate';
      if (sDisabled) sClass += ' opacity-50';
      else if (isUlt && !sCd) sClass += ' is-ultimate-ready';
      var sLabel = sName;
      if (sCd > 0) sLabel += ' (冷却:' + sCd + ')';
      else if (noEnergy) sLabel += ' (能量' + curEnergy + '/' + eCost + ')';
      else if (eCost > 0) sLabel += ' ⚡' + eCost;
      skillButtonsHtml += '<button ' + (sDisabled ? 'disabled class="' + sClass + '"' : 'class="' + sClass + '" onclick="window.UI.useSkill(\'' + sk + '\')"') +
        ' style="font-size:12px;" title="' + (isUlt ? '终结技：需要满能量' : (eCost > 0 ? '能量消耗 ' + eCost : '')) + '">' + sLabel + '</button>';
    });
    if (skillButtonsHtml) {
      var ultLabel = curEnergy >= (window.BattleSys && window.BattleSys.getEnergyMax ? window.BattleSys.getEnergyMax() : 100) ? ' · 终结技就绪' : '';
      skillButtonsHtml = '<div class="panel-deep mt-8"><div class="text-sm text-gold mb-4">⚡ 主动技能' + ultLabel + '</div><div class="btn-row flex-wrap">' + skillButtonsHtml + '</div></div>';
    }

    // ── 绝地反击（修复：升级到 II 后基础 key 已从 hero.skills 移除，原按基础 key 查询恒 false 导致按钮永久消失）──
    var lsKey = hero.skills.indexOf('skill_last_stand_ii') >= 0 ? 'skill_last_stand_ii' : 'skill_last_stand';
    var lastStandState = window.SkillSys.getSkillState(lsKey, hero);
    var lsDef = window.SkillSys.getSkillDef(lsKey);
    var lsName = (lsDef && window.Config) ? window.Config.get(lsDef.nameKey) : '绝地反击';
    var lsThreshold = 0.40;
    if (lsDef && window.SkillSys.getSkillEffect) {
      var lsEffect = window.SkillSys.getSkillEffect(lsDef.effectKey);
      if (lsEffect && lsEffect.hpThresholdPercent) lsThreshold = parseFloat(lsEffect.hpThresholdPercent);
    }
    var canLastStand = lastStandState.ready && hero.hp < hero.maxHp * lsThreshold;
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

  // ── 战斗结算与敌人渲染方法已拆出（阶段 2.6） ──
  startTurn() {
    // ── 回合计数 + 敌人意图预告（阶段3.1）──
    // 玩家行动 = 1 回合。回合开始时为存活敌人计算下回合意图，供玩家决策。
    if (window.BattleSys) {
      window.BattleSys.turnCount = (window.BattleSys.turnCount || 0) + 1;
      if (window.BattleSys.refreshEnemyIntents) window.BattleSys.refreshEnemyIntents();
    }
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
      var aliveAfterAttack = window.BattleSys.getAllAlive().length;
      if (aliveAfterAttack === 0) {
        this.handleVictory();
        return;
      }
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
    if (!result) return;
    result.messages.forEach(m => window.Game.addLog(m.text, m.cls));
    if (result.heroDead) {
      this.handleDeath();
      return;
    }
    var hpBeforeEnemy = window.Game.hero.hp;
    this.executeEnemyTurn();
    window.Game.hero._defendStance = 0;
    if (window.Game.hero.hp >= hpBeforeEnemy) {
      const sceneEl = document.getElementById('scene-area');
      window.Components.showFloat(sceneEl, '格挡！', 'float-heal');
      if (window.VfxSys) window.VfxSys.blockEffect(sceneEl);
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

  /**
   * 技能不可用时给出可见提示（阶段3.1）
   * 原先 canUse 失败即静默 return，玩家点了技能没反应、不知道原因。
   */
  _showSkillUnavailable(check, key) {
    var reason = check ? check.reason : '';
    var msg = '';
    if (reason === 'not_enough_energy') {
      msg = '⚡ 能量不足！需要 ' + check.required + ' 点（当前 ' + check.current + '）——用普攻或受击回复能量';
    } else if (reason === 'cooldown') {
      msg = '⏳ 技能冷却中，还需 ' + check.remaining + ' 回合';
    } else if (reason === 'already_used_this_battle') {
      msg = '本场战斗已使用过该技能';
    } else if (reason === 'hp_too_high') {
      msg = '生命值高于 ' + check.required + ' 时无法发动';
    } else if (reason === 'not_learned') {
      msg = '尚未习得该技能';
    } else {
      msg = '当前无法使用该技能';
    }
    if (window.Game) window.Game.addLog('❌ ' + msg, '');
    if (window.AudioSys) window.AudioSys.playSfx('sfx_error');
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

    // ── 可用性检查前置（阶段3.1 修复）──
    // 原先 self/aoe 技能直接执行，**绕过 canUse** → 战斗怒吼/旋风斩可无视冷却
    // 无限连放，回合制约束形同虚设。现所有技能统一走检查，并对失败给出可见提示。
    var check = window.SkillSys.canUse(key, hero, window.BattleSys.currentEnemy);
    if (!check.ok) {
      this._showSkillUnavailable(check, key);
      return;
    }

    // Self/AoE 技能无需选择目标
    if (tag === 'self' || tag === 'aoe') {
      this._executeSkill(key, -1);
      return;
    }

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
      var aliveAfterSkill = window.BattleSys.getAllAlive().length;
      if (aliveAfterSkill === 0) {
        this.handleVictory();
        return;
      }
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
      var aoeHit = false;
      for (var ai = 0; ai < aoeTargets.length; ai++) {
        var aoeRes = window.PartySys.useCompanionAction(key, hero, aoeTargets[ai], false);
        if (aoeRes && aoeRes.ok) {
          aoeHit = true;
          aoeTotal += aoeRes.dmg || 0;
          if (aoeRes.msg) window.Game.addLog(aoeRes.msg, 'story');
        }
      }
      if (aoeHit && window.SkillSys && compDef.combatAction) {
        window.SkillSys.cooldowns['party_' + key] = compDef.combatAction.cooldown;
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

};
