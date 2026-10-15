// story_ui.js — 故事状态机 UI 播放器
// 修复：StoryEng 返回的节点此前无任何消费方，8 个 StoryGraph/ScenarioGraph JSON 全部失效。
// 本模块负责把节点渲染进对话框区域，点击推进、选择分支、执行 action、接管战斗节点。
// 触发入口：Game.triggerStory（core.js）→ StoryUI.play(node)

window.DRL.register('StoryUI', {
  _active: false,        // 正在播放
  _node: null,           // 当前节点
  _queue: [],            // 战斗中排队的故事节点（战斗结束后 flush）
  _pendingAfterBattle: null, // 战斗节点之后的续播 key
  // 修复：记录上一场胜利击败的敌人 key——故事 battle 节点若对应敌人本场已被击败，
  // 则不再开第二场重复的脚本战（莫德雷德/奈萨里奥二连战），直接续播后续节点。
  _lastDefeatedKeys: null,
  _boundHandler: null,

  play(node) {
    if (!node) return false;
    // 战斗中不插播故事：排队，等战斗结束（battle_ui 调用 flushQueue）
    if (window.BattleSys && window.BattleSys.inBattle) {
      this._queue.push(node);
      return true;
    }
    this._startPlayback(node);
    return true;
  },

  flushQueue() {
    if (window.BattleSys && window.BattleSys.inBattle) return;
    const n = this._queue.shift();
    if (n) this._startPlayback(n);
  },

  // 清空排队的故事节点（逃跑/战败/最终 BOSS 战后使用——不再补播未发生的剧情）
  clearQueue() {
    this._queue = [];
    this._pendingAfterBattle = null;
  },

  resumeAfterBattle() {
    if (window.BattleSys && window.BattleSys.inBattle) return;
    if (this._pendingAfterBattle) {
      const key = this._pendingAfterBattle;
      this._pendingAfterBattle = null;
      this._advance(key);
    } else {
      this.flushQueue();
    }
  },

  end() {
    this._active = false;
    this._node = null;
    this._unbind();
  },

  _startPlayback(node) {
    if (!node) return;
    this._active = true;
    this._node = node;
    this._step(node);
  },

  _step(node) {
    if (!node) { this.end(); return; }
    this._node = node;
    switch (node.type) {
      case 'dialogue':
        this._showText(node);
        break;
      case 'cutscene':
        this._showText(node);
        break;
      case 'action':
        // 立即执行动作并推进
        if (window.StoryEng) window.StoryEng.executeAction(node.action);
        this._advance(node.next);
        break;
      case 'condition': {
        var ok = window.StoryEng ? window.StoryEng.evaluateCondition(node.condition) : true;
        this._advance(ok ? node.trueNode : node.falseNode);
        break;
      }
      case 'branch':
        // 兜底：分支节点无选项时自动推进，避免卡死在无选择的状态
        if (!node.choices || node.choices.length === 0) {
          this._advance(node.next);
        } else {
          this._showChoices(node);
        }
        break;
      case 'battle': {
        // 修复：若该战斗对应的敌人本场已被击败（普通遭遇获胜后 flush 出此节点），
        // 直接续播后续节点，避免莫德雷德/奈萨里奥被迫打第二场重复脚本战。
        var battleKeyMap = { enemy_dark_knight: 'shadow_knight', enemy_dragon_boss: 'netharion', enemy_dark_mage: 'dark_mage' };
        var battleTemplate = battleKeyMap[node.enemyKey] || node.enemyKey;
        if (this._lastDefeatedKeys && this._lastDefeatedKeys.indexOf(battleTemplate) >= 0) {
          this._lastDefeatedKeys = null;
          this._advance(node.next);
          return;
        }
        // 战斗节点：结束剧情，交给战斗系统；胜利后由 battle_ui 调用 resumeAfterBattle 续播
        this._pendingAfterBattle = node.next || null;
        this._active = false;
        this._unbind();
        this._hideChoices();
        if (window.BattleSys && window.BattleSys.startScriptedBattle) {
          var enemy = window.BattleSys.startScriptedBattle(node.enemyKey);
          if (enemy) {
            if (window.Renderer) window.Renderer.setStory('<span class="highlight">' + enemy.name + '</span>出现了！战斗开始！');
            if (window.BattleUI) window.BattleUI.render();
          }
        }
        break;
      }
      case 'end':
        this.end();
        break;
      default:
        this._advance(node.next);
    }
  },

  _advance(nextKey) {
    this._hideChoices();
    if (!nextKey) { this.end(); return; }
    if (!window.StoryEng || !window.StoryEng.activeStory) { this.end(); return; }
    var next = window.StoryEng.advance(nextKey);
    if (!next) { this.end(); return; }
    this._step(next);
  },

  choose(idx) {
    if (!this._active || !this._node || this._node.type !== 'branch') return;
    var choices = this._node.choices || [];
    var choice = choices[idx];
    if (!choice) return;
    this._hideChoices();
    this._advance(choice.next);
  },

  _showText(node) {
    var text = '';
    if (node.textKey) {
      // 先按 DialogueConfig id 解析，再按本地化 key
      if (window.DialogueEng && window.DialogueEng.getDialogue(node.textKey)) {
        text = window.DialogueEng.getText(node.textKey);
      } else {
        text = window.Config ? window.Config.get(node.textKey) : node.textKey;
      }
    } else if (node.text) {
      text = node.text;
    }
    var speaker = '';
    if (node.speaker) {
      if (window.DialogueEng && window.DialogueEng.getSpeaker) {
        var sp = window.DialogueEng.getSpeaker(node.speaker);
        if (sp && sp !== node.speaker) speaker = sp;
      }
      if (!speaker) {
        var npc = window.Config ? window.Config.getById('NpcConfig', node.speaker) : null;
        if (npc && npc.nameKey && window.Config) speaker = window.Config.get(npc.nameKey);
        else speaker = node.speaker;
      }
    }
    var html = speaker ? '<span class="highlight">' + speaker + '</span>' + text : text;
    if (window.Renderer) window.Renderer.setStory(html);
    this._bindAdvance(node.next);
  },

  _showChoices(node) {
    var box = document.getElementById('dialog-choices');
    if (!box) return;
    var html = '';
    (node.choices || []).forEach(function(c, i) {
      var label = window.Config ? window.Config.get(c.textKey) : c.textKey;
      html += '<button class="choice-btn" onclick="window.StoryUI.choose(' + i + ')">' + label + '</button>';
    });
    box.innerHTML = html;
    this._unbind();
  },

  _hideChoices() {
    var box = document.getElementById('dialog-choices');
    if (box) box.innerHTML = '';
  },

  _bindAdvance(nextKey) {
    this._unbind();
    var el = document.getElementById('dialog-box');
    if (!el) return;
    var self = this;
    this._boundHandler = function() { self._advance(nextKey); };
    el.addEventListener('click', this._boundHandler);
    el.style.cursor = 'pointer';
  },

  _unbind() {
    var el = document.getElementById('dialog-box');
    if (el && this._boundHandler) {
      el.removeEventListener('click', this._boundHandler);
      el.style.cursor = '';
    }
    this._boundHandler = null;
  }
});
