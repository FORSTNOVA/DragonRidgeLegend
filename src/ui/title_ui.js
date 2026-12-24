// title_ui.js — 主界面标题画面
// Canvas动画背景 + 菜单交互

const TitleUI = {
  canvas: null,
  ctx: null,
  animFrame: null,
  particles: [],
  stars: [],
  shootingStars: [],
  time: 0,
  dragonBreath: 0,

  // ── 初始化 ──────────────────────────────────
  show() {
    document.getElementById('title-screen').style.display = 'flex';
    this.canvas = document.getElementById('title-canvas');
    this.ctx = this.canvas.getContext('2d');
    this._resizeHandler = () => this.resize();
    this.resize();
    window.addEventListener('resize', this._resizeHandler);
    this.initParticles();
    this.animate();
    // 加载设置
    this._loadSettings();
    // 播放标题BGM
    if (window.AudioSys) { window.AudioSys.stopAmbience(); window.AudioSys.playBGM('bgm_title', 1.5); }
  },

  hide() {
    document.getElementById('title-screen').style.display = 'none';
    if (this._resizeHandler) {
      window.removeEventListener('resize', this._resizeHandler);
      this._resizeHandler = null;
    }
    if (this.animFrame) {
      cancelAnimationFrame(this.animFrame);
      this.animFrame = null;
    }
  },

  resize() {
    const container = document.getElementById('title-screen');
    this.canvas.width = container.offsetWidth;
    this.canvas.height = container.offsetHeight;
  },


  // ── 画布动画背景 ────────────────────────────
  // 粒子/星空/月亮/山脉/龙/英雄/大地/余烬 方法已拆至 title_background.js（阶段 2.6）

  // ── 设置 ────────────────────────────────────
  async _loadSettings() {
    try {
      const settings = await window.SaveMgr.loadGlobal('settings');
      if (settings) {
        if (settings.sfxVolume !== undefined) {
          const sfxEl = document.getElementById('sfx-volume-slider');
          if (sfxEl) { sfxEl.value = settings.sfxVolume; document.getElementById('sfx-volume-value').textContent = Math.round(settings.sfxVolume * 100) + '%'; }
          if (window.AudioSys) window.AudioSys.setSfxVolume(settings.sfxVolume);
        }
        if (settings.musicVolume !== undefined) {
          const musicEl = document.getElementById('music-volume-slider');
          if (musicEl) { musicEl.value = settings.musicVolume; document.getElementById('music-volume-value').textContent = Math.round(settings.musicVolume * 100) + '%'; }
          if (window.AudioSys) window.AudioSys.setMusicVolume(settings.musicVolume);
        }
        if (settings.ambienceVolume !== undefined) {
          const ambEl = document.getElementById('ambience-volume-slider');
          if (ambEl) { ambEl.value = settings.ambienceVolume; document.getElementById('ambience-volume-value').textContent = Math.round(settings.ambienceVolume * 100) + '%'; }
          if (window.AudioSys) window.AudioSys.setAmbienceVolume(settings.ambienceVolume);
        }
        if (settings.windowSize) {
          document.getElementById('window-size-select').value = settings.windowSize;
        }
        this._applyWindowSize(settings.windowSize || 'large');
      }
    } catch (e) {}
  },

  _saveSettings() {
    const sfxVolume = window.AudioSys ? window.AudioSys.sfxVolume : parseFloat(document.getElementById('sfx-volume-slider').value);
    const musicVolume = window.AudioSys ? window.AudioSys.musicVolume : parseFloat(document.getElementById('music-volume-slider').value);
    const ambienceVolume = window.AudioSys ? window.AudioSys.ambienceVolume : parseFloat(document.getElementById('ambience-volume-slider').value);
    const windowSize = document.getElementById('window-size-select').value;
    window.SaveMgr.saveGlobal('settings', { sfxVolume, musicVolume, ambienceVolume, windowSize });
  },

  // 修复：设置面板窗口大小下拉此前无 onchange → 选择后从不生效。
  onWindowSizeChange() {
    const size = document.getElementById('window-size-select').value;
    this._applyWindowSize(size);
    this._saveSettings();
    // 通知主进程实际调整 BrowserWindow 尺寸
    if (window.gameAPI && window.gameAPI.setWindowSize) {
      window.gameAPI.setWindowSize(size).catch(function() {});
    }
  },

  _applyWindowSize(size) {
    const game = document.getElementById('game');
    if (!game) return;
    // 修复：只约束内容最大宽度（原实现还给 #game 加 padding，反而挤压内容空间）。
    // 实际窗口尺寸由主进程 set-window-size 调整；窄屏布局由 CSS 媒体查询接管。
    switch (size) {
      case 'small': game.style.maxWidth = '520px'; break;
      case 'medium': game.style.maxWidth = '640px'; break;
      case 'large': game.style.maxWidth = '800px'; break;
      case 'full': game.style.maxWidth = '960px'; break;
      default: game.style.maxWidth = ''; break;
    }
  },

  // ── 按钮动作 ────────────────────────────────
  startNewGame() {
    this.hide();
    // 停止标题BGM + 播放开始号角
    if (window.AudioSys) {
      window.AudioSys.playSfx('sfx_title_start');
      window.AudioSys.stopBGM(0.5);
    }
    window.Game.newGame();
    window.Renderer.renderStats();
    window.Game.saveGame(0);
    document.getElementById('title-screen').style.display = 'none';
    // 修复（2026-10-16）：必须用 flex —— #game 的 CSS 是 column flexbox，
    // 内联 'block' 会覆盖它，导致纵向 flex 完全失效、子项从不收缩、
    // 底部操作栏被顶出视口（1280x720 实测溢出）。详见 main.css #game 注释。
    document.getElementById('game').style.display = 'flex';
    window.Renderer.setScene('town');
    DialogUI.showIntro();
  },

  continueGame() {
    // 显示存档选择
    document.getElementById('title-menu').style.display = 'none';
    document.getElementById('title-save-panel').style.display = 'block';
    this._renderSaveSlots();
  },

  backToMenu() {
    document.getElementById('title-menu').style.display = 'flex';
    document.getElementById('title-save-panel').style.display = 'none';
    document.getElementById('title-settings-panel').style.display = 'none';
  },

  returnToMenu() {
    // 自动存档后返回主菜单
    window.Game.saveGame(0);
    if (window.AudioSys) { window.AudioSys.stopBGM(0.5); window.AudioSys.stopAmbience(); }
    document.getElementById('game').style.display = 'none';
    this.show();
    this.backToMenu();
  },

  async _renderSaveSlots() {
    const container = document.getElementById('save-slots');
    const saves = await window.SaveMgr.listSaves();
    const saveMap = {};
    saves.forEach(s => { saveMap[s.slot] = s; });

    let html = '';

    // 槽位0 = 自动存档（始终显示在第一位）
    const autoSave = saveMap[0];
    html += '<div class="save-slot-row auto-save">' +
      '<span class="save-slot-name">💾 自动存档</span>' +
      '<span class="save-slot-info">' + (autoSave ? 'Lv.' + autoSave.level + ' — ' + autoSave.playTime : '— 空 —') + '</span>' +
      (autoSave ? '<button class="title-btn small primary" onclick="TitleUI._loadSlot(0)">读取</button>' :
        '<span style="font-size:11px;color:#5a5a6a;">无存档</span>') +
      '</div>';

    // 槽位1-4 = 手动存档
    for (let i = 1; i <= 4; i++) {
      const s = saveMap[i];
      html += '<div class="save-slot-row">' +
        '<span class="save-slot-name">存档 ' + i + '</span>' +
        '<span class="save-slot-info">' + (s ? 'Lv.' + s.level + ' — ' + s.playTime : '— 空 —') + '</span>' +
        (s ? '<button class="title-btn small" onclick="TitleUI._loadSlot(' + i + ')">读取</button>' : '') +
        '</div>';
    }
    container.innerHTML = html;
  },

  async _loadSlot(slot) {
    const success = await window.Game.loadGame(slot);
    if (!success) return;
    // 停止标题BGM + 播放继续号角
    if (window.AudioSys) {
      window.AudioSys.playSfx('sfx_title_start');
      window.AudioSys.stopBGM(0.3);
    }
    window.Game.addLog('📂 从' + (slot === 0 ? '自动存档' : '存档槽' + slot) + '读取成功！', 'heal');
    this.hide();
    // 修复（2026-10-16）：同 startNewGame —— 用 flex 保留 #game 的纵向 flexbox
    document.getElementById('game').style.display = 'flex';
    window.Renderer.renderStats();
    TownUI.show();
  },

  exitGame() {
    if (window.gameAPI && window.gameAPI.quit) {
      window.gameAPI.quit();
    } else {
      // 浏览器环境：关闭窗口
      if (window.close) {
        window.close();
      }
      // 如果无法关闭，显示提示
      document.getElementById('game').style.display = 'none';
      document.getElementById('title-screen').innerHTML =
        '<div style="text-align:center;color:#e0d8c0;padding:60px;">' +
        '<h2 style="color:#f0c060;font-size:24px;">⚔ 龙脊传说 ⚔</h2>' +
        '<p style="margin:20px 0;">感谢游玩。请关闭此页面。</p>' +
        '<p style="color:#8a7a5a;font-size:14px;">传说永存。</p>' +
        '</div>';
    }
  },

  showSettings() {
    document.getElementById('title-menu').style.display = 'none';
    document.getElementById('title-settings-panel').style.display = 'block';

    // 从 AudioSys 当前状态初始化滑块（而非读 DOM 默认值）
    const sfxSlider = document.getElementById('sfx-volume-slider');
    const musicSlider = document.getElementById('music-volume-slider');
    const ambienceSlider = document.getElementById('ambience-volume-slider');
    const sizeSelect = document.getElementById('window-size-select');

    if (window.AudioSys) {
      sfxSlider.value = window.AudioSys.sfxVolume;
      musicSlider.value = window.AudioSys.musicVolume;
      ambienceSlider.value = window.AudioSys.ambienceVolume;
      document.getElementById('sfx-volume-value').textContent = Math.round(window.AudioSys.sfxVolume * 100) + '%';
      document.getElementById('music-volume-value').textContent = Math.round(window.AudioSys.musicVolume * 100) + '%';
      document.getElementById('ambience-volume-value').textContent = Math.round(window.AudioSys.ambienceVolume * 100) + '%';
    }

    if (this._sfxHandler) sfxSlider.removeEventListener('input', this._sfxHandler);
    if (this._musicHandler) musicSlider.removeEventListener('input', this._musicHandler);
    if (this._ambHandler) ambienceSlider.removeEventListener('input', this._ambHandler);
    if (this._sizeHandler) sizeSelect.removeEventListener('change', this._sizeHandler);

    this._sfxHandler = function() {
      const v = parseFloat(this.value);
      document.getElementById('sfx-volume-value').textContent = Math.round(v * 100) + '%';
      if (window.AudioSys) window.AudioSys.setSfxVolume(v);
      TitleUI._saveSettings();
    };
    this._musicHandler = function() {
      const v = parseFloat(this.value);
      document.getElementById('music-volume-value').textContent = Math.round(v * 100) + '%';
      if (window.AudioSys) window.AudioSys.setMusicVolume(v);
      TitleUI._saveSettings();
    };
    this._ambHandler = function() {
      const v = parseFloat(this.value);
      document.getElementById('ambience-volume-value').textContent = Math.round(v * 100) + '%';
      if (window.AudioSys) window.AudioSys.setAmbienceVolume(v);
      TitleUI._saveSettings();
    };
    this._sizeHandler = function() {
      TitleUI._applyWindowSize(this.value);
      TitleUI._saveSettings();
    };
    sfxSlider.addEventListener('input', this._sfxHandler);
    musicSlider.addEventListener('input', this._musicHandler);
    ambienceSlider.addEventListener('input', this._ambHandler);
    sizeSelect.addEventListener('change', this._sizeHandler);
  }
};
