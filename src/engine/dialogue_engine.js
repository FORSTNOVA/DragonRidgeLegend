// dialogue_engine.js — YarnSpinner式分支对话引擎（扩展版：20+NPC）
// 基于小说《龙脊传说》完整人物谱系

class DialogueEngine {
  constructor() {
    this.activeDialogue = null;
    this.dialogueDefs = {};
  }

  async loadAll() {
    this.dialogueDefs = window.Config ? window.Config.getTable('DialogueConfig') : {};
  }

  getDialogue(dialogueKey) {
    return this.dialogueDefs[dialogueKey] || null;
  }

  getText(dialogueKey) {
    const def = this.getDialogue(dialogueKey);
    if (!def) return dialogueKey;
    return window.Config ? window.Config.get(def.textKey) : dialogueKey;
  }

  getSpeaker(dialogueKey) {
    const def = this.getDialogue(dialogueKey);
    if (!def) return '???';
    const npcKey = def.speakerKey;
    if (npcKey === 'narrator') return '';
    const npc = window.Config ? window.Config.getById('NpcConfig', npcKey) : null;
    return npc ? (window.Config.get(npc.nameKey) || npcKey) : this._getHardcodedNpcName(npcKey);
  }

  _getHardcodedNpcName(key) {
    const names = {
      'npc_elder_allen': '艾伦长老', 'npc_hans': '铁匠汉斯', 'npc_martha': '老板娘玛莎',
      'npc_elena': '艾琳娜', 'npc_mordred': '莫德雷德', 'npc_isabel': '伊莎贝尔',
      'npc_merlin': '梅林院长', 'npc_edmond': '艾德蒙团长', 'npc_adrian': '艾德里安王子',
      'npc_cassandra': '卡珊德拉先知', 'npc_silas': '赛德', 'npc_lyra': '莱拉',
      'npc_mia': '米娅', 'npc_old_tom': '老汤姆', 'npc_gareth': '加雷斯',
      'npc_garrick': '加里克', 'npc_elara': '艾拉拉', 'npc_king_ordwin': '奥尔德温三世',
      'npc_reynard': '雷金纳德', 'npc_klaude': '克劳德', 'npc_otto': '奥托',
      'npc_netharion': '奈萨里奥', 'npc_void_voice': '虚空之声', 'npc_silverwing': '银翼',
      'npc_lilian': '巫医莉莉安', 'npc_oldethan': '说书人老伊森', 'npc_elsa': '女祭司艾尔莎',
      'npc_said': '守备队长赛德', 'npc_lucius': '大祭司卢修斯', 'npc_crow': '情报商人乌鸦',
      'npc_ernest': '龙族学者欧内斯特', 'npc_cecilia': '吟游诗人塞西莉亚',
      'npc_augustus': '大主教奥古斯都', 'npc_sera': '女将军塞拉',
      'npc_ironheart': '矮人铁心', 'npc_ivy': '精灵艾薇', 'npc_gabriel': '圣骑士长加布里埃尔'
    };
    return names[key] || key;
  }

  getChoices(node) {
    if (!node || node.type !== 'branch') return [];
    const choices = node.choices || [];
    return choices.map(c => ({
      text: window.Config ? window.Config.get(c.textKey) : c.textKey,
      next: c.next, condition: c.condition || ''
    }));
  }

  // ── 艾伦长老（elder_allen） ─────────────────
  getElderQuote(hero, flags) {
    if (flags.allen_sacrificed) return '他的石屋还开着门。地下密室的辉石还亮着。英雄之刃还在石台上——等下一个从这片村子里走出来的少年。';
    if (flags.netharion_purified && !flags.allen_sacrificed) return '你做到了，里奥。你不仅是英雄的后裔——你是属于你自己的英雄。';
    if (flags.game_completed) return '孩子……你已经不需要我的指引了。去成为你想成为的人吧。';
    if (flags.dragon_contract) return '龙之契约——三百年了。银翼选择了你。你知道这意味着什么——奈萨里奥不是你的敌人。他是被暗影吞噬的守护者。';
    if (flags.blade_awakened) return '英雄之刃醒了。我能看到——剑身上的龙纹在流动。它认可了你。不是因为你姓塞尔瓦托——是因为你值得。';
    if (flags.obtained_hero_blade) return '这把剑——曾是初代勇者塞尔瓦托的佩剑。代代相传，只为等一个能唤醒它的人。它选择了你，里奥。';
    if (hero.level >= 6) return '磐石镇的冒险者公会已经发来了邀请。去吧——更大的世界在等着你。但记住：英雄不在于力量的大小，而是面对恐惧时是否依然选择前进。';
    if (hero.level >= 4) return '暗影洞窟中隐藏着黑暗力量的源头。我年轻时曾去过那里——但我没能进入最深处。也许你能做到。记住——真正的勇气不是不害怕，而是带着恐惧依然前行。';
    if (hero.level >= 2) return '我能看到你身上的变化。每一次战斗都在磨砺你的灵魂。你已经不再是那个只会挥舞木棍的少年了。继续前进吧。';
    return '英雄不在于力量的大小，而在于面对恐惧时是否依然选择前进。准备好了吗，里奥？';
  }

