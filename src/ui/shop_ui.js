// shop_ui.js — 商店/旅店/装备界面

const ShopUI = {
  _errorMsg: '',

  show(category) {
    category = category || 'all';
    // 修复：容错规范化（外部可能传复数/消费类名），避免 titleMap 命中不到显示 "undefined"
    var catAlias = { weapons: 'weapon', weapon: 'weapon', armors: 'armor', armor: 'armor', potions: 'potion', potion: 'potion', consumable: 'potion', consumables: 'potion', all: 'all' };
    category = catAlias[category] || 'all';
    this._lastCategory = category;
    // 首次打开商店音效（仅当 category 无变化或首次调用）
    if (!this._shown && window.AudioSys) {
      window.AudioSys.playSfx('sfx_ui_menu_open');
      this._shown = true;
    }
    // 切换标签音效（category 变化时）
    if (this._lastTabCategory && this._lastTabCategory !== category && window.AudioSys) {
      window.AudioSys.playSfx('sfx_ui_tab');
    }
    this._lastTabCategory = category;
    this._lastTabCategory = category;
    const shopSys = window.ShopSys;
    const hero = window.Game.hero;

    var discount = window.LevelSys ? window.LevelSys.getShopDiscount(hero) : 0;
    var discountHtml = '';
    if (discount > 0) {
      discountHtml = '<div class="text-center text-success text-11 mb-4">💬 魅力折扣：-' + Math.floor(discount * 100) + '%</div>';
    }

    // 分类切换 tab
    var tabs = [
      { key: 'all', name: '🛍 全部' },
      { key: 'weapon', name: '🗡 武器' },
      { key: 'armor', name: '🛡 防具' },
      { key: 'potion', name: '🧪 药水' }
    ];
    var tabHtml = '<div class="shop-tabs">' + tabs.map(function(t) {
      return '<button class="shop-tab' + (category === t.key ? ' active' : '') + '" onclick="window.UI.showShop(\'' + t.key + '\')">' + t.name + '</button>';
    }).join('') + '</div>';

    var titleMap = {
      all: '🛒 汉斯的铁匠铺',
      weapon: '🗡 汉斯的武器铺',
      armor: '🛡 汉斯的防具铺',
      potion: '🧪 玛莎的药水摊'
    };

    let html = '<p class="text-center mt-10 mb-8 text-warm-dim text-sm">🗡 ' +
      window.DialogueEng.getHansGreeting(hero, window.Game.storyState) + '</p>' + discountHtml + tabHtml;

    // Flash error message
    if (this._errorMsg) {
      html += '<div class="text-center text-danger text-md mb-8" style="background:#2a1010;padding:6px;border-radius:4px;">' + this._errorMsg + '</div>';
      this._errorMsg = '';
    }

    // Weapons
    if (category === 'all' || category === 'weapon') {
      shopSys.getWeapons().forEach(w => {
        const name = window.Config.get(w.nameKey);
        const desc = window.Config.get(w.descKey);
        const atk = parseInt(w.atkBonus);
        const baseCost = parseInt(w.cost);
        const cost = shopSys.getDiscountedCost(hero, baseCost);
        const owned = hero.weapon && hero.weapon.key === w.key;
        const currentAtk = hero.weapon ? (parseInt(hero.weapon.atkBonus) || hero.weapon.atk || 0) : 0;
        const canAfford = hero.gold >= cost;
        const betterEquipped = currentAtk >= atk;

        // 精灵图标
        const sprite = window.SpriteSys ? window.SpriteSys.getWeaponIcon(w.key) : null;
        const iconHtml = sprite ? '<span style="font-size:22px;margin-right:6px;' + (sprite.css || '') + '">' + sprite.emoji + '</span>' : '';

        html += '<div class="shop-item">' + iconHtml + '<span><b>' + name + '</b> <span class="text-orange">+' + atk + ' 攻</span><br><small class="text-warm-dim">' + desc + '</small></span>' +
          (owned ? '<span class="text-success">✓ 已装备</span>' :
           betterEquipped ? '<span class="text-muted">已有更强武器</span>' :
           '<span class="price" style="' + (canAfford ? '' : 'color:#f06060;') + '">' + (cost !== baseCost ? '<s class="text-muted text-xs">' + baseCost + '</s> ' : '') + cost + 'g</span> <button onclick="window.UI.buyWeapon(\'' + w.key + '\')" ' + (canAfford ? '' : 'class="opacity-50"') + '>购买</button>') +
          '</div>';
      });
      html += '<div class="divider-dark"></div>';
    }

    // Armors
    if (category === 'all' || category === 'armor') {
      shopSys.getArmors().forEach(a => {
        const name = window.Config.get(a.nameKey);
        const desc = window.Config.get(a.descKey);
        const def = parseInt(a.defBonus);
        const baseCost = parseInt(a.cost);
        const cost = shopSys.getDiscountedCost(hero, baseCost);
        const owned = hero.armor && hero.armor.key === a.key;
        const currentDef = hero.armor ? (parseInt(hero.armor.defBonus) || hero.armor.def || 0) : 0;
        const canAfford = hero.gold >= cost;
        const betterEquipped = currentDef >= def;

        const sprite = window.SpriteSys ? window.SpriteSys.getArmorIcon(a.key) : null;
        const iconHtml = sprite ? '<span style="font-size:22px;margin-right:6px;' + (sprite.css || '') + '">' + sprite.emoji + '</span>' : '';

        html += '<div class="shop-item">' + iconHtml + '<span><b>' + name + '</b> <span style="color:#60a0f0;">+' + def + ' 防</span><br><small class="text-warm-dim">' + desc + '</small></span>' +
          (owned ? '<span class="text-success">✓ 已装备</span>' :
           betterEquipped ? '<span class="text-muted">已有更强防具</span>' :
           '<span class="price" style="' + (canAfford ? '' : 'color:#f06060;') + '">' + (cost !== baseCost ? '<s class="text-muted text-xs">' + baseCost + '</s> ' : '') + cost + 'g</span> <button onclick="window.UI.buyArmor(\'' + a.key + '\')" ' + (canAfford ? '' : 'class="opacity-50"') + '>购买</button>') +
          '</div>';
      });
      html += '<div class="divider-dark"></div>';
    }

    // Potions
    if (category === 'all' || category === 'potion') {
      const potion = shopSys.getPotionInfo();
      const pBaseCost = parseInt(potion.cost || '25');
      // 修复：显示价此前恒为原价（potion.cost），与 buyPotion 实际按 CHA 折扣收费不一致
      const pCost = shopSys.getDiscountedCost(hero, pBaseCost);
      const pAfford = hero.gold >= pCost;
      const pMax = parseInt(potion.maxCarry || '10');
      const pFull = hero.potions >= pMax;
      html += '<div class="shop-item"><span><b>' + window.Config.get(potion.nameKey) + '</b>（恢复' + (parseFloat(potion.healPercent) * 100) + '%生命）<br><small class="text-warm-dim">' + window.Config.get(potion.descKey) + '</small></span>' +
        '<span class="text-nowrap"><span class="text-warm-dim text-11">持有 ' + hero.potions + '/' + pMax + '</span> <span class="price" style="' + (pAfford ? '' : 'color:#f06060;') + '">' + (pCost !== pBaseCost ? '<s class="text-muted text-xs">' + pBaseCost + '</s> ' : '') + pCost + 'g</span> <button onclick="window.UI.buyPotion()" ' + ((pAfford && !pFull) ? '' : 'class="opacity-50"') + '>' + (pFull ? '已满' : '购买') + '</button></span></div>';
    }

    html += '<div class="text-center mt-10"><button onclick="window.UI.showEquipment()">⚔ 查看装备</button> <button onclick="TownUI.show()">↩ 离开铁匠铺</button></div>';

    window.Renderer.setPanel(titleMap[category] + ' — 你的金币：<span class="gold">' + hero.gold + '</span>', html);
  },

  showEquipment() {
    const hero = window.Game.hero;
    const atk = window.BattleSys ? window.BattleSys.getHeroAtk(hero) : hero.baseAtk;
    const def = window.BattleSys ? window.BattleSys.getHeroDef(hero) : hero.baseDef;

    let html = '<div class="p-8" style="padding-top:6px;">';

    // Weapon slot
    html += '<div class="panel-dark mb-10">';
    html += '<div style="font-size:14px;font-weight:bold;color:#c0a060;margin-bottom:4px;">🗡 武器</div>';
    if (hero.weapon) {
      const wName = window.Config.get(hero.weapon.nameKey);
      const wAtk = parseInt(hero.weapon.atkBonus) || 0;
      const wSprite = window.SpriteSys ? window.SpriteSys.getWeaponIcon(hero.weapon.key) : null;
      const wIcon = wSprite ? '<span style="font-size:26px;' + (wSprite.css || '') + '">' + wSprite.emoji + '</span>' : '';
      html += '<div class="flex-between">';
      html += '<span>' + wIcon + ' <b>' + wName + '</b><br><small class="text-warm-dim">' + window.Config.get(hero.weapon.descKey) + '</small></span>';
      html += '<span class="text-orange-bold">+ ' + wAtk + ' 攻击</span>';
      html += '</div>';
    } else {
      html += '<span class="text-muted">空手（拳头） — 攻击 +0</span>';
    }
    html += '</div>';

    // Armor slot
    html += '<div class="panel-dark mb-10">';
    html += '<div style="font-size:14px;font-weight:bold;color:#60a0c0;margin-bottom:4px;">🛡 防具</div>';
    if (hero.armor) {
      const aName = window.Config.get(hero.armor.nameKey);
      const aDef = parseInt(hero.armor.defBonus) || 0;
      const aSprite = window.SpriteSys ? window.SpriteSys.getArmorIcon(hero.armor.key) : null;
      const aIcon = aSprite ? '<span style="font-size:26px;' + (aSprite.css || '') + '">' + aSprite.emoji + '</span>' : '';
      html += '<div class="flex-between">';
      html += '<span>' + aIcon + ' <b>' + aName + '</b><br><small class="text-warm-dim">' + window.Config.get(hero.armor.descKey) + '</small></span>';
      html += '<span class="text-sky-bold">+ ' + aDef + ' 防御</span>';
      html += '</div>';
    } else {
      html += '<span class="text-muted">破布衣 — 防御 +0</span>';
    }
    html += '</div>';

    // Consumables
    html += '<div class="panel-dark mb-10">';
    html += '<div style="font-size:14px;font-weight:bold;color:#60c060;margin-bottom:4px;">🧪 消耗品</div>';
    html += '<span>回复药水 × <b>' + hero.potions + '</b> （恢复40%生命）</span>';
    html += '</div>';

    // Total stats
    html += '<div class="panel-gold"><div class="text-gold text-md mb-6" style="font-weight:bold;">📊 当前属性汇总</div>';
    html += '<div class="text-sm" style="display:grid;grid-template-columns:1fr 1fr;gap:4px;">';
    html += '<div>基础攻击：' + hero.baseAtk + '</div><div>基础防御：' + hero.baseDef + '</div>';
    html += '<div>装备攻击：+' + (hero.weapon ? (parseInt(hero.weapon.atkBonus) || 0) : 0) + '</div>';
    html += '<div>装备防御：+' + (hero.armor ? (parseInt(hero.armor.defBonus) || 0) : 0) + '</div>';
    html += '<div class="text-orange-bold">总攻击：' + atk + '</div>';
    html += '<div class="text-sky-bold">总防御：' + def + '</div>';
    html += '</div></div>';

    html += '</div>';

    html += '<div class="text-center mt-10"><button onclick="window.UI.showShop()">↩ 返回铁匠铺</button> <button onclick="TownUI.show()">🏘 返回村庄</button></div>';

    window.Renderer.setPanel('⚔ 角色装备 — Lv.' + hero.level + ' ' + (window.LevelSys ? window.LevelSys.getTitleForLevel(hero.level) : ''), html);
    window.Renderer.renderStats();
  },

  showInn() {
    const cost = window.ShopSys.getInnCost(window.Game.hero);
    const greeting = window.DialogueEng.getMarthaGreeting(window.Game.hero);

    window.Renderer.setPanel('🏨 安息野猪旅店', `
      <div class="npc-dialogue">
        <span class="npc-name">老板娘玛莎：</span>"${greeting}"
      </div>
      <p style="text-align:center;margin:10px 0;">在这里休息一晚，完全恢复生命值。费用：<span class="gold">${cost} 金币</span>。</p>
      <div class="btn-row">
        <button class="primary" onclick="window.UI.rest()">😴 休息一晚（${cost}g）</button>
        <button onclick="TownUI.show()">↩ 离开</button>
      </div>
    `);
  },

  buyWeapon(key) {
    // key is the entry's key field (e.g. "weapon_wooden_sword"), not the table id
    const weapons = window.ShopSys ? window.ShopSys.getWeapons() : [];
    const weapon = weapons.find(w => w.key === key);
    if (!weapon) return;
    const result = window.ShopSys.buyWeapon(window.Game.hero, weapon);
    if (!result.ok) {
      this._errorMsg = result.reason === 'not_enough_gold' ? '💰 金币不足！需要 ' + parseInt(weapon.cost) + 'g，你只有 ' + window.Game.hero.gold + 'g' : '你已经有更强的武器了！';
      window.Game.addLog(result.reason === 'not_enough_gold' ? '金币不足！' : '你已经有更强的武器了！', '');
      if (window.GameAudio) window.GameAudio.miss();
    } else {
      const name = window.Config.get(weapon.nameKey);
      window.Game.addLog('🛒 购买了' + name + '！（+' + parseInt(weapon.atkBonus) + ' 攻击）', 'gold');
      if (window.GameAudio) { window.GameAudio.buy(); window.GameAudio.sfx('sfx_equip_get'); }
      if (window.AchieveSys) window.AchieveSys.checkAll(window.Game.hero);
      // 修复：item_purchased 此前无任何调用点 → 英雄之刃购买场景（Scenario_Shop）孤儿化
      window.Game.triggerStory('item_purchased|' + weapon.key);
    }
    window.Renderer.renderStats();
    this.show(this._lastCategory);
    window.Game.saveGame(0);
  },

  buyArmor(key) {
    // key is the entry's key field (e.g. "armor_leather_vest"), not the table id
    const armors = window.ShopSys ? window.ShopSys.getArmors() : [];
    const armor = armors.find(a => a.key === key);
    if (!armor) return;
    const result = window.ShopSys.buyArmor(window.Game.hero, armor);
    if (!result.ok) {
      this._errorMsg = result.reason === 'not_enough_gold' ? '💰 金币不足！需要 ' + parseInt(armor.cost) + 'g，你只有 ' + window.Game.hero.gold + 'g' : '你已经有更强的防具了！';
      window.Game.addLog(result.reason === 'not_enough_gold' ? '金币不足！' : '你已经有更强的防具了！', '');
      if (window.GameAudio) window.GameAudio.miss();
    } else {
      const name = window.Config.get(armor.nameKey);
      window.Game.addLog('🛒 购买了' + name + '！（+' + parseInt(armor.defBonus) + ' 防御）', 'gold');
      if (window.GameAudio) { window.GameAudio.buy(); window.GameAudio.sfx('sfx_equip_get'); }
    }
    window.Renderer.renderStats();
    this.show(this._lastCategory);
    window.Game.saveGame(0);
  },

  buyPotion() {
    const result = window.ShopSys.buyPotion(window.Game.hero);
    if (!result.ok) {
      const potion = window.ShopSys.getPotionInfo();
      this._errorMsg = result.reason === 'not_enough_gold' ? '💰 金币不足！需要 ' + potion.cost + 'g，你只有 ' + window.Game.hero.gold + 'g' :
        result.reason === 'max_capacity' ? '你最多只能带10瓶药水！' : '';
      window.Game.addLog(
        result.reason === 'not_enough_gold' ? '金币不足！' :
        result.reason === 'max_capacity' ? '你最多只能带10瓶药水！' : '', '');
      if (window.GameAudio) window.GameAudio.miss();
    } else {
      window.Game.addLog('🛒 购买了1瓶回复药水！', 'gold');
      if (window.GameAudio) { window.GameAudio.buy(); window.GameAudio.sfx('sfx_rare_drop'); }
    }
    window.Renderer.renderStats();
    this.show(this._lastCategory);
    window.Game.saveGame(0);
  },

  rest() {
    const result = window.ShopSys.rest(window.Game.hero);
    if (!result.ok) {
      window.Game.addLog(
        result.reason === 'not_enough_gold' ? '金币不足，无法休息！' :
        result.reason === 'already_full_hp' ? '你的状态很好，不需要休息！' : '', '');
      TownUI.show();
      return;
    }

    // VFX休息治愈效果
    if (window.VfxSys) {
      window.VfxSys.screenFlash('rgba(80,120,255,0.15)', 600);
      window.VfxSys.healEffect(document.getElementById('game') || document.getElementById('scene-area'));
    }
    if (window.AudioSys) {
      window.AudioSys.playSfx('sfx_heal');
      window.AudioSys.playSfx('sfx_campfire');
      // 休息时环境音短暂静音→恢复（模拟入睡→醒来）
      window.AudioSys.setAmbienceVolume(0);
      setTimeout(() => {
        if (window.AudioSys && window.Game) {
          window.AudioSys.setAmbienceVolume(window.AudioSys.ambienceVolume > 0 ? window.AudioSys.ambienceVolume : 0.25);
        }
      }, 1500);
    }

    window.Game.addLog('🛌 在旅店好好休息了一晚，生命值完全恢复！', 'heal');

    // ── 梦境系统 ──────────────────────────
    const flags = window.Game.storyState;
    const hero = window.Game.hero;
    let dreamText = '';
    const roll = Math.random();

    if (hero.level >= 11 && flags.dragon_contract && !flags.dream_of_dragon) {
      // 龙之梦（有龙之契约后触发）
      flags.dream_of_dragon = true;
      dreamText = '你梦见自己在云层之上。<br><br><span class="highlight">银翼</span>的龙背上，风在耳边呼啸。你低头往下看——整个艾尔德兰大陆在你的视野下展开，像一张被揉皱的羊皮纸。<br><br>"现在你看到了——"银翼的声音不是通过耳朵进来的，是直接回荡在你的胸口，"——我每天看到的景色。"<br><br>在远方，龙脊峰顶那道金色的裂隙正在缓缓收窄。不是闭合——是稳定。她告诉你——那是你的功劳。';
      window.Game.addLog('🐉 在梦中，你骑在银翼的背上，俯瞰整个艾尔德兰大陆……', 'story');
    } else if (hero.level >= 8 && flags.goddess_tear_obtained && !flags.dream_of_goddess) {
      // 女神之梦（获得女神之泪后触发）
      flags.dream_of_goddess = true;
      dreamText = '你梦见一片纯白。<br><br>没有天，没有地，只有一道很淡的金色光柱——光柱里站着一个女人。她不是实体——是光本身勾出的轮廓。<br><br>"你用了我的眼泪——"她说，声音像是在很久以前就已经说完了，"——我很高兴。那不是悲伤的眼泪——那是<em>骄傲</em>的眼泪。我把它们留给会需要它们的人。"<br><br>她伸出手——不是触摸——是一个祝福。然后白色的世界开始有颜色了。';
      window.Game.addLog('💧 在梦中，女神艾瑟琳向你微笑了……', 'story');
    } else if (hero.level >= 4 && roll < 0.35 && !flags.dream_realm_entered) {
      // 初次入梦（低概率，4级以上）
      flags.dream_realm_entered = true;
      dreamText = '你沉入一个没有边界的梦里。<br><br>黑暗中，有一个声音——很遥远，很古老，分不清是男是女——像从一口深井里传上来的：<br><br>"你……终于来了……"<br><br>你想回答，但嘴像被什么东西封住了。你只能听。<br><br>"不要害怕……黑暗只是光还没有抵达的地方……去找我的残片——它们在每一个被忘记的地方等你……"<br><br>然后梦碎了。你在自己的心跳声中醒来——但胸口的位置，多了一种很淡的温度。像是谁在你的心口按了一枚看不见的印章。';
      window.Game.addLog('🌙 你做了一个奇怪的梦……一个声音在呼唤你。', 'story');
    } else {
      dreamText = '你躺在柔软的稻草床上，喝着热炖汤。窗外的篝火噼啪作响，远处传来阵阵虫鸣。<br><br>一夜无梦。第二天清晨，你精神焕发地醒来，准备继续你的冒险。';
    }

    // 修复：先触发梦境场景（Scenario_Dream，条件满足时接管对话框），
    // 若场景未激活再显示硬编码梦境文本——此前两者先后覆盖，玩家看到两段互相打架的梦。
    window.Game.triggerStory('inn_rest|0.4');
    if (!(window.StoryUI && window.StoryUI._active)) {
      window.Renderer.setStory(dreamText);
    }

    window.Renderer.renderStats();
    TownUI.show();
    window.Game.saveGame(0);
  }
};
