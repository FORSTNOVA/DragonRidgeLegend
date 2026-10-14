// town_ui.js — 城镇主界面（扩展版：4城镇 + 旅行系统 + 队伍管理）

const TownUI = {
  show() {
    window.BattleSys.endBattle();
    window.Renderer.setScene('town');
    // 修复：离开女神像/其它子面板时停止其 Canvas 动画（原 hide() 无任何调用方，RAF 永不停）
    if (window.GoddessUI && window.GoddessUI.hide) window.GoddessUI.hide();
    // 从商店/旅馆离开 → 关闭音效
    if (ShopUI._shown && window.AudioSys) {
      window.AudioSys.playSfx('sfx_ui_menu_close');
      ShopUI._shown = false;
    }
    // 确保城镇 BGM + 环境音（playBGM 内部有去重，不会重复切）
    if (window.GameAudio && window.Game) {
      window.GameAudio.switchTownBGM(window.Game.currentTown);
      window.GameAudio.switchAmbience(window.Game.currentTown);
    }
    // 重置战斗参数
    if (window.AudioSys) window.AudioSys.setParam('combatIntensity', 0);
    this.showScheduleBoard();
  }
};

// ── 额外界面方法（通过 TownUI._xxx 暴露给 app.js 调度） ──

TownUI._showGuildHall = function() {
  const game = window.Game;
  const hero = game.hero;
  const flags = game.storyState;
  const rankIcon = hero.level >= 15 ? '🏅' : hero.level >= 8 ? '🎖' : hero.level >= 5 ? '📛' : '🔰';
  const rankName = hero.level >= 15 ? 'A级冒险者' : hero.level >= 10 ? 'B级' : hero.level >= 8 ? 'C级' : hero.level >= 5 ? 'D级' : '见习';
  let html = '<div class="p-8">';

  if (game.currentTown === 'boulder') {
    const isabelSprite = window.SpriteSys ? window.SpriteSys.getNpcIcon('npc_isabel') : null;
    html += '<div class="text-center mb-10">' + (isabelSprite ? '<span style="font-size:24px;' + (isabelSprite.css||'') + '">' + isabelSprite.emoji + '</span>' : '') + '</div>';
    html += '<div class="panel-title text-center">📋 冒险者公会 — 磐石镇分部</div>';
    html += '<p class="text-sm text-warm lh-18">墙壁上挂满了悬赏令。伊莎贝尔坐在柜台后——没人知道她在这里坐了多久。</p>';
    html += '<div class="stat-box">';
    html += '<span class="text-orange">' + rankIcon + ' ' + rankName + '</span></div>';
    if (flags.met_elena && !flags.elena_joined && hero.level >= 6) {
      html += '<button class="primary" onclick="window.UI.recruitCompanion(\'elena\')" class="mt-8 w-100">🤝 邀请艾琳娜入队</button>';
    }
  } else if (game.currentTown === 'luminara') {
    html += '<div class="panel-title">📋 冒险者公会 — 辉石城分部</div>';
    html += '<p class="text-sm text-warm">大陆第二大分部，负责东境所有B级以上的高危委托。</p>';
    html += '<div class="stat-box">';
    html += '<span class="text-orange">' + rankIcon + ' ' + rankName + '</span></div>';
  } else if (game.currentTown === 'capital') {
    html += '<div class="panel-title">📋 冒险者公会 — 总部</div>';
    html += '<p class="text-sm text-warm">大陆最大的冒险者公会总部。所有冒险者梦想的终点。</p>';
    html += '<div class="panel-gold stat-box">';
    html += '<span style="color:#f0c060;font-size:15px;">' + rankIcon + ' ' + rankName + '</span></div>';
  }

  html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div></div>';
  window.Renderer.setPanel('📋 冒险者公会', html);
};

TownUI._showAcademy = function() {
  var game = window.Game;
  var hero = game.hero;
  var schedule = game.scheduleState;
  var examUnlocks = schedule ? (schedule.examUnlocks || {}) : {};
  var tier1Unlocked = !!examUnlocks.talent_t1;
  var tier2Unlocked = !!examUnlocks.talent_t2;
  var ultimateUnlocked = !!examUnlocks.ultimate_skill;

  var merlinSprite = window.SpriteSys ? window.SpriteSys.getNpcIcon('npc_merlin') : null;
  var html = '<div class="p-8">';
  if (game.currentTown === 'luminara') {
    html += '<div class="text-center mb-10">' + (merlinSprite ? '<span style="font-size:24px;' + (merlinSprite.css||'') + '">' + merlinSprite.emoji + '</span>' : '') + '</div>';
    html += '<div class="panel-title text-center">📚 辉石学院 — 天赋圣殿</div>';
    html += '<p class="text-sm text-warm lh-18 text-center">梅林院长从古籍中抬起头："天赋不是天生的——是在战斗中淬炼出来的。选一条路，走下去。"</p>';
  } else {
    html += '<div class="panel-title text-center">📚 辉石学院 — 天赋圣殿</div>';
  }

  if (!tier1Unlocked) {
    html += '<p class="text-sm text-center p-20" class="text-maroon">🔒 需通过C级考核（第8周）解锁天赋树</p>';
    html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div></div>';
    window.Renderer.setPanel('📚 辉石学院', html);
    return;
  }

  var purchasedCount = hero.talents ? hero.talents.length : 0;
  html += '<div style="display:flex;justify-content:space-around;margin:6px 0;font-size:11px;color:#8a7a5a;">';
  html += '<span>💰 ' + hero.gold + 'g</span>';
  html += '<span>⭐ 已学' + purchasedCount + '个天赋</span>';
  html += '<span>📈 训练+' + Math.floor((schedule.examTrainingBonus || 0) * 100) + '%</span>';
  html += '</div>';

  var branches = [
    { key: 'str', name: '剑术之道', icon: '⚔', color: '#c06060' },
    { key: 'agi', name: '影之舞', icon: '💨', color: '#60c0f0' },
    { key: 'con', name: '铁壁', icon: '🛡', color: '#60c060' },
    { key: 'wil', name: '血怒', icon: '🔥', color: '#c06060' },
    { key: 'cross', name: '跨分支', icon: '🔗', color: '#f0c060', needTier2: true },
    { key: 'ultimate', name: '终极', icon: '⭐', color: '#f0a040', needUltimate: true }
  ];

  html += '<div class="flex flex-wrap gap-6 mt-8">';
  for (var i = 0; i < branches.length; i++) {
    var b = branches[i];
    var locked = (b.needTier2 && !tier2Unlocked) || (b.needUltimate && !ultimateUnlocked);
    var onClick = locked ? '' : 'onclick="TownUI._showTalentBranch(\'' + b.key + '\')"';
    html += '<button ' + onClick + ' style="flex:1;min-width:90px;padding:10px 6px;font-size:12px;border-color:' + b.color + ';' + (locked ? 'opacity:0.4;' : '') + '">';
    html += b.icon + ' ' + b.name;
    if (locked) html += '<br><small>🔒</small>';
    html += '</button>';
  }
  html += '</div>';

  if (hero.talents && hero.talents.length > 0 && window.SkillSys) {
    html += '<div class="text-xs text-warm-dim text-center mt-6">已学天赋：';
    for (var t = 0; t < hero.talents.length; t++) {
      var tn = window.SkillSys.getTalentNode(hero.talents[t]);
      if (tn) html += '<span class="text-gold" style="margin:0 2px;">' + tn.name + '</span>';
    }
    html += '</div>';
  }

  html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div></div>';
  window.Renderer.setPanel('📚 辉石学院', html);
};