  // ── 铁匠汉斯（hans） ────────────────────────
  getHansGreeting(hero, flags) {
    if (flags.obtained_hero_blade) return '这把剑……我在爷爷的图纸上见过它的素描。三百年前的工艺——现在的铁匠没人能打得出来。你知道这意味着什么吗小子？';
    if (flags.blade_awakened) return '天哪——剑在发光！这不是我打的任何一把剑能做到的！小子你到底是什么人？';
    if (hero.level >= 6) return '磐石镇的铁匠加里克是我师兄——他那边有更好的装备。不过在那之前，先看看我给你准备的！';
    if (hero.level >= 4) return '天哪小子，你简直脱胎换骨了！要不要看看我最好的装备？';
    return '好武器能救你的命！别在装备上省钱，小子！';
  }

  // ── 玛莎老板娘（martha） ────────────────────
  getMarthaGreeting(hero) {
    if (hero.hp < hero.maxHp * 0.5) return '天哪，你身上的伤口！快进来歇歇！我给你热一碗炖汤。';
    if (hero.level >= 8) return '我当年也想去当冒险者来着——后来觉得还是开旅店踏实。不过每次看到你这样年轻人从门口走出去的时候，我还是会想——如果当年我也去了呢？';
    return '累了吧孩子？来，坐下喝碗热汤。安息野猪旅店——村里最好的歇脚地方。';
  }

  // ── 艾琳娜（elena） ─────────────────────────
  getElenaGreeting(flags, hero) {
    if (flags.netharion_purified) return '泪我送上去的。银翼说你在山顶上没有把命印全部顶住——你留了一半。因为你需要留另一半。';
    if (flags.dragon_contract) return '我能感觉到——你心口的契印和我手上的追踪印记在共鸣。银翼选择了你，里奥。我从一开始就知道她会的。';
    if (flags.game_completed) return '你做到了，里奥。你不仅拯救了王国，也让我明白了——真正的强大来自内心。';
    if (flags.defeated_shadow_whelp) return '我父亲的身体还在恢复。但他说——谢谢你。不是因为救了他，是因为你在那头幼龙面前把剑放下了。';
    if (flags.elena_joined) return '北矿脉的调查还剩最后一块区域。然后我们去辉石城——我父亲在学院那边等着。';
    if (flags.met_elena && hero.level >= 6) return '又见面了，里奥。公会那边有新委托——北矿脉的暗影生物越来越多了。组队吗？';
    if (flags.met_elena) return '又见面了，里奥。继续一起冒险吧！';
    return '你就是那个从阿什福德村来的少年？我叫艾琳娜，辉石学院见习法师——目前在冒险者公会挂E级。听说你一个人从村子里打到了这里？';
  }

  // ── 莫德雷德（mordred） ─────────────────────
  getMordredGreeting(flags, hero) {
    if (flags.edmond_sacrificed) return '他留给我这把剑的时候说——接替我的不是军衔最高的人，是该站出来的那个人。我只是在做他说的。';
    if (flags.defeated_mordred) return '哼。那次矿洞的单挑——我没有放水。但你确实挡住了。守誓剑认可了你。';
    // 修复：原 107 行 `met_mordred && !defeated_mordred` 在 106 行提前 return 后恒等价于 met_mordred，
    // 导致 108 行（骑士团台词）永远不可达。现按等级分层使两条台词都可达。
    if (flags.met_mordred && !flags.defeated_mordred && hero && hero.level < 10) return '你还在看什么？要跟我打一场吗？在磐石镇，想要得到尊重要靠剑说话。';
    if (flags.met_mordred) return '辉石城的骑士团——我离开了那里。团长是个好人。但我不配穿那身盔甲。至少现在不配。';
    return '银发剑士靠在铁匠铺门口，巨剑横在身后。他用一种审量的目光看着你。';
  }

