// town_schedule.js — 城镇养成模式：日程面板 + 活动分类/执行 + 周结算 + 随机事件
//（阶段 2.6 从 town_ui.js 拆出；原样搬运，方法均为 TownUI 属性赋值，无对象字面体手术）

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

// ── 资源条渲染（仅日程面板使用，随块拆出） ──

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