TownUI._showTalentBranch = function(branchKey) {
  var game = window.Game;
  var hero = game.hero;
  var schedule = game.scheduleState;
  var examUnlocks = schedule ? (schedule.examUnlocks || {}) : {};
  var tier1Unlocked = !!examUnlocks.talent_t1;

  var treeDefs = window.SkillSys ? window.SkillSys._getTalentTreeDefs() : null;
  if (!treeDefs) { TownUI._showAcademy(); return; }

  var nodes = [];
  var branchName, branchIcon, branchColor;

  if (branchKey === 'cross') {
    branchName = '跨分支'; branchIcon = '🔗'; branchColor = '#f0c060';
    var crossNodes = treeDefs.crossPassives;
    for (var ck in crossNodes) { nodes.push(crossNodes[ck]); }
  } else if (branchKey === 'ultimate') {
    branchName = '终极天赋'; branchIcon = '⭐'; branchColor = '#f0a040';
    if (treeDefs.ultimate) nodes.push(treeDefs.ultimate);
  } else if (treeDefs.branches[branchKey]) {
    var branchDef = treeDefs.branches[branchKey];
    branchName = branchDef.name; branchIcon = branchDef.icon; branchColor = branchDef.color;
    var branchNodes = branchDef.nodes;
    // Sort by tier
    var tierKeys = Object.keys(branchNodes).sort(function(a, b) { return branchNodes[a].tier - branchNodes[b].tier; });
    for (var i = 0; i < tierKeys.length; i++) { nodes.push(branchNodes[tierKeys[i]]); }
  } else {
    TownUI._showAcademy();
    return;
  }

  var html = '<div class="p-8">';
  html += '<div class="panel-title" style="color:' + branchColor + ';">' + branchIcon + ' ' + branchName + '</div>';

  if (!tier1Unlocked) {
    html += '<p class="text-sm text-center p-20" class="text-maroon">🔒 需通过C级考核后解锁</p>';
    html += '<div class="text-center mt-10"><button onclick="TownUI._showAcademy()">↩ 返回天赋树</button></div></div>';
    window.Renderer.setPanel('📚 ' + branchName, html);
    return;
  }

  hero.talents = hero.talents || [];

  for (var n = 0; n < nodes.length; n++) {
    var node = nodes[n];
    var purchased = hero.talents.includes(node.key);
    var check = window.SkillSys.canPurchaseTalent(hero, node.key, game);
    var canBuy = check.ok;
    var lockReason = '';

    if (purchased) {
      lockReason = '';
    } else if (!check.ok) {
      switch (check.reason) {
        case 'level_too_low': lockReason = '需Lv' + check.required; break;
        case 'not_enough_gold': lockReason = '需' + check.required + 'g'; break;
        case 'stat_too_low': var sn = {STR:'力量',INT:'智力',CHA:'魅力',CON:'体质',WIL:'意志',AGI:'敏捷'};
          lockReason = (sn[check.stat]||check.stat) + '不足(需' + check.required + ')'; break;
        case 'requires_node': lockReason = '需先学:' + (check.requiredName || ''); break;
        case 'exam_tier_locked': lockReason = '需通过' + (check.tier >= 2 ? 'A级' : 'C级') + '考核'; break;
        case 'not_enough_any_stats': lockReason = '需任意' + check.required + '属性≥' + check.threshold; break;
        default: lockReason = '条件不足'; break;
      }
    }

    var tierLabel = node.tier ? 'T' + node.tier : '';
    if (node.key === 'ult_legend_hero') tierLabel = '★';

    var bgColor = purchased ? '#0a2a0a' : (check.ok ? '#14141e' : '#1a1a1a');
    var borderColor = purchased ? '#60c060' : (check.ok ? branchColor : '#333');
    var statusIcon = purchased ? ' ✅' : (check.ok ? ' <span class="text-gold">' + node.cost + 'g</span>' : ' 🔒');

    html += '<div style="margin:6px 0;padding:8px;background:' + bgColor + ';border-radius:6px;border:1px solid ' + borderColor + ';">';
    html += '<div style="display:flex;justify-content:space-between;align-items:center;">';
    html += '<b style="color:' + (purchased ? '#60c060' : branchColor) + ';">' + tierLabel + ' ' + node.name + '</b>';
    html += '<span style="font-size:12px;">' + statusIcon + '</span>';
    html += '</div>';
    html += '<div class="text-xs text-warm-dim" style="margin:2px 0;">' + node.desc + '</div>';
    if (!purchased && !canBuy) {
      html += '<div class="text-xs" class="text-maroon">' + lockReason + '</div>';
    }
    if (!purchased && canBuy) {
      html += '<button class="primary mt-4 w-100 text-11" onclick="TownUI._purchaseTalent(\'' + node.key + '\')">💰 购买 (' + node.cost + 'g)</button>';
    }
    html += '</div>';
  }

  html += '<div class="text-center mt-10"><button onclick="TownUI._showAcademy()">↩ 返回天赋树</button></div></div>';
  window.Renderer.setPanel('📚 ' + branchName, html);
};