  // ── 伊莎贝尔（isabel） ──────────────────────
  getIsabelGreeting(flags, hero) {
    if (flags.netharion_purified) return '她放下茶杯，看着远处龙脊峰上那道金光。然后对柜台前的冒险者们宣布——今晚全场酒水免费。';
    if (flags.dragon_contract) return '龙之契约——我在公会档案里看过这个词。三百年来第一次被重新录入。你正在创造历史，小子。';
    if (flags.blade_awakened) return '她把账本合上，摘下银框眼镜擦了擦。然后看着你腰间的剑。"有意思。这把剑上一次发光——是三百年前。"';
    if (flags.met_elena && flags.met_mordred) return '一个村下来的少年，一个辉石学院的法师，一个前辉石城骑士团的剑士。你们三个凑在一起——我在公会干了十年，没见过这种组合。';
    if (hero.level >= 5) return '新来的？去填表。E级冒险者从北矿山道的清剿任务开始。别想着一步登天——我见过太多死在山路上的愣头青了。';
    return '你有什么事？冒险者公会不是慈善机构。想入会——先证明你有资格。';
  }

  // ── 梅林院长（merlin） ──────────────────────
  getMerlinGreeting(flags, hero) {
    if (flags.dragon_contract) return '龙之契约——三百年了。银翼选了你。这意味着奈萨里奥的真相终于可以被揭开了。来吧，那本龙鳞古籍——你该读一读。';
    if (flags.met_merlin) return '你父亲——曾经是我最好的学生。他在龙族历史研究上的天赋无人可及。但他走得太深了。有些真相……是会伤人的。';
    if (hero.level >= 9) return '辉石学院欢迎你，年轻人。你腰上那把剑——如果不介意的话，能让我看看吗？我在古籍上见过它的素描。';
    return '须发皆白的老学者从书堆中抬起头。"哦——你就是那个从阿什福德村来的少年。你父亲当年的研究室——还在楼上。"';
  }

  // ── 艾德蒙团长（edmond） ────────────────────
  getEdmondGreeting(flags, hero) {
    if (flags.edmond_sacrificed) return null; // 已牺牲
    if (hero.level >= 12) return '小子，这个世界上有一些仗——不是靠一个人打的。记住这一点。守誓剑跟了我二十年——但我希望有一天，它不需要再被拔出来。';
    if (flags.met_edmond) return '辉石城骑士团——我们的职责是守护这座城，以及它背后的整片东境。你从磐石镇一路打过来——我听说了。坐。';
    return '骑士团长站在城墙上，辉石的光芒映着他的铠甲。"你就是阿什福德村来的少年？艾德蒙——辉石城骑士团团长。你的名声已经先你一步到了。"';
  }

  // ── 艾德里安王子（adrian） ──────────────────
  getAdrianGreeting(flags, hero) {
    if (flags.shadow_council_exposed) return '父王已经重新拿起了权杖。谢谢你，里奥——不是为了王国，是为了让我相信我做的选择是对的。';
    if (flags.netharion_purified) return '授称典礼被我改成了晚宴。不是什么授爵，不是什么封王子师——就请几个人的晚饭。你可以不来。但厨师是从辉石城雇来的——听说你会来。';
    if (flags.met_adrian) return '王都的情况比我想象的更糟。父王已经三个月没有单独接见我了。所有政务都在宰相和财务大臣手里。我需要一个我能信任的人。';
    if (hero.level >= 14) return '王太子在偏殿等你。他把侍从全部遣走了——今天的对话，只有你我二人。';
    return '艾尔德兰的王太子——看起来不像你想象中的王子。他没有穿朝服，佩剑也不是礼仪用的那种。"你就是里奥？从阿什福德村一路打到这里的人。"';
  }

