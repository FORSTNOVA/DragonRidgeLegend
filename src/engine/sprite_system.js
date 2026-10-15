// sprite_system.js — 龙脊传说 精灵图配置系统
// 为所有敌人/NPC/区域提供统一精灵图管理
// 当前使用 CSS 增强 emoji 占位 + 后续可替换为真实图片

class SpriteSystem {
  constructor() {
    this.imagePath = '../DragonRidgeLegend_Data/StreamingAssets/assets/images/';
    this.useImages = false; // 设为 true 时尝试加载真实图片
    this._cache = {};
    // 修复：不再硬编码开发者本机绝对路径（其它机器/打包环境必失效）。
    // 初始为空，异步解析运行时根目录；解析完成前 _abs 返回相对路径（图片 404 靠 onerror 隐藏）。
    this._rootPrefix = '';
    this._rootReady = false;
    // 异步更新为运行时绝对路径（打包环境）
    if (window.gameAPI && window.gameAPI.getRootDir) {
      var self = this;
      window.gameAPI.getRootDir().then(function(root) {
        self._rootPrefix = 'file:///' + String(root).replace(/\\/g, '/') + '/';
        self._rootReady = true;
      }).catch(function() {});
    }
  }

  /** 将资源相对路径转为 file:// 绝对路径 */
  _abs(relPath) {
    return this._rootPrefix + relPath;
  }

  /** 检查 NPC 立绘是否存在 */
  hasPortrait(npcKey) {
    // 白名单：已生成立绘的 NPC（主线和重要角色 + 次要NPC全覆盖）
    const portraits = {
      npc_elder_allen: true, npc_isabel: true, npc_merlin: true, npc_adrian: true,
      npc_rio: true, npc_elena: true, npc_mordred: true, npc_cassandra: true,
      npc_king_ordwin: true, npc_edmond: true, npc_cecilia: true,
      npc_hans: true, npc_martha: true, npc_mia: true, npc_old_tom: true,
      npc_gareth: true, npc_lilian: true, npc_oldethan: true, npc_elsa: true,
      npc_said: true, npc_lucius: true, npc_crow: true, npc_ernest: true,
      npc_augustus: true, npc_sera: true, npc_ironheart: true, npc_ivy: true,
      npc_gabriel: true, npc_otto: true, npc_garrick: true, npc_lyra: true,
      npc_silas: true, npc_elara: true, npc_reynard: true, npc_klaude: true
    };
    return !!portraits[npcKey];
  }

  /** 获取 NPC 立绘 URL（file:// 绝对路径） */
  getPortraitUrl(npcKey) {
    return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/npc/' + npcKey + '.png?v=20260810');
  }

  // ═══════════════════════════════════════════════
  // 敌人精灵
  // ═══════════════════════════════════════════════