TownUI._purchaseTalent = function(nodeKey) {
  var game = window.Game;
  var hero = game.hero;
  if (!window.SkillSys) return;
  var result = window.SkillSys.purchaseTalent(hero, nodeKey, game);
  if (result.ok) {
    if (window.GameAudio) { window.GameAudio.buy(); }
    window.Game.addLog('🌟 习得天赋：' + result.node.name + '！', 'level');
    window.Renderer.renderStats();
    window.Game.saveGame(0);
    // Refresh current branch view
    var branchKey = result.node._branch || 'str';
    TownUI._showTalentBranch(branchKey);
  } else {
    window.Game.addLog('❌ 无法购买天赋：条件不足。', '');
  }
};

TownUI._showPalace = function() {
  const kingSprite = window.SpriteSys ? window.SpriteSys.getNpcIcon('npc_king_ordwin') : null;
  let html = '<div class="p-8">';
  html += '<div class="text-center mb-10">' + (kingSprite ? '<span style="font-size:28px;' + (kingSprite.css||'') + '">' + kingSprite.emoji + '</span>' : '') + '</div>';
  html += '<div class="panel-title text-center">👑 艾尔德兰王宫</div>';
  html += '<p class="text-sm text-warm lh-18">白垩色的尖塔在阳光下闪耀。但走进偏殿的走廊后，你感受不到王权的威严——只有某种说不清的压抑的沉默。</p>';
  html += '<div class="panel-gold-dim stat-box">';
  html += '<span style="color:#f0a040;font-size:11px;">⚜ "我父王被架空了。" —— 艾德里安王子</span></div>';
  html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div></div>';
  window.Renderer.setPanel('👑 艾尔德兰王宫', html);
};

// ── 旅行 ──────────────────────────────────────

// 首次抵达各城镇的旅行叙事 + 解锁/相遇标记（_doTravel 与 doTravel 共用）
TownUI._travelStories = {
  boulder: '你沿着低语森林边缘的商道向东行走了两天。路面从泥土变成了碎石，然后是石板。第三天清晨，磐石镇的矿石烟囱出现在了地平线上。<br><br>空气中混合着焦煤和打铁的味道——还有冒险者身上那种说不清的风尘气息。一个戴着银框眼镜的女性坐在公会大厅的柜台后，头也不抬。<br><br>"新来的？去填表。"',
  luminara: '从磐石镇到辉石城——这段路走了五天。山麓古道两旁的古树遮天蔽日，偶尔能在林间瞥见银白色的龙影在云层之上一闪而过。<br><br>当辉石城的第一道辉光出现在地平线上时，你感觉到了腰间英雄之刃的轻微震动——它在回应。<br><br>这是你父亲曾经生活过的城市。',
  capital: '辉石城到王都的旅途——马车走了七天。沿途经过三个郡、十一个哨站。越是接近王都，空气中那股暗流涌动的气息就越浓。<br><br>当白垩色的皇宫尖塔终于刺破云层出现在视野里时，一个年轻人——没有穿朝服——已经在城门口等着了。<br><br>"艾德里安，"他伸出手，"我等你很久了。"'
};

// 首次抵达时写入解锁标记与相遇标记（修复：这些标记此前只存在于 _doTravel，
// 而实际旅行路径 doTravel 不含此逻辑 → met_merlin/met_adrian 永不置位）
TownUI._applyTravelNarrative = function(townKey) {
  var game = window.Game;
  var def = game.getTownDef(townKey);
  var story = TownUI._travelStories[townKey] || '你踏上了新的旅途。前方是未知——但你不再害怕。';
  window.Renderer.setStory(story);
  window.Game.addLog('📍 抵达了' + def.name + '。', 'story');

  if (townKey === 'boulder' && !window.Game.storyState.boulder_town_unlocked) {
    window.Game.storyState.boulder_town_unlocked = true;
    window.Game.addLog('⛰ 磐石镇——冒险者汇聚之地。新的篇章开始了。', 'story');
  }
  if (townKey === 'luminara' && !window.Game.storyState.luminara_city_unlocked) {
    window.Game.storyState.luminara_city_unlocked = true;
    window.Game.storyState.met_merlin = true;
    window.Game.addLog('🏰 辉石城——龙之真相在等待着你。', 'story');
  }
  if (townKey === 'capital' && !window.Game.storyState.capital_unlocked) {
    window.Game.storyState.capital_unlocked = true;
    window.Game.storyState.met_adrian = true;
    window.Game.addLog('👑 王都艾尔德兰——暗流涌动的权力中心。', 'story');
  }
};

TownUI._doTravel = function(townKey) {
  const game = window.Game;
  const def = game.getTownDef(townKey);
  if (!game.travelTo(townKey)) return;

  // VFX旅行转场
  if (window.VfxSys) {
    window.VfxSys.sceneTransition('circle', 500);
    window.VfxSys.screenFlash('rgba(240,200,100,0.1)', 300);
  }

  TownUI._applyTravelNarrative(townKey);

  TownUI.show();
};

// ── 队伍管理 ──────────────────────────────────