  // ── 卡珊德拉先知（cassandra） ───────────────
  getCassandraGreeting(flags, hero) {
    if (flags.netharion_purified) return '"女神之泪在封印裂隙中——会重新凝结。等几百年后，如果有人再受暗影污染，那滴泪还在。你给了它一个归宿，它就会一直等着下一个愿意牺牲的人。"';
    if (flags.allen_sacrificed) return '"那个老人——挡住了整片黑暗。他走的时候，嘴角在笑。"她的声音碎了。不是因为悲伤——是因为预言终于完整了。';
    if (flags.met_cassandra) return '"我在预言中看到了一道金色的光——来自一把剑。剑名只被看到了前半截：黎明。后半截在黑暗中。但我知道——那后半截名字只有你能找到。"';
    return '白缎蒙眼的女先知在你的脚步声靠近时微微转了转头。她的声音像从很远的地方传来："你来了。我在预言里见过你——在你七岁那年，第一次梦见龙脊峰的时候。"';
  }

  // ── 赛德（silas） ────────────────────────────
  getSilasGreeting(flags, hero) {
    if (flags.allen_sacrificed) return '他背负着艾伦长老的遗体从山腰走下来。他步子很慢——不是为了稳，是因为他不肯在这种时候走得快。';
    if (flags.met_silas) return '辉石城骑士团副团长——被通缉的叛国者。但你知道他是被陷害的。他手里的残剑还染着暗影生物的残渣。"我不会解释任何事。相信就跟我走。"';
    return '在暗处，一个身披旧斗篷的人靠着墙。"别出声。我是赛德。我知道你在查圣水调包案——跟我来。"';
  }

  // ── 莱拉（lyra） / 银翼（silverwing） ────────
  getSilverwingGreeting(flags, hero) {
    if (flags.netharion_purified) return '她在天际线上盘旋。那条新生的银色鳞片正在那道三百年不愈的暗影裂痕上慢慢生长完整。她等了三百年的不是道歉，不是感激——是确认他还记得。而他第一个念头就回答了她的等待。';
    if (flags.dragon_contract) return '银翼用鼻尖碰了碰你的手背。龙语直接传入你的意念——"他从一开始就选对了。在能杀的时候选择不杀——这才是持剑者该有的资格。"';
    return null;
  }

  // ── 奈萨里奥（netharion） ────────────────────
  getNetharionGreeting(flags, hero) {
    if (flags.netharion_purified) return '"我不会离开裂隙。我将在这里值守——不是作为囚徒，而是作为守护者。"他的金色龙睛望着远方的天空。在那片天际线上，有一条白龙正在等着他值守结束。';
    return null;
  }

  // ── 米娅（mia） ──────────────────────────────
  getMiaGreeting(flags, hero) {
    if (flags.netharion_purified) return '米娅在面包房里搂着加雷斯和罗莎的孩子。她看着东方的天空，轻轻地说了一句——"他会回来的。"';
    if (hero.level >= 5) return '里奥！你每次回来都带着新伤——但眼神越来越亮了。来，新出炉的蜂蜜面包——不收你钱。给冒险者的。';
    return '米娅的面包房就在村口。她总是第一个看到你回来的人。"里奥！今天的训练怎么样？来，刚出炉的蜂蜜面包——你最喜欢的。"';
  }

  // ── 莉莉安（lilian，巫医） ────────────────────
  getLilianQuote(flags, hero) {
    if (flags.lilian_herb_quest) return '你找到暗影苔了！太好了——我在玛莎大婶的果酒里泡了一晚上（别告诉她），提取出了能中和暗影毒素的精华。下次中了暗影生物的毒——我们就不慌了。';
    if (flags.netharion_purified) return '你的伤恢复得比我想象的快。有些伤不是药草能治的——艾伦长老走后你很少说话。里奥，来坐坐就行。不用勉强开口。';
    if (hero.level >= 3) return '里奥——你在低语森林里看到过一种发暗紫色荧光的苔藓吗？那是被暗影污染的植物。帮我采一点回来——我要研究它的药理。';
    return '我在森林边上采了些变异药草。别跟我爹说——他觉得女孩子不该去森林深处。但它们对暗影毒素的药效比普通药材强三倍。';
  }

