// random_events.js — 每周随机事件系统
// 30% + CHA×0.002 触发率，三阶段事件池（新手/中期/后期）

class RandomEvents {

  // ── 触发率 ──────────────────────────
  getTriggerChance(hero) {
    var cha = hero.stats ? (hero.stats.CHA || 0) : 0;
    return 0.30 + cha * 0.002;
  }

  // ── 事件池 ──────────────────────────
  getPool(week) {
    if (week <= 4) return this._tier1Events();
    if (week <= 12) return this._tier2Events();
    return this._tier3Events();
  }

  // Wk1-4: 新手事件（教学导向）
  _tier1Events() {
    return [
      { key: 'elder_training', weight: 15,
        title: '艾伦长老的额外指导',
        text: '艾伦长老在石屋后院的训练场上叫住了你。"里奥，昨天看你挥剑的姿势——还有几处可以改进。"',
        effect: function(hero, game) { hero.stats.STR = Math.min(100, (hero.stats.STR || 0) + 3); },
        resultText: '力量+3'
      },
      { key: 'hidden_chest', weight: 20,
        title: '森林中的隐藏宝箱',
        text: '在低语森林边缘的树洞里，你发现了一个被遗忘的旧木箱——锈迹斑斑的铁锁一碰就碎了。',
        effect: function(hero, game) { hero.gold += 30; },
        resultText: '金币+30'
      },
      { key: 'boar_ambush', weight: 15,
        title: '被野猪偷袭',
        text: '你在森林小径上被一头野猪从灌木丛中冲出来撞倒了——没有受伤，但灰头土脸。',
        effect: function(hero, game) {
          game.scheduleState.mood = Math.max(0, game.scheduleState.mood - 10);
          game.scheduleState.fatigue = Math.min(100, game.scheduleState.fatigue + 5);
        },
        resultText: '心情-10，疲劳+5'
      },
      { key: 'villager_gift', weight: 20,
        title: '村民赠送自制干粮',
        text: '米娅路过时塞给你一个小布袋。"昨天多做了些干粮——你在森林里可能会需要。"',
        effect: function(hero, game) { hero.potions = Math.min(10, (hero.potions || 0) + 2); },
        resultText: '获得2瓶药水'
      },
      { key: 'strange_dream', weight: 15,
        title: '奇怪的梦',
        text: '你梦到了一把剑——剑身上刻着你从未见过的符文。醒来时，其中一枚符文还在你的脑海中发光。',
        effect: function(hero, game) { hero.stats.AGI = Math.min(100, (hero.stats.AGI || 0) + 2); },
        resultText: '想象力+2'
      },
      { key: 'forest_song', weight: 15,
        title: '森林的低语',
        text: '在森林深处，你听到了一阵若有若无的歌声——不是人声，更像是风穿过古代辉石残片的声音。',
        effect: function(hero, game) { hero.stats.WIL = Math.min(100, (hero.stats.WIL || 0) + 2); },
        resultText: '意志+2'
      }
    ];
  }