TownUI._showPartyPanel = function() {
  const game = window.Game;
  const partySys = window.PartySys;

  let html = '<div class="p-8">';
  html += '<div class="panel-title">👥 队伍管理</div>';

  const active = partySys.getActivePartyDefs();
  if (active.length > 0) {
    html += '<div class="mb-10 text-success text-sm">当前队伍成员：</div>';
    active.forEach(c => {
      const sprite = window.SpriteSys ? window.SpriteSys.getNpcIcon(c.key) : null;
      // 同伴立绘（key 映射到 npc_ 前缀）
      const npcKey = 'npc_' + c.key;
      let icon = '';
      if (sprite) {
        if (window.SpriteSys.hasPortrait(npcKey)) {
          const url = window.SpriteSys.getPortraitUrl(npcKey);
          icon = '<span style="display:inline-block;width:40px;height:40px;border-radius:50%;background:#1a1410 url(\'' + url + '\') center/cover;border:2px solid #5a4a30;box-shadow:0 0 6px rgba(240,192,96,0.2);"></span>';
        } else {
          icon = '<span style="font-size:22px;' + (sprite.css || '') + '">' + sprite.emoji + '</span>';
        }
      }
      html += '<div class="party-card">';
      html += icon;
      html += '<div class="flex-1"><b>' + c.name + '</b> — ' + c.title + '<br><small class="text-warm-dim">[' + c.passive.desc + ']</small></div>';
      html += '<button onclick="window.UI.dismissCompanion(\'' + c.key + '\')" class="text-11">解散</button>';
      html += '</div>';
    });
  } else {
    html += '<p class="text-sm text-muted">暂无同伴。与各地NPC互动可招募队友。</p>';
  }

  html += '<div class="mt-10 text-orange text-sm">可招募的同伴：</div>';
  let anyAvailable = false;
  partySys.getAllCompanions().forEach(c => {
    if (active.find(a => a.key === c.key)) return;
    const canJoin = partySys.canRecruit(c.key, game);
    if (canJoin) {
      anyAvailable = true;
      const sprite = window.SpriteSys ? window.SpriteSys.getNpcIcon(c.key) : null;
      const npcKey2 = 'npc_' + c.key;
      let icon = '';
      if (sprite) {
        if (window.SpriteSys.hasPortrait(npcKey2)) {
          const url = window.SpriteSys.getPortraitUrl(npcKey2);
          icon = '<span style="display:inline-block;width:36px;height:36px;border-radius:50%;background:#1a1410 url(\'' + url + '\') center/cover;border:2px solid #5a4a30;"></span>';
        } else {
          icon = '<span style="font-size:20px;' + (sprite.css || '') + '">' + sprite.emoji + '</span>';
        }
      }
      html += '<div class="party-card-dark">';
      html += icon;
      html += '<div class="flex-1"><b>' + c.name + '</b> — ' + c.role + '<br><small class="text-warm-dim">' + c.passive.desc + '</small></div>';
      html += '<button class="primary" onclick="window.UI.recruitCompanion(\'' + c.key + '\')">招募</button>';
      html += '</div>';
    }
  });
  if (!anyAvailable) {
    html += '<p class="text-sm text-muted">暂无符合条件的同伴。继续推进剧情来解锁更多同伴。</p>';
  }

  html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div>';
  html += '</div>';
  window.Renderer.setPanel('👥 队伍管理', html);
};

TownUI._doRecruit = function(key) {
  const game = window.Game;
  const result = window.PartySys.recruit(key, game);
  if (result.ok) {
    window.Renderer.setStory('<span style="color:#60c060;">🤝</span> ' + result.companion.joinStory);
    if (window.GameAudio) window.GameAudio.companion();
  }
  window.Renderer.renderStats();
  TownUI._showPartyPanel();
  window.Game.saveGame(0);
};

TownUI._doDismiss = function(key) {
  window.PartySys.dismiss(key, window.Game);
  if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_cancel');
  window.Renderer.renderStats();
  TownUI._showPartyPanel();
  window.Game.saveGame(0);
};

// ── 养成模式：日程面板 ──────────────────────

TownUI.scheduleTab = 'main';

