// story_engine.js — 状态机故事引擎
// JSON定义的状态机节点图解析和执行
// 节点类型: dialogue/branch/action/condition/battle/cutscene/end

class StoryEngine {
  constructor() {
    this.stories = {};
    this.activeStory = null;
    this.currentNode = null;
    this.flags = {};
    this.pendingTriggers = [];
  }

  async loadAll() {
    const storyKeys = ['story_prologue', 'story_forest', 'story_cavern', 'story_peak', 'story_epilogue'];
    const scenarioKeys = ['scenario_elena', 'scenario_dream', 'scenario_shop_hero_blade'];

    for (const key of [...storyKeys, ...scenarioKeys]) {
      this.stories[key] = await this._loadStory(key);
    }
  }

  async _loadStory(key) {
    const cfg = window.Config;
    if (!cfg) return null;

    // Config keys are the JSON filenames (PascalCase), not the story keys.
    // Map story key → config table key.
    const keyMap = {
      'story_prologue': 'Story_Prophecy',
      'story_forest': 'Story_Forest',
      'story_cavern': 'Story_Cavern',
      'story_peak': 'Story_Peak',
      'story_epilogue': 'Story_Epilogue',
      'scenario_elena': 'Scenario_Elena',
      'scenario_dream': 'Scenario_Dream',
      'scenario_shop_hero_blade': 'Scenario_Shop'
    };

    const configKey = keyMap[key] || key;
    // Config is stored as {tableName: {id: {data}}}, use getById to get the inner object
    let story = cfg.getById(configKey, key);
    return story || null;
  }

  setFlag(key, value = true) {
    // 收敛：剧情 flag 的唯一写入口是 GameCore.setFlag（core.js），
    // 这里不再直接改 storyState，确保 flag 变更必定广播 flag_set 事件。
    if (window.Game && typeof window.Game.setFlag === 'function') {
      window.Game.setFlag(key, value);
    } else if (window.Game && window.Game.storyState) {
      window.Game.storyState[key] = value;
    }
    this.flags[key] = value;
  }

  getFlag(key) {
    return (window.Game && window.Game.storyState && window.Game.storyState[key]) || this.flags[key] || false;
  }

  hasFlag(key) {
    return !!(this.getFlag(key));
  }

  startStory(storyKey) {
    const story = this.stories[storyKey];
    if (!story) return null;
    this.activeStory = story;
    this.currentNode = story.nodes[story.startNode];
    return this.currentNode;
  }

  triggerByType(triggerType, context = {}) {
    const parts = triggerType.split('|');
    const type = parts[0];
    const param = parts[1] || '';
    const subParam = parts[2] || '';

    // 运行时敌人 key（模板 key）与 Story 数据中 EnemyConfig id 的别名映射
    // 修复：shadow_whelp 是"暗影幼龙"（磐石矿道 BOSS），原错配为 enemy_dark_mage →
    // 击败幼龙会误播"击败泽拉斯"剧情；真正的洞窟暗影法师模板 key 是 dark_mage。
    const enemyAliases = {
      shadow_knight: 'enemy_dark_knight',
      netharion: 'enemy_dragon_boss',
      dark_mage: 'enemy_dark_mage'
    };

    switch (type) {
      case 'game_start':
        return this.startStory('story_prologue');
      case 'zone_enter':
        if (subParam === 'first' && !this.hasFlag(param + '_entered')) {
          // 修复：只保留真实存在的故事（原 map 引用 6 个从未加载的故事 key）
          const storyMap = { woods: 'story_forest', cavern: 'story_cavern', peak: 'story_peak' };
          return this.startStory(storyMap[param]);
        }
        // 修复：'zone_enter|x|repeat' 此前无处理 → Scenario_Elena 永不触发。
        // 按场景 triggerType + triggerCondition 全库匹配。
        return this._findScenarioByTrigger(triggerType);
      case 'level_up': {
        var n = this._findMidNodeByTrigger('level_up|' + param);
        return n;
      }
      case 'enemy_defeated': {
        // 修复：原按 node_defeat_{param} 命名查找，与数据中的 triggerType 完全对不上；
        // 改为按 triggerType 全库扫描，并支持模板 key → EnemyConfig id 别名。
        var d = this._findMidNodeByTrigger('enemy_defeated|' + param);
        if (!d && enemyAliases[param]) d = this._findMidNodeByTrigger('enemy_defeated|' + enemyAliases[param]);
        return d;
      }
      case 'enemy_encounter': {
        var e = this._findMidNodeByTrigger('enemy_encounter|' + param);
        if (!e && enemyAliases[param]) e = this._findMidNodeByTrigger('enemy_encounter|' + enemyAliases[param]);
        return e;
      }
      case 'flag_set':
        if (param === 'game_completed') return this.startStory('story_epilogue');
        break;
      case 'item_purchased': {
        // 修复：购买回调传的是装备 inner key（weapon_hero_blade），数据里是表 id（weapon_4）——两者都接受
        var matched = param === 'weapon_4';
        if (!matched && window.Config) {
          var w4 = window.Config.getById('WeaponConfig', 'weapon_4');
          if (w4 && w4.key === param) matched = true;
        }
        if (matched) return this.startStory('scenario_shop_hero_blade');
        return this._findScenarioByTrigger(triggerType);
      }
      case 'inn_rest':
        // 修复：场景触发条件（triggerCondition，含 flag|forest_entered|random|0.4）此前被忽略，
        // 只按随机数硬触发；现在统一走场景匹配（条件不满足则 null）
        return this._findScenarioByTrigger(triggerType);
      case 'achievement':
        // 修复：Story_Forest 的 node_clear_forest（triggerType: achievement|forest_clear）
        // 此前无任何处理分支也无调用点 → 森林清剿叙事链不可达
        return this._findMidNodeByTrigger('achievement|' + param);
    }
    return null;
  }