  // Wk5-12: 中期事件（选择导向）
  _tier2Events() {
    var self = this;
    return [
      { key: 'hans_ore', weight: 15, needsChoice: true,
        title: '铁匠汉斯急需矿石',
        text: '汉斯的矿石库存快用完了。"里奥！帮我个忙——我知道你很忙，但这批矿石不运进来的话，铁匠铺要停工两周。"',
        options: [
          { text: '帮忙搬运矿石', effect: function(hero, game) {
            hero.stats.STR = Math.min(100, (hero.stats.STR || 0) + 2);
            // 修复：npcRelations 的 key 带 npc_ 前缀且条目是对象，原 `game.npcRelations.hans` 恒 undefined
            var hansRel = game.npcRelations ? game.npcRelations['npc_hans'] : null;
            if (hansRel) hansRel.affection = (hansRel.affection || 0) + 3;
          }, resultText: '力量+2，汉斯好感+3' },
          { text: '婉拒——太累了', effect: function(hero, game) {}, resultText: '无事发生' }
        ]
      },
      { key: 'mysterious_traveler', weight: 12,
        title: '神秘旅人',
        text: '旅店里来了一位不寻常的旅人——穿着连帽斗篷，桌上摊开一张画着龙脊峰的地图。他抬头看了你一眼——那双眼睛像看穿了你的全部。',
        effect: function(hero, game) {
          // 修复：原直接置 eastern_wilds_entered=true，会跳过玩家日后合法解锁时的首次进入叙事。
          // 改为记录"线索"标记（不污染 _entered 系列 flag）。
          game.storyState.eastern_wilds_clue = true;
        },
        resultText: '解锁隐藏区域线索：东部荒野'
      },
      { key: 'shadow_surge', weight: 10,
        title: '暗影能量波动',
        text: '一道不自然的紫光从暗影洞窟的方向闪了一下。大地轻轻震颤——然后停止了。本周探索遭遇的敌人会更强，但战利品也更丰厚。',
        effect: function(hero, game) { hero._shadowSurgeWeek = true; },
        resultText: '本周探索奖励×1.5，但敌人更强'
      },
      { key: 'rainy_week', weight: 12,
        title: '大雨封路',
        text: '连续三天暴雨。训练场变成了泥潭——户外训练的效率大幅下降。',
        effect: function(hero, game) { hero._rainyWeek = true; },
        resultText: '本周户外训练效果-30%'
      },
      { key: 'oldethan_story', weight: 10,
        title: '老伊森的预言',
        text: '老伊森坐在井边，罕见地没有说话——只是看着东方的天空。"今晚的星星不对——龙脊峰那边有暗红色的光。不是好兆头。"',
        effect: function(hero, game) {
          hero.stats.WIL = Math.min(100, (hero.stats.WIL || 0) + 1);
          hero.stats.INT = Math.min(100, (hero.stats.INT || 0) + 1);
        },
        resultText: '意志+1，智力+1'
      },
      { key: 'cecilia_song', weight: 10,
        title: '塞西莉亚的歌声',
        text: '黄昏时分，塞西莉亚在旅店大厅里弹起了鲁特琴——唱的是一首关于龙与骑士的老歌。你从没听过——但它让你内心平静。',
        effect: function(hero, game) {
          game.scheduleState.mood = Math.min(100, game.scheduleState.mood + 15);
        },
        resultText: '心情+15'
      },
      { key: 'market_discount', weight: 8,
        title: '集市大甩卖',
        text: '磐石镇的冒险者集市正在进行季度清仓——所有商品八折！',
        effect: function(hero, game) { hero._marketDiscountWeek = true; },
        resultText: '本周商店价格-20%'
      },
      { key: 'wandering_knight', weight: 8, needsChoice: true,
        title: '流浪骑士的请求',
        text: '一个骑着灰马的流浪骑士在村口拦住你。"少年——你可曾见过一条银白色的龙？我在找她。不是为了杀——是为了道歉。"',
        options: [
          { text: '告诉他关于银翼的传闻', effect: function(hero, game) {
            hero.stats.CHA = Math.min(100, (hero.stats.CHA || 0) + 2);
            game.storyState.met_elena = true;
          }, resultText: '魅力+2，艾琳娜传闻解锁' },
          { text: '沉默——你不确定该不该说', effect: function(hero, game) {}, resultText: '无事发生' }
        ]
      },
      { key: 'forest_clearing', weight: 15,
        title: '森林中的辉光',
        text: '在低语森林深处，你碰到了一个发光的蘑菇圈。蘑菇的孢子释放出温热的金色光芒——就像迷你版的辉石。你站了一会儿，感觉身体轻盈了。',
        effect: function(hero, game) {
          game.scheduleState.fatigue = Math.max(0, game.scheduleState.fatigue - 8);
          hero.hp = Math.min(hero.maxHp, hero.hp + 5);
        },
        resultText: '疲劳-8，HP恢复5'
      }
    ];
  }