  /**
   * 获取敌人精灵数据
   * @returns {{ emoji: string, css: object, image: string|null, size: string, anim: string|null }}
   */
  getEnemySprite(enemyKey) {
    const defs = {
      // 低语森林
      shadow_slime:       { emoji: '🟣', size: '48px', css: 'filter:drop-shadow(0 0 12px rgba(160,80,200,0.6)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));transform:scaleY(0.7);', anim: 'vfx-bob-slow' },
      forest_boar:        { emoji: '🐗', size: '56px', css: 'filter:drop-shadow(0 0 8px rgba(100,20,20,0.5)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-bob' },
      goblin_scout:       { emoji: '👺', size: '52px', css: 'filter:drop-shadow(0 0 6px rgba(80,140,60,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-sidle' },

      // 暗影洞窟
      goblin_warrior:     { emoji: '👹', size: '58px', css: 'filter:drop-shadow(0 0 10px rgba(200,80,40,0.5)) drop-shadow(0 4px 10px rgba(0,0,0,0.6));', anim: 'vfx-bob' },
      skeleton_guard:     { emoji: '💀', size: '60px', css: 'filter:drop-shadow(0 0 10px rgba(180,160,200,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-float' },
      dark_mage:          { emoji: '🧙', size: '56px', css: 'filter:drop-shadow(0 0 14px rgba(120,60,180,0.6)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-float-slow', effect: 'vfx-dark-aura' },
      dark_cultist:       { emoji: '👤', size: '54px', css: 'filter:drop-shadow(0 0 10px rgba(100,20,100,0.5)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-sidle' },

      // 北矿山道
      shadow_wolf:        { emoji: '🐺', size: '58px', css: 'filter:drop-shadow(0 0 10px rgba(100,40,80,0.5)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-bob' },
      rock_golem:         { emoji: '🗿', size: '64px', css: 'filter:drop-shadow(0 0 8px rgba(140,120,80,0.4)) drop-shadow(0 6px 12px rgba(0,0,0,0.6));', anim: 'vfx-bob-slow' },
      shadow_whelp:       { emoji: '🐉', size: '72px', css: 'filter:drop-shadow(0 0 20px rgba(200,60,100,0.6)) drop-shadow(0 6px 14px rgba(0,0,0,0.6));', anim: 'vfx-float', effect: 'vfx-boss-aura-small' },

      // 山麓古道
      bandit_scout:       { emoji: '🥷', size: '52px', css: 'filter:drop-shadow(0 0 6px rgba(80,60,100,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-sidle' },
      corrupt_knight:     { emoji: '⚔️', size: '60px', css: 'filter:drop-shadow(0 0 10px rgba(100,30,30,0.5)) drop-shadow(0 4px 10px rgba(0,0,0,0.6));', anim: 'vfx-bob' },

      // 辉石平原
      shadow_stalker:     { emoji: '👻', size: '56px', css: 'filter:drop-shadow(0 0 14px rgba(120,80,160,0.5)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-float' },
      corrupted_mage:     { emoji: '🧙‍♂️', size: '56px', css: 'filter:drop-shadow(0 0 16px rgba(160,40,60,0.6)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-float-slow', effect: 'vfx-dark-aura' },
      shadow_beast:       { emoji: '👾', size: '64px', css: 'filter:drop-shadow(0 0 16px rgba(140,40,180,0.6)) drop-shadow(0 6px 12px rgba(0,0,0,0.6));', anim: 'vfx-float' },

      // 古代遗迹
      ancient_guardian:   { emoji: '🗽', size: '66px', css: 'filter:drop-shadow(0 0 12px rgba(180,160,100,0.5)) drop-shadow(0 6px 12px rgba(0,0,0,0.6));', anim: 'vfx-bob-slow' },
      dragon_spirit:      { emoji: '🐲', size: '64px', css: 'filter:drop-shadow(0 0 18px rgba(200,180,100,0.5)) drop-shadow(0 4px 10px rgba(0,0,0,0.5));', anim: 'vfx-float' },

      // 王都大道
      shadow_knight:      { emoji: '💂', size: '62px', css: 'filter:drop-shadow(0 0 12px rgba(120,30,20,0.5)) drop-shadow(0 4px 10px rgba(0,0,0,0.6));', anim: 'vfx-bob' },
      royal_traitor:      { emoji: '🛡️', size: '58px', css: 'filter:drop-shadow(0 0 10px rgba(160,120,40,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-sidle' },

      // 王都地下
      shadow_elite:       { emoji: '🗡️', size: '60px', css: 'filter:drop-shadow(0 0 14px rgba(180,30,60,0.6)) drop-shadow(0 4px 10px rgba(0,0,0,0.6));', anim: 'vfx-bob' },
      dark_bishop:        { emoji: '♟️', size: '58px', css: 'filter:drop-shadow(0 0 16px rgba(100,40,120,0.6)) drop-shadow(0 4px 8px rgba(0,0,0,0.6));', anim: 'vfx-float-slow', effect: 'vfx-dark-aura' },

      // 龙脊峰
      void_knight:        { emoji: '⚡', size: '64px', css: 'filter:drop-shadow(0 0 20px rgba(180,40,80,0.7)) drop-shadow(0 6px 14px rgba(0,0,0,0.6));', anim: 'vfx-float' },
      void_voice:         { emoji: '🕳️', size: '72px', css: 'filter:drop-shadow(0 0 24px rgba(120,20,120,0.7)) drop-shadow(0 8px 18px rgba(0,0,0,0.7));', anim: 'vfx-float', effect: 'vfx-boss-aura' },
      netharion:          { emoji: '🐲', size: '80px', css: 'filter:drop-shadow(0 0 30px rgba(200,160,60,0.6)) drop-shadow(0 0 50px rgba(200,60,40,0.3)) drop-shadow(0 8px 20px rgba(0,0,0,0.7));', anim: 'vfx-float-slow', effect: 'vfx-boss-aura' },

      // 隐藏区域：东部荒野
      venom_spider:       { emoji: '🕷️', size: '48px', css: 'filter:drop-shadow(0 0 8px rgba(80,160,60,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-sidle' },
      forest_spirit:      { emoji: '🌳', size: '64px', css: 'filter:drop-shadow(0 0 12px rgba(60,120,180,0.4)) drop-shadow(0 4px 10px rgba(0,0,0,0.5));', anim: 'vfx-bob-slow' },
      wild_guardian:      { emoji: '🗿', size: '70px', css: 'filter:drop-shadow(0 0 16px rgba(160,140,60,0.5)) drop-shadow(0 6px 14px rgba(0,0,0,0.6));', anim: 'vfx-bob-slow', effect: 'vfx-boss-aura' },

      // 隐藏区域：古代龙神殿
      dragon_tooth_soldier: { emoji: '🦴', size: '56px', css: 'filter:drop-shadow(0 0 10px rgba(200,180,100,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-float' },
      rift_creature:      { emoji: '🌀', size: '60px', css: 'filter:drop-shadow(0 0 18px rgba(140,80,200,0.6)) drop-shadow(0 4px 10px rgba(0,0,0,0.6));', anim: 'vfx-float', effect: 'vfx-dark-aura' },
      dragon_blood_berserker: { emoji: '🔥', size: '62px', css: 'filter:drop-shadow(0 0 16px rgba(240,100,30,0.6)) drop-shadow(0 6px 12px rgba(0,0,0,0.6));', anim: 'vfx-bob' },
      ancient_dragon_golem: { emoji: '🐲', size: '74px', css: 'filter:drop-shadow(0 0 20px rgba(200,160,60,0.5)) drop-shadow(0 6px 16px rgba(0,0,0,0.6));', anim: 'vfx-float-slow', effect: 'vfx-boss-aura' },
      memory_of_selvator: { emoji: '👑', size: '70px', css: 'filter:drop-shadow(0 0 22px rgba(240,200,100,0.6)) drop-shadow(0 6px 14px rgba(0,0,0,0.6));', anim: 'vfx-float', effect: 'vfx-boss-aura' }
    };

    return defs[enemyKey] || { emoji: '👹', size: '52px', css: 'filter:drop-shadow(0 0 8px rgba(200,60,60,0.4)) drop-shadow(0 4px 8px rgba(0,0,0,0.5));', anim: 'vfx-bob' };
  }

