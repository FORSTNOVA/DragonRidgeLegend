// dialog_ui.js — 对话/剧情界面

const DialogUI = {
  // Show the intro overlay
  showIntro() {
    const overlay = document.getElementById('intro-overlay');
    if (!overlay) return;
    overlay.style.display = 'flex';
    overlay.onclick = () => this.closeIntro();
  },

  closeIntro() {
    document.getElementById('intro-overlay').style.display = 'none';
    window.Game.storyState.intro_shown = true;
    window.Game.addLog('✨ 序幕落下……冒险开始！', 'story');
    window.Game.saveGame(0);
    TownUI.show();
  },

  // Show achievements
  showAchievements() {
    const achieveSys = window.AchieveSys;
    const total = achieveSys.getTotalCount();
    const earned = achieveSys.getEarnedList().length;

    let html = '<p class="text-center mb-8 text-md">已解锁：<b class="text-gold">' + earned + '</b> / ' + total + '</p>';
    html += '<div class="flex gap-4 flex-col">';
    for (const [id, ach] of Object.entries(achieveSys.achievements)) {
      const earnedBg = ach.earned ? '#1a1a20' : '#0e0e14';
      const earnedBorder = ach.earned ? '#5a4a30' : '#1a1a20';
      const textColor = ach.earned ? '#f0c060' : '#3a3a4a';
      html += '<div class="flex gap-4 p-8" style="background:' + earnedBg + ';border:1px solid ' + earnedBorder + ';border-radius:6px;color:' + textColor + ';font-size:12px;align-items:center;">';
      html += '<span class="text-lg">' + (ach.earned ? '🏆' : '🔒') + '</span>';
      html += '<div><b>' + ach.name + '</b><br><small style="opacity:0.7;">' + ach.desc + '</small></div>';
      html += '</div>';
    }
    html += '</div>';
    html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div>';
    window.Renderer.setPanel('🏆 成就殿堂', html);
  },

  // NPC 对话选择项
  _currentNpcKey: null,

  showNpcChoices(npcKey) {
    this._currentNpcKey = npcKey;
    var hero = window.Game.hero;
    var flags = window.Game.storyState;
    var choices = window.DialogueEng.getChoicesForNpc(npcKey, hero, flags);
    if (!choices || choices.length === 0) {
      window.Renderer.hideDialogChoices();
      return;
    }
    // Filter by requireFlag
    choices = choices.filter(function(c) {
      if (c.requireFlag && !flags[c.requireFlag]) return false;
      return true;
    });
    window.Renderer.showDialogChoices(choices);
  },

  selectChoice(choiceId) {
    var npcKey = this._currentNpcKey;
    if (!npcKey) return;
    var hero = window.Game.hero;
    var flags = window.Game.storyState;
    var choices = window.DialogueEng.getChoicesForNpc(npcKey, hero, flags);
    var choice = null;
    for (var i = 0; i < choices.length; i++) {
      if (choices[i].id === choiceId) { choice = choices[i]; break; }
    }
    if (!choice) return;

    // Check condition
    var met = true;
    if (choice.condition) {
      var statVal = hero.stats ? (hero.stats[choice.condition.stat] || 0) : 0;
      met = statVal >= choice.condition.threshold;
    }

    // Apply effects (always allow, but NPC response differs if condition not met)
    var effects = choice.effects || {};
    if (effects.affection && window.Game.npcRelations[npcKey]) {
      var gain = met ? effects.affection : Math.floor(effects.affection * 0.3);
      window.Game.npcRelations[npcKey].affection = Math.min(200, (window.Game.npcRelations[npcKey].affection || 0) + gain);
      window.Game.addLog((met ? '' : '(属性不足，效果减半) ') + '💕 好感度 +' + gain, 'npc');
    }
    if (effects.gold && met) {
      hero.gold += effects.gold;
      window.Game.addLog('💰 获得 ' + effects.gold + ' 金币', 'gold');
    }
    if (effects.stats && met) {
      hero.stats = hero.stats || {};
      for (var s in effects.stats) {
        hero.stats[s] = Math.min(100, (hero.stats[s] || 0) + effects.stats[s]);
      }
      if (window.LevelSys) window.LevelSys.recalcCombatStats(hero);
    }
    if (effects.discount && met) {
      window.Game.addLog('🏪 汉斯给你打了折扣！', 'story');
    }
    if (choice.setFlag) {
      flags[choice.setFlag] = true;
    }

    // Show NPC response
    var resultText = met ? '（对方很满意你的表现。）' : '（对方对你的鲁莽有些意外，但还是回应了你。）';
    window.Game.addLog(resultText, 'story');
    this.closeChoices();
  },

  closeChoices() {
    this._currentNpcKey = null;
    window.Renderer.hideDialogChoices();
    TownUI.showScheduleBoard();
  },

  // New Game+
  newGamePlus() {
    const savedAchievements = JSON.parse(JSON.stringify(window.AchieveSys.achievements));
    const savedKills = window.AchieveSys.totalKills;

    window.Game.newGame();
    window.AchieveSys.achievements = savedAchievements;
    window.AchieveSys.totalKills = savedKills;

    window.Game.storyState = {
      intro_shown: true, woods_entered: true, cavern_entered: true,
      peak_entered: true, forest_cleared: [], cavern_cleared: [],
      met_elena: false, met_mordred: false, boss_defeated: false, game_completed: false,
      defeated_mordred: false, defeated_zeras: false, obtained_hero_blade: false
    };

    if (window.SkillSys) window.SkillSys.resetAllCooldowns();
    if (window.BattleSys) window.BattleSys.endBattle();
    window.Game.scheduleState = window.Game._createDefaultSchedule();
    window.Game.npcRelations = {};
    window.Game.scheduleMode = true;

    window.Renderer.setStory('⚡ <span class="text-gold">新游戏+</span><br><br>你再次踏上了冒险之旅。虽然身体回到了最初的起点，但你心中的经验和智慧不会消失。<br><br>这一次，你要挑战更高的目标——<span class="text-orange">完成所有成就！</span>');
    window.Game.addLog('🔄 新游戏+ 开始！成就已继承。挑战所有成就吧！', 'level');

    window.Renderer.renderStats();
    TownUI.show();
    window.Game.saveGame(0);
  }
};