  // ── 老伊森（oldethan，说书人） ────────────────
  getOldEthanQuote(flags, hero) {
    if (flags.netharion_purified) return '我昨晚又梦到了。龙脊峰上不是黑云——是两道金光。一道从山顶，一道从村子里。孩子们说老伊森又在讲梦话——但我这辈子从不胡说。';
    if (flags.dragon_contract) return '龙之契约——三百年没人缔结完整契约了。初代勇者只缔结了两道。你知道第三道代表什么吗？代表你愿意接受龙族的代价。不只是力量——是命运。';
    if (hero.level >= 5) return '小伙子——我梦见龙脊峰裂了。黑雾涌出来盖住了天。但雾里有道光——从一个人手里射出来的。那背影像你。';
    return '呵呵——老头子讲的故事没人听了吗？坐下，孩子。让我给你讲三百年前初代勇者塞尔瓦托和七英雄的故事——讲了六十年，今天可能是最后一次了。';
  }

  // ── 艾尔莎（elsa，女祭司） ────────────────────
  getElsaQuote(flags, hero) {
    if (flags.elsa_blessing && flags.netharion_purified) return '女神像不再发光了。不是坏了——是不需要了。艾伦的石碑立在她旁边——我觉得女神和他，在互相守护。';
    if (flags.elsa_blessing) return '女神艾瑟琳的祝福已经降在你身上了——我能看到。不是辉光石的光——是恩典。去吧——我会每天在女神像前为你祈祷。';
    if (hero.level >= 4) return '里奥——昨晚女神像的眼睛发出了金色的光。只是一瞬。光的方向指向龙脊峰。你被选中了。让我为你请求女神的祝福。';
    return '你身上有一种光——不是从神像来的。是从你自己的心里。我是神殿的女祭司——见过很多朝圣者。但你和他们都不一样。';
  }

  // ── 赛德（said，守备队长） ────────────────────
  getSaidGreeting(flags, hero) {
    if (flags.shadow_council_exposed) return '我的清白——是金子做的。被陷害叛国三年后终于洗清了。帮我洗清的不是王都来的审判——是一个背着剑的男孩。';
    if (flags.edmond_sacrificed) return '艾德蒙——我和他并肩作战十年。他永远做正确的事。我不是军衔最高的人——但我欠他的。这条命现在要为辉石城而活——替他。';
    return '守备队长赛德——退役辉石城骑士。磐石镇是我的退休计划——但最近暗影生物多了。你是不是该升级装备了？';
  }

  // ── 卢修斯（lucius，大祭司） ──────────────────
  getLuciusGreeting(flags, hero) {
    if (flags.netharion_purified) return '三百年的封印——三百年的祈祷——今天得到了回应。不是我的祈祷——是你的剑。英雄不是神选——是神借凡人之手完成的故事。';
    if (flags.dragon_contract) return '龙契——神学和龙族学分歧了三百年。今天我有答案了：龙契不是诅咒，是恩赐。银翼选你是因为在她眼中你已经是英雄了。';
    return '把手放在这块辉光石上——你的命运之线是金色的。而且分叉了三次。每一次分叉都对应一个选择。有意思。';
  }

  // ── 乌鸦（crow，情报商人） ────────────────────
  getCrowGreeting(flags, hero) {
    if (flags.shadow_council_exposed) return '暗影议会的秘密账本——我收了三年的东西。只有你说"让我看看"。值了——每个情报值了。';
    if (hero.level >= 8) return '阿尔伯特公爵——产业三分之一假名注册。另外三分之一署的是暗影议会。最后三分之一我也不敢查。但你想知道？';
    return '情报商人"乌鸦"。暗影议会在磐石镇的眼线——十金币。在辉石城的卧底——一百。但你在找的那个人——免费。' + (flags.met_elena ? '因为他也认识那个银发法师。' : '');
  }

  // ── 欧内斯特（ernest，龙族学者） ──────────────
  getErnestGreeting(flags, hero) {
    if (flags.netharion_purified) return '奈萨里奥被净化了——不是被杀。龙不是野兽。他们的感情比人类深，时间比人类长。三百年不是惩罚——是孤独。谢谢你让他不再孤独。';
    if (flags.dragon_contract) return '龙契第三道叫"代价"。前两道是力量和共鸣——第三道是你愿意替龙族承受的未来。银翼没有随便选你。';
    return '啊——阿什福德村的少年！我研究龙史四十年——你剑上的铭文，我在初代勇者日记里见过一模一样的。坐下聊。';
  }

