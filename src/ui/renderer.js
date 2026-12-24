// renderer.js — 主渲染调度器
// 管理场景切换、UI元素更新

class Renderer {
  constructor() {
    this.currentScene = 'town';
    this._bound = false;
  }

  // ── 事件订阅（渐进解耦）──────────────────────────────
  // 背景：renderStats 原有 44 处直接调用点，全部是"状态变了→重画顶栏"的重复逻辑。
  // 改为订阅后，新增的写入方只需 emit，无需再手动调 renderStats。
  //
  // 设计取舍：**不删除既有 44 处调用点**。那些调用点多在"面板整体重渲染"路径上，
  // 语义是重画整个面板而非仅刷新状态栏，事件驱动无法完全替代。
  // 此处只做**增量订阅**——GameCore.notifyHeroChange 广播时自动补一次状态栏刷新，
  // 相当于给遗漏的写入点兜底，同时让新代码可以完全事件驱动。
  //
  // 去重：_lastStatsSig 记录上次渲染的状态签名，签名未变则跳过重绘，
  // 避免战斗中高频 emit 造成无谓 DOM 操作。
  bindEvents() {
    if (this._bound || !window.Events) return;
    this._bound = true;
    var self = this;

    var onHeroChange = function() { self._refreshStatsIfChanged(); };
    window.Events.on('hero_changed', onHeroChange);
    window.Events.on('hp_changed', onHeroChange);
    window.Events.on('gold_changed', onHeroChange);
    window.Events.on('xp_changed', onHeroChange);
    window.Events.on('level_changed', onHeroChange);

    // 剧情 flag 变化可能影响区域解锁/任务显示，状态栏需同步
    window.Events.on('flag_set', function() { self._refreshStatsIfChanged(); });
  }

  _statsSignature() {
    var game = window.Game;
    if (!game || !game.hero) return '';
    var h = game.hero;
    var s = game.scheduleState;
    return [
      h.level, h.hp, h.maxHp, h.xp, h.gold, h.potions,
      h.weapon ? (h.weapon.key || '') : '-',
      h.armor ? (h.armor.key || '') : '-',
      h.atkBuff || 0, h.defBuff || 0,
      game.currentTown,
      s ? s.week + '/' + s.month + '/' + s.year + '/' + s.season + '/' + s.actionPoints + '/' + s.mood : ''
    ].join('|');
  }

  _refreshStatsIfChanged() {
    if (!window.Game || !window.Game.hero) return;
    // 标题画面/过场时不刷状态栏——此时状态栏不可见，重绘无意义
    var gameEl = document.getElementById('game');
    if (gameEl && gameEl.style.display === 'none') return;

    var sig = this._statsSignature();
    if (sig === this._lastStatsSig) return;
    this._lastStatsSig = sig;
    this.renderStats();
  }

