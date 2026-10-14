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

  // ── 粒子系统 ────────────────────────────────
  initParticles() {
    this.particles = [];
    this.stars = [];
    // 火焰余烬
    for (let i = 0; i < 50; i++) {
      this.particles.push({
        x: this.canvas.width * (0.55 + Math.random() * 0.35),
        y: this.canvas.height * (0.45 + Math.random() * 0.4),
        size: 1 + Math.random() * 3,
        speed: 0.3 + Math.random() * 1.2,
        opacity: 0.3 + Math.random() * 0.7,
        life: Math.random() * Math.PI * 2,
        drift: (Math.random() - 0.5) * 0.8
      });
    }
    // 星空
    for (let i = 0; i < 80; i++) {
      this.stars.push({
        x: Math.random() * this.canvas.width,
        y: Math.random() * this.canvas.height * 0.55,
        size: 0.5 + Math.random() * 1.8,
        twinkle: Math.random() * Math.PI * 2,
        speed: 0.01 + Math.random() * 0.04
      });
    }
    // 流星（初始空，周期性生成）
    this.shootingStars = [];
    this._nextShootingStar = this.time + 3 + Math.random() * 5;
  },

  // ── 动画循环 ────────────────────────────────
  animate() {
    this.time += 0.016;
    this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height);
    this._drawSky();
    this._drawStars();
    this._drawMoon();
    this._drawMountains();
    this._drawDragon();
    this._drawHero();
    this._drawGround();
    this._drawEmbers();
    this.animFrame = requestAnimationFrame(() => this.animate());
  },

  // ── 天空 ────────────────────────────────────
  _drawSky() {
    const w = this.canvas.width, h = this.canvas.height;
    const sky = this.ctx.createLinearGradient(0, 0, 0, h);
    sky.addColorStop(0, '#050510');
    sky.addColorStop(0.3, '#0a0a25');
    sky.addColorStop(0.6, '#151530');
    sky.addColorStop(0.85, '#2a1a1a');
    sky.addColorStop(1, '#1a0f0a');
    this.ctx.fillStyle = sky;
    this.ctx.fillRect(0, 0, w, h);
  },

  // ── 星星 ────────────────────────────────────
  _drawStars() {
    this.stars.forEach(s => {
      s.twinkle += s.speed;
      const alpha = 0.3 + 0.7 * Math.abs(Math.sin(s.twinkle));
      this.ctx.fillStyle = `rgba(255,240,200,${alpha})`;
      this.ctx.beginPath();
      this.ctx.arc(s.x, s.y, s.size, 0, Math.PI * 2);
      this.ctx.fill();
    });

    // 流星效果
    this._drawShootingStars();
  },

  _drawShootingStars() {
    // 周期性生成流星
    if (this.time > this._nextShootingStar) {
      this.shootingStars.push({
        x: Math.random() * this.canvas.width * 0.7 + this.canvas.width * 0.15,
        y: Math.random() * this.canvas.height * 0.15,
        vx: -2 - Math.random() * 3,
        vy: 1.5 + Math.random() * 2.5,
        life: 0,
        maxLife: 40 + Math.random() * 30,
        alpha: 0.6 + Math.random() * 0.4
      });
      this._nextShootingStar = this.time + 4 + Math.random() * 8;
    }

    // 绘制流星
    this.shootingStars = this.shootingStars.filter(s => {
      s.life++;
      if (s.life >= s.maxLife) return false;
      const progress = s.life / s.maxLife;
      const alpha = s.alpha * (1 - progress) * (progress < 0.3 ? progress / 0.3 : 1);

      // 流星头部
      this.ctx.fillStyle = `rgba(255,255,255,${alpha})`;
      this.ctx.beginPath();
      this.ctx.arc(s.x + s.vx * s.life, s.y + s.vy * s.life, 2, 0, Math.PI * 2);
      this.ctx.fill();

      // 流星尾迹
      const trailLen = 20;
      const grad = this.ctx.createLinearGradient(
        s.x + s.vx * s.life, s.y + s.vy * s.life,
        s.x + s.vx * (s.life - trailLen), s.y + s.vy * (s.life - trailLen)
      );
      grad.addColorStop(0, `rgba(255,255,240,${alpha})`);
      grad.addColorStop(1, `rgba(255,255,240,0)`);
      this.ctx.strokeStyle = grad;
      this.ctx.lineWidth = 1.5;
      this.ctx.beginPath();
      this.ctx.moveTo(s.x + s.vx * s.life, s.y + s.vy * s.life);
      this.ctx.lineTo(s.x + s.vx * (s.life - trailLen), s.y + s.vy * (s.life - trailLen));
      this.ctx.stroke();

      return true;
    });
  },

  // ── 月亮 ────────────────────────────────────
  _drawMoon() {
    const w = this.canvas.width, h = this.canvas.height;
    const mx = w * 0.78, my = h * 0.18, mr = Math.min(w, h) * 0.07;

    // 月晕
    const glow = this.ctx.createRadialGradient(mx, my, mr * 0.6, mx, my, mr * 2.5);
    glow.addColorStop(0, 'rgba(240,200,150,0.4)');
    glow.addColorStop(0.4, 'rgba(240,200,150,0.1)');
    glow.addColorStop(1, 'rgba(240,200,150,0)');
    this.ctx.fillStyle = glow;
    this.ctx.beginPath();
    this.ctx.arc(mx, my, mr * 2.5, 0, Math.PI * 2);
    this.ctx.fill();

    // 月面
    const moon = this.ctx.createRadialGradient(mx - mr * 0.15, my - mr * 0.1, 0, mx, my, mr);
    moon.addColorStop(0, '#fff8e8');
    moon.addColorStop(0.5, '#f0d890');
    moon.addColorStop(1, '#c0a060');
    this.ctx.fillStyle = moon;
    this.ctx.beginPath();
    this.ctx.arc(mx, my, mr, 0, Math.PI * 2);
    this.ctx.fill();
  },

  // ── 远山 ────────────────────────────────────
  _drawMountains() {
    const w = this.canvas.width, h = this.canvas.height;
    const baseY = h * 0.62;

    // 后层远山
    this.ctx.fillStyle = '#1a1a2e';
    this.ctx.beginPath();
    this.ctx.moveTo(0, h);
    this.ctx.lineTo(0, baseY - h * 0.02);
    this.ctx.quadraticCurveTo(w * 0.1, baseY - h * 0.12, w * 0.2, baseY - h * 0.04);
    this.ctx.quadraticCurveTo(w * 0.35, baseY - h * 0.18, w * 0.45, baseY - h * 0.06);
    this.ctx.quadraticCurveTo(w * 0.55, baseY - h * 0.14, w * 0.7, baseY - h * 0.05);
    this.ctx.quadraticCurveTo(w * 0.85, baseY - h * 0.1, w, baseY - h * 0.03);
    this.ctx.lineTo(w, h);
    this.ctx.closePath();
    this.ctx.fill();

    // 前层山
    this.ctx.fillStyle = '#12121f';
    this.ctx.beginPath();
    this.ctx.moveTo(0, h);
    this.ctx.lineTo(0, baseY + h * 0.02);
    this.ctx.quadraticCurveTo(w * 0.15, baseY - h * 0.06, w * 0.3, baseY);
    this.ctx.quadraticCurveTo(w * 0.5, baseY - h * 0.1, w * 0.6, baseY + h * 0.01);
    this.ctx.quadraticCurveTo(w * 0.8, baseY - h * 0.05, w, baseY + h * 0.03);
    this.ctx.lineTo(w, h);
    this.ctx.closePath();
    this.ctx.fill();

    // 龙脊峰（中央尖峰）
    this.ctx.fillStyle = '#0f0f1a';
    this.ctx.beginPath();
    const px = w * 0.48, py = baseY - h * 0.22;
    this.ctx.moveTo(px - w * 0.08, baseY);
    this.ctx.lineTo(px, py);
    this.ctx.lineTo(px + w * 0.08, baseY);
    this.ctx.closePath();
    this.ctx.fill();

    // 峰顶裂隙光
    const fissureGlow = this.ctx.createRadialGradient(px, py, 0, px, py, w * 0.06);
    fissureGlow.addColorStop(0, 'rgba(240,192,96,0.5)');
    fissureGlow.addColorStop(0.5, 'rgba(240,150,60,0.15)');
    fissureGlow.addColorStop(1, 'rgba(240,100,40,0)');
    this.ctx.fillStyle = fissureGlow;
    this.ctx.beginPath();
    this.ctx.arc(px, py, w * 0.06, 0, Math.PI * 2);
    this.ctx.fill();

    // 裂隙线
    this.ctx.strokeStyle = 'rgba(240,200,100,0.4)';
    this.ctx.lineWidth = 1.5;
    this.ctx.beginPath();
    this.ctx.moveTo(px, py - h * 0.03);
    this.ctx.lineTo(px, py + h * 0.02);
    this.ctx.stroke();
  },

  // ── 恶龙 ────────────────────────────────────
  _drawDragon() {
    const w = this.canvas.width, h = this.canvas.height;
    const dx = w * 0.65, dy = h * 0.38;
    const scale = Math.min(w, h) / 800;

    this.ctx.save();
    this.ctx.translate(dx, dy);
    this.ctx.scale(scale, scale);

    // 龙身主体 — 深色剪影
    const bodyGrad = this.ctx.createLinearGradient(0, -120, 0, 180);
    bodyGrad.addColorStop(0, '#1a1020');
    bodyGrad.addColorStop(0.4, '#251830');
    bodyGrad.addColorStop(1, '#150d18');
    this.ctx.fillStyle = bodyGrad;

    // 龙躯干
    this.ctx.beginPath();
    this.ctx.ellipse(0, 20, 110, 70, 0, 0, Math.PI * 2);
    this.ctx.fill();

    // 龙颈
    this.ctx.beginPath();
    this.ctx.moveTo(-60, -20);
    this.ctx.quadraticCurveTo(-90, -100, -40, -150);
    this.ctx.quadraticCurveTo(-10, -170, 20, -140);
    this.ctx.lineTo(40, -30);
    this.ctx.quadraticCurveTo(10, 0, -60, -20);
    this.ctx.fill();

    // 龙头
    this.ctx.beginPath();
    this.ctx.moveTo(-50, -155);
    this.ctx.quadraticCurveTo(-90, -170, -100, -140);
    this.ctx.quadraticCurveTo(-110, -100, -60, -115);
    this.ctx.lineTo(-30, -115);
    this.ctx.quadraticCurveTo(-10, -130, -50, -155);
    this.ctx.fill();

    // 龙角
    this.ctx.fillStyle = '#1a1025';
    this.ctx.beginPath();
    this.ctx.moveTo(-80, -150);
    this.ctx.lineTo(-105, -200);
    this.ctx.lineTo(-70, -175);
    this.ctx.lineTo(-55, -195);
    this.ctx.lineTo(-50, -160);
    this.ctx.closePath();
    this.ctx.fill();

    // 龙眼（发光）
    const eyeGlow = this.ctx.createRadialGradient(-80, -130, 2, -80, -130, 20);
    eyeGlow.addColorStop(0, 'rgba(255,80,30,0.9)');
    eyeGlow.addColorStop(0.3, 'rgba(200,40,10,0.5)');
    eyeGlow.addColorStop(1, 'rgba(150,20,5,0)');
    this.ctx.fillStyle = eyeGlow;
    this.ctx.beginPath();
    this.ctx.arc(-80, -130, 20, 0, Math.PI * 2);
    this.ctx.fill();

    // 龙眼瞳孔
    this.ctx.fillStyle = '#ff4020';
    this.ctx.beginPath();
    this.ctx.ellipse(-78, -130, 5, 3, -0.2, 0, Math.PI * 2);
    this.ctx.fill();

    // 龙息光（呼吸动画）
    this.dragonBreath = (Math.sin(this.time * 0.7) + 1) / 2;
    const breathAlpha = 0.1 + this.dragonBreath * 0.25;
    const breathGlow = this.ctx.createRadialGradient(-100, -125, 5, -115, -125, 35);
    breathGlow.addColorStop(0, `rgba(255,100,30,${breathAlpha})`);
    breathGlow.addColorStop(1, 'rgba(255,60,20,0)');
    this.ctx.fillStyle = breathGlow;
    this.ctx.beginPath();
    this.ctx.arc(-105, -125, 35, 0, Math.PI * 2);
    this.ctx.fill();

    // 龙翼（展开）
    this.ctx.fillStyle = '#1a1025';
    this.ctx.beginPath();
    this.ctx.moveTo(-30, -40);
    this.ctx.quadraticCurveTo(-80, -180, -160, -200);
    this.ctx.quadraticCurveTo(-140, -120, -180, -60);
    this.ctx.quadraticCurveTo(-120, -30, -60, -10);
    this.ctx.quadraticCurveTo(-40, -20, -30, -40);
    this.ctx.fill();

    // 龙翼膜
    this.ctx.fillStyle = '#150d20';
    this.ctx.beginPath();
    this.ctx.moveTo(-55, -60);
    this.ctx.quadraticCurveTo(-100, -140, -150, -155);
    this.ctx.quadraticCurveTo(-120, -100, -150, -70);
    this.ctx.quadraticCurveTo(-100, -55, -55, -40);
    this.ctx.closePath();
    this.ctx.fill();

    // 龙尾
    this.ctx.fillStyle = '#1a1020';
    this.ctx.beginPath();
    this.ctx.moveTo(90, 10);
    this.ctx.quadraticCurveTo(160, -20, 200, -80);
    this.ctx.quadraticCurveTo(190, -30, 130, 20);
    this.ctx.quadraticCurveTo(110, 30, 90, 10);
    this.ctx.fill();

    // 龙鳞高光
    this.ctx.strokeStyle = 'rgba(80,40,60,0.3)';
    this.ctx.lineWidth = 1;
    for (let i = 0; i < 4; i++) {
      this.ctx.beginPath();
      this.ctx.arc(-30 + i * 25, -10 + i * 8, 20, 0, Math.PI * 1.5);
      this.ctx.stroke();
    }

    this.ctx.restore();
  },

  // ── 少年勇者 ────────────────────────────────
  _drawHero() {
    const w = this.canvas.width, h = this.canvas.height;
    const hx = w * 0.32, hy = h * 0.68;
    const scale = Math.min(w, h) / 900;

    this.ctx.save();
    this.ctx.translate(hx, hy);
    this.ctx.scale(scale, scale);

    // 披风（风中飘动）
    const capeWave = Math.sin(this.time * 1.2) * 8;
    this.ctx.fillStyle = '#1a1520';
    this.ctx.beginPath();
    this.ctx.moveTo(-5, -35);
    this.ctx.quadraticCurveTo(25 + capeWave, -30, 45 + capeWave, 10);
    this.ctx.quadraticCurveTo(30, 20, 15, 25);
    this.ctx.lineTo(-5, -5);
    this.ctx.closePath();
    this.ctx.fill();

    // 身体
    this.ctx.fillStyle = '#1c1825';
    this.ctx.beginPath();
    this.ctx.roundRect(-8, -20, 16, 40, 3);
    this.ctx.fill();

    // 腰带
    this.ctx.fillStyle = '#2a2030';
    this.ctx.fillRect(-9, 8, 18, 5);

    // 腿
    this.ctx.fillStyle = '#181520';
    this.ctx.fillRect(-6, 18, 5, 28);
    this.ctx.fillRect(1, 18, 5, 28);

    // 靴子
    this.ctx.fillStyle = '#1a1220';
    this.ctx.fillRect(-7, 38, 8, 8);
    this.ctx.fillRect(0, 38, 8, 8);

    // 头
    this.ctx.fillStyle = '#1e1828';
    this.ctx.beginPath();
    this.ctx.arc(0, -28, 10, 0, Math.PI * 2);
    this.ctx.fill();

    // 头发
    this.ctx.fillStyle = '#151020';
    this.ctx.beginPath();
    this.ctx.arc(0, -30, 11, Math.PI, Math.PI * 2);
    this.ctx.fill();

    // 剑（举起，脉冲微光）
    const swordGlow = 0.35 + Math.sin(this.time * 1.5) * 0.35 + Math.sin(this.time * 2.7) * 0.15;
    const swordBright = Math.max(0, swordGlow);
    this.ctx.strokeStyle = '#c0b0d0';
    this.ctx.lineWidth = 2;
    this.ctx.beginPath();
    this.ctx.moveTo(12, -10);
    this.ctx.lineTo(10, -60);
    this.ctx.stroke();

    // 剑柄
    this.ctx.fillStyle = '#f0c060';
    this.ctx.fillRect(8, -12, 8, 3);
    this.ctx.fillRect(11, -15, 2, 6);

    // 剑光
    const bladeGlow = this.ctx.createLinearGradient(10, -60, 10, -10);
    bladeGlow.addColorStop(0, `rgba(240,192,96,${swordBright})`);
    bladeGlow.addColorStop(0.6, `rgba(240,192,96,${swordBright * 0.3})`);
    bladeGlow.addColorStop(1, 'rgba(240,192,96,0)');
    this.ctx.strokeStyle = bladeGlow;
    this.ctx.lineWidth = 4;
    this.ctx.beginPath();
    this.ctx.moveTo(10, -55);
    this.ctx.lineTo(10, -15);
    this.ctx.stroke();

    // 护肩
    this.ctx.fillStyle = '#2a2035';
    this.ctx.beginPath();
    this.ctx.ellipse(-7, -18, 6, 4, -0.3, 0, Math.PI * 2);
    this.ctx.fill();
    this.ctx.beginPath();
    this.ctx.ellipse(7, -18, 6, 4, 0.3, 0, Math.PI * 2);
    this.ctx.fill();

    this.ctx.restore();
  },

  // ── 地面 ────────────────────────────────────
  _drawGround() {
    const w = this.canvas.width, h = this.canvas.height;
    const groundY = h * 0.72;

    const ground = this.ctx.createLinearGradient(0, groundY, 0, h);
    ground.addColorStop(0, '#1a1510');
    ground.addColorStop(0.3, '#151010');
    ground.addColorStop(1, '#0a0808');
    this.ctx.fillStyle = ground;
    this.ctx.fillRect(0, groundY, w, h - groundY);

    // 地面线
    this.ctx.strokeStyle = 'rgba(60,40,30,0.6)';
    this.ctx.lineWidth = 1;
    this.ctx.beginPath();
    this.ctx.moveTo(0, groundY);
    for (let x = 0; x < w; x += 30) {
      this.ctx.lineTo(x, groundY + Math.sin(x * 0.02) * 5);
    }
    this.ctx.stroke();

    // 散落的岩石
    this.ctx.fillStyle = '#1a1518';
    [
      [w * 0.25, groundY + 8, 15, 6],
      [w * 0.6, groundY + 5, 22, 8],
      [w * 0.42, groundY + 12, 10, 5],
      [w * 0.8, groundY + 6, 18, 7]
    ].forEach(([rx, ry, rw, rh]) => {
      this.ctx.beginPath();
      this.ctx.ellipse(rx, ry, rw, rh, 0, 0, Math.PI * 2);
      this.ctx.fill();
    });
  },

  // ── 火焰余烬粒子 ────────────────────────────
  _drawEmbers() {
    const w = this.canvas.width;
    this.particles.forEach(p => {
      p.life += 0.02;
      p.y -= p.speed;
      p.x += Math.sin(p.life * 0.5) * p.drift;
      if (p.y < -10) {
        p.y = this.canvas.height * (0.5 + Math.random() * 0.3);
        p.x = w * (0.55 + Math.random() * 0.35);
        p.life = 0;
      }
      const alpha = p.opacity * (1 - (p.life % Math.PI) / Math.PI);
      this.ctx.fillStyle = `rgba(255,${140 + Math.floor(Math.random() * 80)},${30 + Math.floor(Math.random() * 40)},${Math.max(0, alpha)})`;
      this.ctx.beginPath();
      this.ctx.arc(p.x, p.y, p.size, 0, Math.PI * 2);
      this.ctx.fill();
    });
  },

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
    document.getElementById('game').style.display = 'block';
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
    document.getElementById('game').style.display = 'block';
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
