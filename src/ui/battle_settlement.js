// battle_settlement.js — 战斗结算流程（阶段 2.6 从 battle_ui.js 拆出）
// handleVictory / 升级结算 / BOSS胜利 / 最终抉择 / 战败 / BGM恢复。
Object.assign(BattleUI, {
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
});

// ── 阶段 2.2：战斗域事件接线 ──
// battle:defeat / hero:died 已在各结束路径发射，但订阅方要等工作项 2.3
// （败北剧情钩子 / UI 层）才接入；先声明为可选事件，避免无监听器告警噪音。
if (window.Events) {
  window.Events.markOptional('battle:defeat');
  window.Events.markOptional('hero:died');
}