  /**
   * 渲染敌人精灵 HTML
   */
  renderEnemyHTML(enemyKey, isBoss) {
    const sprite = this.getEnemySprite(enemyKey);
    const size = isBoss ? (parseInt(sprite.size) + 12) + 'px' : sprite.size;
    const effectClass = sprite.effect || '';
    const animClass = sprite.anim || '';

    // 检查是否有真实图片
    const hasImage = this._hasEnemyImage(enemyKey);
    let iconHtml;
    if (hasImage) {
      const imgSize = parseInt(size) + 10;
      const url = this.imagePath + 'enemies/' + enemyKey + '.png?v=20260808';
      iconHtml = '<span class="sprite-enemy ' + animClass + '" style="display:inline-block;width:' + imgSize + 'px;height:' + imgSize + 'px;background:#1a1410 url(\'' + url + '\') center/cover;border-radius:50%;border:2px solid ' + (isBoss ? '#f0c060' : '#5a4a30') + ';box-shadow:0 0 ' + (isBoss ? '14px rgba(240,192,96,0.4)' : '8px rgba(0,0,0,0.3)') + ';' + (sprite.css || '') + '"></span>';
    } else {
      iconHtml = '<span class="scene-enemy-icon sprite-enemy ' + animClass + '" style="font-size:' + size + ';' + sprite.css + '">' + sprite.emoji + '</span>';
    }

    return `
      <div class="vfx-sprite-container" style="position:relative;display:inline-block;">
        ${effectClass ? '<div class="' + effectClass + '"></div>' : ''}
        ${iconHtml}
      </div>
    `;
  }