  // ── 塞西莉亚（cecilia，吟游诗人） ──────────────
  getCeciliaGreeting(flags, hero) {
    if (flags.cecilia_song_heard) return '那首歌不是我写的——是艾德蒙团长在辉石城保卫战后，在我梦里对我说的。我把每个字写成了曲。不是表演——是传唱。';
    if (flags.dragon_contract) return '龙契的歌——整个大陆只有一首。初代勇者活着时听过一次。但我母亲死前唱给了我——我以为是故事。直到今天看到银翼的航迹。坐——我唱给你听。';
    if (hero.level >= 6) return '新大厅开幕献唱——唯一没听我唱歌的就是那个从阿什福德村来的少年。里奥对吧？坐下——这首歌里有你的故事。';
    return '我的竖琴叫"回声"——琴弦里混了独角兽的鬃毛。所以你听到的不只是旋律——是我见过、听过、信过的东西。';
  }

  // ── 奥古斯都（augustus，大主教） ──────────────
  getAugustusGreeting(flags, hero) {
    if (flags.edmond_sacrificed) return '艾德蒙走的时候睁着眼睛。不是在害怕——是在看辉石城的城墙。他守护了三十年的东西。这个人不需要祈祷——他本身就是别人的祈祷。';
    if (flags.dragon_contract) return '龙族不是神的造物——龙息教会三百年来最不肯承认的事实。你是对的——让我看到的。龙契不是为了获得龙的力量——是成为龙与人之间的桥。';
    return '年轻人——你剑上的光，比大圣堂的辉光石还刺眼。不是因为亮度——是那不是被神加持的光。是你自己发出来的。';
  }

  // ── 塞拉（sera，女将军） ──────────────────────
  getSeraGreeting(flags, hero) {
    if (flags.shadow_council_exposed) return '叛国将领名单比我想的长。但名单上没有艾德蒙。这证明了一件事：有些人不需要军衔就能成为英雄。而你——需要一个军衔。不是为了荣耀——是为了赏金发放程序。';
    if (flags.edmond_sacrificed) return '艾德蒙——我手下最不会服从军令的团长。军人以服从为天职——但他以良知为天职。现在我知道了——哪一个是对的。';
    return '阿什福德村的小子？听说你单挑了一整座暗影洞窟。不是在质疑——是在评估。王家军需要你这样的人才。';
  }

  // ── 铁心（ironheart，矮人锻造大师） ────────────
  getIronheartGreeting(flags, hero) {
    if (flags.blade_awakened) return '英雄之刃——让矮人看看。锻造工艺三百年前就失传了——不是因为技术，是锻炉温度达不到。初代勇者是用龙焰淬火的——现在只有银翼能烧到三千度。我来写信？';
    if (hero.level >= 10) return '你腰间的剑——不是辉石钢。是龙脊铁——龙脊峰特有矿石。硬度是辉石钢的1.5倍——炉温要三千度才能熔。你怎么做到的？';
    return '矮人铁心——辉石城最好的锻造师。锤子重三十八斤——脾气比锤子略轻。听说要去龙脊峰？需要一件我锻的东西——不是为了攻击力，是运气。';
  }

  // ── 艾薇（ivy，精灵附魔宗师） ────────────────
  getIvyGreeting(flags, hero) {
    if (flags.dragon_contract) return '龙契附魔——我研究了一百二十年。在精灵族不算长。龙族符文的核心不是力量——是信任。银翼信你——你剑上的符文就活了。不需要别的附魔。';
    if (flags.blade_awakened) return '英雄之刃的符文有三层。第一层亮了——剑自己的意志。第二层需要龙契激活——还未亮。第三层——精灵古籍说——只在面对死亡选择不拔剑时才会亮。这很荒唐。但精灵古籍从来不写荒唐话。';
    return '精灵的附魔和人类的锻造不同。人类把材料嵌进剑——精灵把意图放进剑。你的剑已经有了意图——只需要一点精灵的帮助让它说出来。';
  }