  // Wk13-20: 后期事件（高压导向）
  _tier3Events() {
    return [
      { key: 'dark_temptation', weight: 12,
        title: '暗影中的低语',
        text: '夜深了——你一个人坐在石屋里。突然炉火变成了暗紫色。一个声音从火焰中传出——低沉而古老。"你累了——不是吗。我可以让你不用再战斗。"',
        effect: function(hero, game) {
          // 已由 EndingSys.temptationWk10/Wk16 处理核心腐蚀逻辑
          // 此处做叙事提示
          game.scheduleState.darkValue = Math.min(150, (game.scheduleState.darkValue || 0) + 8);
        },
        resultText: '黑暗值+8',
        condition: function(hero, game) { return !game.storyState.corruption_final; }
      },
      { key: 'volcano_eruption', weight: 10,
        title: '龙脊峰火山喷发',
        text: '龙脊峰顶喷出了暗红色的岩浆柱——整个磐石镇都能看到。灰烬飘了两天两夜。冒险者公会发出紧急公告：峰顶的危险级别上升。',
        effect: function(hero, game) { hero._volcanoWeek = true; },
        resultText: '本周龙脊峰探索奖励×2，但遭遇危险+50%'
      },
      { key: 'villager_panic', weight: 12, needsChoice: true,
        title: '村民恐慌',
        text: '暗影裂隙的扩张让村民们陷入了恐慌。一群人在旅店门口聚集——有人喊着要逃到更远的镇子去。米娅站在柜台上试图安抚人群。',
        options: [
          { text: '站出来安抚村民（CHA检定）', condition: function(hero) { return (hero.stats.CHA || 0) >= 35; },
            effect: function(hero, game) {
              game.scheduleState.mood = Math.min(100, game.scheduleState.mood + 10);
              hero.stats.CHA = Math.min(100, (hero.stats.CHA || 0) + 2);
            }, resultText: '魅力+2，村民镇定下来（影响结局CG）' },
          { text: '默默离开——你不擅长这种事', effect: function(hero, game) {
            game.scheduleState.mood = Math.max(0, game.scheduleState.mood - 5);
          }, resultText: '心情-5' }
        ]
      },
      { key: 'mordred_dream', weight: 10,
        title: '莫德雷德的梦境',
        text: '你梦到了莫德雷德——那个黑暗骑士。但在梦里他没有面具。他坐在你对面，用一双疲惫的灰色眼睛看着你。"如果你在诅咒之前遇到我——我们可能会是朋友。"',
        effect: function(hero, game) {
          hero.stats.WIL = Math.min(100, (hero.stats.WIL || 0) + 2);
          game.storyState.mordred_dream = true;
        },
        resultText: '意志+2（WIL检定后获得诅咒真相线索）',
        condition: function(hero, game) { return game.storyState.defeated_mordred; }
      },
      { key: 'elena_warning', weight: 10,
        title: '艾琳娜的预感',
        text: '艾琳娜找到你——她的银发在晚风中微微发光。"里奥——我昨晚感受到了一道非常强的暗影波动。不是从龙脊峰——是从更远的地方。有人在召唤什么东西。"',
        effect: function(hero, game) {
          hero.stats.INT = Math.min(100, (hero.stats.INT || 0) + 1);
        },
        resultText: '智力+1，暗影议会线索推进',
        condition: function(hero, game) { return game.storyState.met_elena; }
      },
      { key: 'merlin_scroll', weight: 8,
        title: '梅林的古卷',
        text: '梅林在整理图书馆时发现了一卷被尘封的羊皮纸——上面记载了一种古代封印术的核心公式。"里奥——这可能是我们对付裂隙的最后一张牌。"',
        effect: function(hero, game) {
          hero.stats.INT = Math.min(100, (hero.stats.INT || 0) + 3);
          game.storyState.ancient_text_read = (game.storyState.ancient_text_read || 0) + 1;
        },
        resultText: '智力+3，古代文献+1',
        condition: function(hero, game) { return game.storyState.met_merlin; }
      },
      { key: 'allens_letter', weight: 8,
        title: '艾伦长老的信',
        text: '艾伦长老托人送来一封信——他的手已经写不动字了，所以信是口述的。信的最后一行写着："里奥——不要为我的离开悲伤。我唯一的遗憾是看不到你成为英雄的那一天。但我知道——你已经准备好了。"',
        effect: function(hero, game) {
          game.scheduleState.mood = Math.min(100, game.scheduleState.mood + 5);
          hero.stats.WIL = Math.min(100, (hero.stats.WIL || 0) + 3);
        },
        resultText: '意志+3，心情+5',
        condition: function(hero, game) { return game.storyState.allen_sacrificed; }
      },
      { key: 'silver_wing_sighting', weight: 8,
        title: '银翼的守护',
        text: '你在龙脊峰的山腰看到了银翼——那条银白色的巨龙。她在云层中盘旋——巨大的翅膀在日光下折射出彩虹。她低头看了你一眼。然后向山顶飞去——风在她身后散开。',
        effect: function(hero, game) {
          hero.blessingStacks = Math.min(99, (hero.blessingStacks || 0) + 5);
        },
        resultText: '女神祝福+5层',
        condition: function(hero, game) { return game.storyState.elsa_blessing; }
      }
    ];
  }

  // ── 事件执行 ──────────────────────────

  /** 尝试触发事件。返回 null 或 { title, text, options?, resultText? } */
  tryTrigger(game) {
    var hero = game.hero;
    var week = game.scheduleState.totalWeeks;
    var chance = this.getTriggerChance(hero);
    if (Math.random() > chance) return null;

    var pool = this.getPool(week);
    // 过滤条件事件
    var candidates = [];
    for (var i = 0; i < pool.length; i++) {
      var evt = pool[i];
      if (evt.condition && !evt.condition(hero, game)) continue;
      var w = evt.weight || 10;
      for (var j = 0; j < w; j++) candidates.push(i);
    }
    if (candidates.length === 0) return null;

    var picked = pool[candidates[Math.floor(Math.random() * candidates.length)]];
    var result = {
      title: picked.title,
      text: picked.text,
      needsChoice: !!picked.needsChoice,
      options: picked.options || null
    };

    // 无选择的事件自动执行
    if (!picked.needsChoice && picked.effect) {
      picked.effect(hero, game);
      result.resultText = picked.resultText || '';
      result.autoApplied = true;
    }

    result._eventRef = picked;
    return result;
  }

  /** 执行玩家选择 */
  applyChoice(eventResult, optionIndex) {
    var picked = eventResult._eventRef;
    if (!picked || !picked.options) return null;
    var opt = picked.options[optionIndex];
    if (!opt) return null;
    // 检查选项条件
    if (opt.condition) {
      var hero = window.Game.hero;
      if (!opt.condition(hero, window.Game)) return null;
    }
    if (opt.effect) opt.effect(window.Game.hero, window.Game);
    // 修复：标记事件已消费——此前 needsChoice 恒为 true，周报重渲染会再次生成选项按钮，
    // 玩家可无限重复点击同一选项刷取属性/金币。
    eventResult.needsChoice = false;
    return { resultText: opt.resultText || '' };
  }
}

DRL.register('RandomEvents', new RandomEvents());