  /** 检查敌人是否有真实立绘 */
  _hasEnemyImage(enemyKey) {
    const portraits = {
      netharion: true, shadow_whelp: true, void_voice: true,
      shadow_knight: true, wild_guardian: true, dark_mage: true,
      goblin_warrior: true, shadow_wolf: true, skeleton_guard: true,
      shadow_slime: true, forest_boar: true, goblin_scout: true,
      dark_cultist: true, rock_golem: true,
      venom_spider: true, forest_spirit: true, bandit_scout: true,
      corrupt_knight: true, shadow_stalker: true, shadow_elite: true,
      corrupted_mage: true, shadow_beast: true, ancient_guardian: true,
      dragon_spirit: true, royal_traitor: true, dark_bishop: true,
      void_knight: true, dragon_tooth_soldier: true, rift_creature: true,
      dragon_blood_berserker: true, ancient_dragon_golem: true,
      memory_of_selvator: true
    };
    return !!portraits[enemyKey];
  }

  /** 主角立绘等级档位 */
  getHeroPortrait(level) {
    if (level >= 16) return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/npc/npc_rio_t4.png');
    if (level >= 11) return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/npc/npc_rio_t3.png');
    if (level >= 6)  return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/npc/npc_rio_t2.png');
    return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/npc/npc_rio.png');
  }

  /** 检查武器是否有真实图标 */
  _hasWeaponImage(weaponKey) {
    const icons = { iron_sword: true, hero_blade: true, dragon_slayer: true };
    return !!icons[weaponKey];
  }

  /** 检查防具是否有真实图标 */
  _hasArmorImage(armorKey) {
    const icons = { plate_armor: true, dragon_scale: true };
    return !!icons[armorKey];
  }

  /** 获取城镇展示立绘 URL */
  getTownCardUrl(townKey) {
    return this._abs('DragonRidgeLegend_Data/StreamingAssets/assets/images/zones/' + townKey + '_card.png?v=20260810');
  }

  /** 检查城镇是否有展示立绘 */
  hasTownCard(townKey) {
    const cards = { ashford: true, boulder: true, luminara: true, capital: true };
    return !!cards[townKey];
  }

  // ═══════════════════════════════════════════════
  // 城镇图标
  // ═══════════════════════════════════════════════

  getTownSprite(townKey) {
    const defs = {
      ashford:  { emoji: '🏘️', name: '阿什福德村', css: 'filter:drop-shadow(0 0 8px rgba(240,200,120,0.3));' },
      boulder:  { emoji: '⛰️', name: '磐石镇', css: 'filter:drop-shadow(0 0 8px rgba(160,140,120,0.3));' },
      luminara: { emoji: '🏰', name: '辉石城', css: 'filter:drop-shadow(0 0 12px rgba(200,180,100,0.4));' },
      capital:  { emoji: '👑', name: '王都艾尔德兰', css: 'filter:drop-shadow(0 0 14px rgba(240,200,100,0.5));' }
    };
    return defs[townKey] || { emoji: '🏘️', name: '未知', css: '' };
  }

