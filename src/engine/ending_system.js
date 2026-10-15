// ending_system.js — 叙事Flag + 结局判定系统
// 管理16个叙事标记、暗蚀诱惑事件、6结局优先级算法

class EndingSystem {

  // ── Flag 定义 ──────────────────────────
  FLAG_DEFS = {
    // Ch1 选择点：剑 vs 书
    focus_sword:      { stage: 1, desc: '选择了剑之道' },
    focus_scholar:    { stage: 1, desc: '选择了书之道' },
    // Ch2 选择点：信任莫德雷德的警告
    trusted_mordred:  { stage: 2, desc: '信任了莫德雷德的警告' },
    // Ch3 选择点：救村子 vs 追龙
    saved_village:    { stage: 3, desc: '选择留下来救村子' },
    pursued_dragon:   { stage: 3, desc: '选择追击暗影龙' },
    // 暗蚀标记（Wk10 / Wk16 / Ch4 三阶段）
    corruption_1:     { stage: 4, desc: '第一道暗蚀——Wk10' },
    corruption_2:     { stage: 4, desc: '第二道暗蚀——Wk16' },
    corruption_final: { stage: 4, desc: '最终暗蚀——Ch4深渊抉择' },
    // Ch5 最终选择
    final_destroy:    { stage: 5, desc: '最终选择：毁灭' },
    final_absorb:     { stage: 5, desc: '最终选择：吞噬' },
    final_purify:     { stage: 5, desc: '最终选择：净化' },
    // 状态标记
    exam_failed_A:    { stage: 0, desc: 'A级考核未通过' },
    dragon_defeated:  { stage: 0, desc: '奈萨里奥已被击败' },
    // 角色线推进
    hans_line_stage4:    { stage: 0, desc: '汉斯线第4阶段' },
    mordred_line_stage4: { stage: 0, desc: '莫德雷德线第4阶段' },
    eileen_line_stage3:  { stage: 0, desc: '艾琳线第3阶段' },
  };

  // ── 暗蚀判定 ──────────────────────────
  isCorrupted(flags) {
    return !!(flags.corruption_final || (flags.corruption_1 && flags.corruption_2));
  }

  // ── 暗蚀诱惑事件 ──────────────────────

  /** Wk10 暗蚀诱惑——英雄在梦中听到低语 */
  temptationWk10(hero, flags) {
    if (flags.corruption_1) return { resisted: true, auto: false, msg: '' };
    // WIL >= 60 自动抵抗
    var wil = hero.stats ? hero.stats.WIL : 0;
    if (wil >= 60) {
      flags.corruption_1 = false;
      return { resisted: true, auto: true,
        msg: '你的意志足够坚定——梦中的低语在你醒来时便消散了。你没有给它任何回应。' };
    }
    return { resisted: false, needChoice: true };
  }

  /** Wk16 暗蚀诱惑——暗影议会通过裂隙直接传话 */
  temptationWk16(hero, flags) {
    if (flags.corruption_2) return { resisted: true, auto: false, msg: '' };
    // 修复：Wk10 已堕落 → Wk16 无需再抵抗（原条件 `corruption_1 && corruption_2`
    // 被上一行的提前 return 挡住，永远不可达）
    if (flags.corruption_1) return { resisted: false, alreadyCorrupted: true };
    var wil = hero.stats ? hero.stats.WIL : 0;
    if (wil >= 60) {
      flags.corruption_2 = false;
      return { resisted: true, auto: true,
        msg: '暗影的诱惑再次袭来——但你心中那一丝光亮没有被遮蔽。你听见了，但你没有动摇。' };
    }
    return { resisted: false, needChoice: true };
  }

  /** Ch4 最终暗蚀——在深渊裂隙前，奈萨里奥的暗影面发出邀请 */
  temptationFinal(hero, flags) {
    if (flags.corruption_final) return { resisted: true, auto: false, msg: '' };
    var wil = hero.stats ? hero.stats.WIL : 0;
    if (wil >= 60) {
      flags.corruption_final = false;
      return { resisted: true, auto: true,
        msg: '深渊的声音咆哮着——但你的意志如钢铁般坚不可摧。暗影无法吞噬你——因为你的心中没有给它留位置。' };
    }
    return { resisted: false, needChoice: true };
  }

  /** 玩家选择接受暗蚀 */
  acceptCorruption(flags, stage) {
    if (stage === 1) flags.corruption_1 = true;
    if (stage === 2) flags.corruption_2 = true;
    if (stage === 'final') flags.corruption_final = true;
  }

  // ── 结局判定（优先级降序） ────────────

