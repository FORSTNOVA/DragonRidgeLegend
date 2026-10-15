// app.js — 游戏启动引导 + 音效引擎 + UI调度（扩展版）
// 连接所有引擎模块和UI模块

// ── 音效引擎（使用 AudioSys v2.0 统一管理）────
// 向后兼容的旧接口 + 新增完整音效 API
function _initAudio() {
  if (window.AudioSys) window.AudioSys.init();
}

window.DRL.register('GameAudio', {
  init: _initAudio,
  // 旧接口（向后兼容）
  hit:    () => window.AudioSys && window.AudioSys.playSfx('sfx_slash'),
  crit:   () => window.AudioSys && window.AudioSys.playSfx('sfx_crit'),
  heal:   () => window.AudioSys && window.AudioSys.playSfx('sfx_heal'),
  gold:   () => window.AudioSys && window.AudioSys.playSfx('sfx_ui_gold_get'),
  level:  () => window.AudioSys && window.AudioSys.playSfx('sfx_levelup'),
  buy:    () => window.AudioSys && window.AudioSys.playSfx('sfx_ui_confirm'),
  miss:   () => window.AudioSys && window.AudioSys.playSfx('sfx_error'),
  boss:   () => window.AudioSys && window.AudioSys.playSfx('sfx_crit'),
  win:    () => window.AudioSys && window.AudioSys.playSfx('sfx_victory'),
  travel: () => window.AudioSys && window.AudioSys.playSfx('sfx_ui_menu_open'),
  companion: () => window.AudioSys && window.AudioSys.playSfx('sfx_skill'),

  // ── 新接口：精准 SFX ──
  sfx: (name) => window.AudioSys && window.AudioSys.playSfx(name),

  // ── BGM 控制 ──
  playBGM:   (key, fade) => window.AudioSys && window.AudioSys.playBGM(key, fade),
  stopBGM:   (fade)       => window.AudioSys && window.AudioSys.stopBGM(fade),
  setMusicVolume: (v)     => window.AudioSys && window.AudioSys.setMusicVolume(v),
  setSfxVolume:   (v)     => window.AudioSys && window.AudioSys.setSfxVolume(v),
  toggleMusic: ()        => window.AudioSys && window.AudioSys.toggleMusic(),
  toggleSfx:   ()        => window.AudioSys && window.AudioSys.toggleSfx(),

  // ── 自适应参数 ──
  setParam: (name, value) => window.AudioSys && window.AudioSys.setParam(name, value),

  // ── 环境音 ──
  playAmbience: (zone)   => window.AudioSys && window.AudioSys.playAmbience(zone),
  stopAmbience: ()       => window.AudioSys && window.AudioSys.stopAmbience(),
  setAmbienceVolume: (v) => window.AudioSys && window.AudioSys.setAmbienceVolume(v),

  // ── 混响 ──
  setReverb: (type)      => window.AudioSys && window.AudioSys.setReverb(type),

  // ── 音乐过渡 helper ──
  // 根据城镇 key 自动切换到对应 BGM
  switchTownBGM(townKey) {
    const map = {
      ashford: 'bgm_town_ashford', boulder: 'bgm_town_boulder',
      luminara: 'bgm_town_luminara', capital: 'bgm_town_capital'
    };
    const bgm = map[townKey] || 'bgm_town_ashford';
    if (window.AudioSys) window.AudioSys.playBGM(bgm, 2.0);
  },
  // 根据区域 key 自动切换
  switchZoneBGM(zoneKey) {
    const map = {
      woods: 'bgm_zone_forest', cavern: 'bgm_zone_cavern',
      boulder_mines: 'bgm_zone_mines', boulder_pass: 'bgm_zone_mines',
      luminara_plains: 'bgm_zone_plains', luminara_ruins: 'bgm_zone_ruins',
      capital_road: 'bgm_zone_plains', capital_underground: 'bgm_zone_underground',
      peak: 'bgm_zone_peak', eastern_wilds: 'bgm_zone_forest',
      dragon_shrine: 'bgm_zone_ruins'
    };
    const bgm = map[zoneKey] || 'bgm_zone_forest';
    if (window.AudioSys) window.AudioSys.playBGM(bgm, 1.5);
  },
  switchAmbience(zoneKey) {
    const map = {
      ashford: 'ashford_village', boulder: 'boulder_town',
      luminara: 'luminara_city', capital: 'capital',
      woods: 'forest', cavern: 'cavern', boulder_mines: 'mines',
      boulder_pass: 'plains', luminara_plains: 'plains',
      luminara_ruins: 'ruins', capital_road: 'plains',
      capital_underground: 'underground', peak: 'peak',
      eastern_wilds: 'forest', dragon_shrine: 'ruins'
    };
    let amb = map[zoneKey] || 'ashford_village';

    // 夜间环境变体（秋季/冬季→夜间蟋蟀+猫头鹰）
    const schedule = window.Game && window.Game.scheduleState;
    const isNight = schedule && (schedule.season === 'winter' || schedule.season === 'autumn');
    const isSpring = schedule && schedule.season === 'spring';
    if (isNight) {
      const nightMap = {
        ashford_village: 'ashford_village_night', boulder_town: 'boulder_town_night',
        luminara_city: 'luminara_city_night', capital: 'capital_night',
        forest: 'forest_night', plains: 'plains_night'
      };
      if (nightMap[amb]) amb = nightMap[amb];
    } else if (isSpring) {
      // 春季 = 雨天变体
      const rainMap = { forest: 'forest_rain', plains: 'plains_rain', ashford_village: 'ashford_village_rain' };
      if (rainMap[amb]) amb = rainMap[amb];
    }

    if (window.AudioSys) window.AudioSys.playAmbience(amb);
  }
});