  // ── 加布里埃尔（gabriel，圣骑士长） ────────────
  getGabrielGreeting(flags, hero) {
    if (flags.netharion_purified) return '你净化了奈萨里奥——没有"消灭"。圣骑士的剑法以斩杀为终极——但今天看到了另一种终极。也许圣典需要修订。';
    if (flags.shadow_council_exposed) return '圣骑士团在这场风暴中保持了沉默。因为每次调查暗影议会——线索都在教会内部断掉。但今天——不需要再沉默了。';
    return '你的剑——上面有初代勇者的残余意志。不是剑灵——是他的执念。他没有杀死奈萨里奥——这剑替他记了三百年。';
  }

  // ── 奥托（otto，财务大臣/无名者） ─────────────
  getOttoGreeting(flags, hero) {
    if (flags.shadow_council_exposed) return null;
    if (flags.met_adrian && hero.level >= 16) return '财务大臣的笑脸太完美了。完美到你注意到了一个细节——提到暗影议会时他瞳孔没有任何反应。不是冷漠——是没有东西可以收缩。';
    return '财务大臣奥托——王国经济体系的缔造者。每次对你点头微笑——但你发现他从来没在你腰间剑上目光停留超过一秒。';
  }

  // ── 主调度 ───────────────────────────────────
  getTownDialogue(npcKey, hero, flags) {
    switch (npcKey) {
      case 'npc_elder_allen': return { speaker: '艾伦长老', text: this.getElderQuote(hero, flags) };
      case 'npc_hans': return { speaker: '铁匠汉斯', text: this.getHansGreeting(hero, flags) };
      case 'npc_martha': return { speaker: '老板娘玛莎', text: this.getMarthaGreeting(hero) };
      case 'npc_elena': return { speaker: '艾琳娜', text: this.getElenaGreeting(flags, hero) };
      case 'npc_mordred': return { speaker: '莫德雷德', text: this.getMordredGreeting(flags, hero) };
      case 'npc_isabel': return { speaker: '伊莎贝尔', text: this.getIsabelGreeting(flags, hero) };
      case 'npc_merlin': return { speaker: '梅林院长', text: this.getMerlinGreeting(flags, hero) };
      case 'npc_edmond': return { speaker: '艾德蒙团长', text: this.getEdmondGreeting(flags, hero) };
      case 'npc_adrian': return { speaker: '艾德里安王子', text: this.getAdrianGreeting(flags, hero) };
      case 'npc_cassandra': return { speaker: '卡珊德拉先知', text: this.getCassandraGreeting(flags, hero) };
      case 'npc_silas': return { speaker: '赛德', text: this.getSilasGreeting(flags, hero) };
      case 'npc_silverwing': return { speaker: '银翼', text: this.getSilverwingGreeting(flags, hero) };
      case 'npc_netharion': return { speaker: '奈萨里奥', text: this.getNetharionGreeting(flags, hero) };
      case 'npc_mia': return { speaker: '面包师米娅', text: this.getMiaGreeting(flags, hero) };
      case 'npc_lilian': return { speaker: '巫医莉莉安', text: this.getLilianQuote(flags, hero) };
      case 'npc_oldethan': return { speaker: '说书人老伊森', text: this.getOldEthanQuote(flags, hero) };
      case 'npc_elsa': return { speaker: '女祭司艾尔莎', text: this.getElsaQuote(flags, hero) };
      case 'npc_said': return { speaker: '守备队长赛德', text: this.getSaidGreeting(flags, hero) };
      case 'npc_lucius': return { speaker: '大祭司卢修斯', text: this.getLuciusGreeting(flags, hero) };
      case 'npc_crow': return { speaker: '情报商人乌鸦', text: this.getCrowGreeting(flags, hero) };
      case 'npc_ernest': return { speaker: '龙族学者欧内斯特', text: this.getErnestGreeting(flags, hero) };
      case 'npc_cecilia': return { speaker: '吟游诗人塞西莉亚', text: this.getCeciliaGreeting(flags, hero) };
      case 'npc_augustus': return { speaker: '大主教奥古斯都', text: this.getAugustusGreeting(flags, hero) };
      case 'npc_sera': return { speaker: '女将军塞拉', text: this.getSeraGreeting(flags, hero) };
      case 'npc_ironheart': return { speaker: '矮人铁心', text: this.getIronheartGreeting(flags, hero) };
      case 'npc_ivy': return { speaker: '精灵艾薇', text: this.getIvyGreeting(flags, hero) };
      case 'npc_gabriel': return { speaker: '圣骑士长加布里埃尔', text: this.getGabrielGreeting(flags, hero) };
      case 'npc_otto': return { speaker: '财务大臣奥托', text: this.getOttoGreeting(flags, hero) };
      case 'npc_old_tom': return { speaker: '老汤姆', text: '女神像上的古老文字？那些是初代勇者时代留下的预警符文。自从魔龙被净化之后——它们就不再发光了。用不着了。' };
      case 'npc_gareth': return { speaker: '加雷斯', text: hero.level >= 8 ? '里奥！我孩子已经能在广场上追着黑牙满村跑了。他说长大了也要当冒险者——我让他先学会挥木棍。' : '我们民兵队负责村子的外围巡逻。暗影生物越来越近了——但你来了之后，它们好像在撤退。' };
      case 'npc_garrick': return { speaker: '铁匠加里克', text: hero.level >= 6 ? '汉斯是我师弟——他的手艺在阿什福德村算是顶尖的。但在这里？我教他什么叫真正的锻造。来看看我的新货。' : '磐石镇的铁匠铺——全东境最好的矿石都经过我的手。你小子看起来需要一把像样的武器。' };
      case 'npc_lyra': return { speaker: '莱拉', text: '冒险者公会E级成员。我负责磐石镇的委托发布——你有本事，我有委托。公平交易。' };
      case 'npc_elara': return { speaker: '艾拉拉', text: '辉石城神殿的大祭司——卢修斯大人让我来接你。他说命运之线在今天早上忽然变得很清晰。' };
      case 'npc_king_ordwin': return { speaker: '奥尔德温三世', text: flags.shadow_council_exposed ? '我的权杖被架空了三年。三年。一个国王——在自己的王座上被架空。谢谢你让这一切结束。' : null };
      case 'npc_klaude': return { speaker: '克劳德', text: flags.shadow_council_exposed ? null : '宰相的笑容无懈可击。但你注意到——他的眼睛从不在你腰间的剑上停留超过一秒。' };
      default: return { speaker: '', text: '' };
    }
  }