  _findMidNode(midKey) {
    if (!this.activeStory || !this.activeStory.midNodes) return null;
    const midNode = this.activeStory.midNodes['node_' + midKey];
    if (midNode) {
      this.currentNode = midNode;
      return midNode;
    }
    return null;
  }

  // 修复：跨所有已加载故事按 triggerType 查找 midNode（原实现只在 activeStory 里找，
  // 而 activeStory 平时为 null → 升级/击败敌人的剧情节点永远无法触发）
  _findMidNodeByTrigger(triggerStr) {
    for (const storyKey in this.stories) {
      const story = this.stories[storyKey];
      if (!story || !story.midNodes) continue;
      for (const nid in story.midNodes) {
        const node = story.midNodes[nid];
        if (node && node.triggerType === triggerStr) {
          this.activeStory = story;
          this.currentNode = node;
          return node;
        }
      }
    }
    return null;
  }

  // 按场景（Scenario）的 triggerType + triggerCondition 匹配并启动。
  // 修复：triggerCondition 字段此前无任何消费方，Scenario_Elena/Dream 的前置条件与随机率全部失效。
  _findScenarioByTrigger(triggerType) {
    const parts = String(triggerType || '').split('|');
    const type = parts[0];
    const param = parts[1] || '';
    const subParam = parts[2] || '';
    for (const key in this.stories) {
      const s = this.stories[key];
      if (!s || !s.triggerType) continue;
      const stParts = String(s.triggerType).split('|');
      if (stParts[0] !== type) continue;
      if (stParts[1] !== undefined && stParts[1] !== param) continue;
      if (stParts[2] !== undefined && stParts[2] !== subParam) continue;
      if (!this.evaluateCondition(s.triggerCondition)) continue;
      return this.startStory(key);
    }
    return null;
  }

  evaluateCondition(conditionStr) {
    if (!conditionStr) return true;
    const parts = conditionStr.split('|');
    let result = true;
    // Iterate in pairs: [cmd, arg, cmd, arg, ...]
    for (let i = 0; i < parts.length; i += 2) {
      const cmd = parts[i];
      const arg = parts[i + 1] || '';
      if (cmd === 'flag') {
        result = result && this.hasFlag(arg);
      } else if (cmd === 'not_flag') {
        result = result && !this.hasFlag(arg);
      } else if (cmd === 'random') {
        result = result && Math.random() < parseFloat(arg);
      }
    }
    return result;
  }

  getCurrentNode() {
    return this.currentNode;
  }

  advance(nextKey) {
    if (!this.activeStory) return null;
    const allNodes = { ...this.activeStory.nodes, ...(this.activeStory.midNodes || {}) };
    const next = allNodes[nextKey];
    if (next) {
      this.currentNode = next;
      return next;
    }
    return null;
  }

  executeAction(actionStr) {
    if (!actionStr) return;
    let storyTensionChanged = false;
    const actions = actionStr.split('|');
    let i = 0;
    while (i < actions.length) {
      const cmd = actions[i++];
      switch (cmd) {
        case 'set_flag':
          const flag = actions[i++];
          this.setFlag(flag);
          // 关键剧情标志 → 提升故事张力
          if (['allen_sacrificed', 'edmond_sacrificed', 'shadow_council_exposed',
               'game_completed', 'netharion_purified', 'obtained_hero_blade',
               'blade_awakened', 'dragon_contract'].includes(flag)) {
            storyTensionChanged = true;
            if (window.AudioSys) window.AudioSys.setParam('storyTension', 0.8);
          }
          break;
        case 'set_quest':
          if (window.Game) window.Game.updateQuest ? window.Game.updateQuest(actions[i++]) : null;
          break;
        case 'unlock_zone':
          this.setFlag('zone_' + actions[i++] + '_unlocked');
          break;
        case 'give_item':
          const itemKey = actions[i++];
          if (window.Game && window.Game.hero) {
            if (itemKey.startsWith('weapon_')) {
              const weapon = window.Config.getByKey('WeaponConfig', itemKey);
              if (weapon) window.Game.hero.weapon = weapon;
            }
          }
          break;
        case 'achieve':
          if (window.AchieveSys) window.AchieveSys.earn(actions[i++]);
          break;
        case 'set_dialogue':
          i++; // Skip
          break;
        default:
          break;
      }
    }
    // 剧情执行完毕后，延迟重置张力（但如果设置了关键flag则保持高张力状态）
    if (!storyTensionChanged && window.AudioSys) {
      setTimeout(() => {
        if (window.AudioSys) window.AudioSys.setParam('storyTension', 0);
      }, 3000);
    }
  }

  isNodeType(node, type) {
    return node && node.type === type;
  }
}

DRL.register('StoryEng', new StoryEngine());