// ── UI 调度层 ──────────────────────────────────
window.DRL.register('UI', {
  // Town
  showTown: () => { window.GameAudio.init(); TownUI.show(); },
  showZones: () => { window.GameAudio.init(); ZoneUI.show(); },
  enterZone: (idx) => { window.GameAudio.init(); ZoneUI.enter(idx); },

  // Shop
  showShop: (cat) => ShopUI.show(cat),
  showInn: () => ShopUI.showInn(),
  showEquipment: () => ShopUI.showEquipment(),
  buyWeapon: (key) => { window.GameAudio.init(); ShopUI.buyWeapon(key); },
  buyArmor: (key) => { window.GameAudio.init(); ShopUI.buyArmor(key); },
  buyPotion: () => { window.GameAudio.init(); ShopUI.buyPotion(); },
  rest: () => { window.GameAudio.init(); window.GameAudio.heal(); ShopUI.rest(); },

  // Battle
  playerAttack: () => { window.GameAudio.init(); BattleUI.playerAttack(); },
  playerDefend: () => { window.GameAudio.init(); BattleUI.playerDefend(); },
  usePotion: () => { window.GameAudio.init(); BattleUI.usePotion(); },
  useSkill: (key) => { window.GameAudio.init(); BattleUI.useSkill(key); },
  flee: () => { window.GameAudio.init(); BattleUI.flee(); },
  useCompanionAction: (key) => { window.GameAudio.init(); window.GameAudio.companion(); BattleUI.useCompanionAction(key); },
  selectTarget: (index) => { window.GameAudio.init(); BattleUI.selectTarget(index); },
  cancelTargeting: () => { BattleUI.cancelTargeting(); },
  switchRow: () => { window.GameAudio.init(); BattleUI.switchRow(); },
  // 最终抉择（结局三路线）
  chooseFinalEnding: (choice) => { window.GameAudio.init(); BattleUI.chooseFinalEnding(choice); },

  // 修复：通用返回——任何面板/故事/覆盖层都能一键回到日程板，杜绝"卡在界面"
  // （注意：TownUI 是顶层 const，不是 window 属性——必须用裸引用，window.TownUI 恒为 undefined）
  goBack: () => {
    // 1) 故事播放中：先结束当前故事
    if (window.StoryUI && window.StoryUI._active) {
      window.StoryUI.end();
      return;
    }
    // 2) 战斗中：不允许强制退出（需逃跑/结束战斗）
    if (window.BattleSys && window.BattleSys.inBattle) {
      if (window.AudioSys) window.AudioSys.playSfx('sfx_error');
      return;
    }
    // 3) 其余面板统一回到城镇日程板
    if (typeof TownUI !== 'undefined') TownUI.show();
  },

  // Travel & Party
  travelTo: (townKey) => { window.GameAudio.init(); window.GameAudio.travel(); TownUI._doTravel(townKey); },
  showParty: () => { window.GameAudio.init(); TownUI._showPartyPanel(); },
  recruitCompanion: (key) => { window.GameAudio.init(); if (window.AudioSys) window.AudioSys.playSfx('sfx_party_join'); TownUI._doRecruit(key); },
  dismissCompanion: (key) => { TownUI._doDismiss(key); },

  // Town services
  showGuildHall: () => { window.GameAudio.init(); if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_menu_open'); TownUI._showGuildHall(); },
  showAcademy: () => { window.GameAudio.init(); if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_menu_open'); TownUI._showAcademy(); },
  showPalace: () => { window.GameAudio.init(); if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_menu_open'); TownUI._showPalace(); },

  // Dialog / Save / Goddess
  showAchievements: () => DialogUI.showAchievements(),
  showSaveMenu: () => SaveUI.show(),
  saveSlot: (slot) => SaveUI.saveSlot(slot),
  loadSlot: (slot) => SaveUI.loadSlot(slot),
  deleteSlot: (slot) => SaveUI.deleteSlot(slot),
  newGamePlus: () => DialogUI.newGamePlus(),
  showGoddess: () => GoddessUI.show(),
  goddessBless: () => GoddessUI.bless(),

  // Dialog choices
  selectDialogChoice: (choiceId) => DialogUI.selectChoice(choiceId),
  closeDialogChoices: () => DialogUI.closeChoices()
});

// ── 启动流程 ───────────────────────────────────
async function bootstrap() {
  // 修复：获取主进程启动模式（--safe-mode 原先从未传到渲染层，window.__safeMode 恒 undefined）
  if (window.gameAPI && window.gameAPI.getLaunchMode) {
    try {
      const mode = await window.gameAPI.getLaunchMode();
      window.__safeMode = !!(mode && mode.safeMode);
      window.__debugMode = !!(mode && mode.debugMode);
      // 生产包标识：调试台在打包版默认禁用（debug_console.js 消费）
      window.__isPackaged = !!(mode && mode.isPackaged);
    } catch (e) { /* 非 Electron 环境（纯浏览器）忽略 */ }
  }

  // 初始化音效系统
  if (window.AudioSys) {
    window.AudioSys.init();
    // 加载已保存的音量设置
    try {
      const settings = await window.SaveMgr.loadGlobal('settings');
      if (settings) {
        if (settings.sfxVolume !== undefined) window.AudioSys.setSfxVolume(settings.sfxVolume);
        if (settings.musicVolume !== undefined) window.AudioSys.setMusicVolume(settings.musicVolume);
        if (settings.ambienceVolume !== undefined) window.AudioSys.setAmbienceVolume(settings.ambienceVolume);
      }
    } catch(e) {}
  }

  await window.Game.init();

  // 状态变更事件订阅（渐进解耦）：状态栏改为事件驱动刷新，
  // 配合 GameCore.notifyHeroChange 的合并广播，避免高频重绘。
  if (window.Renderer && window.Renderer.bindEvents) window.Renderer.bindEvents();

  // 配置校验（仅 devel/bug 报告用）
  if (window.Validator) {
    window.Validator.printReport();
  }

  // 初始化游戏数据但不自动开始
  const saved = await window.Game.loadGame(0);
  if (!saved || !window.Game.storyState) {
    window.Game.newGame();
  }
  window.Renderer.renderStats();

  // 显示标题画面
  TitleUI.show();
}

// ── 全局 Esc 逃生键（修复：任何界面按 Esc 都能退出当前状态，不会卡死） ──
document.addEventListener('keydown', function(e) {
  if (e.key !== 'Escape') return;
  // 1) 关闭调试台
  var dc = document.getElementById('debug-console');
  if (dc && dc.style.display === 'block') { dc.style.display = 'none'; return; }
  // 2) 跳过正在播放的故事
  if (window.StoryUI && window.StoryUI._active) { window.StoryUI.end(); return; }
  // 3) 游戏中且非战斗 → 返回日程板
  var game = document.getElementById('game');
  if (game && game.style.display !== 'none' && window.BattleSys && !window.BattleSys.inBattle && typeof TownUI !== 'undefined') {
    TownUI.show();
  }
});

if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', bootstrap);
} else {
  bootstrap();
}