  renderStats() {
    const game = window.Game;
    if (!game || !game.hero) return;

    const hero = game.hero;
    const lvlSys = window.LevelSys;

    // 主角头像：按等级档位切换立绘
    var avatarEl = document.getElementById('char-avatar');
    if (avatarEl && window.SpriteSys && window.SpriteSys.hasPortrait('npc_rio')) {
      var avatarIcon = avatarEl.querySelector('.avatar-icon');
      if (avatarIcon) {
        var heroPortraitUrl = window.SpriteSys.getHeroPortrait(hero.level);
        avatarIcon.dataset.portrait = '1';
        avatarIcon.textContent = '';
        avatarIcon.style.cssText = 'display:inline-block;width:56px;height:56px;border-radius:50%;background:#1a1410 url(\'' + heroPortraitUrl + '\') center/cover;border:2px solid ' + (hero.level >= 16 ? '#f0c060' : hero.level >= 11 ? '#c0a060' : '#5a4a30') + ';box-shadow:0 0 ' + (hero.level >= 16 ? '12px rgba(240,192,96,0.4)' : '10px rgba(240,192,96,0.25)') + ';';
      }
    }

    // 等级 & 称号
    document.getElementById('lvl').textContent = hero.level;
    document.getElementById('title').textContent = lvlSys ? lvlSys.getTitleForLevel(hero.level) : '冒险者';

    // HP
    document.getElementById('hp-text').textContent = hero.hp + '/' + hero.maxHp;
    const hpPct = hero.hp / hero.maxHp;
    document.getElementById('hp-bar').style.width = (hpPct * 100) + '%';

    // 低HP濒死效果 — 红色画面边缘压暗
    if (window.VfxSys) {
      window.VfxSys.setVignette(hpPct <= 0.3);
    }

    // XP
    const needed = lvlSys ? lvlSys.xpNeeded(hero.level) : 50;
    document.getElementById('xp-text').textContent = hero.xp + '/' + needed;
    document.getElementById('xp-bar').style.width = (hero.xp / needed * 100) + '%';

    // 战斗属性
    const atk = window.BattleSys ? window.BattleSys.getHeroAtk(hero) : hero.baseAtk;
    document.getElementById('atk').textContent = atk + (hero.atkBuff > 0 ? ' ⬆' : '');

    const def = window.BattleSys ? window.BattleSys.getHeroDef(hero) : hero.baseDef;
    document.getElementById('def').textContent = def;

    // 暴击率 & 闪避率
    if (window.LevelSys) {
      var critRate = window.LevelSys.getCritRate(hero);
      var dodgeRate = window.LevelSys.getDodgeRate(hero);
      var critEl = document.getElementById('crit-rate');
      var dodgeEl = document.getElementById('dodge-rate');
      if (critEl) critEl.textContent = (critRate * 100).toFixed(1);
      if (dodgeEl) dodgeEl.textContent = (dodgeRate * 100).toFixed(1);
    }

    // 顶部资源
    document.getElementById('top-gold').textContent = '💰 ' + hero.gold;

    // 顶部信息
    var town = game.getTownDef(game.currentTown);
    document.getElementById('top-location').textContent = town.icon + ' ' + town.name;

    // 时间 & 行动力
    if (game.scheduleMode && game.scheduleState) {
      var s = game.scheduleState;
      var seasonIcons = { spring: '🌸', summer: '☀', autumn: '🍂', winter: '❄' };
      document.getElementById('top-time').textContent =
        window.TimeSys.getWeekDisplay(s) + ' ' + (seasonIcons[s.season] || '');
      document.getElementById('top-ap').textContent = '⚡ ' + s.actionPoints;

      var moodEmoji = s.mood >= 80 ? '😄' : s.mood >= 50 ? '😊' : s.mood >= 30 ? '😐' : '😞';
      document.getElementById('top-mood').textContent = moodEmoji;
    }

    // 装备（含精灵图标）
    var weaponName = hero.weapon ?
      (window.Config ? window.Config.get(hero.weapon.nameKey) : hero.weapon.name || hero.weapon.key) : '拳头';
    var weaponBonus = hero.weapon ? ' (+' + (parseInt(hero.weapon.atkBonus) || hero.weapon.atk || 0) + ' 攻)' : '';
    var armorName = hero.armor ?
      (window.Config ? window.Config.get(hero.armor.nameKey) : hero.armor.name || hero.armor.key) : '破布衣';
    var armorBonus = hero.armor ? ' (+' + (parseInt(hero.armor.defBonus) || hero.armor.def || 0) + ' 防)' : '';

    // 使用精灵系统图标（武器优先真实图标）
    var weaponIcon = '', armorIcon = '';
    if (window.SpriteSys && hero.weapon) {
      var wKey = hero.weapon.key || '';
      var wi = window.SpriteSys.getWeaponIcon(wKey);
      if (window.SpriteSys._hasWeaponImage && window.SpriteSys._hasWeaponImage(wKey)) {
        var wUrl = window.SpriteSys.imagePath + 'weapons/' + wKey + '.png?v=20260808';
        weaponIcon = '<span style="display:inline-block;width:22px;height:22px;background:url(\'' + wUrl + '\') center/contain;vertical-align:middle;margin-right:2px;"></span>';
      } else {
        weaponIcon = '<span style="' + (wi.css || '') + '">' + wi.emoji + '</span> ';
      }
    }
    if (window.SpriteSys && hero.armor) {
      var aKey = hero.armor.key || '';
      var ai = window.SpriteSys.getArmorIcon(aKey);
      if (window.SpriteSys._hasArmorImage && window.SpriteSys._hasArmorImage(aKey)) {
        var aUrl = window.SpriteSys.imagePath + 'weapons/' + aKey + '.png?v=20260808';
        armorIcon = '<span style="display:inline-block;width:22px;height:22px;background:url(\'' + aUrl + '\') center/contain;vertical-align:middle;margin-right:2px;"></span>';
      } else {
        armorIcon = '<span style="' + (ai.css || '') + '">' + ai.emoji + '</span> ';
      }
    }

    document.getElementById('equip').innerHTML =
      '武器：' + weaponIcon + weaponName + weaponBonus + ' | 防具：' + armorIcon + armorName + armorBonus + ' | 药水：' + hero.potions;

    // 六维属性
    if (hero.stats) {
      document.getElementById('stat-str').textContent = (hero.stats.STR || 0).toFixed(1);
      document.getElementById('stat-int').textContent = (hero.stats.INT || 0).toFixed(1);
      document.getElementById('stat-cha').textContent = (hero.stats.CHA || 0).toFixed(1);
      document.getElementById('stat-phy').textContent = (hero.stats.CON || 0).toFixed(1);
      document.getElementById('stat-emo').textContent = (hero.stats.WIL || 0).toFixed(1);
      document.getElementById('stat-img').textContent = (hero.stats.AGI || 0).toFixed(1);
    }

    // 被动技能
    var charStats = document.getElementById('char-stats');
    var passiveEl = document.getElementById('passive-indicator');
    var passiveHtml = window.Components.buildPassiveTags(hero, window.SkillSys);
    if (passiveHtml) {
      if (!passiveEl) {
        passiveEl = document.createElement('div');
        passiveEl.id = 'passive-indicator';
        passiveEl.style.cssText = 'text-align:center;font-size:10px;padding:4px 0;border-top:1px solid rgba(58,48,40,0.4);margin-top:2px;';
        charStats.parentNode.insertBefore(passiveEl, charStats.nextSibling);
      }
      passiveEl.innerHTML = passiveHtml;
    } else if (passiveEl) {
      passiveEl.remove();
    }

    // 天赋标签
    var talentEl = document.getElementById('talent-indicator');
    var talentHtml = window.Components.buildTalentTags(hero, window.SkillSys);
    if (talentHtml) {
      if (!talentEl) {
        talentEl = document.createElement('div');
        talentEl.id = 'talent-indicator';
        talentEl.style.cssText = 'text-align:center;font-size:10px;padding:4px 0;border-top:1px solid rgba(192,160,96,0.3);margin-top:2px;';
        charStats.parentNode.insertBefore(talentEl, charStats.nextSibling);
      }
      talentEl.innerHTML = talentHtml;
    } else if (talentEl) {
      talentEl.remove();
    }

    // 祝福指示器
    var blessEl = document.getElementById('blessing-indicator');
    if (hero.blessingStacks > 0) {
      if (!blessEl) {
        blessEl = document.createElement('div');
        blessEl.id = 'blessing-indicator';
        blessEl.style.cssText = 'text-align:center;font-size:10px;color:#f0c060;padding:4px 0;border-top:1px solid rgba(240,192,96,0.2);margin-top:2px;';
        charStats.parentNode.insertBefore(blessEl, charStats.nextSibling);
      }
      blessEl.textContent = '✨ 祝福 ×' + hero.blessingStacks + '（攻击+10%）';
    } else if (blessEl) {
      blessEl.remove();
    }

    // 日志
    document.getElementById('log').innerHTML = window.Components.buildLogEntries(game.getLog());
  }

