// zone_ui.js — 区域选择 + 战斗入口（扩展版：4区域多地域体系）

const ZoneUI = {
  show() {
    const game = window.Game;
    const hero = game.hero;
    const town = game.getTownDef(game.currentTown);
    const zones = town.zones;

    let html = '';
    html += '<div class="text-sm text-gold mb-8">📍 当前地点：' + town.icon + ' ' + town.name + '</div>';

    zones.forEach((z, i) => {
      const zoneInfo = game.getZoneInfo(i);
      const locked = hero.level < z.minLvl;
      const levelDiff = hero.level - z.minLvl;

      // SpriteSys区域图标
      let zoneIcon = z.icon;
      if (window.SpriteSys) {
        const s = window.SpriteSys.getZoneSprite(z.key);
        zoneIcon = '<span style="font-size:24px;' + (s.css || '') + '">' + s.emoji + '</span>';
      }

      // 危险等级指示器
      let dangerHtml = '';
      if (levelDiff < 1 && !locked) {
        dangerHtml = '<span class="text-danger text-xs">⚠ 危险</span>';
      } else if (levelDiff < 3 && !locked) {
        dangerHtml = '<span class="text-orange text-xs">⚡ 挑战</span>';
      } else if (!locked) {
        dangerHtml = '<span class="text-success text-xs">✓ 轻松</span>';
      }

      html += '<button class="zone-btn" ' +
        (locked ? 'disabled' : 'onclick="ZoneUI._selectZone(this,' + i + ')"') + '>' +
        zoneIcon + ' ' + z.name +
        (locked ? ' 🔒 (需Lv.' + z.minLvl + ')' : '') +
        (dangerHtml ? '<br>' + dangerHtml : '') +
        (zoneInfo ? '<br><small class="text-xs text-warm-dim">' + zoneInfo.desc + '</small>' : '') +
        '</button>';
    });

    // 隐藏区域
    const hiddenZones = game.getHiddenZones();
    if (hiddenZones && hiddenZones.length > 0) {
      html += '<div class="mt-12" style="padding-top:10px;border-top:1px dashed #4a3f2e;">';
      html += '<div class="text-sm text-orange mb-6">🔮 隐藏区域</div>';
      hiddenZones.forEach((z, i) => {
        const unlocked = game.isHiddenZoneUnlocked(i);
        const blockReason = game.getHiddenZoneBlockReason(i);
        html += '<button class="zone-btn" style="' + (unlocked ? 'border-color:#f0a040;' : '') + '" ' +
          (unlocked ? 'onclick="ZoneUI.enterHidden(' + i + ')"' : 'disabled') + '>' +
          z.icon + ' ' + z.name + (unlocked ? '' : ' ' + blockReason) +
          '<br><small class="text-xs text-warm-dim">' + z.desc + '</small>' +
          '</button>';
      });
      html += '</div>';
    }

    // 提示
    html += '<div class="mt-10 text-sm text-warm-dim text-center">';
    if (hiddenZones && hiddenZones.length > 0 && hiddenZones.some((z, i) => game.isHiddenZoneUnlocked(i))) {
      html += '🔮 隐藏区域已开放！探索隐藏区域可获得稀有奖励和特殊剧情。';
    } else if (hero.level < Math.min(...zones.map(z => z.minLvl))) {
      html += '💡 提示：等级不足，先在当前区域练级吧';
    } else if (hero.level >= 18) {
      html += '💡 提示：龙脊峰是最终决战之地——备足药水，带上你最信任的队友！';
    } else if (hero.level >= 15) {
      html += '💡 提示：王都周边的敌人极为危险，建议组队前往';
    } else {
      html += '💡 提示：击败敌人可以获得经验和金币，提升等级解锁更多区域';
    }
    html += '</div>';

    html += '<div class="btn-row"><button onclick="TownUI.show()">↩ 返回' + town.name + '</button></div>';

    window.Renderer.setPanel('🗺 选择冒险地点 — ' + town.name, html);
  },

  enter(idx) {
    const game = window.Game;
    const town = game.getTownDef(game.currentTown);
    const zoneInfo = game.getZoneInfo(idx);
    if (!zoneInfo) {
      console.warn('[ZoneUI] getZoneInfo returned null for idx=' + idx + ' town=' + game.currentTown);
      return;
    }

    const hero = game.hero;
    const flags = game.storyState;
    const zoneKey = zoneInfo.key;

    // ── 首次进入叙事（移到遇敌之前：故事在战斗开始前播放，不再被战斗状态压入队列） ──
    let entryHtml = '';
    const firstKey = zoneKey + '_entered';
    if (!flags[firstKey]) {
      // 修复：必须先触发首入故事、后置标志。原顺序（先置 flags[firstKey]=true 再触发）
      // 使 triggerByType 的 `!hasFlag(param+'_entered')` 恒为 false →
      // Story_Forest / Story_Cavern / Story_Peak 的首入剧情从未播放过。
      window.Game.triggerStory('zone_enter|' + zoneKey + '|first');
      flags[firstKey] = true;
      // 修复：Story_Forest 等图数据使用 forest_entered，与运行时 woods_entered 错位——写入别名
      if (zoneKey === 'woods') flags.forest_entered = true;
      // 首次发现区域音效
      if (window.AudioSys) window.AudioSys.playSfx('sfx_zone_discovery');
      const narratives = {
        woods: '你推开村庄最后一道栅栏，踏入了低语森林的小径。阳光透过层层叠叠的树叶洒下斑驳的光点，空气中混合着松脂和泥土的气息。你握紧了手中的剑——这是你第一次真正离开村庄。<br><br>远处，有什么东西在树丛中窸窣作响。',
        cavern: '洞窟的入口如同巨兽的咽喉，吞噬着一切光明。阴冷的风从深处吹来，带着腐朽与硫磺的气息。你点燃了火把，昏暗的光线下，洞壁上隐约可见古老的符文——那是上一次封印魔龙时留下的痕迹。<br><br>深处——有光在闪烁。但不是火光。',
        boulder_mines: '北矿山道的入口处立着一块旧木牌——"E级冒险者以下禁止入内。"你跨过木牌，矿道里的空气瞬间变冷。墙壁上残留着暗影腐蚀过的痕迹——黑色的晶体在矿脉缝隙里微微反光。<br><br>有人在深处。',
        boulder_pass: '山麓古道盘绕着古老的岩石山体。这里曾经是连接东西境的商贸要道——但现在，路面上长满了泛着暗紫色荧光的苔藓。暗影议会的斥候在此出没。<br><br>风中传来一个声音——不是人的声音。是龙鸣。',
        luminara_plains: '辉石城外的广袤平原被辉光石的光芒染成了温暖的琥珀色。但这片美丽的平原并不安全——暗影议会的斥候在草丛中潜伏，黑色的雾气在地面上贴着草尖飘移。<br><br>在平原尽头，你隐约能看到古代遗迹的轮廓。',
        luminara_ruins: '远古龙族的遗迹——巨大的龙形石柱倒塌在荒草丛中。石壁上刻着已经快要风化殆尽的龙语文字。但在遗迹最深处——一座完整的龙形祭坛还保存着。<br><br>祭坛上有一个凹槽——形状和你腰间的英雄之刃一模一样。',
        capital_road: '通往王都的主干道——白石铺就，宽阔平整。但道路两侧的树林里，暗影议会的残党在暗中潜伏。空气中弥漫着一种说不清的紧张气息——仿佛整个王国都在屏息等待。',
        capital_underground: '王都地下的密道网络——比你想象的更加庞大。这是暗影议会在王国心脏地带的秘密据点。墙壁上镶嵌着暗紫色的水晶——不是辉光石，是暗晶。它们在吸收周围的光。<br><br>深处传来了心跳的声音——不，不是心跳。是徽章。深渊徽章。',
        peak: '龙脊峰——这个名字让无数冒险者望而却步。火山灰遮蔽了天空，滚烫的岩石在你脚下发出暗红色的光芒。抬头望去，山顶被永不消散的暗影笼罩。<br><br>在那阴影之中，有什么东西正在注视着你。而一道银白色的龙影在更高处盘旋——她也在等。'
      };
      entryHtml = narratives[zoneKey] ?
        '<div class="zone-first-entry"><em>' + narratives[zoneKey] + '</em></div>' : '';

      const zoneNames = {
        woods: '🌲 第一次踏入低语森林……', cavern: '🕳 进入暗影洞窟……',
        boulder_mines: '⛏ 进入北矿山道……', boulder_pass: '🏔 踏上山麓古道……',
        luminara_plains: '🌾 踏入辉石平原……', luminara_ruins: '🏛 发现古代龙族遗迹……',
        capital_road: '🛤 行走王都大道……', capital_underground: '🕳 潜入王都地下……',
        peak: '🏔 登上龙脊峰……'
      };
      window.Game.addLog(zoneNames[zoneKey] || '进入了新区域……', 'story');
      // 首入故事已在本块开头触发（此时未进入战斗，StoryUI 立即播放）
    } else {
      // 修复：repeat 型场景（Scenario_Elena：zone_enter|woods|repeat）此前无触发点
      window.Game.triggerStory('zone_enter|' + zoneKey + '|repeat');
    }

    // 敌人生成
    var enemy = null;
    try {
      enemy = window.BattleSys.startEncounter(idx, zoneKey, game.currentTown);
    } catch (e) {
      console.error('[ZoneUI] startEncounter failed:', e);
      window.Game.addLog('⚠ 进入区域时发生错误，请重试。', '');
      TownUI.show();
      return;
    }
    if (!enemy) {
      console.warn('[ZoneUI] startEncounter returned null for zone=' + zoneKey);
      window.Game.addLog('该区域暂时没有敌人出现……', '');
      TownUI.show();
      return;
    }

    // 危险区域预警音效（等级差<0）
    const levelDiff = hero.level - zoneInfo.minLevel;
    if (levelDiff < 0 && window.AudioSys) {
      window.AudioSys.playSfx('sfx_ui_warning');
    }

    // 遭遇触发
    window.Game.triggerStory('enemy_encounter|' + enemy.key, { enemy: enemy });

    // 区域特殊剧情触发
    this._checkZoneTriggers(zoneKey, hero, flags);

    // 切换区域环境音（BGM 由 BattleSys.startEncounter 内部根据敌人类型自动切换）
    if (window.GameAudio) {
      window.GameAudio.switchAmbience(zoneKey);
    }

    let storyHtml = entryHtml + '你进入了<span class="text-gold">' + zoneInfo.name + '</span>……';
    if (enemy.storyText) {
      storyHtml += '<br><br>' + enemy.storyText;
    }
    // 若首入故事正在播放（StoryUI 激活），不要用遭遇文本覆盖剧情对话
    if (!(window.StoryUI && window.StoryUI._active)) {
      window.Renderer.setStory(storyHtml);
    }

    window.Game.addLog('⚔ 在' + zoneInfo.name + '遭遇了' + enemy.name + '！', '');
    if (enemy.boss) {
      window.Components.shake(document.getElementById('game'));
    }

    BattleUI.render();
    window.Renderer.renderStats();
  },

  // ── 隐藏区域入口 ──────────────────────────────
  enterHidden(hiddenIdx) {
    const game = window.Game;
    const zone = game.getHiddenZoneInfo(hiddenIdx);
    if (!zone || !game.isHiddenZoneUnlocked(hiddenIdx)) return;

    const hero = game.hero;
    const flags = game.storyState;
    const zoneKey = zone.key;

    // 敌人生成（隐藏区域使用专用敌人池）
    const enemy = window.BattleSys.startEncounter(hiddenIdx, zoneKey, game.currentTown);
    if (!enemy) {
      window.Game.addLog('该区域暂时没有敌人出现……', '');
      TownUI.show();
      return;
    }

    // 首次进入叙事
    let entryHtml = '';
    const firstKey = zoneKey + '_entered';
    if (!flags[firstKey]) {
      flags[firstKey] = true;
      // 首次发现区域音效
      if (window.AudioSys) window.AudioSys.playSfx('sfx_zone_discovery');
      // 隐藏区域额外神秘音效
      if (window.AudioSys) window.AudioSys.playSfx('sfx_secret_found');
      const hiddenNarratives = {
        eastern_wilds: '你翻过阿什福德村东侧最后一道山丘——这里的土地从未被开垦过。古老的风吹过荒野，卷起暗紫色的沙尘。<br><br>在前方的乱石阵中，一尊半埋在地下的石巨人雕像——只有一只眼睛还在发光。那不是辉光石的蓝色——而是暗晶的紫色。<br><br>有人比你先一步到过这里。',
        dragon_shrine: '穿过古代遗迹最深处的龙形祭坛，一道隐藏在石壁后的暗门无声地滑开。你踏入了一座完整的远古龙族神殿——三百年未被惊扰。<br><br>殿内的空气带着龙息残留的温度。墙上的浮雕在辉光石的照耀下栩栩如生——七条龙盘旋在七座山峰之上。中央的祭坛上躺着一块发光的辉光石——纯净得像是刚刚从地脉中取出。<br><br>一道半透明的人影站在祭坛前。他转过身——腰间挂着一把和你一模一样的剑。'
      };
      entryHtml = hiddenNarratives[zoneKey] ?
        '<div class="zone-first-entry"><em>' + hiddenNarratives[zoneKey] + '</em></div>' : '';

      const zoneNames = {
        eastern_wilds: '🏜 踏入东部荒野……', dragon_shrine: '🐉 进入古代龙神殿……'
      };
      window.Game.addLog(zoneNames[zoneKey] || '发现了隐藏区域！', 'story');
    }

    // 遭遇触发
    window.Game.triggerStory('enemy_encounter|' + enemy.key, { enemy: enemy });
    this._checkHiddenTriggers(zoneKey, hero, flags);

    // 切换区域环境音（BGM 由 BattleSys.startEncounter 内部切换）
    if (window.GameAudio) {
      window.GameAudio.switchAmbience(zoneKey);
    }

    let storyHtml = entryHtml + '你进入了<span style="color:#f0a040;">' + zone.name + '</span>——隐藏区域！';
    if (enemy.storyText) {
      storyHtml += '<br><br>' + enemy.storyText;
    }
    window.Renderer.setStory(storyHtml);
    window.Game.addLog('🔮 在隐藏区域' + zone.name + '遭遇了' + enemy.name + '！', '');
    if (enemy.boss) {
      window.Components.shake(document.getElementById('game'));
    }
    BattleUI.render();
    window.Renderer.renderStats();
  },

  // ── 隐藏区域特殊事件 ──────────────────────────
  _checkHiddenTriggers(zoneKey, hero, flags) {
    const game = window.Game;

    // 东部荒野击败荒野守护者后——发现古代文献
    if (zoneKey === 'eastern_wilds' && flags.defeated_wild_guardian && flags.ancient_text_read < 5) {
      flags.ancient_text_read++;
      window.Game.addLog('📜 在荒野守护者的残骸中发现了一块龙语铭文碎片！（' + flags.ancient_text_read + '/5）', 'loot');
    }

    // 古代龙神殿遭遇塞尔瓦托之影
    if (zoneKey === 'dragon_shrine' && (flags.memory_of_selvator_encountered === undefined)) {
      flags.memory_of_selvator_encountered = true;
      window.Game.addLog('✨ 古代龙神殿中出现了初代勇者的幻影！', 'story');
    }

    // 击败塞尔瓦托之影后——获得女神之泪
    if (zoneKey === 'dragon_shrine' && flags.dragon_contract && !flags.goddess_tear_obtained && hero.level >= 14) {
      flags.goddess_tear_obtained = true;
      window.Game.addLog('💧 获得了女神之泪——传说中能净化一切暗影的圣物！', 'level');
      window.Renderer.setStory('塞尔瓦托的幻影微笑着消散了。在他消失的位置——祭坛的正中央——一滴悬浮在空中的液体正在发出金色的微光。<br><br>"这是<span class="text-gold">女神艾瑟琳的眼泪</span>——三百年前，她把它托付给了初代勇者。现在，轮到你把它带回去了。"<br><br>你伸出手。那滴眼泪落在你的掌心——不凉，反而带有体温。像是一个迟到了三百年的拥抱。');
    }

    // 东部荒野发现龙鳞碎片
    if (zoneKey === 'eastern_wilds' && hero.level >= 6 && !flags.dragon_scale_collected) {
      flags.dragon_scale_collected = 1;
      window.Game.addLog('🔮 在东部荒野发现了第一块龙鳞碎片——上面有银白色的纹路！', 'loot');
      window.Renderer.setStory('在荒野的石缝中，一块泛着银白色光泽的鳞片引起了你的注意。<br><br>这不是普通龙族的鳞片——鳞片边缘有一圈极淡的金色光晕，摸上去微微发暖。你知道这属于谁。<br><br><span class="text-gold">银翼</span>——她在很久很久以前，也曾在这片天空下翱翔。');
    }
  },

  // 检查区域特殊剧情触发
  _checkZoneTriggers(zoneKey, hero, flags) {
    const game = window.Game;

    // 暗影洞窟——古代文献发现（随机）
    if (zoneKey === 'cavern' && flags.ancient_text_read < 2 && hero.level >= 5 && Math.random() < 0.4) {
      flags.ancient_text_read++;
      window.Game.addLog('📜 在洞窟的符文墙壁上拓下了一段龙语铭文！（' + flags.ancient_text_read + '/5）', 'loot');
    }

    // 暗影洞窟遇到艾琳娜
    if (zoneKey === 'cavern' && !flags.met_elena && hero.level >= 3) {
      flags.met_elena = true;
      window.Game.addLog('👩‍🦳 在洞窟深处遇到了辉石学院的见习法师——艾琳娜！', 'story');
      window.Renderer.setStory('在暗影洞窟的深处，你遇到了一个银发的年轻女性。她的法杖顶端镶嵌着一枚辉光石——不是普通的辉光石，是经过附魔工坊精炼过的共鸣水晶。<br><br>"你就是那个从阿什福德村来的少年？"她打量着你，"我叫艾琳娜——辉石学院见习法师。这个洞窟里的暗影生物最近忽然变多了——你注意到了吗？"<br><br>她顿了顿，然后伸出手："组队调查一下？我一个人忙不过来。"');
    }

    // 矿洞——发现龙鳞碎片
    if (zoneKey === 'boulder_mines' && !flags.dragon_scale_collected && hero.level >= 7 && Math.random() < 0.3) {
      flags.dragon_scale_collected = 1;
      window.Game.addLog('🔮 在矿脉深处发现了一块龙鳞碎片——泛着银白色的光泽！', 'loot');
    }

    // 矿洞遇到莫德雷德
    if (zoneKey === 'boulder_mines' && !flags.met_mordred && hero.level >= 6) {
      flags.met_mordred = true;
      window.Game.addLog('⚔ 在北矿山道遇到了骄傲的银发剑士——莫德雷德！', 'story');
    }

    // 暗影洞窟深处——英雄之刃觉醒条件
    if (zoneKey === 'cavern' && flags.obtained_hero_blade && !flags.blade_awakened && hero.level >= 8) {
      flags.blade_awakened = true;
      window.Game.addLog('✨ 英雄之刃在你手中发出了第一缕微光！剑开始觉醒了！', 'level');
    }

    // 矿洞——艾琳娜入队条件（如果还没入队）
    if (zoneKey === 'boulder_mines' && flags.met_elena && !flags.elena_joined && hero.level >= 6) {
      if (window.PartySys && window.PartySys.canRecruit('elena', game)) {
        window.Game.addLog('🤝 艾琳娜提议组队进行北矿脉调查。', 'story');
      }
    }

    // 古代遗迹——发现古代文献
    if (zoneKey === 'luminara_ruins' && flags.ancient_text_read < 4 && hero.level >= 10 && Math.random() < 0.5) {
      flags.ancient_text_read++;
      window.Game.addLog('📜 在遗迹石壁上发现了一段完整的龙语铭文！（' + flags.ancient_text_read + '/5）', 'loot');
    }

    // 古代遗迹——龙之契约
    if (zoneKey === 'luminara_ruins' && flags.blade_awakened && !flags.dragon_contract && hero.level >= 11) {
      flags.dragon_contract = true;
      window.Game.addLog('🐉 龙之契约缔结！银翼的生命力与你的命印开始共鸣！', 'level');
    }

    // 王都地下——最后一份古代文献
    if (zoneKey === 'capital_underground' && flags.ancient_text_read < 5 && hero.level >= 16 && Math.random() < 0.5) {
      flags.ancient_text_read++;
      window.Game.addLog('📜 在暗影议会的秘密档案中发现了被篡改的龙语铭文副本！（' + flags.ancient_text_read + '/5）', 'loot');
    }

    // 王都地下——暗影议会揭露
    if (zoneKey === 'capital_underground' && hero.level >= 16 && !flags.shadow_council_exposed) {
      flags.shadow_council_exposed = true;
      window.Game.addLog('🔍 暗影议会的阴谋浮出水面！', 'story');
    }
  },

  /** 区域按钮选中态——点击后高亮再进入 */
  _selectZone(btn, idx) {
    // 移除其他选中态
    document.querySelectorAll('.zone-btn').forEach(b => b.classList.remove('zone-selected'));
    btn.classList.add('zone-selected');
    // 短暂延迟后进入战斗
    setTimeout(() => this.enter(idx), 200);
  }
};