  // ═══════════════════════════════════════════════
  // 区域图标
  // ═══════════════════════════════════════════════

  getZoneSprite(zoneKey) {
    const defs = {
      woods:             { emoji: '🌲', css: 'filter:drop-shadow(0 0 8px rgba(60,140,60,0.3));' },
      cavern:            { emoji: '🕳️', css: 'filter:drop-shadow(0 0 8px rgba(80,60,120,0.3));' },
      boulder_mines:     { emoji: '⛏️', css: 'filter:drop-shadow(0 0 8px rgba(160,120,80,0.3));' },
      boulder_pass:      { emoji: '🏔️', css: 'filter:drop-shadow(0 0 8px rgba(140,160,180,0.3));' },
      luminara_plains:   { emoji: '🌾', css: 'filter:drop-shadow(0 0 8px rgba(180,160,80,0.3));' },
      luminara_ruins:    { emoji: '🏛️', css: 'filter:drop-shadow(0 0 10px rgba(200,180,100,0.3));' },
      capital_road:      { emoji: '🛤️', css: 'filter:drop-shadow(0 0 8px rgba(160,140,100,0.3));' },
      capital_underground: { emoji: '🕳️', css: 'filter:drop-shadow(0 0 10px rgba(100,40,100,0.3));' },
      peak:              { emoji: '🏔️', css: 'filter:drop-shadow(0 0 14px rgba(200,60,40,0.3));' },
      eastern_wilds:     { emoji: '🏜️', css: 'filter:drop-shadow(0 0 8px rgba(200,160,80,0.3));' },
      dragon_shrine:     { emoji: '🐉', css: 'filter:drop-shadow(0 0 14px rgba(240,200,100,0.4));' },
      dream_realm:       { emoji: '✨', css: 'filter:drop-shadow(0 0 12px rgba(200,180,240,0.4));' }
    };
    return defs[zoneKey] || { emoji: '📍', css: '' };
  }

  // ═══════════════════════════════════════════════
  // 武器/防具图标
  // ═══════════════════════════════════════════════

  getWeaponIcon(weaponKey) {
    const defs = {
      training_sword:  { emoji: '🗡️', name: '训练剑' },
      iron_sword:      { emoji: '⚔️', name: '铁剑' },
      steel_blade:     { emoji: '⚔️', name: '钢刃' },
      hero_blade:      { emoji: '🗡️', name: '英雄之刃', css: 'filter:drop-shadow(0 0 8px rgba(240,192,96,0.6));' },
      knight_sword:    { emoji: '⚔️', name: '骑士剑' },
      dragon_slayer:   { emoji: '🗡️', name: '屠龙剑', css: 'filter:drop-shadow(0 0 10px rgba(240,160,40,0.5));' }
    };
    return defs[weaponKey] || { emoji: '🗡️', name: '武器' };
  }

  getArmorIcon(armorKey) {
    const defs = {
      cloth_armor:   { emoji: '👕', name: '布衣' },
      leather_armor: { emoji: '🦺', name: '皮甲' },
      chain_mail:    { emoji: '🛡️', name: '锁子甲' },
      plate_armor:   { emoji: '🛡️', name: '板甲', css: 'filter:drop-shadow(0 0 6px rgba(200,180,140,0.4));' },
      dragon_scale:  { emoji: '🛡️', name: '龙鳞甲', css: 'filter:drop-shadow(0 0 10px rgba(240,160,40,0.5));' }
    };
    return defs[armorKey] || { emoji: '🛡️', name: '防具' };
  }

  // ═══════════════════════════════════════════════
  // NPC 图标
  // ═══════════════════════════════════════════════