TownUI.showScheduleBoard = function() {
  var game = window.Game;
  var schedule = game.scheduleState;
  var hero = game.hero;
  var timeDisplay = window.TimeSys.getWeekDisplay(schedule);
  var moodEffect = window.MoodSys.getMoodEffects(schedule);
  var fatigueEffect = window.MoodSys.getFatigueEffects(schedule);
  var seasonIcon = { spring: '🌸', summer: '☀', autumn: '🍂', winter: '❄' }[schedule.season] || '';

  var town = game.getTownDef(game.currentTown);
  var townCardHtml = '';
  if (window.SpriteSys && window.SpriteSys.hasTownCard(game.currentTown)) {
    var cardUrl = window.SpriteSys.getTownCardUrl(game.currentTown);
      townCardHtml = '<div class="scene-placeholder" style="background:linear-gradient(180deg,rgba(10,10,20,0.2) 0%,rgba(10,10,20,0.55) 100%),url(\'' + cardUrl + '\') center/cover;border-radius:8px;min-height:160px;display:flex;flex-direction:column;align-items:center;justify-content:flex-end;padding:20px 16px 16px;">'
      + '<span class="scene-name" style="font-size:18px;font-weight:bold;color:#f0c060;text-shadow:0 2px 10px rgba(0,0,0,0.9);letter-spacing:1px;">' + town.name + '</span>'
      + '<div class="text-11 text-warm-dim mt-4" style="text-shadow:0 1px 4px rgba(0,0,0,0.8);">' + timeDisplay + ' ' + seasonIcon + '</div>'
      + '</div>';
  } else {
    townCardHtml = '<div class="scene-placeholder">'
      + '<span class="scene-icon">' + town.icon + '</span>'
      + '<span class="scene-name">' + town.name + '</span>'
      + '<div class="text-11 text-warm-dim mt-4">' + timeDisplay + ' ' + seasonIcon + '</div>'
      + '</div>';
  }
  window.Renderer.updateSceneContent(townCardHtml);

  // 修复：行动力上限硬编码 Math.max(3,10) 恒为 10，但 AP 可达 12（基础 10 + 心情奖励 2）→ 显示 12/10 溢出
  var apHtml = TownUI._buildResourceBar('行动力', schedule.actionPoints, 12, '#60a0c0', false);
  var ppHtml = TownUI._buildResourceBar('耐心值', schedule.patiencePoints, 3, '#c060c0', false);
  var moodHtml = TownUI._buildResourceBar('心情', schedule.mood, 100, moodEffect.color, false);
  var fatigueHtml = TownUI._buildResourceBar('疲劳', schedule.fatigue, 100, '#c0a040', true);

  var now = new Date();
  var seasonNames = { spring: '春', summer: '夏', autumn: '秋', winter: '冬' };
  var seasonName = seasonNames[schedule.season] || '';

  var categories = [
    { key: 'combat', icon: '⚔', name: '外出探险', color: '#c06060' },
    { key: 'study', icon: '📚', name: '课程学习', color: '#60a0c0' },
    { key: 'work', icon: '💰', name: '打工赚钱', color: '#f0c060' },
    { key: 'social', icon: '💬', name: '社交互动', color: '#c060c0' },
    { key: 'shop', icon: '🛒', name: '购物补给', color: '#f0a040' },
    { key: 'rest', icon: '😴', name: '休息恢复', color: '#60c060' },
    { key: 'special', icon: '✨', name: '特殊活动', color: '#f0a040' }
  ];

  var catHtml = '<div class="schedule-categories" class="flex flex-wrap gap-6 mt-8">';
  categories.forEach(function(c) {
    catHtml += '<button class="schedule-cat-btn" style="border-color:' + c.color + ';flex:1;min-width:90px;padding:8px 4px;font-size:12px;" onclick="TownUI.showCategory(\'' + c.key + '\')">' + c.icon + ' ' + c.name + '</button>';
  });
  catHtml += '</div>';

  var endWeekBtn = schedule.actionPoints > 0
    ? '<button class="danger" class="mt-8 w-100" onclick="TownUI.confirmEndWeek()">⚠ 结束本周（剩余 ' + schedule.actionPoints + ' 行动力）</button>'
    : '<button class="primary" class="mt-8 w-100" onclick="TownUI.endWeek()">✅ 结束本周</button>';

  var warningHtml = fatigueEffect.warning ? '<div style="color:#f0a040;font-size:12px;margin:4px 0;">⚠ ' + fatigueEffect.warning + '</div>' : '';
  if (schedule.mood < 30) {
    warningHtml += '<div style="color:#c06060;font-size:12px;margin:4px 0;">💔 心情低落，所有活动收益降低！</div>';
  }

  // ── 修复：城镇设施入口行（原公会/学院/王宫/队伍/存档/女神/成就/旅店无任何入口按钮） ──
  var facilityHtml = '<div class="mt-8" style="border-top:1px solid #2a2520;padding-top:8px;">'
    + '<div class="text-11 text-warm-dim mb-4">🏛 城镇设施</div>'
    + '<div class="flex flex-wrap gap-6">'
    + '<button class="text-11" onclick="TownUI._showGuildHall()">📋 公会</button>'
    + '<button class="text-11" onclick="TownUI._showAcademy()">📚 学院</button>'
    + '<button class="text-11" onclick="TownUI._showPalace()">👑 王宫</button>'
    + '<button class="text-11" onclick="TownUI._showPartyPanel()">👥 队伍</button>'
    + '<button class="text-11" onclick="ShopUI.showInn()">🏨 旅店</button>'
    + '<button class="text-11" onclick="GoddessUI.show()">🗿 女神像</button>'
    + '<button class="text-11" onclick="DialogUI.showAchievements()">🏆 成就</button>'
    + '<button class="text-11" onclick="SaveUI.show()">💾 存档</button>'
    + '</div></div>';

  window.Renderer.setPanel('📅 ' + timeDisplay + ' ' + seasonIcon + ' ' + seasonName + '季', ''
    + '<div class="schedule-resources" class="mb-6">'
    + apHtml + ppHtml + moodHtml + fatigueHtml
    + '</div>'
    + warningHtml
    + '<div class="mt-6 text-sm text-warm-dim">本周剩余行动力：<b class="text-gold">' + schedule.actionPoints + '</b> | 请选择活动类别：</div>'
    + catHtml
    + facilityHtml
    + '<div class="mt-10">' + endWeekBtn + '</div>'
  );

  window.Renderer.renderStats();
  window.Game.saveGame(0);
};

TownUI.showCategory = function(categoryKey) {
  var game = window.Game;
  // 修复：社交活动需先选择 NPC（minAffection 门槛决定），日程板分类列表无法提供 NPC 上下文，
  // 原实现导致"社交互动"分类恒为空。直接跳转到 NPC 选择面板。
  if (categoryKey === 'social') {
    this.showSocialPanel();
    return;
  }
  var activities = window.ActivitySys.getAvailableActivities(game).filter(function(a) {
    return a.category === categoryKey;
  });

  var catNames = { combat: '外出探险', study: '课程学习', work: '打工赚钱', social: '社交互动', shop: '购物补给', rest: '休息恢复', special: '特殊活动' };
  var html = '<div class="panel-subtitle">' + (catNames[categoryKey] || categoryKey) + ' — 选择一项活动</div>';
  html += '<div class="activity-list">';

  if (activities.length === 0) {
    html += '<p class="text-muted text-center p-20">暂无可用的活动。请提升等级或属性后再来。</p>';
  }

  activities.forEach(function(act) {
    var canDo = act.canAfford;
    var apCost = act.costAP ? '<span style="color:#60a0c0;"> -' + act.costAP + ' AP</span>' : '';
    var ppCost = act.costPatience ? '<span style="color:#c060c0;"> -' + act.costPatience + ' 耐心</span>' : '';
    var goldCost = act.costGold ? '<span class="text-gold"> -' + act.costGold + 'g</span>' : '';

    html += '<div class="activity-item" style="display:flex;justify-content:space-between;align-items:center;padding:8px;margin:4px 0;background:#14141e;border-radius:4px;border:1px solid #2a2520;' + (canDo ? '' : 'opacity:0.5;') + '">';
    html += '<div class="flex-1">';
    html += '<b>' + act.name + '</b> <span class="text-warm-dim text-xs">' + apCost + ppCost + goldCost + '</span>';
    html += '<div style="font-size:11px;color:#6a6a7a;">' + (act.description || '') + '</div>';
    html += '</div>';
    html += '<button ' + (canDo ? 'onclick="TownUI.executeActivity(\'' + act.id + '\')"' : 'disabled') + ' class="ml-8">' + (canDo ? '执行' : '不足') + '</button>';
    html += '</div>';
  });

  if (categoryKey === 'social') {
    html += '<div class="mt-10 text-center">';
    html += '<button class="primary" onclick="TownUI.showSocialPanel()">💬 选择特定NPC互动</button>';
    html += '</div>';
  }

  html += '<div class="text-center mt-10"><button onclick="TownUI.showScheduleBoard()">↩ 返回日程板</button></div>';

  window.Renderer.setPanel('📋 ' + (catNames[categoryKey] || categoryKey), html);
};