  getChoicesForNpc(npcKey, hero, flags) {
    switch (npcKey) {
      case 'npc_hans':
        return [
          { id: 'hans_chat', text: '闲聊最近的情况', condition: null, effects: { affection: 2 } },
          { id: 'hans_bargain', text: '讨价还价（试试口才）', condition: { stat: 'CHA', threshold: 25 }, effects: { affection: 1, discount: 10 } },
          { id: 'hans_wrestle', text: '来一场掰手腕较量', condition: { stat: 'STR', threshold: 30 }, effects: { affection: 3, gold: 20 } }
        ];
      case 'npc_elder_allen':
        return [
          { id: 'elder_chat', text: '聆听长老的教诲', condition: null, effects: { affection: 2 } },
          { id: 'elder_train', text: '请求战斗指导', condition: { stat: 'STR', threshold: 1 }, effects: { affection: 3, stats: { STR: 0.5 } } },
          { id: 'elder_father', text: '询问父亲的事', condition: null, effects: { affection: 5 }, requireFlag: 'met_adrian' }
        ];
      case 'npc_mordred':
        return [
          { id: 'mordred_chat', text: '保持沉默，等待他说话', condition: null, effects: { affection: 1 } },
          { id: 'mordred_challenge', text: '接受他的挑战', condition: { stat: 'STR', threshold: 35 }, effects: { affection: 5 }, setFlag: 'defeated_mordred' },
          { id: 'mordred_ask_shadow', text: '询问他身上的暗影纹路', condition: { stat: 'WIL', threshold: 40 }, effects: { affection: 5 }, setFlag: 'mordred_truth_revealed' }
        ];
    }
    // 通用对话选项（未专门定制的NPC）
    return [
      { id: 'gen_chat', text: '闲聊几句', condition: null, effects: { affection: 2 } },
      { id: 'gen_praise', text: '赞美对方', condition: { stat: 'CHA', threshold: 15 }, effects: { affection: 3 } },
      { id: 'gen_help', text: '询问是否需要帮忙', condition: { stat: 'WIL', threshold: 20 }, effects: { affection: 4, gold: 10 } }
    ];
  }
}

DRL.register('DialogueEng', new DialogueEngine());
