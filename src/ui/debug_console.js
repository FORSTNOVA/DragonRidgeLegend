// debug_console.js — 调试控制台（按 ~ 键打开）
// 用法：游戏运行中按 ~ → 输入命令 → Enter

(function() {
  var _panel = null, _input = null, _visible = false;

  var COMMANDS = {
    help: function() { return '命令: stats gold flags level heal fatigue mood battle event events eval'; },
    stats: function() {
      var h = window.Game.hero;
      if (!h) return 'No hero';
      var s = h.stats;
      return 'Lv.' + h.level + ' HP:' + h.hp + '/' + h.maxHp + ' Gold:' + h.gold + '\n' +
        'STR:' + (s.STR||0).toFixed(1) + ' AGI:' + (s.AGI||0).toFixed(1) + ' CON:' + (s.CON||0).toFixed(1) +
        ' INT:' + (s.INT||0).toFixed(1) + ' CHA:' + (s.CHA||0).toFixed(1) + ' WIL:' + (s.WIL||0).toFixed(1);
    },
    flags: function() {
      var fs = window.Game.storyState;
      if (!fs) return 'No storyState';
      var list = [];
      for (var k in fs) { if (fs[k]) list.push(k); }
      return list.length + ' flags: ' + list.join(', ');
    },
    gold: function(v) {
      if (!window.Game.hero) return 'No hero';
      if (v) { window.Game.hero.gold += parseInt(v); return 'Gold +' + v + ' = ' + window.Game.hero.gold; }
      return 'Gold: ' + window.Game.hero.gold;
    },
    level: function(v) {
      if (!window.Game.hero) return 'No hero';
      var lv = parseInt(v) || 0;
      if (lv > 0) { window.Game.hero.level = lv; window.Game.hero.hp = window.Game.hero.maxHp; return 'Level set to ' + lv; }
      return 'Level: ' + window.Game.hero.level;
    },
    heal: function() {
      if (!window.Game.hero) return 'No hero';
      window.Game.hero.hp = window.Game.hero.maxHp;
      return 'Full HP: ' + window.Game.hero.hp;
    },
    fatigue: function(v) {
      var s = window.Game.scheduleState;
      if (!s) return 'No schedule';
      if (v) { s.fatigue = Math.max(0, parseInt(v)); return 'Fatigue set to ' + s.fatigue; }
      return 'Fatigue: ' + s.fatigue + ' Mood: ' + s.mood;
    },
    mood: function(v) {
      var s = window.Game.scheduleState;
      if (!s) return 'No schedule';
      if (v) { s.mood = Math.max(0, Math.min(100, parseInt(v))); return 'Mood set to ' + s.mood; }
      return 'Mood: ' + s.mood;
    },
    events: function(arg) {
      if (!window.Events) return 'EventBus not loaded';
      if (arg === 'debug') { window.Events.setDebug(!window.Events._logEvents); return '事件流打印: ' + (window.Events._logEvents ? 'ON' : 'OFF'); }
      if (arg === 'warn') { window.Events.setWarnNoListener(!window.Events._warnNoListener); return '无监听器告警: ' + (window.Events._warnNoListener ? 'ON' : 'OFF'); }
      if (arg === 'reset') { window.Events.resetStats(); return '事件统计已重置'; }
      var list = window.Events.listEvents();
      var result = [];
      for (var e in list) { result.push(e + '(' + list[e] + ')'); }
      var s = window.Events.stats();
      var noL = [];
      for (var n in s.noListener) { noL.push(n + '×' + s.noListener[n]); }
      return (result.length ? '订阅: ' + result.join(', ') : '无活跃订阅') +
        '\n无监听器发射: ' + (noL.length ? noL.join(', ') : '(无)') +
        '\n(events debug / events warn / events reset 切换)';
    },
    battle: function(zone) {
      if (!zone) return 'Usage: battle woods|cavern|peak';
      window.Game.triggerStory('zone_enter|' + zone + '|first');
      return 'Forcing encounter in ' + zone + '...';
    },
    eval: function(code) {
      try { var r = window.eval(code); return String(r); } catch(e) { return 'Error: ' + e.message; }
    },
    endgame: function() {
      if (!window.Game.storyState) return 'No storyState';
      window.Game.storyState.game_completed = true;
      window.Game.triggerStory('flag_set|game_completed');
      return 'Game completed flag set.';
    }
  };

  function createPanel() {
    if (_panel) return;
    _panel = document.createElement('div');
    _panel.id = 'debug-console';
    _panel.style.cssText = 'position:fixed;bottom:0;left:0;right:0;z-index:9999;background:rgba(10,10,20,0.95);border-top:2px solid #f0c060;padding:8px;display:none;font-family:monospace;';
    // 修复：此前只能靠 Esc 关闭（不可发现）；加可见关闭按钮
    var closeBtn = document.createElement('button');
    closeBtn.textContent = '✕ 关闭 (Esc)';
    closeBtn.style.cssText = 'position:absolute;top:-26px;right:8px;background:rgba(10,10,20,0.9);color:#f0c060;border:1px solid #f0c060;padding:2px 8px;font-size:11px;cursor:pointer;font-family:monospace;';
    closeBtn.onclick = hide;
    _panel.appendChild(closeBtn);
    _input = document.createElement('input');
    _input.style.cssText = 'width:100%;background:#0a0a14;color:#f0c060;border:1px solid #5a4a30;padding:8px 12px;font-size:14px;font-family:monospace;outline:none;';
    _input.placeholder = '> 输入命令 (help 查看列表) ...';
    _input.onkeydown = function(e) {
      if (e.key === 'Enter') { executeCmd(_input.value); _input.value = ''; }
      if (e.key === 'Escape') { hide(); }
    };
    _panel.appendChild(_input);
    document.body.appendChild(_panel);
  }

  function executeCmd(raw) {
    var parts = raw.trim().split(/\s+/);
    var cmd = parts[0].toLowerCase();
    var args = parts.slice(1);
    var handler = COMMANDS[cmd];
    var result = handler ? handler.apply(null, args) : 'Unknown command: ' + cmd + ' (try "help")';
    showResult(result);
  }

  function showResult(text) {
    var el = document.createElement('div');
    el.style.cssText = 'color:#c0c0c0;padding:4px 0;font-size:12px;white-space:pre-wrap;border-bottom:1px solid rgba(90,80,50,0.3);';
    el.textContent = text;
    _panel.insertBefore(el, _input);
    if (_panel.children.length > 8) _panel.removeChild(_panel.firstChild);
  }

  function show() { if (!_panel) createPanel(); _panel.style.display = 'block'; _input.focus(); _visible = true; }
  function hide() { if (_panel) { _panel.style.display = 'none'; _visible = false; } }

  // 修复（2026-10-10 审查 P2）：调试台随生产包发布，玩家按 ` 键即可改金币/强制触发剧情。
  // 现在打包版默认禁用；开发环境（未打包）与 --devtools 启动不受影响。
  function isEnabled() {
    if (!window.__isPackaged) return true;       // 开发环境
    return !!window.__debugMode;                  // 打包版需 --devtools 显式启用
  }

  document.addEventListener('keydown', function(e) {
    if (e.key === '`' || e.key === '~') {
      e.preventDefault();
      if (!isEnabled()) return;
      _visible ? hide() : show();
    }
  });
})();