TownUI.executeActivity = function(activityId) {
  var game = window.Game;
  var def = window.ActivitySys.definitions[activityId];

  if (def && def.category === 'combat') {
    var schedule = game.scheduleState;
    var costAP = def.costAP || 0;
    if (schedule.actionPoints < costAP) {
      window.Game.addLog('⚡ 行动力不足！无法外出探险。', '');
      TownUI.showScheduleBoard();
      window.Renderer.renderStats();
      return;
    }
    schedule.actionPoints -= costAP;
    schedule.activitiesDone.push(activityId);
    window.Game.addLog('⚔ 消耗 ' + costAP + ' 行动力，前往战斗区域……', 'story');
    window.UI.showZones();
    return;
  }

  // 商店类活动：打开对应购物界面
  if (def && def.uiAction) {
    if (def.uiAction === 'showShop') {
      window.UI.showShop(def.shopCategory || 'all');
    } else if (def.uiAction === 'showEquipment') {
      window.UI.showEquipment();
    } else if (def.uiAction === 'buyPotion') {
      window.UI.buyPotion();
    }
    return;
  }

  var result = window.ActivitySys.execute(activityId, {}, game);
  if (result.success) {
    var actName = def ? def.name : activityId;
    window.Game.addLog('✅ 完成了活动：' + actName, 'story');

    var statNames = { STR: '力量', INT: '智力', CHA: '魅力', CON: '体质', WIL: '意志', AGI: '敏捷' };
    for (var stat in result.statChanges) {
      if (result.statChanges[stat] > 0) {
        window.Game.addLog('📈 ' + (statNames[stat] || stat) + ' +' + result.statChanges[stat].toFixed(1), 'level');
      }
    }
    if (result.goldEarned) window.Game.addLog('💰 获得 ' + result.goldEarned + ' 金币', 'gold');
    if (result.xpEarned) window.Game.addLog('⭐ 获得 ' + result.xpEarned + ' 经验', 'level');
    if (result.affectionGained) window.Game.addLog('💕 好感度 +' + result.affectionGained, 'npc');

    if (window.LevelSys) window.LevelSys.recalcCombatStats(game.hero);

    var levelUps = window.LevelSys.checkLevelUp(game.hero);
    if (levelUps.length > 0) {
      levelUps.forEach(function(lu) {
        window.Game.addLog('🎉 升级！Lv.' + lu.level + ' ' + lu.title, 'level');
      });
    }

    window.Game.saveGame(0);
  }
  TownUI.showScheduleBoard();
  window.Renderer.renderStats();
};

TownUI.confirmEndWeek = function() {
  var ap = window.Game.scheduleState.actionPoints;
  if (ap > 0) {
    window.Renderer.setPanel('⚠ 确认结束本周', ''
      + '<p class="text-center text-orange p-10">你还有 <b>' + ap + '</b> 点行动力未使用，确定要结束本周吗？</p>'
      + '<p class="text-center text-sm text-warm-dim">未使用的行动力不会累积到下周。</p>'
      + '<div style="display:flex;justify-content:center;gap:10px;margin-top:12px;">'
      + '<button class="danger" onclick="TownUI.endWeek()">确定结束</button>'
      + '<button onclick="TownUI.showScheduleBoard()">继续安排</button>'
      + '</div>'
    );
    return;
  }
  TownUI.endWeek();
};

TownUI.endWeek = function() {
  var game = window.Game;
  var result = window.ActivitySys.endWeek(game);
  TownUI._lastWeekResult = result;
  TownUI._renderWeekReport(result);
};