  setPanel(title, html) {
    if (window.DRL && window.DRL.PreactUI && typeof window.DRL.PreactUI.unmountPreactPanel === 'function') {
      window.DRL.PreactUI.unmountPreactPanel();
    }
    document.getElementById('panel-title').textContent = title;
    document.getElementById('action-content').innerHTML = html;
  }

  mountComponent(title, vnode) {
    if (window.DRL && window.DRL.PreactUI && typeof window.DRL.PreactUI.mountPreactPanel === 'function') {
      return window.DRL.PreactUI.mountPreactPanel(title, vnode, 'action-content');
    }
    return false;
  }

  setStory(html) {
    var speakerEl = document.getElementById('dialog-speaker');
    var textEl = document.getElementById('dialog-text');
    // 对话推进音效（仅当内容变化）
    if (html && html !== this._lastStoryHtml && window.AudioSys) {
      window.AudioSys.playSfx('sfx_ui_tab');
    }
    this._lastStoryHtml = html;
    var match = html.match(/^<span class="highlight">([^<]+)<\/span>/);
    if (match) {
      var speakerName = match[1];
      speakerEl.textContent = speakerName;
      // NPC 对话微妙音色暗示
      if (window.AudioSys && speakerName) {
        window.AudioSys.playDialogueTone(speakerName);
      }
      textEl.innerHTML = html;

      // NPC头像匹配（通过名字反查npc key）
      if (window.SpriteSys) {
        var npcKey = this._matchNpcKey(speakerName);
        if (npcKey) {
          var sprite = window.SpriteSys.getNpcIcon(npcKey);
          var portraitEl = document.getElementById('dialog-portrait');
          if (!portraitEl) {
            portraitEl = document.createElement('span');
            portraitEl.id = 'dialog-portrait';
            speakerEl.parentNode.insertBefore(portraitEl, speakerEl);
          }
          // 优先使用真实立绘，否则降级 emoji
          if (window.SpriteSys.hasPortrait(npcKey)) {
            portraitEl.textContent = '';
            var url = window.SpriteSys.getPortraitUrl(npcKey);
            portraitEl.style.cssText = 'display:inline-block;width:36px;height:36px;border-radius:50%;background:#1a1410 url(\'' + url + '\') center/cover;margin-right:6px;vertical-align:middle;border:2px solid #5a4a30;box-shadow:0 0 6px rgba(240,192,96,0.2);';
          } else {
            portraitEl.textContent = sprite.emoji;
            portraitEl.style.cssText = 'font-size:28px;margin-right:6px;vertical-align:middle;' + (sprite.css || '');
          }
        }
      }
    } else {
      speakerEl.textContent = '';
      textEl.innerHTML = html;
      portraitEl = document.getElementById('dialog-portrait');
      if (portraitEl) portraitEl.textContent = '';
    }
  }

