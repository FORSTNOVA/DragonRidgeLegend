// battle_system.js — 战斗逻辑核心（扩展版：多区域敌人 + 队伍战斗）
// 处理攻击/防御/逃跑/药水/敌人AI/胜利/死亡

class BattleSystem {
  constructor() {
    this.inBattle = false;
    this.comboCount = 0;
    this.currentEnemies = [];
    this.currentZone = null;
    this.currentTown = null;
    this.currentFormation = null;
    this.zoneIdx = -1;
    // ── 魔龙Boss三阶段状态机 ──
    this.bossPhase = 0;
    this._netharionTurnCounter = 0;
    this._phaseTransitionQueued = false;
    this._pendingOverflow = 0;
    this._nextPhase = 0;
    // ── 关卡设计修复 P0-3：主线/隐藏 BOSS 保证出现机制 ──
    // 玩家在区域内连续遭遇 N 次非BOSS敌人后，下次必遭遇尚未击败的BOSS。
    // 主线BOSS（影响剧情推进）使用较低阈值；隐藏区域BOSS使用较高阈值。
    // 计数器持久化到 storyState._bossGuaranteeCounters，跨战斗/会话生效。
    this._mainBossZones = {
      boulder_mines: 'shadow_whelp',     // 主线：暗影幼龙，Lv7+
      capital_underground: 'void_voice', // 主线：虚空之声，Lv18+
      peak: ['void_voice_peak', 'netharion'] // 主线：虚空之声 + 最终BOSS 奈萨里奥
    };
    this._hiddenBossZones = {
      eastern_wilds: 'wild_guardian',
      dragon_shrine: ['ancient_dragon_golem', 'memory_of_selvator']
    };
    this._mainBossThreshold = 4;   // 主线BOSS：4次未遇必触发
    this._hiddenBossThreshold = 6; // 隐藏BOSS：6次未遇必触发
  }

  // 向后兼容：单敌人访问
  get currentEnemy() { return this.currentEnemies[0] || null; }
  set currentEnemy(v) { this.currentEnemies = v ? [v] : []; }

  getAllAlive() { return this.currentEnemies.filter(function(e) { return e.hp > 0; }); }
  getFrontEnemies() { return this.currentEnemies.filter(function(e) { return e.row === 'front' && e.hp > 0; }); }
  getBackEnemies() { return this.currentEnemies.filter(function(e) { return e.row === 'back' && e.hp > 0; }); }
  isFrontLineDead() { return this.getFrontEnemies().length === 0; }

  getValidTargets(attackType) {
    if (attackType === 'melee') {
      var front = this.getFrontEnemies();
      return front.length > 0 ? front : this.getAllAlive();
    }
    return this.getAllAlive();
  }

  calcDamageModifier(target, attackType) {
    if (attackType === 'aoe' || attackType === 'self') return 1.0;
    if (!target || target.row === 'front') return 1.0;
    if (attackType === 'melee' && !this.isFrontLineDead()) return 0;
    if (attackType === 'melee' && this.isFrontLineDead()) return 1.0;
    if (attackType === 'ranged' || attackType === 'magic') return 0.70;
    if (attackType === 'pierce') return 0.80;
    return 1.0;
  }

  canTarget(attackType, target) {
    if (attackType === 'aoe' || attackType === 'self') return true;
    if (attackType === 'melee' && !this.isFrontLineDead()) return target.row === 'front';
    return true;
  }

  switchRow(hero) {
    if (!this.inBattle) return { ok: false, reason: 'not_in_battle' };
    hero._rowSwitchesUsed = hero._rowSwitchesUsed || 0;
    if (hero._rowSwitchesUsed >= 2) return { ok: false, reason: 'no_switches_left' };
    if (hero.row === 'back') {
      var frontAllies = this._getFrontAllies(hero);
      // 修复：_getFrontAllies 返回数字，原 `.length` 恒 undefined 使前排上限永不拦截
      if (frontAllies >= 2) return { ok: false, reason: 'front_full' };
    }
    hero.row = (hero.row === 'front') ? 'back' : 'front';
    hero._rowSwitchesUsed++;
    return { ok: true, newRow: hero.row };
  }