TownUI._renderWeekReport = function(result) {
  var game = window.Game;
  var schedule = game.scheduleState;

  var report = '<div class="text-center p-10">';
  report += '<h3 style="color:#f0c060;margin-bottom:4px;">📰 第 ' + schedule.year + ' 年 ' + schedule.month + ' 月 周报</h3>';
  report += '<p style="color:#8a7a5a;font-size:13px;">' + result.nextWeek + '</p>';

  if (result.levelUps && result.levelUps.length > 0) {
    report += '<div style="margin:8px 0;color:#c0a0f0;">🎉 等级提升了！</div>';
  }
  if (result.events && result.events.length > 0) {
    report += '<div style="margin:8px 0;color:#60c0f0;">📢 特殊事件触发！</div>';
    result.events.forEach(function(e) {
      if (e.indexOf('exam_') !== 0) {
        var eventName = e;
        var cfg = window.Config;
        if (cfg) {
          var eventTable = cfg.getTable('CalendarEvents');
          if (eventTable) {
            var ek = (e.indexOf('event_') === 0) ? e : ('event_' + e);
            var evDef = eventTable[ek];
            if (evDef && evDef.nameKey) {
              eventName = cfg.get(evDef.nameKey);
            }
          }
        }
        report += '<p class="text-sm text-warm">' + eventName + '</p>';
      }
    });
  }

  // 考核结果显示
  if (result.examResults) {
    for (var week in result.examResults) {
      var exam = result.examResults[week];
      var passedColor = exam.passed ? '#f0c060' : '#c06060';
      var passedText = exam.passed ? '通过' : '未通过';
      report += '<div style="margin:8px 0;padding:8px;background:#14141e;border-radius:6px;border:1px solid ' + passedColor + ';">';
      report += '<div style="font-size:14px;color:' + passedColor + ';font-weight:bold;">📝 ' + exam.grade + '级考核 — ' + passedText + '！</div>';
      if (exam.passed && exam.rewards) {
        exam.rewards.messages.forEach(function(m) {
          report += '<div class="text-sm text-warm">' + m + '</div>';
        });
      }
      report += '</div>';
    }
  }

  // 修复：随机事件此前在周报中完全不可见（endWeek 返回值被忽略），
  // 选择型事件的效果（applyChoice）也从未被任何按钮调用。
  TownUI._pendingRandomEvent = null;
  if (result.randomEvent) {
    var re = result.randomEvent;
    TownUI._pendingRandomEvent = re;
    report += '<div style="margin:8px 0;padding:10px;background:#141428;border-radius:6px;border:1px solid #4a3a6a;">';
    report += '<div style="font-size:14px;color:#c0a0f0;font-weight:bold;">🎲 ' + re.title + '</div>';
    report += '<p class="text-sm text-warm mt-4">' + re.text + '</p>';
    if (re.autoApplied && re.resultText) {
      report += '<p class="text-sm text-gold mt-4">' + re.resultText + '</p>';
    }
    if (re.needsChoice && re.options) {
      report += '<div class="mt-8" style="display:flex;flex-direction:column;gap:6px;">';
      re.options.forEach(function(opt, oi) {
        report += '<button class="text-11" onclick="TownUI.chooseRandomEvent(' + oi + ')">' + opt.text + '</button>';
      });
      report += '</div>';
    }
    report += '</div>';
  }

  report += '<p class="mt-8 text-sm text-warm-dim">心情: ' + schedule.mood + '/100 | 疲劳: ' + schedule.fatigue + '/100 | 黑暗值: ' + schedule.darkValue + '/150</p>';

  report += '<button class="primary" class="mt-12" onclick="TownUI.showScheduleBoard()">进入下周</button>';
  report += '</div>';

  window.Renderer.setPanel('📰 周报', report);
  window.Renderer.renderStats();
  window.Game.saveGame(0);
};

TownUI.chooseRandomEvent = function(optionIndex) {
  var re = TownUI._pendingRandomEvent;
  if (!re) return;
  var result = window.RandomEvents ? window.RandomEvents.applyChoice(re, optionIndex) : null;
  if (!result) return;
  TownUI._pendingRandomEvent = null;
  window.Game.addLog('🎲 ' + re.title + ' — ' + result.resultText, 'story');
  window.Game.saveGame(0);
  // 重新渲染同一份周报（不再次推进时间）
  if (TownUI._lastWeekResult) TownUI._renderWeekReport(TownUI._lastWeekResult);
  window.Renderer.renderStats();
};

TownUI.showSocialPanel = function() {
  var game = window.Game;
  var currentTown = game.currentTown;
  var townDef = game.getTownDef(currentTown);
  var allNpcKeys = Object.keys(game.npcRelations);
  // 旅行消耗参数
  var TRAVEL_FATIGUE = 8;
  var html = '';

  // ── 城镇切换栏 ──
  var towns = [
    { key: 'ashford', name: '阿什福德村', icon: '🏘' },
    { key: 'boulder', name: '磐石镇', icon: '⛰' },
    { key: 'luminara', name: '辉石城', icon: '🏰' },
    { key: 'capital', name: '王都艾尔德兰', icon: '👑' }
  ];
  html += '<div class="town-travel-bar" style="display:flex;flex-wrap:wrap;gap:4px;margin-bottom:10px;padding:6px;background:#14141e;border-radius:4px;border:1px solid #2a2520;">';
  html += '<span style="font-size:11px;color:#8a7a5a;width:100%;margin-bottom:2px;">📍 当前：' + townDef.icon + ' <b style="color:#f0c060;">' + townDef.name + '</b> （旅行消耗 ' + TRAVEL_FATIGUE + ' 疲劳）</span>';
  towns.forEach(function(t) {
    if (t.key === currentTown) {
      html += '<span style="padding:4px 8px;font-size:11px;background:#2a2010;color:#f0c060;border:1px solid #5a4a20;border-radius:3px;">' + t.icon + ' ' + t.name + '</span>';
    } else if (game.canTravelTo(t.key)) {
      html += '<button onclick="TownUI.doTravel(\'' + t.key + '\')" style="padding:4px 8px;font-size:11px;background:#1a1a24;color:#60c0a0;border:1px solid #2a5a3a;border-radius:3px;cursor:pointer;">' + t.icon + ' ' + t.name + '</button>';
    } else {
      html += '<span style="padding:4px 8px;font-size:11px;opacity:0.4;color:#6a5a5a;border:1px solid #2a2a2a;border-radius:3px;">🔒 ' + t.name + '</span>';
    }
  });
  html += '</div>';

  html += '<div class="panel-subtitle">💬 选择一位同伴互动：</div>';

  // 按当前城镇过滤（companion NPC始终显示）
  var companionKeys = ['elena','mordred','adrian','silverwing'];
  var npcKeys = allNpcKeys.filter(function(nk) {
    var shortKey = (nk.indexOf('npc_') === 0) ? nk.slice(4) : nk;
    if (companionKeys.indexOf(nk) >= 0 || companionKeys.indexOf(shortKey) >= 0) return true;
    var def = window.Config ? window.Config.getById('NpcConfig', nk) : null;
    if (!def || !def.location) return false;
    return def.location === currentTown;
  });

  if (npcKeys.length === 0) {
    html += '<p class="text-muted text-center p-20">暂无认识的NPC。推进剧情将解锁更多社交对象。</p>';
  }

  npcKeys.forEach(function(npcKey) {
    var rel = game.npcRelations[npcKey];
    if (!rel) return;
    var def = window.Config ? window.Config.getById('NpcConfig', npcKey) : null;
    var name = def ? (window.Config.get(def.nameKey) || npcKey) : npcKey;
    var aff = window.NPCRelSys.getAffectionLevel(rel.affection);
    var canInteract = window.NPCRelSys.canInteract(npcKey, game);

    html += '<div class="npc-relation-item" class="list-card">';
    html += '<div>';
    html += '<b>' + name + '</b> <span style="color:' + aff.color + ';font-size:11px;">' + aff.title + ' (' + rel.affection + ')</span>';
    html += '<div style="font-size:10px;color:#6a6a7a;">羁绊: ' + (rel.affinity || 0).toFixed(1) + '</div>';
    html += '</div>';
    html += '<div style="display:flex;gap:4px;">';
    html += '<button onclick="DialogUI.showNpcChoices(\'' + npcKey + '\')" class="text-11">交谈</button>';
    html += '<button ' + (canInteract ? 'onclick="TownUI.showNPCInteractions(\'' + npcKey + '\')"' : 'disabled') + ' class="text-11">互动</button>';
    html += '</div>';
    html += '</div>';
  });

  html += '<div class="text-center mt-10"><button onclick="TownUI.showScheduleBoard()">↩ 返回日程板</button></div>';
  window.Renderer.setPanel('💬 社交', html);
};