  /** 返回结局 key 和元数据 */
  resolveEnding(flags, hero) {
    var corrupted = this.isCorrupted(flags);
    var hasFinalChoice = flags.final_destroy || flags.final_absorb || flags.final_purify;

    // 1. 堕落结局：被暗蚀吞噬 + 选择吞噬力量
    if (corrupted && flags.final_absorb) {
      return this._ending('ending_corruption');
    }

    // 2. 牺牲结局：未被腐蚀 + 选择毁灭裂隙
    if (!corrupted && flags.final_destroy) {
      return this._ending('ending_sacrifice');
    }

    // 3. 净化结局：未被腐蚀 + 选择净化
    if (!corrupted && flags.final_purify) {
      return this._ending('ending_purification');
    }

    // 4. 隐士·剑：走剑道 + 未做最终选择（或没有触发最终选择）
    if (flags.focus_sword && !hasFinalChoice) {
      return this._ending('ending_hermit_sword');
    }

    // 5. 隐士·智：走书道 + 未做最终选择
    if (flags.focus_scholar && !hasFinalChoice) {
      return this._ending('ending_hermit_wisdom');
    }

    // 6. 凡人结局：默认fallback
    return this._ending('ending_mortal');
  }

  _ending(key) {
    var defs = {
      ending_corruption: {
        name: '暗影龙王',
        key: 'ending_corruption',
        desc: '你吞噬了奈萨里奥的暗影之力——成为了新的暗影龙王。裂隙没有关闭，但它在你的意志下不再扩张。世界得以存续——代价是你的灵魂永远被暗影束缚。',
        cg: 'corruption',
        tier: 'dark'
      },
      ending_sacrifice: {
        name: '传承之光',
        key: 'ending_sacrifice',
        desc: '你毁灭了裂隙——也毁灭了自己。但在最后的光芒中，英雄之刃碎裂成十二道辉光，散入艾尔德兰的每一个角落。下一个勇者——不再需要等三百年。',
        cg: 'sacrifice',
        tier: 'golden'
      },
      ending_purification: {
        name: '龙之契约',
        key: 'ending_purification',
        desc: '你净化了奈萨里奥。暗影魔龙恢复了真名与荣耀——作为艾尔德兰的守护者，它与你缔结了永恒的契约。裂隙不再扩张，光明重归大地。',
        cg: 'purification',
        tier: 'golden'
      },
      ending_hermit_sword: {
        name: '剑圣归隐',
        key: 'ending_hermit_sword',
        desc: '你击败了奈萨里奥——但你没有触及裂隙的本质。你选择了放下剑，回到东方的山间隐修。传说仍在，但讲述的是那个"来过、胜过、然后走了"的剑士。',
        cg: 'hermit_sword',
        tier: 'neutral'
      },
      ending_hermit_wisdom: {
        name: '贤者之书',
        key: 'ending_hermit_wisdom',
        desc: '你用智慧而非蛮力解决了裂隙的扩张——通过古代文献中的封印术。世界得救了，但没有人知道是你做的。你在图书馆的角落里度过了余生——写了十二本关于暗影与龙的书。',
        cg: 'hermit_wisdom',
        tier: 'neutral'
      },
      ending_mortal: {
        name: '平凡之路',
        key: 'ending_mortal',
        desc: '你击败了魔龙——但旅途到此为止。没有英雄式的结局，没有传说的续写。你回到阿什福德村，在黄昏中望着远山。世界记住了你——但你不属于传说。',
        cg: 'mortal',
        tier: 'neutral'
      }
    };
    return defs[key] || defs['ending_mortal'];
  }

  // ── 结局CG内容（供UI调用） ────────────

