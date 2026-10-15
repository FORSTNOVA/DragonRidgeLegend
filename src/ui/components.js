// components.js — 可复用UI组件
// HP条、技能标签、日志条目、浮动伤害数字

class UIComponents {
  showFloat(parentEl, text, cls) {
    if (!parentEl) return;
    const el = document.createElement('span');
    el.className = 'float-text ' + cls;
    el.textContent = text;
    el.style.left = (25 + Math.random() * 55) + '%';
    el.style.top = (15 + Math.random() * 35) + '%';
    if (!parentEl.style.position || parentEl.style.position === 'static') {
      parentEl.style.position = 'relative';
    }
    parentEl.appendChild(el);
    setTimeout(() => el.remove(), 1300);
  }

  shake(element) {
    if (!element) return;
    element.classList.add('shake');
    setTimeout(() => element.classList.remove('shake'), 500);
  }

  showSaveIndicator() {
    const ind = document.getElementById('save-indicator');
    if (!ind) return;
    ind.classList.add('show');
    setTimeout(() => ind.classList.remove('show'), 1500);
  }

  buildHpBar(current, max, extraClasses = '') {
    const pct = Math.max(0, (current / max * 100)).toFixed(0);
    return '<div class="hp-bar-outer"><div class="hp-bar-inner ' + extraClasses +
      '" style="width:' + pct + '%;"></div></div>';
  }

  buildXpBar(current, needed) {
    const pct = (current / needed * 100).toFixed(0);
    return '<div class="xp-bar-outer"><div class="xp-bar-inner" style="width:' + pct + '%;"></div></div>';
  }

  buildSkillTags(hero, skillSys) {
    if (!skillSys) return '';
    var html = '';

    // 从 SkillSys 获取所有技能定义（含内置）
    // 修复：原传 hero.level（数字）→ getActiveSkills 取 .skills 恒 undefined，返回空数组
    var allSkills = skillSys.getActiveSkills ? skillSys.getActiveSkills(hero) : {};
    var skillDefs = {};
    for (var i = 0; i < allSkills.length; i++) {
      var k = allSkills[i];
      if (typeof k === 'string') {
        var def = skillSys.getSkillDef(k);
        if (def) skillDefs[k] = def;
      }
    }

    // 也包含 Config 表中的技能
    var tableSkills = window.Config ? window.Config.getTable('SkillConfig') : {};
    for (var ck in tableSkills) {
      if (!skillDefs[ck]) {
        skillDefs[ck] = tableSkills[ck];
      }
    }

    for (var key in skillDefs) {
      def = skillDefs[key];
      var state = skillSys.getSkillState(key, hero);
      var name = (def ? (window.Config ? window.Config.get(def.nameKey) : def.name || def.key || key) : key);

      if (!state.unlocked) {
        html += '<span class="skill-tag locked">🔒 ' + name + '(Lv.' + state.required + '解锁)</span>';
      } else if (!state.learned) {
        html += '<span class="skill-tag locked">' + name + '(Lv.' + (def.unlockLevel || '?') + ')</span>';
      } else if (state.onCooldown) {
        html += '<span class="skill-tag cooldown">' + name + '(冷却:' + state.remaining + ')</span>';
      } else {
        html += '<span class="skill-tag ready" onclick="window.UI.useSkill(\'' + key + '\')">' + name + '</span>';
      }
    }
    return html;
  }

  buildPassiveTags(hero, skillSys) {
    if (!hero || !hero.passives || hero.passives.length === 0) return '';
    if (!skillSys) return '';
    var html = '<div style="margin-top:4px;font-size:10px;color:#8a7a5a;">🛡 被动技能：';
    for (var i = 0; i < hero.passives.length; i++) {
      var def = skillSys.getSkillDef(hero.passives[i]);
      var name = def ? (window.Config ? window.Config.get(def.nameKey) : def.name || hero.passives[i]) : hero.passives[i];
      html += '<span class="passive-tag" style="display:inline-block;margin:2px;padding:2px 6px;background:#151520;border-radius:3px;border:1px solid #3a3028;">' + name + '</span>';
    }
    html += '</div>';
    return html;
  }

  buildTalentTags(hero, skillSys) {
    if (!hero || !hero.talents || hero.talents.length === 0) return '';
    if (!skillSys) return '';
    var html = '<div style="margin-top:4px;font-size:10px;color:#c0a060;">⭐ 天赋：';
    for (var i = 0; i < hero.talents.length; i++) {
      var node = skillSys.getTalentNode(hero.talents[i]);
      if (node) {
        html += '<span class="passive-tag" style="display:inline-block;margin:2px;padding:2px 6px;background:#151520;border-radius:3px;border:1px solid #5a4a20;">' + node.name + '</span>';
      }
    }
    html += '</div>';
    return html;
  }

  buildStatusBadges(badges) {
    if (!badges || badges.length === 0) return '';
    return '<div class="status-icons">' +
      badges.map(b => '<span class="status-badge status-' + b.type + '">' + b.key + '</span>').join('') +
      '</div>';
  }

  buildLogEntries(logs) {
    if (!logs || logs.length === 0) return '';
    return logs.map(l =>
      '<div class="log-entry ' + (l.cls || '') + '">' + l.msg + '</div>'
    ).join('');
  }

  buildNpcDialogue(npcName, text, npcKey) {
    // 使用精灵系统获取NPC图标（优先真实立绘，降级 emoji）
    let iconHtml = '';
    if (npcKey && window.SpriteSys) {
      if (window.SpriteSys.hasPortrait(npcKey)) {
        const url = window.SpriteSys.getPortraitUrl(npcKey);
        iconHtml = '<span class="npc-icon" style="display:inline-block;width:28px;height:28px;border-radius:50%;background:#1a1410 url(\'' + url + '\') center/cover;margin-right:6px;vertical-align:middle;border:1.5px solid #5a4a30;"></span>';
      } else {
        const sprite = window.SpriteSys.getNpcIcon(npcKey);
        iconHtml = '<span class="npc-icon" style="font-size:20px;margin-right:4px;vertical-align:middle;' + (sprite.css || '') + '">' + sprite.emoji + '</span>';
      }
    }
    return '<div class="npc-dialogue">' + iconHtml + '<span class="npc-name">' + npcName + '：</span>"' + text + '"</div>';
  }

  buildQuestPanel(name, desc) {
    return '<div class="quest-panel"><span class="q-title">📜 主线任务：</span>' +
      '<span class="q-desc">' + desc + '</span></div>';
  }
}

DRL.register('Components', new UIComponents());