TownUI.showNPCInteractions = function(npcKey) {
  var game = window.Game;
  var interactions = window.NPCRelSys.getAvailableInteractions(npcKey, game);
  var def = window.Config ? window.Config.getById('NpcConfig', npcKey) : null;
  var name = def ? (window.Config.get(def.nameKey) || npcKey) : npcKey;
  var rel = window.NPCRelSys.getRelation(npcKey, game);
  var aff = rel ? window.NPCRelSys.getAffectionLevel(rel.affection) : { title: '陌生', color: '#888' };

  var html = '<div class="mb-8">';
  html += '<span style="color:' + aff.color + ';">' + name + '</span> <span class="text-sm text-warm-dim">— ' + aff.title + '</span>';
  html += '</div>';

  if (interactions.length === 0) {
    html += '<p class="text-muted text-center p-20">好感度不足，暂无更多互动选项。</p>';
  }

  interactions.forEach(function(i) {
    // 修复：NPC 互动此前不校验行动力/耐心（按钮恒可点、execute 无条件扣减 → 0 AP 可刷好感、AP/耐心可为负）
    var canDo = game.scheduleState.actionPoints >= (i.costAP || 0) &&
                game.scheduleState.patiencePoints >= (i.costPatience || 0);
    html += '<div class="list-card">';
    html += '<div>';
    html += '<b>' + i.name + '</b> <span class="text-warm-dim text-xs">-' + i.costAP + 'AP -' + i.costPatience + '耐心</span>';
    html += '</div>';
    html += '<button ' + (canDo ? 'onclick="TownUI.executeNPCInteraction(\'' + npcKey + '\', \'' + i.id + '\')"' : 'disabled class="opacity-50"') + '>' + (canDo ? '选择' : '不足') + '</button>';
    html += '</div>';
  });

  html += '<div class="text-center mt-10"><button onclick="TownUI.showSocialPanel()">↩ 返回</button></div>';
  window.Renderer.setPanel('💬 互动选项', html);
};

TownUI.executeNPCInteraction = function(npcKey, interactionId) {
  var result = window.ActivitySys.execute(interactionId, { npcKey: npcKey }, window.Game);
  if (result.success) {
    // 修复：记录本周互动次数（配合 NPCRelSys.canInteract 的每周 2 次上限）
    if (window.NPCRelSys && window.NPCRelSys.recordInteraction) window.NPCRelSys.recordInteraction(npcKey, window.Game);
    var events = window.NPCRelSys.checkRelationEvents(npcKey, window.Game);
    events.forEach(function(e) { window.Game.addLog('💕 ' + e.text, 'npc'); });
    window.Game.saveGame(0);
  }
  TownUI.showSocialPanel();
  window.Renderer.renderStats();
};

TownUI.doTravel = function(townKey) {
  var game = window.Game;
  var schedule = game.scheduleState;
  var TRAVEL_FATIGUE = 8;
  if (schedule.fatigue + TRAVEL_FATIGUE > 100) {
    window.Game.addLog('⚠ 疲劳过高，无法旅行。请先休息。', '');
    return;
  }
  if (!game.travelTo(townKey)) {
    window.Game.addLog('⚠ 无法前往该城镇。', '');
    return;
  }
  schedule.fatigue = Math.min(100, schedule.fatigue + TRAVEL_FATIGUE);
  window.Game.addLog('🚶 旅行消耗了 ' + TRAVEL_FATIGUE + ' 点疲劳。', '');
  // 修复：实际旅行路径此前不写解锁/相遇标记 → met_merlin/met_adrian 永不置位
  TownUI._applyTravelNarrative(townKey);
  window.Game.saveGame(0);
  TownUI.showSocialPanel();
  window.Renderer.renderStats();
};

TownUI._buildResourceBar = function(name, current, max, color, reverse) {
  var pct = Math.min(100, Math.max(0, (current / max * 100))).toFixed(0);
  var barColor = reverse
    ? (current > 80 ? '#c06060' : current > 50 ? '#c0a040' : '#60c060')
    : color;
  return '<div class="resource-bar" style="margin:3px 0;">'
    + '<span class="resource-name" style="font-size:11px;color:#8a7a5a;display:inline-block;width:45px;">' + name + '</span>'
    + '<div class="resource-track" style="display:inline-block;width:120px;height:10px;background:#1a1a2e;border-radius:3px;vertical-align:middle;margin:0 6px;">'
    + '<div class="resource-fill" style="width:' + pct + '%;height:100%;background:' + barColor + ';border-radius:3px;"></div>'
    + '</div>'
    + '<span class="resource-value text-11 text-warm">' + current + '/' + max + '</span>'
    + '</div>';
};