  _matchNpcKey(name) {
    var map = {
      // 阿什福德村
      '艾伦长老': 'npc_elder_allen', '汉斯': 'npc_hans', '铁匠汉斯': 'npc_hans',
      '玛莎': 'npc_martha', '老板娘玛莎': 'npc_martha',
      '米娅': 'npc_mia', '面包师米娅': 'npc_mia',
      '老汤姆': 'npc_old_tom', '加雷斯': 'npc_gareth',
      // 低语森林
      '莉莉安': 'npc_lilian', '巫医莉莉安': 'npc_lilian',
      // 磐石镇
      '老伊森': 'npc_oldethan', '说书人老伊森': 'npc_oldethan',
      '艾尔莎': 'npc_elsa', '女祭司艾尔莎': 'npc_elsa',
      '赛德': 'npc_said', '守备队长赛德': 'npc_said',
      '加里克': 'npc_garrick', '铁匠加里克': 'npc_garrick',
      '莱拉': 'npc_lyra', '歌女莱拉': 'npc_lyra',
      '铁心': 'npc_ironheart', '矮人铁心': 'npc_ironheart',
      // 辉石城
      '伊莎贝尔': 'npc_isabel', '艾琳娜': 'npc_elena', '莫德雷德': 'npc_mordred',
      '卢修斯': 'npc_lucius', '大祭司卢修斯': 'npc_lucius',
      '厄内斯特': 'npc_ernest', '龙族学者欧内斯特': 'npc_ernest', '欧内斯特': 'npc_ernest',
      '艾拉拉': 'npc_elara', '艾拉拉教师': 'npc_elara',
      '塞拉斯': 'npc_silas', '商队护卫塞拉斯': 'npc_silas',
      '塞西莉亚': 'npc_cecilia', '吟游诗人塞西莉亚': 'npc_cecilia',
      '梅林': 'npc_merlin', '梅林院长': 'npc_merlin',
      '艾德蒙': 'npc_edmond', '艾德蒙团长': 'npc_edmond',
      // 王都
      '克劳': 'npc_crow', '情报商人乌鸦': 'npc_crow', '乌鸦': 'npc_crow',
      '奥古斯都': 'npc_augustus', '大主教奥古斯都': 'npc_augustus',
      '塞拉': 'npc_sera', '女将军塞拉': 'npc_sera',
      '艾薇': 'npc_ivy', '精灵艾薇': 'npc_ivy',
      '艾德里安': 'npc_adrian', '艾德里安王子': 'npc_adrian',
      '卡珊德拉': 'npc_cassandra', '卡珊德拉先知': 'npc_cassandra',
      '加百列': 'npc_gabriel', '圣骑士长加布里埃尔': 'npc_gabriel', '加布里埃尔': 'npc_gabriel',
      '奥托': 'npc_otto', '财务大臣奥托': 'npc_otto',
      '奥德温国王': 'npc_king_ordwin', '奥尔德温三世': 'npc_king_ordwin',
      '雷纳德': 'npc_reynard', '雷金纳德': 'npc_reynard', '圣骑士雷纳德': 'npc_reynard',
      '克劳德': 'npc_klaude',
      '里奥': 'npc_rio' // 主角专属立绘
    };
    return map[name] || null;
  }