  getNpcIcon(npcKey) {
    const defs = {
      npc_elena:      { emoji: '👩‍🦳', css: 'filter:drop-shadow(0 0 6px rgba(200,200,240,0.4));' },
      npc_mordred:    { emoji: '🧔', css: 'filter:drop-shadow(0 0 6px rgba(200,180,140,0.3));' },
      npc_adrian:     { emoji: '🤴', css: 'filter:drop-shadow(0 0 8px rgba(240,200,100,0.4));' },
      npc_isabel:     { emoji: '👩‍💼', css: 'filter:drop-shadow(0 0 6px rgba(180,160,140,0.3));' },
      npc_merlin:     { emoji: '🧙‍♂️', css: 'filter:drop-shadow(0 0 8px rgba(160,140,200,0.4));' },
      npc_edmond:     { emoji: '🛡️', css: 'filter:drop-shadow(0 0 6px rgba(200,160,100,0.4));' },
      npc_cassandra:  { emoji: '🔮', css: 'filter:drop-shadow(0 0 10px rgba(200,180,240,0.5));' },
      npc_elder_allen:{ emoji: '👴', css: 'filter:drop-shadow(0 0 6px rgba(240,200,120,0.3));' },
      npc_hans:       { emoji: '🔨', css: '' },
      npc_martha:     { emoji: '👩‍🍳', css: '' },
      npc_mia:        { emoji: '👧', css: '' },
      npc_old_tom:    { emoji: '👴', css: '' },
      npc_gareth:     { emoji: '🧔', css: '' },
      npc_lilian:     { emoji: '👩‍🌾', css: 'filter:drop-shadow(0 0 6px rgba(100,200,100,0.3));' },
      npc_oldethan:   { emoji: '👴', css: 'filter:drop-shadow(0 0 6px rgba(200,180,140,0.3));' },
      npc_elsa:       { emoji: '👩‍🦰', css: 'filter:drop-shadow(0 0 6px rgba(240,200,100,0.4));' },
      npc_garrick:    { emoji: '🧔', css: '' },
      npc_lyra:       { emoji: '🎵', css: 'filter:drop-shadow(0 0 6px rgba(200,160,200,0.3));' },
      npc_said:       { emoji: '🗡️', css: 'filter:drop-shadow(0 0 6px rgba(160,140,200,0.3));' },
      npc_lucius:     { emoji: '📜', css: '' },
      npc_crow:       { emoji: '🦅', css: '' },
      npc_ernest:     { emoji: '🧔', css: '' },
      npc_cecilia:    { emoji: '🎤', css: 'filter:drop-shadow(0 0 8px rgba(240,200,200,0.4));' },
      npc_silas:      { emoji: '🧔', css: '' },
      npc_elara:      { emoji: '👩‍🏫', css: '' },
      npc_augustus:   { emoji: '👨‍⚖️', css: '' },
      npc_sera:       { emoji: '👩‍🔬', css: '' },
      npc_ironheart:  { emoji: '⚒️', css: 'filter:drop-shadow(0 0 6px rgba(200,100,40,0.4));' },
      npc_ivy:        { emoji: '🌿', css: 'filter:drop-shadow(0 0 6px rgba(100,180,100,0.3));' },
      npc_king_ordwin:{ emoji: '👑', css: 'filter:drop-shadow(0 0 10px rgba(240,200,100,0.5));' },
      npc_reynard:    { emoji: '🛡️', css: '' },
      npc_klaude:     { emoji: '👤', css: 'filter:drop-shadow(0 0 8px rgba(100,20,100,0.4));' },
      npc_gabriel:    { emoji: '🛡️', css: 'filter:drop-shadow(0 0 6px rgba(240,200,100,0.3));' },
      npc_otto:       { emoji: '💰', css: '' }
    };
    return defs[npcKey] || { emoji: '👤', css: '' };
  }
}

DRL.register('SpriteSys', new SpriteSystem());