  _getFrontAllies(hero) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var frontCount = hero.row === 'front' ? 1 : 0;
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].row === 'front' && companions[i].hp > 0) frontCount++;
    }
    return frontCount;
  }

  _targetLowestConFront(hero) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var targets = [{ ref: hero, row: hero.row || 'front', hp: hero.hp, con: hero.stats ? hero.stats.CON : 0 }];
    for (var i = 0; i < companions.length; i++) {
      var c = companions[i];
      if (c.hp > 0) targets.push({ ref: c, row: c.row || 'front', hp: c.hp, con: c.stats ? c.stats.CON : 0 });
    }
    var frontTargets = targets.filter(function(t) { return t.row === 'front'; });
    if (frontTargets.length === 0) frontTargets = targets.filter(function(t) { return t.hp > 0; });
    frontTargets.sort(function(a, b) { return a.con - b.con; });
    return frontTargets[0] || null;
  }

  _targetLowestHpBack(hero) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var targets = [{ ref: hero, row: hero.row || 'front', hp: hero.hp }];
    for (var i = 0; i < companions.length; i++) {
      var c = companions[i];
      if (c.hp > 0) targets.push({ ref: c, row: c.row || 'front', hp: c.hp });
    }
    var backTargets = targets.filter(function(t) { return t.row === 'back'; });
    if (backTargets.length === 0) backTargets = targets.filter(function(t) { return t.hp > 0; });
    backTargets.sort(function(a, b) { return a.hp - b.hp; });
    return backTargets[0] || null;
  }

  getHeroAtk(hero) {
    // Delegate to SkillSys for full buff calculation (awakening, blessing, etc.)
    // 修复：SkillSys.getHeroAtk 内部已含天赋 ATK 加成，此处原重复加一次导致双算
    if (window.SkillSys && window.SkillSys.getHeroAtk) {
      return window.SkillSys.getHeroAtk(hero);
    }
    var atk = hero.baseAtk;
    if (hero.weapon) atk += (parseInt(hero.weapon.atkBonus) || hero.weapon.atk || 0);
    if (hero.atkBuff > 0) atk = Math.floor(atk * (1 + parseFloat(hero.atkBuffMult || 0.5)));
    if (hero.blessingStacks > 0) atk = Math.floor(atk * 1.1);
    return atk;
  }

  getHeroDef(hero) {
    var def = hero.baseDef + (hero.armor ? (parseInt(hero.armor.defBonus) || hero.armor.def || 0) : 0);
    // Dragon awakening def buff
    if (window.SkillSys && window.SkillSys.isAwakened && window.SkillSys.isAwakened(hero)) {
      def = Math.floor(def * (1 + (hero._awakeningDefBuff || 0)));
    }
    // 天赋 DEF 加成
    if (window.SkillSys && window.SkillSys.getTalentDefBonus) {
      def += window.SkillSys.getTalentDefBonus(hero);
    }
    return def;
  }

  // ── 敌人模板（扩展版） ──────────────────────

  _getEnemyTemplates() {
    // 数据驱动（2026-10-14）：42 个敌人模板已迁移至
    // DragonRidgeLegend_Data/.../GeneratedData/EnemyTemplateConfig.json。
    // 该表优先于内置 fallback——Mod 覆盖此表即可调整敌人属性或新增敌人；
    // 表缺失/为空时回退内置模板，保证数据损坏时游戏仍可运行。
    // 注意：单一事实源是 JSON 表，_builtinEnemyTemplates() 仅作兜底，
    //       新增/修改敌人请改 JSON，不要改下方内置块。
    var table = (window.Config && window.Config.getTable)
      ? window.Config.getTable('EnemyTemplateConfig') : null;
    if (table && Object.keys(table).length > 0) {
      // 深拷贝：消费方仅做读取，防止意外写穿共享配置表
      return JSON.parse(JSON.stringify(table));
    }
    return this._builtinEnemyTemplates();
  }

  // 内置兜底模板（单一事实源在 EnemyTemplateConfig.json，仅在表缺失时使用）
  _builtinEnemyTemplates() {
    return {
      // 低语森林（Lv 1-4）
      shadow_slime: { name: '暗影史莱姆', hp: 18, atk: 4, def: 1, xp: 15, gold: [8, 15], special: '0', boss: false, story: '一团泛着暗紫色光晕的粘液状生物——被从封印裂隙泄漏的暗影能量污染的普通史莱姆。它没有眼睛，但你能感觉到它在看着你。' },
      forest_boar: { name: '暗影野猪', hp: 25, atk: 6, def: 3, xp: 22, gold: [12, 20], special: 'charge', boss: false, story: '一头被暗影侵蚀的野猪，獠牙上缠绕着不祥的黑色雾气。它的眼睛里没有野兽的凶光——只有暗影的空洞。' },
      goblin_scout: { name: '地精斥候', hp: 30, atk: 8, def: 4, xp: 30, gold: [18, 28], special: 'poisonDart', boss: false, dodge: 0.15, story: '一个瘦小的地精潜伏在树丛后。它的腰间挂着一排淬毒的吹箭——这是暗影议会低级仆从的标准装备。' },
      // 关卡设计修复 P1-2：新增低语森林过渡敌人，填补 Lv3-5 空白
      // 原池仅 3 个敌人，玩家在 Lv2-3 阶段反复刷同 3 种敌人，缺乏新鲜感与难度梯度
      shadow_ranger: { name: '暗影游侠', hp: 38, atk: 11, def: 5, xp: 38, gold: [22, 35], special: 'shadowStep', boss: false, dodge: 0.18, story: '一个披着破旧斗篷的弓手——曾经是边境哨所的猎人，被暗影议会的金币收买。他的箭头上裹着暗紫色的布条——上面浸的不是毒，是暗影液。他在瞄准时还会犹豫，但已经回不去了。' },
      shadow_wolf_pup: { name: '暗影狼崽', hp: 45, atk: 13, def: 6, xp: 45, gold: [25, 40], special: 'packTactics', boss: false, dodge: 0.12, story: '一只被暗影侵蚀的幼狼——它的毛发上已经开始长出暗紫色的晶簇，但体型还只有成年狼的一半。它的眼睛里还残留着野生动物的恐惧——它不是自愿变成这样的。' },

      // 暗影洞窟（Lv 3-8）
      goblin_warrior: { name: '地精战士', hp: 40, atk: 11, def: 5, xp: 40, gold: [25, 40], special: 'rage', boss: false, story: '全副武装的地精战士——盔甲上刻着暗影议会的标记。它的战斧比它自己还重。' },
      skeleton_guard: { name: '骷髅守卫', hp: 50, atk: 13, def: 7, xp: 50, gold: [30, 50], special: 'boneArmor', boss: false, story: '一具披着锈蚀铠甲的骷髅。它的眼眶里燃烧着暗紫色的火焰——那是被暗影力量强行拉回现世的亡魂。' },
      dark_mage: { name: '暗影法师', hp: 38, atk: 16, def: 4, xp: 55, gold: [35, 55], special: 'darkBolt', boss: false, story: '一个披着黑袍的人类法师——但他眼睛里的光芒已经完全被暗影吞噬。他曾经是辉石学院的学生。' },
      dark_cultist: { name: '暗影信徒', hp: 55, atk: 15, def: 6, xp: 60, gold: [40, 65], special: 'shadowCurse', boss: false, story: '暗影议会的低级成员——为了力量将灵魂出卖给了暗影。他的脸上还残留着正常人的五官，但那已经是面具了。' },

      // 北矿山道（Lv 5-9）
      shadow_wolf: { name: '暗影狼', hp: 60, atk: 17, def: 8, xp: 70, gold: [50, 80], special: 'packTactics', boss: false, dodge: 0.10, story: '一群被暗影操控的森林狼。它们的毛皮上长出了暗紫色的晶簇——不是装饰，是暗影能量在它们体内结晶化的表现。' },
      rock_golem: { name: '岩石魔像', hp: 90, atk: 20, def: 14, xp: 85, gold: [60, 100], special: 'boulderThrow', boss: false, story: '一头由矿石和岩石拼接而成的魔像——暗影议会用禁术将矿石活化做成的守卫。它的核心是一块拳头大的暗晶。' },
      shadow_whelp: { name: '暗影幼龙', hp: 150, atk: 24, def: 16, xp: 150, gold: [200, 350], special: 'shadowFlame', boss: true, story: '一条被暗影污染的亚龙——不是真正的龙族，而是一条在暗影泄漏区长大的火蜥蜴。它的眼睛里有一丝极淡的金色——那是还没有被完全吞噬的本性。' },

      // 山麓古道（Lv 7-12）
      bandit_scout: { name: '暗影斥候', hp: 75, atk: 19, def: 9, xp: 80, gold: [65, 100], special: 'shadowStep', boss: false, dodge: 0.20, story: '暗影议会的斥候——轻甲、匕首、暗影步。他走路的姿势像猫，但踩过的石头上会留下黑色的腐蚀脚印。' },
      corrupt_knight: { name: '堕落骑士', hp: 110, atk: 24, def: 14, xp: 100, gold: [80, 130], special: 'shieldBash', boss: false, story: '一位曾经宣誓效忠辉石城的骑士。他的铠甲上还刻着辉石城的徽章——但已经被人用剑刃从中间划掉了。' },

      // 辉石平原（Lv 10-15）
      shadow_stalker: { name: '暗影潜行者', hp: 100, atk: 26, def: 11, xp: 110, gold: [90, 140], special: 'shadowAmbush', boss: false, dodge: 0.25, story: '一个完全消失在暗影中的刺客——你只能看到地面上那一滩不断移动的、比影子更黑的影子。' },
      corrupted_mage: { name: '堕暗法师', hp: 80, atk: 32, def: 8, xp: 125, gold: [100, 160], special: 'darkStorm', boss: false, story: '前辉石学院法师——梅林院长的学生之一。暗影议会用他父亲的命要挟他堕落。但他父亲十年前就已经死了——没有人告诉他。' },
      shadow_beast: { name: '暗影巨兽', hp: 160, atk: 30, def: 18, xp: 160, gold: [150, 250], special: 'devourShadow', boss: false, story: '一头由暗影凝结而成的巨型生物——没有固定的形状，只有一张永远张开的嘴。' },

      // 古代遗迹（Lv 12-17）
      ancient_guardian: { name: '遗迹守护者', hp: 180, atk: 34, def: 20, xp: 180, gold: [180, 280], special: 'ancientWrath', boss: false, story: '远古龙族留下的石像守卫——三百年没有被激活。但暗影的力量正在渗入它的核心。它的眼睛本该是金色——现在有一只是暗紫色。' },
      dragon_spirit: { name: '龙魂残影', hp: 120, atk: 40, def: 12, xp: 200, gold: [200, 300], special: 'dragonEcho', boss: false, dodge: 0.15, story: '一条远古龙族残留在遗迹中的灵魂回响——没有被完全腐蚀，但已经无法分辨敌我。你能感觉到它在痛苦。' },

      // 王都大道（Lv 15-19）
      shadow_knight: { name: '暗影骑士·莫德雷德', hp: 200, atk: 36, def: 22, xp: 220, gold: [200, 350], special: 'deathCharge', boss: true, story: '暗影议会的中级指挥官——全身板甲，坐骑是一匹被暗影寄生的噩梦马。他的头盔下没有脸——只有两团紫色的光。', _mordredPhase: 0, _mordredFrenzyTurns: 0 },
      royal_traitor: { name: '叛国王军', hp: 180, atk: 34, def: 18, xp: 200, gold: [180, 300], special: 'formationStrike', boss: false, story: '被宰相收买的王国军士兵。他们的剑本该守护王都——现在指向了不该指向的人。' },

      // 王都地下（Lv 17-20）
      shadow_elite: { name: '暗影精锐', hp: 240, atk: 40, def: 24, xp: 260, gold: [250, 400], special: 'shadowBlade', boss: false, story: '暗影议会的精锐护卫——每一个都是被虚空之声亲自转化的前冒险者。他们还记得自己曾经是谁——这才是最可怕的。' },
      dark_bishop: { name: '暗影主教', hp: 160, atk: 48, def: 10, xp: 280, gold: [280, 450], special: 'voidBolt', boss: false, story: '龙息教会的叛教者——用女神艾瑟琳的神术公式逆向推导出了暗影法术。他胸前的女神徽章被熔掉了一半，另一半镶着一块暗晶。' },

      // 龙脊峰（Lv 18+）
      void_knight: { name: '虚空骑士', hp: 300, atk: 46, def: 26, xp: 320, gold: [350, 500], special: 'voidSlash', boss: false, story: '虚空之声的近卫——最强大的暗影骑士。他的剑刃上缠着你从未见过的黑暗——不是雾气，是液态的暗影。' },
      void_voice: { name: '⚡ 虚空之声', hp: 500, atk: 50, def: 20, xp: 500, gold: [500, 1000], special: 'voidAnnihilate', boss: true, story: '虚空之声——暗影议会的真正主人。三百年前将自己的心脏变成了暗影容器的人。他是卡珊德拉先知的孪生弟弟。他等了三百年——不是为了力量，是为了向这个没有救他姐姐的世界复仇。' },
      netharion: { name: '🐉 暗影魔龙奈萨里奥', hp: 200, atk: 25, def: 15, xp: 800, gold: [1000, 2000], special: 'dragonCataclysm', boss: true, attackType: 'melee', story: '远古黑龙奈萨里奥——曾经的世界守护者，被暗影吞噬了三百年。在他被净化之前，他是这个大陆上最危险的存在。但在他眼底深处——有一丝等待了三百年、从未熄灭的金色残火。<br><br><span style="color:#f0c060;">不是杀死——是净化。</span>' },

      // 【隐藏区域】东部荒野（Lv 4-8）
      venom_spider: { name: '毒雾蜘蛛', hp: 45, atk: 12, def: 5, xp: 42, gold: [28, 45], special: 'venomBite', boss: false, dodge: 0.12, story: '一只被暗影能量催化变异的巨型蜘蛛。它的毒囊里不仅有毒液——还有从暗晶矿脉渗透出来的暗影物质。被它咬过的伤口不会立刻疼，而是在三小时后才开始发黑。' },
      forest_spirit: { name: '森林之灵（暴走）', hp: 70, atk: 18, def: 8, xp: 65, gold: [45, 75], special: 'natureRage', boss: false, story: '一棵被暗影污染的千年古树——原本是低语森林的守护之灵。它的树皮上还残留着曾经的翠绿色纹路，但大部分已经被暗紫色的晶簇覆盖。它不是自愿的——你能感觉到树干深处微弱的求救。' },
      wild_guardian: { name: '🏜 荒野守护者', hp: 200, atk: 28, def: 18, xp: 180, gold: [250, 400], special: 'earthShatter', boss: true, story: '东部荒野深处的古代石巨人——上一次龙族战争时留下的守护兵器。三百年来它一直沉睡——直到暗影议会的斥候用暗晶强行激活了它的核心。<br><br>它的左眼里本该是辉光石的蓝色——现在亮着暗紫色的光。右眼已经碎了——从碎片的位置看，是被什么东西从内部打破的。' },

      // 【隐藏区域】古代龙神殿（Lv 13-17）
      dragon_tooth_soldier: { name: '龙牙兵', hp: 200, atk: 38, def: 22, xp: 200, gold: [200, 320], special: 'boneLance', boss: false, story: '由古代龙族牙齿化成的守卫——龙牙的形状仍然清晰可辨。但牙质已经被暗影侵蚀出了黑色的裂纹。它们还保留着生前最后一刻的姿势——守护神殿入口。' },
      rift_creature: { name: '裂隙魔物', hp: 130, atk: 44, def: 10, xp: 230, gold: [220, 350], special: 'riftSlash', boss: false, dodge: 0.18, story: '从世界裂隙中涌出的异界生物——它的身体结构不符合艾尔德兰大陆的任何物理法则。它没有固定的形态，每一次闪烁都会变成不同的样子。唯一不变的是它身上的暗紫色光芒——和龙脊峰顶的裂隙一模一样。' },
      dragon_blood_berserker: { name: '龙血狂战士', hp: 280, atk: 50, def: 16, xp: 280, gold: [280, 420], special: 'bloodFrenzy', boss: false, story: '三百年前接触过龙血的古代战士——被封印在神殿深处。暗影议会的入侵惊醒了他们。他们身上的龙血本该是金色的——现在却泛着不祥的紫色。' },
      ancient_dragon_golem: { name: '🐉 古代守护龙像', hp: 450, atk: 52, def: 28, xp: 400, gold: [500, 800], special: 'dragonJudgment', boss: true, story: '远古龙族用纯辉光石铸造的终极守护者——体形是一头成年的石龙。三百年来它守护着龙之契约的秘密。但在暗影议会的禁术侵蚀下，它的辉光核心正在被暗晶替代。<br><br>在它胸腔的位置——有一块纯净的、还在发光的辉光石。那是它在等你取的。' },

      // 【新增】各区域补充敌人
      mountain_bandit: { name: '山贼残党', hp: 65, atk: 20, def: 10, xp: 75, gold: [70, 110], special: 'ambush', boss: false, story: '一群逃入山中的盗贼——他们的首领在被捕前曾是A级冒险者。他们没有暗影的力量，但他们的刀法——是实战淬炼出来的。' },
      wind_drake: { name: '风翼龙', hp: 140, atk: 30, def: 15, xp: 140, gold: [180, 280], special: 'windGust', boss: false, dodge: 0.20, story: '一头野生的亚龙——不是龙族，但体内有稀薄的龙血。它的翼展能卷起足以掀翻马车的狂风。' },
      shadow_assassin: { name: '暗影刺客', hp: 120, atk: 42, def: 8, xp: 210, gold: [200, 320], special: 'assassinate', boss: false, dodge: 0.30, story: '暗影议会培养的专业刺客——无声、无形、致命。但此刻他犹豫了——因为你身后站着银翼。' },
      corrupt_priest: { name: '堕落祭司', hp: 140, atk: 44, def: 12, xp: 240, gold: [240, 380], special: 'profaneLight', boss: false, story: '龙息教会的高阶祭司——他将艾瑟琳女神的祝福术逆向推导成了亵渎之光的公式。他的法袍上还别着女神徽章——但女神像的眼睛被他用暗晶熔掉了。' },
      flesh_golem: { name: '血肉魔像', hp: 350, atk: 44, def: 20, xp: 300, gold: [300, 480], special: 'fleshMend', boss: false, story: '暗影议会用俘获的冒险者尸体缝合而成的怪物——其中一具尸体上还穿着辉石城骑士团的铠甲。你认得那个徽章。那是艾德蒙团长曾经的副官。' },
      crystal_scorpion: { name: '晶蝎', hp: 110, atk: 28, def: 16, xp: 130, gold: [130, 200], special: 'crystalShard', boss: false, story: '在辉石平原上挖洞而居的巨型蝎子——它的甲壳吸收了辉光石碎屑，在阳光下会反射出琥珀色的光芒。但最近——它身上开始长出暗紫色的晶簇。' },
      void_spawn: { name: '虚空幼体', hp: 260, atk: 48, def: 14, xp: 340, gold: [320, 500], special: 'voidLash', boss: false, dodge: 0.22, story: '虚空之声在龙脊峰顶分裂出的暗影碎片——每一个都含有他的一点意志。它们不会说话，但你能听到它们在同时重复同一句话——<br><br><em>"姐姐......我疼......"</em>' },
      memory_of_selvator: { name: '✨ 塞尔瓦托之影', hp: 350, atk: 40, def: 24, xp: 350, gold: [0, 0], special: 'heroicBlade', boss: true, story: '初代勇者留在古代神殿中的一道幻影——不是幽灵，是塞尔瓦托三百年前用最后一次龙之契约的力量留下的记忆结晶。他站在祭坛前，手里的剑和你腰间的一模一样。<br><br><span style="color:#f0c060;">"来——让我看看三百年后的勇者，够不够资格。」</span>' },

      // ── 魔龙Boss战召唤物 ──
      fire_lizard: { name: '火蜥蜴', hp: 35, atk: 36, def: 22, xp: 25, gold: [30, 50], special: '0', boss: false, attackType: 'melee', story: '从龙脊峰火山口爬出的火蜥蜴——它们的鳞片上还沾着熔岩。这些生物是奈萨里奥暗影吐息孵化出来的——每一条都是三百年前那场战争留下的余烬。' }
    };
  }

  _getZoneMultiplier(zoneKey) {
    // 关卡设计修复 P1-1：cavern 倍率从 1.3 → 1.2，缓解 woods(1.0) → cavern 的难度陡增
    // 原 woods 入门敌人 HP18/ATK4，cavern 入门 HP40/ATK11，倍率1.3下变为HP52/ATK14，
    // 对 Lv3 玩家（maxHp≈66）过于残酷，2-3次攻击即致死。
    var multipliers = {
      woods: 1.0, cavern: 1.2, boulder_mines: 1.4,
      boulder_pass: 1.5, luminara_plains: 1.6, luminara_ruins: 1.7,
      capital_road: 1.75, capital_underground: 1.8, peak: 1.8,
      eastern_wilds: 1.3, dragon_shrine: 1.7
    };
    return multipliers[zoneKey] || 1.0;
  }

  startEncounter(zoneIdx, zoneKey, townKey) {
    const templates = this._getEnemyTemplates();
    const cfg = window.Config;
    const hero = window.Game ? window.Game.hero : null;
    const scaleFactor = this._getZoneMultiplier(zoneKey);

    // 1. 尝试从Config获取编队
    var formations = null;
    if (cfg && cfg.getFormationsForZone) {
      formations = cfg.getFormationsForZone(zoneKey);
    }
    // 2. Fallback: 硬编码编队
    if (!formations || formations.length === 0) {
      formations = this._getZoneFormations(zoneKey, hero ? hero.level : 1);
    }

    // 3. 选编队：加权随机（含BOSS保证机制）
    if (!formations || formations.length === 0) {
      // 极度fallback：用旧池子创建一个单敌人编队
      var fallbackAvailable = this._getEnemiesForZone(zoneKey, hero ? hero.level : 1);
      if (fallbackAvailable.length === 0) { console.warn('[BattleSys] startEncounter: no formations AND no fallback enemies for zone=' + zoneKey); return null; }
      var fbTemplate = fallbackAvailable[Math.floor(Math.random() * fallbackAvailable.length)];
      formations = [{ formationId: 'fallback', weight: 100, front: [fbTemplate.key], back: [] }];
    }

    var formation = this._pickFormation(formations, zoneKey, hero);

    // 4. 从编队创建敌人
    var enemies = [];
    var frontKeys = formation.front || [];
    var backKeys = formation.back || [];
    var posIdx = 0;

    for (var fi = 0; fi < frontKeys.length && posIdx < 2; fi++) {
      var enemyData = this._createEnemyFromKey(frontKeys[fi], templates, cfg, scaleFactor, zoneKey);
      if (enemyData) {
        enemyData.row = 'front';
        enemyData.position = posIdx;
        enemies.push(enemyData);
        posIdx++;
      }
    }
    for (var bi = 0; bi < backKeys.length && posIdx < 4; bi++) {
      var enemyDataB = this._createEnemyFromKey(backKeys[bi], templates, cfg, scaleFactor, zoneKey);
      if (enemyDataB) {
        enemyDataB.row = 'back';
        enemyDataB.position = posIdx;
        enemies.push(enemyDataB);
        posIdx++;
      }
    }

    if (enemies.length === 0) { console.warn('[BattleSys] startEncounter: no enemies created from formation ' + (formation.formationId || 'unknown') + ' zone=' + zoneKey + ' front=' + JSON.stringify(frontKeys) + ' back=' + JSON.stringify(backKeys)); return null; }

    this.currentEnemies = enemies;
    this.currentZone = zoneKey;
    this.currentTown = townKey;
    this.currentFormation = formation.formationId || null;
    this.inBattle = true;
    this.comboCount = 0;
    this._firstHit = true;

    var hasBoss = enemies.some(function(e) { return e.boss; });
    // 遇敌音效 + 战斗序奏 + BGM切换
    if (window.GameAudio) {
      window.GameAudio.sfx('sfx_encounter');
      window.GameAudio.sfx('sfx_battle_intro');
      // 龙族遭遇 → 龙吼
      var isDragon = enemies.some(function(e) {
        var k = e.key || '';
        return k.includes('dragon') || k.includes('whelp') || k.includes('netharion') || k.includes('wyrm');
      });
      if (isDragon && window.AudioSys) window.AudioSys.playSfx('sfx_dragon_roar');
      // 修复：对 AudioSys 统一判空（原直接调用，AudioSys 缺失时抛 TypeError）
      if (window.AudioSys) {
        window.AudioSys.setParam('combatIntensity', hasBoss ? 1.0 : 0.7);
        if (hasBoss) {
          window.AudioSys.playBGM('bgm_battle_boss', 0.5);
        } else {
          window.AudioSys.playBGM('bgm_battle_normal', 0.5);
        }
      }
    }

    // Dragonblood Heritage: grant shield at combat start
    if (window.SkillSys && hero) {
      window.SkillSys.resetBattleState(hero);
      hero._talentFirstStrikeUsed = false;
      hero._talentDeathSavesUsed = 0;
      hero._rowSwitchesUsed = 0;
      hero._tacticsUsed = false;
      var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
      for (var ci = 0; ci < companions.length; ci++) { companions[ci]._inspired = false; }
      var shield = window.SkillSys.getCombatShield(hero);
      if (shield > 0) {
        hero._combatShield = shield;
      }
    }

    // INT 洞察：战斗开始揭示敌人信息
    if (hero) this._applyInsight(hero);

    // ── 魔龙Boss：初始化三阶段 ──
    var hasNetharion = enemies.some(function(e) { return e.key === 'netharion'; });
    if (hasNetharion && hero) {
      this._initNetharionBoss(hero);
    }

    return enemies[0]; // 向后兼容
  }

  // 修复：故事状态机的 battle 节点需要"按敌人 key 直接开战"的入口（此前无此能力，
  // 导致 Story_Peak 的莫德雷德/魔龙战斗节点无法执行）
  startScriptedBattle(enemyKey) {
    var templates = this._getEnemyTemplates();
    var enemy = this._createEnemyFromKey(enemyKey, templates, window.Config, 1.0, null);
    if (!enemy) return null;
    this.currentEnemies = [enemy];
    this.currentZone = null;
    this.currentTown = window.Game ? window.Game.currentTown : null;
    this.currentFormation = 'story:' + enemyKey;
    this.inBattle = true;
    this.comboCount = 0;
    this._firstHit = true;

    var hero = window.Game ? window.Game.hero : null;
    if (window.SkillSys && hero) {
      window.SkillSys.resetBattleState(hero);
      hero._talentFirstStrikeUsed = false;
      hero._talentDeathSavesUsed = 0;
      hero._rowSwitchesUsed = 0;
      hero._tacticsUsed = false;
      var shield = window.SkillSys.getCombatShield(hero);
      if (shield > 0) hero._combatShield = shield;
    }
    if (window.AudioSys) {
      window.AudioSys.setParam('combatIntensity', enemy.boss ? 1.0 : 0.7);
      window.AudioSys.playBGM(enemy.boss ? 'bgm_battle_boss' : 'bgm_battle_normal', 0.5);
      window.AudioSys.playSfx('sfx_encounter');
    }
    return enemy;
  }

  _createEnemyFromKey(key, templates, cfg, scaleFactor, zoneKey) {
    // 先从Config查找
    var t = null;
    if (cfg) {
      t = cfg.getById('EnemyConfig', key);
    }
    if (t) {
      var name = cfg.get(t.nameKey) || key;
      var hp = Math.floor(parseInt(t.baseHp) * scaleFactor);
      return {
        key: key,
        name: name,
        hp: hp, maxHp: hp,
        atk: Math.floor(parseInt(t.baseAtk) * scaleFactor),
        def: Math.floor(parseInt(t.baseDef) * scaleFactor),
        xp: Math.floor(parseInt(t.xpReward) * scaleFactor),
        gold: [Math.floor(parseInt(t.goldMin) * scaleFactor), Math.floor(parseInt(t.goldMax) * scaleFactor)],
        special: t.special || '0',
        boss: t.boss === '1',
        attackType: t.attackType || 'melee',
        storyText: cfg.get(t.storyKey) || '',
        dodgeBonus: parseFloat(t.dodgeBonus || '0'),
        // 修复：莫德雷德二阶段字段必须随实例初始化（原缺失导致 `_mordredPhase === 0` 恒 false）
        _mordredPhase: 0, _mordredFrenzyTurns: 0,
        stunTurns: 0, bleedTurns: 0, poisonTurns: 0, defBuff: 0,
        row: 'front', position: 0
      };
    }
    // Fallback: 从模板查找
    if (!templates[key]) {
      // 尝试按常见命名转换
      var mappedKey = key;
      if (key === 'enemy_slime') mappedKey = 'shadow_slime';
      else if (key === 'enemy_boar') mappedKey = 'forest_boar';
      else if (key === 'enemy_goblin_scout') mappedKey = 'goblin_scout';
      else if (key === 'enemy_goblin_warrior') mappedKey = 'goblin_warrior';
      else if (key === 'enemy_skeleton') mappedKey = 'skeleton_guard';
      else if (key === 'enemy_dark_mage') mappedKey = 'dark_mage';
      else if (key === 'enemy_dark_knight') mappedKey = 'shadow_knight';
      else if (key === 'enemy_fire_lizard') mappedKey = 'wind_drake';
      else if (key === 'enemy_dragon_boss') mappedKey = 'shadow_whelp';
      if (templates[mappedKey]) key = mappedKey;
    }
    var tmpl = templates[key];
    if (!tmpl) return null;
    var scaledHp = Math.floor(tmpl.hp * scaleFactor);
    return {
      key: key,
      name: tmpl.name,
      hp: scaledHp, maxHp: scaledHp,
      atk: Math.floor(tmpl.atk * scaleFactor),
      def: Math.floor(tmpl.def * scaleFactor),
      xp: Math.floor(tmpl.xp * scaleFactor),
      gold: tmpl.gold,
      special: tmpl.special || '0',
      boss: tmpl.boss || false,
      attackType: tmpl.attackType || 'melee',
      storyText: tmpl.storyText || tmpl.story || '',
      dodgeBonus: tmpl.dodgeBonus || tmpl.dodge || 0,
      // 修复：莫德雷德二阶段字段随模板拷贝（原缺失导致二阶段永不触发）
      _mordredPhase: tmpl._mordredPhase !== undefined ? tmpl._mordredPhase : 0,
      _mordredFrenzyTurns: tmpl._mordredFrenzyTurns !== undefined ? tmpl._mordredFrenzyTurns : 0,
      stunTurns: 0, bleedTurns: 0, poisonTurns: 0, defBuff: 0,
      row: 'front', position: 0
    };
  }

  _pickFormation(formations, zoneKey, hero) {
    // BOSS保证机制：检查是否需要强制出BOSS（含隐藏区域）
    var guaranteedBossKey = null;
    if (hero && (this._mainBossZones[zoneKey] || this._hiddenBossZones[zoneKey])) {
      guaranteedBossKey = this._pickGuaranteedBossKey(zoneKey, hero);
    }
    if (guaranteedBossKey) {
      // 找含有该BOSS的编队
      for (var i = 0; i < formations.length; i++) {
        var f = formations[i];
        var allKeys = (f.front || []).concat(f.back || []);
        if (allKeys.indexOf(guaranteedBossKey) >= 0) {
          this._lastEncounterWasGuaranteedBoss = true;
          // 修复：触发保证BOSS后重置该区域计数器，否则只增不减导致此后每场必出BOSS
          this._resetBossCounter(zoneKey, hero);
          return f;
        }
      }
    }
    // 加权随机
    this._lastEncounterWasGuaranteedBoss = false;
    if (hero) this._incrementBossCounter(zoneKey, hero);
    var totalWeight = 0;
    for (var j = 0; j < formations.length; j++) {
      totalWeight += formations[j].weight || 100;
    }
    var roll = Math.random() * totalWeight;
    for (var k = 0; k < formations.length; k++) {
      roll -= formations[k].weight || 100;
      if (roll <= 0) return formations[k];
    }
    return formations[formations.length - 1];
  }

  _pickGuaranteedBossKey(zoneKey, hero) {
    var counters = hero._bossGuaranteeCounters || {};
    var mainBossKeys = this._mainBossZones[zoneKey];
    var hiddenBossKeys = this._hiddenBossZones[zoneKey];
    if (!mainBossKeys && !hiddenBossKeys) return null;
    // 修复：隐藏区域使用各自阈值（原恒用主线阈值 4，_hiddenBossThreshold 从未生效）
    var threshold = hiddenBossKeys ? this._hiddenBossThreshold : this._mainBossThreshold;
    var keysToCheck = mainBossKeys || hiddenBossKeys || [];
    if (!Array.isArray(keysToCheck)) keysToCheck = [keysToCheck];
    for (var i = 0; i < keysToCheck.length; i++) {
      var k = keysToCheck[i];
      var count = counters[k] || 0;
      if (count >= threshold) return k;
    }
    return null;
  }

  _resetBossCounter(zoneKey, hero) {
    if (!hero) return;
    hero._bossGuaranteeCounters = hero._bossGuaranteeCounters || {};
    var mainBossKeys = this._mainBossZones[zoneKey];
    var hiddenBossKeys = this._hiddenBossZones[zoneKey];
    var keysToCheck = mainBossKeys || hiddenBossKeys || [];
    if (!Array.isArray(keysToCheck)) keysToCheck = [keysToCheck];
    for (var i = 0; i < keysToCheck.length; i++) {
      hero._bossGuaranteeCounters[keysToCheck[i]] = 0;
    }
  }

  _incrementBossCounter(zoneKey, hero) {
    if (!hero) return;
    hero._bossGuaranteeCounters = hero._bossGuaranteeCounters || {};
    var mainBossKeys = this._mainBossZones[zoneKey];
    var hiddenBossKeys = this._hiddenBossZones[zoneKey];
    var keysToCheck = mainBossKeys || hiddenBossKeys || [];
    if (!Array.isArray(keysToCheck)) keysToCheck = [keysToCheck];
    for (var i = 0; i < keysToCheck.length; i++) {
      var k = keysToCheck[i];
      hero._bossGuaranteeCounters[k] = (hero._bossGuaranteeCounters[k] || 0) + 1;
    }
  }

  _getZoneFormations(zoneKey, heroLevel) {
    var formations = {
      woods: [
        { formationId: 'woods_solo_slime', weight: 50, front: ['shadow_slime'], back: [] },
        { formationId: 'woods_slime_pair', weight: 30, front: ['shadow_slime', 'shadow_slime'], back: [] },
        { formationId: 'woods_scout_pair', weight: 20, front: ['forest_boar'], back: ['goblin_scout'] }
      ],
      cavern: [
        { formationId: 'cavern_goblin', weight: 40, front: ['goblin_warrior'], back: [] },
        { formationId: 'cavern_duo', weight: 30, front: ['goblin_warrior'], back: ['dark_mage'] },
        { formationId: 'cavern_bones', weight: 20, front: ['skeleton_guard', 'skeleton_guard'], back: [] },
        { formationId: 'cavern_elite', weight: 10, front: ['skeleton_guard'], back: ['dark_mage'] }
      ],
      boulder_mines: [
        { formationId: 'mines_wolf', weight: 45, front: ['shadow_wolf'], back: [] },
        { formationId: 'mines_duo', weight: 30, front: ['shadow_wolf'], back: ['dark_cultist'] },
        { formationId: 'mines_golem', weight: 20, front: ['rock_golem'], back: [] },
        { formationId: 'mines_boss', weight: 5, front: ['shadow_whelp'], back: [] }
      ],
      boulder_pass: [
        { formationId: 'pass_scout', weight: 40, front: ['bandit_scout'], back: [] },
        { formationId: 'pass_knight', weight: 30, front: ['corrupt_knight'], back: [] },
        { formationId: 'pass_ambush', weight: 20, front: ['bandit_scout'], back: ['mountain_bandit'] },
        { formationId: 'pass_drake', weight: 10, front: ['wind_drake'], back: [] }
      ],
      luminara_plains: [
        { formationId: 'plains_stalker', weight: 35, front: ['shadow_stalker'], back: [] },
        { formationId: 'plains_mage', weight: 25, front: ['shadow_beast'], back: ['corrupted_mage'] },
        { formationId: 'plains_beast', weight: 20, front: ['shadow_beast'], back: [] },
        { formationId: 'plains_scorpion', weight: 20, front: ['crystal_scorpion'], back: ['shadow_stalker'] }
      ],
      luminara_ruins: [
        { formationId: 'ruins_guardian', weight: 40, front: ['ancient_guardian'], back: [] },
        { formationId: 'ruins_spirit', weight: 30, front: ['ancient_guardian'], back: ['dragon_spirit'] },
        { formationId: 'ruins_duo', weight: 30, front: ['dragon_spirit'], back: ['corrupted_mage'] }
      ],
      capital_road: [
        { formationId: 'road_knight', weight: 35, front: ['shadow_knight'], back: [] },
        { formationId: 'road_formation', weight: 25, front: ['shadow_knight', 'royal_traitor'], back: [] },
        { formationId: 'road_assassin', weight: 25, front: ['royal_traitor'], back: ['shadow_assassin'] },
        { formationId: 'road_stalker', weight: 15, front: ['shadow_stalker'], back: ['shadow_assassin'] }
      ],
      capital_underground: [
        { formationId: 'ug_elite', weight: 30, front: ['shadow_elite'], back: [] },
        { formationId: 'ug_caster', weight: 25, front: ['flesh_golem'], back: ['dark_bishop'] },
        { formationId: 'ug_priest', weight: 20, front: ['shadow_elite'], back: ['corrupt_priest'] },
        { formationId: 'ug_knight', weight: 15, front: ['flesh_golem'], back: ['void_knight'] },
        { formationId: 'ug_boss', weight: 5, front: ['void_voice'], back: [] }
      ],
      peak: [
        { formationId: 'peak_knight', weight: 30, front: ['void_knight'], back: [] },
        { formationId: 'peak_elite_duo', weight: 25, front: ['void_knight'], back: ['shadow_elite'] },
        { formationId: 'peak_spawn', weight: 20, front: ['void_spawn'], back: ['void_knight'] },
        { formationId: 'peak_boss_voice', weight: 10, front: ['void_voice'], back: [] },
        { formationId: 'peak_boss_netharion', weight: 5, front: [], back: ['netharion'] }
      ],
      eastern_wilds: [
        { formationId: 'wilds_spider', weight: 40, front: ['venom_spider'], back: [] },
        { formationId: 'wilds_wolf', weight: 30, front: ['shadow_wolf'], back: ['venom_spider'] },
        { formationId: 'wilds_spirit', weight: 20, front: ['forest_spirit'], back: [] },
        { formationId: 'wilds_boss', weight: 10, front: ['wild_guardian'], back: [] }
      ],
      dragon_shrine: [
        { formationId: 'shrine_soldier', weight: 35, front: ['dragon_tooth_soldier'], back: [] },
        { formationId: 'shrine_rift', weight: 25, front: ['dragon_tooth_soldier'], back: ['rift_creature'] },
        { formationId: 'shrine_berserker', weight: 20, front: ['dragon_blood_berserker'], back: [] },
        { formationId: 'shrine_boss_golem', weight: 10, front: ['ancient_dragon_golem'], back: [] },
        { formationId: 'shrine_boss_selvator', weight: 5, front: ['memory_of_selvator'], back: [] }
      ]
    };
    return formations[zoneKey] || formations['woods'];
  }

  _getEnemiesForZone(zoneKey, heroLevel) {
    const t = this._getEnemyTemplates();
    const zonePools = {
      woods: [
        { ...t.shadow_slime, key: 'shadow_slime', weight: 1.0, _alreadyScaled: false },
        { ...t.forest_boar, key: 'forest_boar', weight: 1.0, _alreadyScaled: false },
        { ...t.goblin_scout, key: 'goblin_scout', weight: 0.8, _alreadyScaled: false },
        // 关卡设计修复 P1-2：Lv3+ 玩家可见的新过渡敌人
        ...(heroLevel >= 3 ? [{ ...t.shadow_ranger, key: 'shadow_ranger', weight: 0.7, _alreadyScaled: false }] : []),
        ...(heroLevel >= 4 ? [{ ...t.shadow_wolf_pup, key: 'shadow_wolf_pup', weight: 0.6, _alreadyScaled: false }] : [])
      ],
      cavern: [
        { ...t.goblin_warrior, key: 'goblin_warrior', weight: 1.0, _alreadyScaled: false },
        { ...t.skeleton_guard, key: 'skeleton_guard', weight: 0.9, _alreadyScaled: false },
        { ...t.dark_mage, key: 'dark_mage', weight: 0.7, _alreadyScaled: false },
        { ...t.dark_cultist, key: 'dark_cultist', weight: 0.6, _alreadyScaled: false }
      ],
      boulder_mines: [
        { ...t.shadow_wolf, key: 'shadow_wolf', weight: 1.0, _alreadyScaled: false },
        { ...t.rock_golem, key: 'rock_golem', weight: 0.8, _alreadyScaled: false },
        { ...t.dark_cultist, key: 'dark_cultist_mines', weight: 0.6, _alreadyScaled: false },
        ...(heroLevel >= 7 ? [{ ...t.shadow_whelp, key: 'shadow_whelp', weight: 0.05, _alreadyScaled: false }] : [])
      ],
      boulder_pass: [
        { ...t.bandit_scout, key: 'bandit_scout', weight: 1.0, _alreadyScaled: false },
        { ...t.corrupt_knight, key: 'corrupt_knight', weight: 0.8, _alreadyScaled: false },
        { ...t.mountain_bandit, key: 'mountain_bandit', weight: 0.8, _alreadyScaled: false },
        ...(heroLevel >= 8 ? [{ ...t.wind_drake, key: 'wind_drake', weight: 0.3, _alreadyScaled: false }] : [])
      ],
      luminara_plains: [
        { ...t.shadow_stalker, key: 'shadow_stalker', weight: 1.0, _alreadyScaled: false },
        { ...t.corrupted_mage, key: 'corrupted_mage', weight: 0.8, _alreadyScaled: false },
        { ...t.shadow_beast, key: 'shadow_beast', weight: 0.6, _alreadyScaled: false },
        { ...t.crystal_scorpion, key: 'crystal_scorpion', weight: 0.7, _alreadyScaled: false }
      ],
      luminara_ruins: [
        { ...t.ancient_guardian, key: 'ancient_guardian', weight: 1.0, _alreadyScaled: false },
        { ...t.dragon_spirit, key: 'dragon_spirit', weight: 0.7, _alreadyScaled: false },
        { ...t.corrupted_mage, key: 'corrupted_mage_ruins', weight: 0.5, _alreadyScaled: false }
      ],
      capital_road: [
        { ...t.shadow_knight, key: 'shadow_knight', weight: 1.0, _alreadyScaled: false },
        { ...t.royal_traitor, key: 'royal_traitor', weight: 0.8, _alreadyScaled: false },
        { ...t.shadow_assassin, key: 'shadow_assassin', weight: 0.6, _alreadyScaled: false },
        { ...t.shadow_stalker, key: 'shadow_stalker_road', weight: 0.5, _alreadyScaled: false }
      ],
      capital_underground: [
        { ...t.shadow_elite, key: 'shadow_elite', weight: 1.0, _alreadyScaled: false },
        { ...t.dark_bishop, key: 'dark_bishop', weight: 0.8, _alreadyScaled: false },
        { ...t.corrupt_priest, key: 'corrupt_priest', weight: 0.7, _alreadyScaled: false },
        { ...t.flesh_golem, key: 'flesh_golem', weight: 0.5, _alreadyScaled: false },
        { ...t.void_knight, key: 'void_knight_ug', weight: 0.4, _alreadyScaled: false },
        ...(heroLevel >= 18 ? [{ ...t.void_voice, key: 'void_voice', weight: 0.03, _alreadyScaled: false }] : [])
      ],
      peak: [
        { ...t.void_knight, key: 'void_knight_peak', weight: 1.0, _alreadyScaled: false },
        { ...t.shadow_elite, key: 'shadow_elite_peak', weight: 0.7, _alreadyScaled: false },
        { ...t.void_spawn, key: 'void_spawn_peak', weight: 0.6, _alreadyScaled: false },
        ...(heroLevel >= 18 ? [
          { ...t.void_voice, key: 'void_voice_peak', weight: 0.08, _alreadyScaled: false },
          { ...t.netharion, key: 'netharion', weight: 0.02, _alreadyScaled: false }
        ] : [])
      ],
      // 【隐藏区域】东部荒野
      eastern_wilds: [
        { ...t.venom_spider, key: 'venom_spider', weight: 1.0, _alreadyScaled: false },
        { ...t.shadow_wolf, key: 'shadow_wolf_wilds', weight: 0.8, _alreadyScaled: false },
        { ...t.forest_spirit, key: 'forest_spirit', weight: 0.6, _alreadyScaled: false },
        ...(heroLevel >= 6 ? [{ ...t.wild_guardian, key: 'wild_guardian', weight: 0.04, _alreadyScaled: false }] : [])
      ],
      // 【隐藏区域】古代龙神殿
      dragon_shrine: [
        { ...t.dragon_tooth_soldier, key: 'dragon_tooth_soldier', weight: 1.0, _alreadyScaled: false },
        { ...t.rift_creature, key: 'rift_creature', weight: 0.8, _alreadyScaled: false },
        { ...t.dragon_blood_berserker, key: 'dragon_blood_berserker', weight: 0.7, _alreadyScaled: false },
        ...(heroLevel >= 15 ? [
          { ...t.ancient_dragon_golem, key: 'ancient_dragon_golem', weight: 0.05, _alreadyScaled: false },
          { ...t.memory_of_selvator, key: 'memory_of_selvator', weight: 0.03, _alreadyScaled: false }
        ] : [])
      ]
    };
    return zonePools[zoneKey] || zonePools['woods'];
  }

  // ── 战斗逻辑（与之前相同，增加新特殊攻击） ──

  playerAttack(hero, targetIndex) {
    if (!this.inBattle || hero.hp <= 0) return null;
    var attackType = 'melee';
    var validTargets = this.getValidTargets(attackType);
    if (validTargets.length === 0) return { hit: false, messages: [{ text: '没有可以攻击的目标！', cls: '' }] };

    // 选择目标：指定index或自动选第一个
    var enemy;
    if (targetIndex !== undefined && targetIndex >= 0 && targetIndex < this.currentEnemies.length) {
      enemy = this.currentEnemies[targetIndex];
    } else {
      enemy = validTargets[0];
    }
    if (!enemy || enemy.hp <= 0) {
      enemy = validTargets[0];
      if (!enemy) return { hit: false, messages: [{ text: '没有可以攻击的目标！', cls: '' }] };
    }

    // 可达性检查
    if (!this.canTarget(attackType, enemy)) {
      return { hit: false, messages: [{ text: '无法攻击后排的' + enemy.name + '！（需先击败前排敌人）', cls: '' }] };
    }

    var result = { hit: true, crit: false, dmg: 0, enemyDead: false, heroDead: false, messages: [], targetIndex: this.currentEnemies.indexOf(enemy) };

    // Enemy dodge check
    var dodgeChance = parseFloat(window.Config ? window.Config.getParamNum('dodgeBaseChance', 0.05) : 0.05) + (enemy.dodgeBonus || 0);
    if (Math.random() < dodgeChance) {
      result.hit = false;
      result.messages.push({ text: '你的攻击落空了！' + enemy.name + '灵巧地闪避了！', cls: '' });
      if (window.GameAudio) window.GameAudio.sfx('sfx_attack_miss');
      return result;
    }

    var atk = this.getHeroAtk(hero);
    var effectiveDef = window.StatusFX ? window.StatusFX.getEffectiveDef(enemy) : (enemy.def || 0);
    effectiveDef = Math.max(0, effectiveDef + (enemy.defBuff || 0));
    var rawDmg = Math.max(1, atk + Math.floor(Math.random() * 6) - effectiveDef);

    // 站位伤害修正
    var dmgMod = this.calcDamageModifier(enemy, attackType);
    if (dmgMod === 0) {
      return { hit: false, messages: [{ text: '你的近战攻击无法命中后排的' + enemy.name + '！', cls: '' }] };
    }
    rawDmg = Math.floor(rawDmg * dmgMod);

    // Crit calculation
    var critChance = (window.LevelSys ? window.LevelSys.getCritRate(hero) : 0.10) +
      this.comboCount * parseFloat(window.Config ? window.Config.getParamNum('comboCritBonusPerCombo', 0.03) : 0.03);
    if (window.SkillSys && window.SkillSys.getTalentCritRateBonus) {
      critChance += window.SkillSys.getTalentCritRateBonus(hero);
    }
    if (window.SkillSys && window.SkillSys.hasTalentFirstStrikeCrit && window.SkillSys.hasTalentFirstStrikeCrit(hero)) {
      if (!hero._talentFirstStrikeUsed) {
        critChance = 1.0;
        hero._talentFirstStrikeUsed = true;
      }
    }
    var critMult = window.SkillSys ? window.SkillSys.getComboCritMultiplier(hero, this.comboCount) :
      parseFloat(window.Config ? window.Config.getParamNum('critMultiplier', 2.0) : 2.0);
    if (window.SkillSys && window.SkillSys.getTalentCritDmgBonus) {
      critMult += window.SkillSys.getTalentCritDmgBonus(hero);
    }

    if (Math.random() < critChance) {
      rawDmg = Math.floor(rawDmg * critMult);
      result.crit = true;
    }

    // 天赋低血量增伤
    if (window.SkillSys && window.SkillSys.getTalentLowHpDmgBonus) {
      var lowHpBonus = window.SkillSys.getTalentLowHpDmgBonus(hero);
      if (lowHpBonus.bonus > 0 && lowHpBonus.threshold > 0 && hero.hp <= hero.maxHp * lowHpBonus.threshold) {
        rawDmg = Math.floor(rawDmg * (1 + lowHpBonus.bonus));
        result.messages.push({ text: '💢 血怒！伤害提升！', cls: 'dmg' });
      }
    }

    // 天赋全伤害加成
    if (window.SkillSys && window.SkillSys.getTalentAllDmgBonus) {
      var allBonus = window.SkillSys.getTalentAllDmgBonus(hero);
      if (allBonus > 0) rawDmg = Math.floor(rawDmg * (1 + allBonus));
    }

    // ── 力竭承伤加成（+50%）──
    if (enemy.exhaustionTurns > 0) {
      rawDmg = Math.floor(rawDmg * 1.5);
    }

    // ── 莫德雷德阶段检测 ──
    if (enemy.key === 'shadow_knight') {
      var mordredCheck = this._checkMordredPhaseTransition(enemy, rawDmg, hero);
      rawDmg = mordredCheck.actualDmg;
      if (mordredCheck.transition) {
        result.phaseTransition = 2;
        result.messages.push({ text: '💀🌑 暗影纹路在莫德雷德的铠甲上蔓延——诅咒爆发了！！', cls: 'dmg' });
        result.messages.push({ text: '💬 "这诅咒……终于要结束了……"', cls: '' });
        if (window.VfxSys) { window.VfxSys.screenFlash('rgba(60,20,80,0.4)', 600); window.VfxSys.screenShake(4); }
      }
    }

    // ── 魔龙阶段溢出保护 ──
    if (enemy.key === 'netharion' && this.bossPhase > 0) {
      var phaseCheck = this._checkNetharionPhaseTransition(enemy, rawDmg);
      rawDmg = phaseCheck.actualDmg;
      if (phaseCheck.transition) {
        result.phaseTransition = phaseCheck.newPhase;
      }
    } else {
      enemy.hp = Math.max(0, enemy.hp - rawDmg);
    }

    result.dmg = rawDmg;

    var posTag = enemy.row === 'back' ? '后排' : '';
    if (result.crit) {
      this.comboCount++;
      result.messages.push({ text: '🗡 暴击！对' + posTag + enemy.name + '造成' + result.dmg + '点伤害！', cls: 'dmg' });
      if (window.GameAudio) { window.GameAudio.sfx('sfx_attack_crit'); if (window.AudioSys) window.AudioSys.playComboSFX(this.comboCount); }
    } else {
      // 连击断播放失落音效（仅当之前连击≥3）
      if (this.comboCount >= 3 && window.AudioSys) {
        window.AudioSys.playComboBreak(this.comboCount);
      }
      this.comboCount = 0;
      result.messages.push({ text: '🗡 攻击了' + posTag + enemy.name + '，造成' + result.dmg + '点伤害', cls: 'dmg' });
      if (window.GameAudio) window.GameAudio.sfx('sfx_attack_hit');
      // 首击特殊音效
      if (this._firstHit && window.AudioSys) {
        window.AudioSys.playSfx('sfx_first_blood');
        this._firstHit = false;
      }
    }

    result.enemyDead = enemy.hp <= 0 && !result.phaseTransition;
    return result;
  }

  playerDefend(hero) {
    if (!this.inBattle || hero.hp <= 0) return null;
    // Defend against the first alive enemy's attack
    var alive = this.getAllAlive();
    var enemy = alive.length > 0 ? alive[0] : null;
    if (!enemy) return null;
    var extraDef = window.SkillSys ? window.SkillSys.getDefendExtraDef(hero) :
      parseInt(window.Config ? window.Config.getParamNum('defendExtraDef', 4) : 4);
    var reducedDmg = Math.max(0, enemy.atk - this.getHeroDef(hero) - extraDef + Math.floor(Math.random() * 3));
    hero.hp = Math.max(0, hero.hp - reducedDmg);
    if (window.GameAudio) window.GameAudio.sfx('sfx_block');
    return {
      dmgTaken: reducedDmg, blocked: reducedDmg <= 0, heroDead: hero.hp <= 0,
      messages: [{ text: '🛡 防御姿态，' + enemy.name + '只造成了' + reducedDmg + '点伤害。', cls: '' }]
    };
  }

  usePotion(hero) {
    const healPct = parseFloat(window.Config ? window.Config.getParamNum('potionHealPercent', 0.40) : 0.40);
    var preserveChance = this.getPotionPreserveChance(hero);
    var preserved = Math.random() < preserveChance;
    if (!preserved) hero.potions--;
    const heal = Math.floor(hero.maxHp * healPct);
    hero.hp = Math.min(hero.maxHp, hero.hp + heal);
    // 药水音效
    if (window.GameAudio) window.GameAudio.sfx('sfx_potion_use');
    var msgs = [{ text: '🧪 喝下药水，恢复了' + heal + '点生命！', cls: 'heal' }];
    if (preserved) msgs.push({ text: '💬 魅力使你保住了这瓶药水！', cls: 'heal' });
    return { heal, messages: msgs };
  }

  flee(hero) {
    if (!this.inBattle) return { success: false, reason: 'not_in_battle' };
    var hasBoss = this.currentEnemies.some(function(e) { return e.boss; });
    if (hasBoss) {
      if (window.GameAudio) window.GameAudio.sfx('sfx_flee_fail');
      return { success: false, reason: 'boss_cannot_flee', messages: [{ text: '⚡ 无法从BOSS战斗中逃跑！', cls: '' }] };
    }
    const base = parseFloat(window.Config ? window.Config.getParamNum('fleeBaseChance', 0.50) : 0.50);
    const bonus = parseFloat(window.Config ? window.Config.getParamNum('fleePerLevelBonus', 0.03) : 0.03);
    const escaped = Math.random() < (base + hero.level * bonus);
    if (window.GameAudio) {
      window.GameAudio.sfx(escaped ? 'sfx_flee' : 'sfx_flee_fail');
    }
    return {
      success: escaped,
      messages: escaped ?
        [{ text: '🏃 安全逃离了战斗。', cls: '' }] :
        [{ text: '逃跑失败！敌人拦住了去路！', cls: 'dmg' }]
    };
  }

  enemyTurn(hero) {
    if (!this.inBattle || hero.hp <= 0) return null;
    var allResults = { type: 'multi', attacks: [], heroDead: false, messages: [], totalDmg: 0 };

    var alive = this.getAllAlive();
    for (var i = 0; i < alive.length; i++) {
      var enemy = alive[i];
      if (enemy.hp <= 0) continue;

      // 状态处理
      if (window.StatusFX) {
        var status = window.StatusFX.processEnemyTurn(enemy);
        if (status.stunned) {
          allResults.messages.push({ text: enemy.name + '无法行动！', cls: '' });
          continue;
        }
        if (status.dead) {
          // 修复：原静默 continue，流血/中毒致死无任何反馈；合并伤害文案并提示死亡
          if (status.messages && status.messages.length > 0) {
            allResults.messages = allResults.messages.concat(status.messages);
          }
          allResults.messages.push({ text: '💀 ' + enemy.name + ' 因持续伤害倒下了！', cls: 'dmg' });
          continue;
        }
        if (status.messages && status.messages.length > 0) {
          allResults.messages = allResults.messages.concat(status.messages);
        }
      }

      // ── 魔龙Boss阶段AI / 火蜥蜴AI ──
      if (enemy.key === 'netharion' && this.bossPhase > 0) {
        this._netharionPhaseTurn(enemy, hero, allResults);
        if (allResults.heroDead) break;
        continue;
      }
      if (enemy.key.indexOf('fire_lizard') === 0) {
        this._fireLizardTurn(enemy, hero, allResults);
        if (allResults.heroDead) break;
        continue;
      }

      // ── 莫德雷德 Phase 2 AI ──
      if (enemy.key === 'shadow_knight' && enemy._mordredPhase >= 2) {
        this._mordredP2Turn(enemy, hero, allResults);
        if (hero.hp <= 0) { allResults.heroDead = true; break; }
        continue;
      }

      // AI目标选择
      var attackType = enemy.attackType || 'melee';
      var targetInfo = this._pickEnemyTarget(enemy, attackType, hero);
      if (!targetInfo) continue;

      // 英雄闪避
      if (targetInfo.ref === hero) {
        var heroDodge = (window.LevelSys ? window.LevelSys.getDodgeRate(hero) : 0.05)
          + (window.SkillSys ? window.SkillSys.getDodgeBonus(hero) : 0);
        if (window.SkillSys && window.SkillSys.getTalentDodgeBonus) {
          heroDodge += window.SkillSys.getTalentDodgeBonus(hero);
        }
        if (heroDodge > 0 && Math.random() < heroDodge) {
          allResults.messages.push({ text: '💨 你闪避了' + enemy.name + '的攻击！', cls: 'heal' });
          continue;
        }
      }

      // 特殊攻击判定
      var specialChance = parseFloat(window.Config ? window.Config.getParamNum('enemySpecialChance', 0.25) : 0.25);
      if (enemy.special && enemy.special !== '0' && Math.random() < specialChance) {
        var specialResult = this._enemySpecial(hero, enemy, targetInfo);
        allResults.messages = allResults.messages.concat(specialResult.messages);
        allResults.totalDmg += specialResult.dmg;
        if (specialResult.heroDead) { allResults.heroDead = true; break; }
        continue;
      }

      // 普通攻击
      var targetDef = targetInfo.ref === hero ? this.getHeroDef(hero) : (targetInfo.ref.def || 0);
      var rawDmg = Math.max(1, enemy.atk + Math.floor(Math.random() * 4) - targetDef);

      // 护盾吸收（仅对英雄）
      if (targetInfo.ref === hero && hero._combatShield > 0) {
        var hadShield = hero._combatShield;
        var absorbed = Math.min(hero._combatShield, rawDmg);
        hero._combatShield -= absorbed;
        rawDmg -= absorbed;
        // 护盾归零 → 破碎音效
        if (hadShield > 0 && hero._combatShield === 0 && window.AudioSys) {
          window.AudioSys.playSfx('sfx_shield_break');
        }
        if (absorbed > 0) {
          allResults.messages.push({ text: '🛡 龙裔护盾吸收了' + absorbed + '点伤害！', cls: 'heal' });
        }
      }

      // 敌人暴击
      var enemyCritChance = parseFloat(window.Config ? window.Config.getParamNum('enemyCritChanceBase', 0.08) : 0.08);
      if (Math.random() < enemyCritChance) {
        var enemyCritMult = parseFloat(window.Config ? window.Config.getParamNum('enemyCritMultiplier', 1.8) : 1.8);
        rawDmg = Math.floor(rawDmg * enemyCritMult);
        allResults.messages.push({ text: '💢 ' + enemy.name + '发动了暴击！造成' + rawDmg + '点伤害！', cls: 'dmg' });
        if (window.GameAudio) window.GameAudio.sfx('sfx_enemy_crit');
      } else if (rawDmg > 0) {
        var targetName = targetInfo.ref === hero ? '你' : (targetInfo.ref.name || '同伴');
        allResults.messages.push({ text: enemy.name + '对' + targetName + '发动攻击，造成' + rawDmg + '点伤害！', cls: 'dmg' });
        if (window.GameAudio) window.GameAudio.sfx('sfx_enemy_attack');
      }

      allResults.totalDmg += rawDmg;

      // CHA 鼓舞：同伴HP<30%触发DEF+30%
      if (targetInfo.ref !== hero && targetInfo.ref.hp > 0) {
        this.tryInspire(hero, targetInfo.ref);
      }
      // 同伴受鼓舞时伤害-30%
      var companionDmg = rawDmg;
      if (targetInfo.ref !== hero && targetInfo.ref._inspired) {
        companionDmg = Math.floor(rawDmg * 0.70);
      }
      // 对目标造成伤害
      if (targetInfo.ref === hero) {
        hero.hp = Math.max(0, hero.hp - rawDmg);
      } else {
        targetInfo.ref.hp = Math.max(0, (targetInfo.ref.hp || 0) - companionDmg);
      }

      // 天赋荆棘反伤
      if (rawDmg > 0 && targetInfo.ref === hero && window.SkillSys && window.SkillSys.getTalentThorns) {
        var thornsPct = window.SkillSys.getTalentThorns(hero);
        if (thornsPct > 0) {
          var thornsDmg = Math.floor(rawDmg * thornsPct);
          enemy.hp = Math.max(0, enemy.hp - thornsDmg);
          allResults.messages.push({ text: '🌿 荆棘之甲反弹' + thornsDmg + '点伤害！', cls: 'dmg' });
        }
      }

      if (hero.hp <= 0) { allResults.heroDead = true; break; }
    }

    allResults.heroDead = hero.hp <= 0;
    return allResults;
  }

  _pickEnemyTarget(enemy, attackType, hero) {
    if (attackType === 'ranged' || attackType === 'magic') {
      return this._targetLowestHpBack(hero);
    }
    return this._targetLowestConFront(hero);
  }

  _enemySpecial(hero, enemy, targetInfo) {
    if (!targetInfo) targetInfo = { ref: hero };
    const type = enemy.special;
    const result = { type: 'special', dmg: 0, heroDead: false, messages: [], specialType: type };
    let dmg = 0;

    switch (type) {
      case 'charge':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.3) - this.getHeroDef(hero) + 2);
        result.messages.push({ text: '🐗 ' + enemy.name + '发起冲锋！造成' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'poisonDart':
        dmg = Math.max(1, enemy.atk - this.getHeroDef(hero));
        hero.poisonTurns = (hero.poisonTurns || 0) + 2;
        result.messages.push({ text: '🎯 ' + enemy.name + '射出毒镖！' + dmg + '点伤害，你中毒了！（2回合）', cls: 'dmg' });
        break;
      case 'rage':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.5) - this.getHeroDef(hero));
        enemy.def = Math.max(1, enemy.def - 2);
        result.messages.push({ text: '😤 ' + enemy.name + '陷入狂暴！造成' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'boneArmor':
        if (window.StatusFX) window.StatusFX.applyDefBuff(enemy, 3);
        result.dmg = 0;
        result.messages.push({ text: '🦴 ' + enemy.name + '召唤了骨甲护体！', cls: '' });
        return result;
      case 'darkBolt':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.4) - this.getHeroDef(hero) + 3);
        result.messages.push({ text: '🔮 ' + enemy.name + '释放了暗影箭！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'shieldBash':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.2) - this.getHeroDef(hero));
        hero.stunTurns = (hero.stunTurns || 0) + 1;
        result.messages.push({ text: '🛡 ' + enemy.name + '发动盾击！你被眩晕了！（1回合）', cls: 'dmg' });
        break;
      case 'fireBreath':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.6) - this.getHeroDef(hero));
        hero.poisonTurns = (hero.poisonTurns || 0) + 1;
        result.messages.push({ text: '🔥 ' + enemy.name + '喷吐烈焰！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'shadowFlame':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - this.getHeroDef(hero));
        result.messages.push({ text: '🌑 ' + enemy.name + '释放了暗影吐息！！' + dmg + '点毁灭性伤害！！', cls: 'dmg' });
        break;
      // 新增特殊攻击类型
      case 'shadowCurse':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.3) - this.getHeroDef(hero));
        hero.atkBuff = Math.max(0, hero.atkBuff - 1);
        result.messages.push({ text: '🌑 ' + enemy.name + '施加了暗影诅咒！' + dmg + '点伤害，攻击力下降！', cls: 'dmg' });
        break;
      case 'packTactics':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.8) - this.getHeroDef(hero));
        result.messages.push({ text: '🐺 ' + enemy.name + '发动了群体战术！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'boulderThrow':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.6) - this.getHeroDef(hero) + 5);
        hero.stunTurns = (hero.stunTurns || 0) + 1;
        result.messages.push({ text: '🪨 ' + enemy.name + '投掷巨岩！' + dmg + '点伤害，你被击晕！（1回合）', cls: 'dmg' });
        break;
      case 'shadowStep':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - Math.floor(this.getHeroDef(hero) * 0.5));
        result.messages.push({ text: '👤 ' + enemy.name + '从暗影中突袭！' + dmg + '点伤害！（穿透防御）', cls: 'dmg' });
        break;
      case 'shadowAmbush':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.2) - this.getHeroDef(hero));
        result.messages.push({ text: '🌑 ' + enemy.name + '发动暗影伏击！！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'darkStorm':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.8) - this.getHeroDef(hero));
        hero.poisonTurns = (hero.poisonTurns || 0) + 2;
        result.messages.push({ text: '⛈ ' + enemy.name + '召唤暗影风暴！' + dmg + '点伤害+中毒！', cls: 'dmg' });
        break;
      case 'devourShadow':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.7) - this.getHeroDef(hero));
        enemy.hp = Math.min(enemy.maxHp, enemy.hp + Math.floor(dmg * 0.5));
        result.messages.push({ text: '🕳 ' + enemy.name + '吞噬暗影！' + dmg + '点伤害，回复了生命！', cls: 'dmg' });
        break;
      case 'ancientWrath':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - this.getHeroDef(hero) + 10);
        result.messages.push({ text: '⚡ ' + enemy.name + '释放古代龙族之怒！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'dragonEcho':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.5) - this.getHeroDef(hero));
        hero.stunTurns = (hero.stunTurns || 0) + 1;
        result.messages.push({ text: '🐉 ' + enemy.name + '发出龙魂回响！' + dmg + '点伤害，龙威震慑了你！', cls: 'dmg' });
        break;
      case 'deathCharge':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - this.getHeroDef(hero));
        result.messages.push({ text: '💀 ' + enemy.name + '发动死亡冲锋！！' + dmg + '点伤害！！', cls: 'dmg' });
        break;
      case 'formationStrike':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.6) - this.getHeroDef(hero) + 3);
        result.messages.push({ text: '⚔ ' + enemy.name + '发动军阵合击！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'shadowBlade':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.3) - this.getHeroDef(hero));
        result.messages.push({ text: '🗡 ' + enemy.name + '释放暗影刀锋！！' + dmg + '点毁灭性伤害！！', cls: 'dmg' });
        break;
      case 'voidBolt':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.5) - this.getHeroDef(hero));
        hero.atkBuff = Math.max(0, hero.atkBuff - 2);
        result.messages.push({ text: '🕳 ' + enemy.name + '释放虚空之箭！！' + dmg + '点伤害，攻击力大幅下降！', cls: 'dmg' });
        break;
      case 'voidSlash':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.8) - this.getHeroDef(hero));
        result.messages.push({ text: '🌑 ' + enemy.name + '挥出虚空斩！！' + dmg + '点毁灭性伤害！！', cls: 'dmg' });
        break;
      case 'voidAnnihilate':
        dmg = Math.max(1, Math.floor(enemy.atk * 3.5) - Math.floor(this.getHeroDef(hero) * 0.3));
        result.messages.push({ text: '💀 ' + enemy.name + '释放了虚空湮灭！！！' + dmg + '点致命伤害！！！', cls: 'dmg' });
        break;
      case 'dragonCataclysm':
        dmg = Math.max(1, Math.floor(enemy.atk * 4.0) - this.getHeroDef(hero));
        result.messages.push({ text: '🐉🌑 奈萨里奥释放了灭世龙息！！！' + dmg + '点毁灭性伤害！！！', cls: 'dmg' });
        break;
      // ── 隐藏区域 / 新增敌人特殊攻击 ──────────
      case 'venomBite':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.3) - this.getHeroDef(hero));
        hero.poisonTurns = (hero.poisonTurns || 0) + 3;
        result.messages.push({ text: '🕷 ' + enemy.name + '注入暗影毒素！' + dmg + '点伤害，深度中毒！（3回合）', cls: 'dmg' });
        break;
      case 'natureRage':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.8) - this.getHeroDef(hero));
        result.messages.push({ text: '🌿💢 ' + enemy.name + '释放了被扭曲的自然之力！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'earthShatter':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.2) - this.getHeroDef(hero) + 8);
        hero.stunTurns = (hero.stunTurns || 0) + 1;
        result.messages.push({ text: '🪨💥 ' + enemy.name + '震裂大地！！' + dmg + '点伤害，你被击晕！（1回合）', cls: 'dmg' });
        break;
      case 'boneLance':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - this.getHeroDef(hero));
        hero.poisonTurns = (hero.poisonTurns || 0) + 1;
        result.messages.push({ text: '🦴 ' + enemy.name + '投掷了龙牙骨矛！' + dmg + '点伤害，暗影侵蚀！（1回合中毒）', cls: 'dmg' });
        break;
      case 'riftSlash':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.4) - Math.floor(this.getHeroDef(hero) * 0.6));
        result.messages.push({ text: '🌀 ' + enemy.name + '撕裂了空间！' + dmg + '点伤害！（无视大半防御）', cls: 'dmg' });
        break;
      case 'bloodFrenzy':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.6) - this.getHeroDef(hero));
        enemy.atk = Math.floor(enemy.atk * 1.15);
        result.messages.push({ text: '🩸 ' + enemy.name + '龙血沸腾！！' + dmg + '点伤害，攻击力永久提升！', cls: 'dmg' });
        break;
      case 'dragonJudgment':
        dmg = Math.max(1, Math.floor(enemy.atk * 3.0) - this.getHeroDef(hero) + 15);
        result.messages.push({ text: '🐉⚖ ' + enemy.name + '释放了龙神的审判！！' + dmg + '点毁灭性伤害！！', cls: 'dmg' });
        break;
      case 'ambush':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.0) - Math.floor(this.getHeroDef(hero) * 0.5));
        result.messages.push({ text: '🏹 ' + enemy.name + '从暗处发动伏击！' + dmg + '点伤害！（半穿防）', cls: 'dmg' });
        break;
      case 'windGust':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.6) - this.getHeroDef(hero));
        hero.stunTurns = (hero.stunTurns || 0) + 1;
        result.messages.push({ text: '🌪 ' + enemy.name + '掀起狂风！' + dmg + '点伤害，你被吹飞！（眩晕1回合）', cls: 'dmg' });
        break;
      case 'assassinate':
        dmg = Math.max(1, Math.floor(enemy.atk * 3.0) - Math.floor(this.getHeroDef(hero) * 0.3));
        result.messages.push({ text: '🗡💀 ' + enemy.name + '发动了致命刺杀！！！' + dmg + '点伤害！！', cls: 'dmg' });
        break;
      case 'profaneLight':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.2) - this.getHeroDef(hero));
        hero.blessingStacks = Math.max(0, hero.blessingStacks - 3);
        result.messages.push({ text: '✝🌑 ' + enemy.name + '施放了亵渎之光！' + dmg + '点伤害，女神祝福被削弱！', cls: 'dmg' });
        break;
      case 'fleshMend':
        const heal = Math.floor(enemy.maxHp * 0.25);
        enemy.hp = Math.min(enemy.maxHp, enemy.hp + heal);
        result.dmg = 0;
        result.messages.push({ text: '🧟 ' + enemy.name + '缝合了伤口！恢复了' + heal + '点生命！', cls: 'heal' });
        return result;
      case 'crystalShard':
        dmg = Math.max(1, Math.floor(enemy.atk * 1.5) - this.getHeroDef(hero) + 6);
        result.messages.push({ text: '💎 ' + enemy.name + '发射了辉石晶片！' + dmg + '点伤害！', cls: 'dmg' });
        break;
      case 'voidLash':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.5) - this.getHeroDef(hero));
        hero.atkBuff = Math.max(0, hero.atkBuff - 1);
        result.messages.push({ text: '🕳 ' + enemy.name + '伸出虚空触须！' + dmg + '点伤害，攻击力下降！', cls: 'dmg' });
        break;
      case 'heroicBlade':
        dmg = Math.max(1, Math.floor(enemy.atk * 2.5) - this.getHeroDef(hero));
        result.messages.push({ text: '⚔✨ 塞尔瓦托施展了英雄剑技！' + dmg + '点伤害！"这一剑——你看清楚了吗？"', cls: 'dmg' });
        break;
    }

    // 修复：特殊攻击此前无视龙裔护盾（与普攻路径不一致）——护盾先吸收伤害
    if (targetInfo.ref === hero && hero._combatShield > 0) {
      var shieldAbsorb = Math.min(hero._combatShield, dmg);
      hero._combatShield -= shieldAbsorb;
      dmg -= shieldAbsorb;
      if (shieldAbsorb > 0) result.messages.push({ text: '🛡 龙裔护盾吸收了' + shieldAbsorb + '点伤害！', cls: 'heal' });
    }

    result.dmg = dmg;
    // 对目标造成伤害
    if (targetInfo.ref === hero) {
      hero.hp = Math.max(0, hero.hp - dmg);
    } else {
      targetInfo.ref.hp = Math.max(0, (targetInfo.ref.hp || 0) - dmg);
    }

    // 天赋荆棘反伤（仅英雄受击时）
    if (dmg > 0 && targetInfo.ref === hero && window.SkillSys && window.SkillSys.getTalentThorns) {
      var thornsPct2 = window.SkillSys.getTalentThorns(hero);
      if (thornsPct2 > 0) {
        var thornsDmg2 = Math.floor(dmg * thornsPct2);
        enemy.hp = Math.max(0, enemy.hp - thornsDmg2);
        result.messages.push({ text: '🌿 荆棘之甲反弹' + thornsDmg2 + '点伤害！', cls: 'dmg' });
      }
    }

    result.heroDead = hero.hp <= 0;
    // 特殊攻击音效
    if (window.GameAudio) {
      const sfxMap = {
        charge:'sfx_special_earth', poisonDart:'sfx_special_poison', rage:'sfx_crit',
        boneArmor:'sfx_block', darkBolt:'sfx_special_shadow', shieldBash:'sfx_block',
        fireBreath:'sfx_special_fire', shadowFlame:'sfx_special_fire',
        shadowCurse:'sfx_special_shadow', packTactics:'sfx_special_earth',
        boulderThrow:'sfx_special_earth', shadowStep:'sfx_special_shadow',
        shadowAmbush:'sfx_special_shadow', darkStorm:'sfx_special_lightning',
        devourShadow:'sfx_special_shadow', ancientWrath:'sfx_special_lightning',
        dragonEcho:'sfx_special_dragon', deathCharge:'sfx_special_shadow',
        formationStrike:'sfx_special_earth', shadowBlade:'sfx_special_shadow',
        voidBolt:'sfx_special_void', voidSlash:'sfx_special_void',
        voidAnnihilate:'sfx_special_void', dragonCataclysm:'sfx_special_dragon',
        venomBite:'sfx_special_poison', natureRage:'sfx_special_earth',
        earthShatter:'sfx_special_earth', boneLance:'sfx_special_shadow',
        riftSlash:'sfx_special_void', bloodFrenzy:'sfx_crit',
        dragonJudgment:'sfx_special_dragon', ambush:'sfx_special_shadow',
        windGust:'sfx_special_ice', assassinate:'sfx_special_shadow',
        profaneLight:'sfx_special_fire', crystalShard:'sfx_special_ice',
        voidLash:'sfx_special_void', heroicBlade:'sfx_crit'
      };
      window.GameAudio.sfx(sfxMap[type] || 'sfx_special_shadow');
    }
    return result;
  }

  getVictoryRewards() {
    var totalGold = 0;
    var totalXp = 0;
    for (var i = 0; i < this.currentEnemies.length; i++) {
      var e = this.currentEnemies[i];
      totalGold += e.gold[0] + Math.floor(Math.random() * (e.gold[1] - e.gold[0] + 1));
      totalXp += e.xp || 0;
    }
    return { gold: totalGold, xp: totalXp };
  }

  rollLootDrop(hero) {
    const drops = [];
    const potionChance = parseFloat(window.Config ? window.Config.getParamNum('dropPotionChance', 0.18) : 0.18);
    const goldChance = parseFloat(window.Config ? window.Config.getParamNum('dropGoldChance', 0.06) : 0.06);

    if (Math.random() < potionChance) {
      hero.potions++;
      drops.push({ type: 'potion', text: '💊 获得1瓶药水！' });
      if (window.AudioSys) window.AudioSys.playSfx('sfx_rare_drop');
    } else if (Math.random() < goldChance && hero.gold < 600) {
      const mult = parseFloat(window.Config ? window.Config.getParamNum('dropGoldMultiplier', 0.50) : 0.50);
      const bonus = Math.floor(this.getVictoryRewards().gold * mult);
      hero.gold += bonus;
      drops.push({ type: 'gold', text: '💰 额外获得' + bonus + '金币！', amount: bonus });
      if (window.AudioSys) window.AudioSys.playSfx('sfx_rare_drop');
    }
    return drops;
  }

  handleDeath(hero) {
    // Indomitable Will: check death save first
    if (window.SkillSys && window.SkillSys.checkDeathSave(hero)) {
      return { saved: true, msg: '💪 不屈意志！你拒绝倒下，HP锁定为1！' };
    }
    // 天赋免死次数
    if (window.SkillSys && window.SkillSys.getTalentDeathSaveBonus) {
      var talentSaves = window.SkillSys.getTalentDeathSaveBonus(hero);
      var usedTalentSaves = hero._talentDeathSavesUsed || 0;
      if (usedTalentSaves < talentSaves) {
        hero._talentDeathSavesUsed = usedTalentSaves + 1;
        hero.hp = 1;
        if (window.GameAudio) window.GameAudio.sfx('sfx_levelup');
        return { saved: true, msg: '🔥 天赋·不死之魂！你拒绝倒下，HP锁定为1！（剩余免死：' + (talentSaves - hero._talentDeathSavesUsed) + '）' };
      }
    }
    // WIL (emotion) 免死检定：概率 = emotion × 0.008
    var deathSaveChance = window.LevelSys ? window.LevelSys.getStatusResist(hero) : 0;
    if (deathSaveChance > 0 && !hero._deathSaveUsed && Math.random() < deathSaveChance) {
      hero._deathSaveUsed = true;
      hero.hp = 1;
      if (window.GameAudio) window.GameAudio.sfx('sfx_levelup');
      return { saved: true, msg: '✨ 坚强的意志让你从死亡边缘挣扎了回来！HP锁定为1！' };
    }
    var lostGold = hero.gold;
    var lostWeapon = hero.weapon;
    var lostArmor = hero.armor;
    hero.hp = hero.maxHp;
    hero.gold = 0;
    hero.weapon = null;
    hero.armor = null;
    hero.blessingStacks = 0;
    if (window.StatusFX) window.StatusFX.clearAll(hero);
    if (window.GameAudio) window.GameAudio.sfx('sfx_player_death');
    return { saved: false, lostGold, lostWeapon, lostArmor };
  }

  /** 战后被动处理（Bloodlust回血） */
  processPostVictoryPassives(hero) {
    var heal = window.SkillSys ? window.SkillSys.getHealOnKill(hero) : 0;
    if (heal > 0) {
      hero.hp = Math.min(hero.maxHp, hero.hp + heal);
      return heal;
    }
    return 0;
  }

  endBattle() {
    this.inBattle = false;
    this.comboCount = 0;
    this._firstHit = false;
    this.currentEnemies = [];
    this.currentFormation = null;
    this.bossPhase = 0;
    this._netharionTurnCounter = 0;
    this._phaseTransitionQueued = false;
    this._pendingOverflow = 0;
    this._nextPhase = 0;
    if (window.SkillSys) window.SkillSys.resetAllCooldowns();
    // 重置音乐参数
    if (window.AudioSys) window.AudioSys.setParam('combatIntensity', 0);
    // 修复（2026-10-10 审查）：hero 战斗状态清理收口到 endBattle。
    // 原先只有胜利/通用Boss/死亡三个路径手动调 StatusFX.clearAll，
    // 逃跑成功与最终Boss胜利两条路径漏调 → 玩家带中毒/眩晕回城，
    // 且 save_manager 会把这些残留持久化进存档（save.json 带毒），
    // 下一场开局还会被自己的眩晕锁一回合。
    // 现在所有结束路径（含未来新增）统一在此清理，幂等无害。
    if (window.StatusFX && window.Game && window.Game.hero) {
      window.StatusFX.clearAll(window.Game.hero);
    }
  }

  // ═══════════════════════════════════════════════════════════
  // 魔龙奈萨里奥三阶段Boss战
  // ═══════════════════════════════════════════════════════════

  _getNetharion() {
    for (var i = 0; i < this.currentEnemies.length; i++) {
      if (this.currentEnemies[i].key === 'netharion' && this.currentEnemies[i].hp > 0) {
        return this.currentEnemies[i];
      }
    }
    return null;
  }

  _initNetharionBoss(hero) {
    this.bossPhase = 1;
    this._netharionTurnCounter = 0;
    this._phaseTransitionQueued = false;
    this._pendingOverflow = 0;
    this._nextPhase = 0;

    var netharion = this._getNetharion();
    if (!netharion) return;

    netharion.row = 'front';
    netharion._netharionBaseAtk = netharion.atk;

    if (Math.random() < 0.5) {
      this._spawnFireLizard();
    }

    if (hero) { hero._rowSwitchesUsed = 0; hero._talentFirstStrikeUsed = false; }

    window.Game.addLog('🐉 暗影魔龙奈萨里奥展开了遮天蔽日的双翼——战斗开始！', 'story');
  }

  _spawnFireLizard() {
    var t = this._getEnemyTemplates().fire_lizard;
    var pos = this.currentEnemies.length;
    var lizard = {
      key: 'fire_lizard_' + Date.now(),
      name: t.name,
      hp: 35, maxHp: 35,
      atk: 36, def: 22,
      xp: t.xp, gold: t.gold,
      special: '0',
      boss: false,
      attackType: 'melee',
      row: 'front',
      position: pos,
      stunTurns: 0, bleedTurns: 0, poisonTurns: 0, defBuff: 0, burnTurns: 0,
      shadowErosionStacks: 0, shadowErosionTurns: 0, fearTurns: 0, exhaustionTurns: 0,
      _summoned: true
    };
    this.currentEnemies.push(lizard);
    return lizard;
  }

  _spawnFireLizards(count) {
    for (var i = 0; i < count; i++) { this._spawnFireLizard(); }
  }

  _removeFireLizards() {
    this.currentEnemies = this.currentEnemies.filter(function(e) {
      return e.key.indexOf('fire_lizard') !== 0;
    });
  }

  _countAliveFireLizards() {
    var count = 0;
    for (var i = 0; i < this.currentEnemies.length; i++) {
      if (this.currentEnemies[i].key.indexOf('fire_lizard') === 0 && this.currentEnemies[i].hp > 0) {
        count++;
      }
    }
    return count;
  }

  // ── 溢出伤害保护 ──────────────────────────

  _checkNetharionPhaseTransition(enemy, rawDmg) {
    if (enemy.key !== 'netharion' || this.bossPhase === 0 || this.bossPhase === 3) {
      enemy.hp = Math.max(0, enemy.hp - rawDmg);
      return { actualDmg: rawDmg, transition: false };
    }

    var currentHp = enemy.hp;
    var newHp = currentHp - rawDmg;

    if (this.bossPhase === 1 && newHp <= Math.floor(enemy.maxHp * 0.5)) {
      var threshold = Math.floor(enemy.maxHp * 0.5);
      var phaseDmg = currentHp - threshold;
      enemy.hp = threshold;
      this._pendingOverflow = Math.max(0, rawDmg - phaseDmg);
      this._phaseTransitionQueued = true;
      this._nextPhase = 2;
      return { actualDmg: phaseDmg, transition: true, newPhase: 2 };
    }

    if (this.bossPhase === 2 && newHp <= Math.floor(enemy.maxHp * 0.26)) {
      var threshold2 = Math.floor(enemy.maxHp * 0.26);
      var phaseDmg2 = currentHp - threshold2;
      enemy.hp = threshold2;
      this._pendingOverflow = Math.max(0, rawDmg - phaseDmg2);
      this._phaseTransitionQueued = true;
      this._nextPhase = 3;
      return { actualDmg: phaseDmg2, transition: true, newPhase: 3 };
    }

    enemy.hp = Math.max(0, newHp);
    return { actualDmg: rawDmg, transition: false };
  }

  _executeNetharionPhaseTransition(hero) {
    this._phaseTransitionQueued = false;
    var newPhase = this._nextPhase;
    this._nextPhase = 0;

    if (newPhase === 2) return this._netharionP1toP2(hero);
    if (newPhase === 3) return this._netharionP2toP3(hero);
    return null;
  }

  _netharionP1toP2(hero) {
    var netharion = this._getNetharion();
    if (!netharion) return null;

    if (window.StatusFX) window.StatusFX.clearDebuffsOnly(netharion);
    netharion.row = 'back';
    this.bossPhase = 2;
    this._netharionTurnCounter = 0;

    this._spawnFireLizards(2);

    var overflow = this._pendingOverflow;
    this._pendingOverflow = 0;
    if (overflow > 0) {
      var p2Threshold = Math.floor(netharion.maxHp * 0.26);
      var p2Hp = netharion.hp;
      if (overflow >= (p2Hp - p2Threshold)) {
        var p2Dmg = p2Hp - p2Threshold;
        netharion.hp = p2Threshold;
        this._pendingOverflow = overflow - p2Dmg;
        this._phaseTransitionQueued = true;
        this._nextPhase = 3;
      } else {
        netharion.hp = Math.max(p2Threshold, p2Hp - overflow);
      }
    }

    return { phase: 2, messages: [
      { text: '🐉💥 奈萨里奥发出震天咆哮，展开双翼腾空而起！', cls: 'story' },
      { text: '🌑 暗影能量从火山口喷涌而出，战场被黑暗笼罩……', cls: 'story' },
      { text: '🔥 地面裂缝中爬出了火蜥蜴！', cls: 'story' },
      { text: '⚠ 龙已升至后排——近战攻击无法命中！', cls: 'dmg' }
    ]};
  }

  _netharionP2toP3(hero) {
    var netharion = this._getNetharion();
    if (!netharion) return null;

    var selfDmg = Math.floor(netharion.maxHp * 0.05);
    netharion.hp = Math.max(0, netharion.hp - selfDmg);

    this._removeFireLizards();
    netharion.row = 'front';
    netharion.atk = Math.floor((netharion._netharionBaseAtk || netharion.atk) * 1.3);

    if (window.StatusFX) window.StatusFX.clearDebuffsOnly(netharion);

    this.bossPhase = 3;
    this._netharionTurnCounter = 0;

    var overflow = this._pendingOverflow;
    this._pendingOverflow = 0;
    if (overflow > 0) {
      netharion.hp = Math.max(0, netharion.hp - overflow);
    }

    return { phase: 3, messages: [
      { text: '🐉💀 "这不可能——！！"奈萨里奥痛苦地嚎叫！', cls: 'story' },
      { text: '🌑 暗影力量开始反噬——黑色裂纹从龙翼蔓延至全身！', cls: 'story' },
      { text: '💥 龙从高空坠落，冲击波将所有火蜥蜴震飞！', cls: 'story' },
      { text: '⚡ "既然如此……让我带你一起去死！！"', cls: 'dmg' },
      { text: '⚠ 奈萨里奥陷入暴走状态！ATK×1.3！但已落回地面！', cls: 'dmg' }
    ]};
  }

  // ── Phase 1 AI ──────────────────────────────

  _netharionPhaseTurn(enemy, hero, allResults) {
    if (this.bossPhase === 1) this._netharionP1Turn(enemy, hero, allResults);
    else if (this.bossPhase === 2) this._netharionP2Turn(enemy, hero, allResults);
    else if (this.bossPhase === 3) this._netharionP3Turn(enemy, hero, allResults);
    this._netharionTurnCounter++;
  }

  _netharionP1Turn(enemy, hero, allResults) {
    var turnInPhase = this._netharionTurnCounter;
    if (turnInPhase % 3 === 0) {
      this._netharionClawRend(enemy, hero, allResults);
    } else {
      this._netharionShadowBreath(enemy, hero, allResults);
    }
  }

  _netharionClawRend(enemy, hero, allResults) {
    var target = this._targetLowestConFront(hero);
    if (!target) return;

    var targetDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var effectiveDef = Math.floor(targetDef * 0.8);
    var rawDmg = Math.max(1, Math.floor(enemy.atk * 2.0) + Math.floor(Math.random() * 4) - effectiveDef);

    if (target.ref === hero && hero._combatShield > 0) {
      var absorbed = Math.min(hero._combatShield, rawDmg);
      hero._combatShield -= absorbed;
      rawDmg -= absorbed;
      if (absorbed > 0) allResults.messages.push({ text: '🛡 护盾吸收了' + absorbed + '点伤害！', cls: 'heal' });
    }

    if (target.ref === hero) {
      hero.hp = Math.max(0, hero.hp - rawDmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - rawDmg);
    }

    var targetName = target.ref === hero ? '你' : (target.ref.name || '同伴');
    allResults.messages.push({ text: '🐉🦴 奈萨里奥发动【龙爪撕裂】！对' + targetName + '造成' + rawDmg + '点伤害！（无视20%护甲）', cls: 'dmg' });
    allResults.totalDmg += rawDmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  _netharionShadowBreath(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var frontTargets = [];
    if ((hero.row || 'front') === 'front' && hero.hp > 0) frontTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].row === 'front' && companions[i].hp > 0) {
        frontTargets.push({ ref: companions[i], name: companions[i].name });
      }
    }

    for (var j = 0; j < frontTargets.length; j++) {
      var t = frontTargets[j];
      var tDef = t.ref === hero ? this.getHeroDef(hero) : (t.ref.def || 0);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.5) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) {
          var a2 = Math.min(hero._combatShield, dmg);
          hero._combatShield -= a2;
          dmg -= a2;
        }
        hero.hp = Math.max(0, hero.hp - dmg);
        if (window.StatusFX) window.StatusFX.applyShadowErosion(hero, 1, 3);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
        if (window.StatusFX) window.StatusFX.applyShadowErosion(t.ref, 1, 3);
      }

      allResults.messages.push({ text: '🌑🔥 暗影吐息灼烧' + t.name + '！造成' + dmg + '点伤害，[暗影侵蚀]层数+1！', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }

    if (frontTargets.length === 0) {
      var d2 = Math.max(1, Math.floor(enemy.atk * 1.5) - this.getHeroDef(hero));
      hero.hp = Math.max(0, hero.hp - d2);
      if (window.StatusFX) window.StatusFX.applyShadowErosion(hero, 1, 3);
      allResults.messages.push({ text: '🌑🔥 暗影吐息命中了你！造成' + d2 + '点伤害，[暗影侵蚀]+1！', cls: 'dmg' });
      allResults.totalDmg += d2;
    }

    if (hero.hp <= 0) allResults.heroDead = true;
  }

  // ── Phase 2 AI ──────────────────────────────

  _netharionP2Turn(enemy, hero, allResults) {
    var targetCount = (this._netharionTurnCounter % 2 === 0) ? 2 : 1;
    var lizardCount = this._countAliveFireLizards();
    if (lizardCount < targetCount) {
      this._spawnFireLizards(targetCount - lizardCount);
      allResults.messages.push({ text: '🔥 奈萨里奥召唤了火蜥蜴！（当前' + targetCount + '只）', cls: '' });
    }

    var turnInPhase = this._netharionTurnCounter;
    if (turnInPhase % 2 === 0) {
      this._netharionFallingFire(enemy, hero, allResults);
    } else {
      this._netharionShadowBarrage(enemy, hero, allResults);
    }
  }

  _netharionFallingFire(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [];
    if (hero.hp > 0) allTargets.push({ ref: hero, row: hero.row || 'front', name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], row: companions[i].row || 'front', name: companions[i].name });
    }
    if (allTargets.length === 0) return;

    var target;
    var roll = Math.random();
    if (roll < 0.4) {
      var fronts = allTargets.filter(function(t) { return t.row === 'front'; });
      target = fronts.length > 0 ? fronts[Math.floor(Math.random() * fronts.length)] : allTargets[Math.floor(Math.random() * allTargets.length)];
    } else {
      var backs = allTargets.filter(function(t) { return t.row === 'back'; });
      target = backs.length > 0 ? backs[Math.floor(Math.random() * backs.length)] : allTargets[Math.floor(Math.random() * allTargets.length)];
    }

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var dmg = Math.max(1, Math.floor(enemy.atk * 2.0) + Math.floor(Math.random() * 5) - tDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var ab = Math.min(hero._combatShield, dmg); hero._combatShield -= ab; dmg -= ab; }
      hero.hp = Math.max(0, hero.hp - dmg);
      if (window.StatusFX) window.StatusFX.applyBurn(hero, 3);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - dmg);
    }

    allResults.messages.push({ text: '☄🔥 陨落之火砸向' + target.name + '！造成' + dmg + '点伤害，[灼烧]3回合！', cls: 'dmg' });
    allResults.totalDmg += dmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  _netharionShadowBarrage(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var backTargets = [];
    if ((hero.row || 'front') === 'back' && hero.hp > 0) backTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].row === 'back' && companions[i].hp > 0) {
        backTargets.push({ ref: companions[i], name: companions[i].name });
      }
    }

    if (backTargets.length === 0) {
      backTargets.push({ ref: hero, name: '你' });
    }

    for (var j = 0; j < backTargets.length; j++) {
      var t = backTargets[j];
      var tDef = t.ref === hero ? Math.floor(this.getHeroDef(hero) * 0.7) : Math.floor((t.ref.def || 0) * 0.7);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.2) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) { var a3 = Math.min(hero._combatShield, dmg); hero._combatShield -= a3; dmg -= a3; }
        hero.hp = Math.max(0, hero.hp - dmg);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
      }

      allResults.messages.push({ text: '🌑💥 暗影弹幕轰炸' + t.name + '！造成' + dmg + '点伤害！（无视30%护甲）', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  // ── Phase 3 AI ──────────────────────────────

  _netharionP3Turn(enemy, hero, allResults) {
    var turnInPhase = this._netharionTurnCounter;
    var cycle = turnInPhase % 3;

    if (cycle === 0) {
      this._netharionFinalRoar(enemy, hero, allResults);
    } else if (cycle === 1) {
      allResults.messages.push({ text: '💤 奈萨里奥力竭了！暗影能量从裂纹中泄出——"就是现在！！！"', cls: 'heal' });
      if (window.StatusFX) window.StatusFX.applyExhaustion(enemy, 1);
    } else {
      this._netharionShadowFrenzy(enemy, hero, allResults);
    }
  }

  _netharionFinalRoar(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [{ ref: hero, hp: hero.hp, name: '你' }];
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], hp: companions[i].hp, name: companions[i].name });
    }
    allTargets.sort(function(a, b) { return b.hp - a.hp; });
    var target = allTargets[0];
    if (!target) return;

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var effectiveDef = Math.floor(tDef * 0.5);
    var rawDmg = Math.max(1, Math.floor(enemy.atk * 4.0) + Math.floor(Math.random() * 8) - effectiveDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var ab = Math.min(hero._combatShield, rawDmg); hero._combatShield -= ab; rawDmg -= ab; }
      hero.hp = Math.max(0, hero.hp - rawDmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - rawDmg);
    }

    allResults.messages.push({ text: '🐉💀⚡ 奈萨里奥深吸一口气——"终·焉·咆·哮——！！！"对' + target.name + '造成' + rawDmg + '点毁灭性伤害！！（无视50%护甲）', cls: 'dmg' });
    allResults.totalDmg += rawDmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  _netharionShadowFrenzy(enemy, hero, allResults) {
    var companions = window.PartySys ? window.PartySys.getActivePartyDefs() : [];
    var allTargets = [];
    if (hero.hp > 0) allTargets.push({ ref: hero, name: '你' });
    for (var i = 0; i < companions.length; i++) {
      if (companions[i].hp > 0) allTargets.push({ ref: companions[i], name: companions[i].name });
    }

    for (var j = 0; j < allTargets.length; j++) {
      var t = allTargets[j];
      var tDef = t.ref === hero ? this.getHeroDef(hero) : (t.ref.def || 0);
      var dmg = Math.max(1, Math.floor(enemy.atk * 1.5) + Math.floor(Math.random() * 3) - tDef);

      if (t.ref === hero) {
        if (hero._combatShield > 0) { var a4 = Math.min(hero._combatShield, dmg); hero._combatShield -= a4; dmg -= a4; }
        hero.hp = Math.max(0, hero.hp - dmg);
        if (window.StatusFX) window.StatusFX.applyFear(hero, 1);
      } else {
        t.ref.hp = Math.max(0, (t.ref.hp || 0) - dmg);
      }

      allResults.messages.push({ text: '🌑🌀 暗影狂乱席卷' + t.name + '！造成' + dmg + '点伤害，[恐惧]！', cls: 'dmg' });
      allResults.totalDmg += dmg;
    }
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  _fireLizardTurn(enemy, hero, allResults) {
    var target = this._targetLowestConFront(hero);
    if (!target) return;

    var tDef = target.ref === hero ? this.getHeroDef(hero) : (target.ref.def || 0);
    var dmg = Math.max(1, enemy.atk + Math.floor(Math.random() * 3) - tDef);

    if (target.ref === hero) {
      if (hero._combatShield > 0) { var a = Math.min(hero._combatShield, dmg); hero._combatShield -= a; dmg -= a; }
      hero.hp = Math.max(0, hero.hp - dmg);
    } else {
      target.ref.hp = Math.max(0, (target.ref.hp || 0) - dmg);
    }

    var targetName = target.ref === hero ? '你' : (target.ref.name || '同伴');
    allResults.messages.push({ text: '🦎 ' + enemy.name + '向' + targetName + '发动攻击，造成' + dmg + '点伤害', cls: 'dmg' });
    allResults.totalDmg += dmg;
    if (hero.hp <= 0) allResults.heroDead = true;
  }

  // ═══════════════════════════════════════════════════════════
  // 莫德雷德 2阶段 Boss 战

  _checkMordredPhaseTransition(enemy, rawDmg, hero) {
    if (!enemy || enemy.key !== 'shadow_knight') return { transition: false };
    if (enemy._mordredPhase >= 2) return { transition: false };

    var p2Threshold = Math.floor(enemy.maxHp * 0.51);
    var newHp = enemy.hp - rawDmg;

    if (enemy._mordredPhase === 0 && newHp <= p2Threshold) {
      var overflow = Math.max(0, p2Threshold - newHp);
      enemy._mordredPhase = 2;
      enemy._mordredFrenzyTurns = 0;
      enemy.def = Math.max(0, enemy.def - Math.floor(enemy.def * 0.20));
      // 溢出伤害不清零（不像魔龙那样保护阈值）
      var actualDmg = rawDmg;
      return { transition: true, phase: 2, actualDmg: actualDmg, overflow: overflow };
    }
    return { transition: false, actualDmg: rawDmg };
  }

  _mordredP2Turn(enemy, hero, allResults) {
    enemy._mordredFrenzyTurns = (enemy._mordredFrenzyTurns || 0) + 1;
    var turnInFrenzy = enemy._mordredFrenzyTurns;

    // 暗影狂化：每回合ATK+10%（可叠加），DEF-20%
    enemy.atk = Math.floor(enemy.atk * 1.10);
    enemy.def = Math.max(0, enemy.def - Math.floor(enemy._baseDef || enemy.def) * 0.20);

    // 5回合后自毁
    if (turnInFrenzy >= 5) {
      enemy.hp = 0;
      allResults.messages.push({ text: '💀💬 莫德雷德的暗影诅咒吞噬了他自己……"这诅咒……终于要结束了……"', cls: 'dmg' });
      return;
    }

    // 修复：走了莫德雷德个人线时 40% 概率跳过本回合攻击。原判定位于伤害结算之后，
    // "跳过"只是空文案，伤害已经打出。
    if (window.Game && window.Game.storyState.trusted_mordred && Math.random() < 0.40) {
      allResults.messages.push({ text: '💬 莫德雷德犹豫了一瞬……（本回合未攻击）', cls: '' });
      return;
    }

    // Phase 2 攻击模式：奇数回合狂乱斩，偶数回合暗影爆发
    if (turnInFrenzy % 2 === 0) {
      var rawDmg = Math.max(1, Math.floor(enemy.atk * 1.8) - this.getHeroDef(hero));
      // 修复：P2 攻击此前无视龙裔护盾（与普攻路径不一致）
      if (hero._combatShield > 0) {
        var ab = Math.min(hero._combatShield, rawDmg);
        hero._combatShield -= ab;
        rawDmg -= ab;
        if (ab > 0) allResults.messages.push({ text: '🛡 龙裔护盾吸收了' + ab + '点伤害！', cls: 'heal' });
      }
      hero.hp = Math.max(0, hero.hp - rawDmg);
      allResults.totalDmg = (allResults.totalDmg || 0) + rawDmg;
      allResults.messages.push({ text: '💀⚔ 莫德雷德发动【暗影狂乱斩】！' + rawDmg + '点伤害！', cls: 'dmg' });
    } else {
      var rawDmg2 = Math.max(1, Math.floor(enemy.atk * 1.3) - this.getHeroDef(hero));
      if (hero._combatShield > 0) {
        var ab2 = Math.min(hero._combatShield, rawDmg2);
        hero._combatShield -= ab2;
        rawDmg2 -= ab2;
        if (ab2 > 0) allResults.messages.push({ text: '🛡 龙裔护盾吸收了' + ab2 + '点伤害！', cls: 'heal' });
      }
      hero.hp = Math.max(0, hero.hp - rawDmg2);
      allResults.totalDmg = (allResults.totalDmg || 0) + rawDmg2;
      allResults.messages.push({ text: '💀🌑 莫德雷德释放【暗影爆发】！' + rawDmg2 + '点伤害！', cls: 'dmg' });
      // 自损：自身HP-3%
      var selfDmg = Math.floor(enemy.maxHp * 0.03);
      enemy.hp = Math.max(0, enemy.hp - selfDmg);
      allResults.messages.push({ text: '💬 "每一击都在消耗我自己……但不重要了。"（自损' + selfDmg + '点）', cls: '' });
    }

    // 叙事台词随回合变化
    var frenzyLines = [
      '💬 "你还不明白吗——这诅咒一旦启动，不是你死就是我亡！！"',
      '💬 "我没有选择——从来都没有！！"',
      '💬 "如果你失败了——至少证明我当初没看错你。"',
      '💬 "这把剑……太重了……我举不起来了……"'
    ];
    if (turnInFrenzy <= frenzyLines.length) {
      allResults.messages.push({ text: frenzyLines[turnInFrenzy - 1], cls: '' });
    }
  }

  // ═══════════════════════════════════════════════════════════
  // INT/CHA 被动效果
  // ── INT 洞察：战斗开始揭示敌人信息 ──
  _applyInsight(hero) {
    var intel = hero.stats ? (hero.stats.INT || 0) : 0;
    if (intel < 30) return;
    var count = intel >= 60 ? this.currentEnemies.length : 1;
    var revealed = 0;
    for (var i = 0; i < this.currentEnemies.length && revealed < count; i++) {
      if (this.currentEnemies[i].hp > 0 && !this.currentEnemies[i]._revealed) {
        this.currentEnemies[i]._revealed = true;
        revealed++;
      }
    }
    if (revealed > 0 && window.Game && window.Game.addLog) {
      window.Game.addLog('🔍 洞察：你洞悉了' + revealed + '名敌人的弱点信息！', 'info');
    }
  }

  // ── INT 战术：查看敌人下回合行动（每场1次，INT≥50）──
  canPeekSkill(hero) {
    var intel = hero.stats ? (hero.stats.INT || 0) : 0;
    if (intel < 50) return false;
    return !hero._tacticsUsed;
  }

  peekEnemySkill(hero, enemyIndex) {
    if (!this.canPeekSkill(hero)) return null;
    hero._tacticsUsed = true;
    var enemy = this.currentEnemies[enemyIndex];
    if (!enemy || enemy.hp <= 0) return null;
    var actionHint = enemy._nextSkill || '普攻';
    return { name: enemy.name, nextAction: actionHint };
  }

  // ── CHA 鼓舞：同伴HP<30%时触发，DEF+30% ──
  tryInspire(hero, companion) {
    var cha = hero.stats ? (hero.stats.CHA || 0) : 0;
    if (cha < 40) return false;
    if (!companion || companion.hp <= 0) return false;
    if (companion.hp / companion.maxHp >= 0.30) return false;
    if (companion._inspired) return false;
    companion._inspired = true;
    if (window.Game && window.Game.addLog) {
      window.Game.addLog('💬 里奥鼓舞了' + companion.name + '！DEF+30%！', 'buff');
    }
    return true;
  }

  // ── CHA 议价：药水不消耗概率 ──
  getPotionPreserveChance(hero) {
    var cha = hero.stats ? (hero.stats.CHA || 0) : 0;
    return cha * 0.004;
  }
}

window.BattleSys = new BattleSystem();