  setScene(sceneClass) {
    var area = document.getElementById('scene-area');
    if (area) {
      area.className = 'scene-' + (sceneClass || 'town');
      // 场景切换淡入
      area.classList.remove('scene-fade-in');
      void area.offsetWidth; // 强制回流重置动画
      area.classList.add('scene-fade-in');
      setTimeout(() => area.classList.remove('scene-fade-in'), 500);
    }
    this.currentScene = sceneClass || 'town';
    // Canvas 场景背景
    if (window.SceneBg) window.SceneBg.setScene(sceneClass || 'town');
    // 混响联动
    if (window.AudioSys) {
      const reverbMap = {
        'town': 'outdoor', 'shop': 'indoor', 'inn': 'indoor',
        'boss': 'cave', 'battle': 'hall',
        'forest': 'outdoor', 'cavern': 'cave', 'ruins': 'ruins',
        'peak': 'peak', 'underground': 'cave', 'palace': 'hall',
        'academy': 'hall', 'guild': 'hall', 'goddess': 'hall'
      };
      window.AudioSys.setReverb(reverbMap[sceneClass] || 'outdoor');
    }
  }

  updateSceneContent(html) {
    var content = document.getElementById('scene-content');
    if (content) content.innerHTML = html;
  }

  updateQuest(desc) {
    var el = document.getElementById('quest-desc');
    if (el) el.textContent = desc || '';
  }

  async refresh() {
    this.renderStats();
  }

  showDialogChoices(choices) {
    var container = document.getElementById('dialog-choices');
    if (!container) return;
    container.style.display = 'block';
    var hero = window.Game ? window.Game.hero : null;
    // 按 priority 降序排列
    choices = choices.slice().sort(function(a, b) { return (b.priority || 0) - (a.priority || 0); });
    var html = '';
    for (var i = 0; i < choices.length; i++) {
      var c = choices[i];
      var met = true;
      var condText = '';
      // 支持旧格式 condition: {stat, threshold}
      if (c.condition && hero) {
        var statVal = hero.stats ? (hero.stats[c.condition.stat] || 0) : 0;
        met = statVal >= c.condition.threshold;
        var statName = { STR:'力量', INT:'智力', CHA:'魅力', CON:'体质', WIL:'意志', AGI:'敏捷' }[c.condition.stat] || c.condition.stat;
        condText = ' [需' + statName + '≥' + c.condition.threshold + ']';
      }
      // 支持新格式 attr_min: {STR: 20, CHA: 15}
      if (c.attr_min && hero) {
        met = true;
        var condTexts = [];
        for (var stat in c.attr_min) {
          var val = hero.stats ? (hero.stats[stat] || 0) : 0;
          if (val < c.attr_min[stat]) met = false;
          var sName = { STR:'力量', INT:'智力', CHA:'魅力', CON:'体质', WIL:'意志', AGI:'敏捷' }[stat] || stat;
          condTexts.push(sName + '≥' + c.attr_min[stat]);
        }
        condText = ' [需' + condTexts.join('，') + ']';
      }
      html += '<button class="dialog-choice-btn' + (met ? '' : ' locked') + '" onclick="window.UI.selectDialogChoice(\'' + c.id + '\')">' + c.text + '<span class="choice-condition">' + condText + '</span></button>';
    }
    html += '<button class="dialog-choice-btn" onclick="window.UI.closeDialogChoices()" style="border-color:#555;">离开</button>';
    container.innerHTML = html;
  }

  hideDialogChoices() {
    var container = document.getElementById('dialog-choices');
    if (container) { container.style.display = 'none'; container.innerHTML = ''; }
  }
}

DRL.register('Renderer', new Renderer());

if (window.Events) {
  window.Events.on('quest:updated', function() {
    var q = window.Game && window.Game.currentQuest;
    if (!q || !window.Renderer) return;
    window.Renderer.updateQuest(q.desc || q.name || '');
  });
}