  getEndingContent(endingKey) {
    var contents = {
      ending_corruption: {
        title: '暗影龙王',
        subtitle: '你成为了自己曾想毁灭的存在',
        sceneText: '奈萨里奥的暗影之力涌入你的身体——不是侵蚀，是<span class="text-gold">臣服</span>。<br><br>裂隙没有关闭。但它不再扩张——因为现在，它听从你的意志。<br><br>在艾尔德兰的每一个村庄里，人们抬头看到的不再是日光——是永恒的金色暮光。他们不知道发生了什么。只知道暗影龙不再来了。<br><br>在深渊的王座上，你睁开了眼睛——一只金色，一只暗红。<br><br><span class="text-red">传说没有结束。它只是换了一个名字。</span>',
        vfx: { flash: 'rgba(80,20,100,0.5)', shake: 8, particles: 'shadow' }
      },
      ending_sacrifice: {
        title: '传承之光',
        subtitle: '一人之死，换一界之生',
        sceneText: '裂隙在你面前崩塌——连同你自己。<br><br>但在最后一瞬间，英雄之刃碎成了十二道辉光——射向艾尔德兰的十二个方向。<br><br>在阿什福德村，一个孩子捡起了落在地上的辉光碎片——它还在发着金黄色的光。和三百年前塞尔瓦托的那把剑——一模一样的光。<br><br>艾伦长老在最后一刻看到了天空中的十二道光芒。他笑了——然后永远闭上了眼睛。<br><br><span class="text-gold">你不是第一个勇者。但你是最后一个——因为从现在起，每一个人都是勇者。</span>',
        vfx: { flash: 'rgba(240,200,100,0.4)', shake: 6, particles: 'golden' }
      },
      ending_purification: {
        title: '龙之契约',
        subtitle: '三百年的暗影——终结于理解而非毁灭',
        sceneText: '奈萨里奥低下头——那头曾经不可一世的暗影魔龙——在你面前屈膝了。<br><br>不是臣服于力量——是臣服于<span class="text-gold">一个人在看到全部黑暗后仍选择不放弃他的仁慈</span>。<br><br>"我的真名——奈萨里奥·辉翼——我已经三百年没有说起过了。"<br><br>龙背上——暗晶全部碎裂。新的鳞片生长出来——不是暗红，是金辉色。<br><br>裂隙没有关闭——但在奈萨里奥的守护下，它永远不会再扩张。他将在山巅值守——直到世界不再需要守护者。<br><br><span class="text-gold">传说成真了。但不是以任何人预料的方式。</span>',
        vfx: { flash: 'rgba(240,200,100,0.3)', shake: 4, particles: 'golden' }
      },
      ending_hermit_sword: {
        title: '剑圣归隐',
        subtitle: '有些传说不需要被讲述',
        sceneText: '你击败了奈萨里奥——剑技臻至化境。<br><br>但击败魔龙之后，你看着崩塌的裂隙——和手中的剑——问了自己一个问题：<br><br>"然后呢？"<br><br>你选择了离开。回到东方的山间——那个塞尔瓦托也曾经修行过的地方。你不再战斗——只是每天清晨拔剑千次，然后坐在瀑布旁看水流。<br><br>偶尔有冒险者找上门来——"请剑圣出山！"<br><br>你告诉他们：<br><br><span class="text-gold">"传说已经结束了。我只是一个喜欢剑的老头。"</span>',
        vfx: { flash: 'rgba(200,200,220,0.2)', shake: 2, particles: 'spark' }
      },
      ending_hermit_wisdom: {
        title: '贤者之书',
        subtitle: '真正的力量在于理解——而非征服',
        sceneText: '你没有正面击败奈萨里奥——你<span class="text-gold">理解</span>了他。<br><br>通过古代龙语文献、辉光石的共鸣频率、以及塞尔瓦托留下的笔记——你找到了一种封印术，一种不需要杀死任何人就能停止裂隙扩张的方法。<br><br>封印成功的那一刻——没有光柱冲天，没有金色祥云。只有一本合上的书。<br><br>你回到图书馆，写了一辈子。十二本关于暗影与龙的书——每一本都比上一本更薄。因为你知道得越多，需要写的越少。<br><br>最后一本的最后一页只有一行字：<br><br><span class="text-gold">"他们以为勇者必须握剑。但剑只能切开——不能理解。"</span>',
        vfx: { flash: 'rgba(180,200,220,0.2)', shake: 1, particles: 'spark' }
      },
      ending_mortal: {
        title: '平凡之路',
        subtitle: '传说属于世界——但生活属于你',
        sceneText: '你击败了奈萨里奥。世界安全了。你回到了阿什福德村。<br><br>没有金色祥云，没有龙啸天际。只是一个普通的黄昏——和任何一天一样。<br><br>艾伦长老已经不在了。但村子还在——孩子还在跑，面包房还在烤面包。这就是你战斗的原因——不是为了让传说记住你，而是<span class="text-gold">让这些普通的黄昏继续发生</span>。<br><br>你坐在村口的长椅上——那把曾经和艾伦一起坐过的长椅——看着远山。<br><br>有人问："你是那个击败魔龙的人吗？"<br><br>你说："我只是一个路过的冒险者。"<br><br>然后你笑了——因为这就是你想要的全部。',
        vfx: { flash: 'rgba(220,180,140,0.2)', shake: 1, particles: 'spark' }
      }
    };
    return contents[endingKey] || contents['ending_mortal'];
  }

  // ── 在 newGame 时初始化所有叙事Flag ──
  initFlags(flags) {
    for (var key in this.FLAG_DEFS) {
      if (!(key in flags)) flags[key] = false;
    }
  }
}

DRL.register('EndingSys', new EndingSystem());
