// scene_backgrounds.js — 龙脊传说 Canvas 场景背景渲染
// 为 4 个城镇 + 6 个战斗区域绘制像素风背景
// 替代纯 CSS 渐变色，提升视觉沉浸感

class SceneBackgrounds {
  constructor() {
    this.canvas = null;
    this.ctx = null;
    this.currentScene = null;
    this.frameId = null;
    this.time = 0;
    this.particles = [];
  }

  init(canvasId) {
    this.canvas = document.getElementById(canvasId || 'scene-canvas');
    if (!this.canvas) {
      // 自动创建 Canvas 并插入到 scene-content 区域
      const sceneContent = document.getElementById('scene-content');
      if (!sceneContent) return;
      this.canvas = document.createElement('canvas');
      this.canvas.id = 'scene-canvas';
      this.canvas.style.cssText = 'position:absolute;top:0;left:0;width:100%;height:100%;z-index:0;border-radius:8px;';
      const sceneArea = document.getElementById('scene-area');
      if (sceneArea) {
        sceneArea.style.position = 'relative';
        sceneArea.insertBefore(this.canvas, sceneArea.firstChild);
      }
    }
    this.ctx = this.canvas.getContext('2d');
    this._resize();
  }

  _resize() {
    if (!this.canvas) return;
    const rect = this.canvas.parentElement.getBoundingClientRect();
    this.canvas.width = rect.width || 400;
    this.canvas.height = rect.height || 180;
    this.w = this.canvas.width;
    this.h = this.canvas.height;
  }

  // ═══════════════════════════════════════════════
  // 场景切换
  // ═══════════════════════════════════════════════

  setScene(scene) {
    this.currentScene = scene;
    this._resize();
    if (this.frameId) cancelAnimationFrame(this.frameId);
    this._draw(0);
    // 启动动画循环（仅对有粒子的场景）
    // 修复：init() 未接线时 canvas/ctx 为空，原代码仍会启动一个永不停歇的空转
    // requestAnimationFrame 循环（每帧只做 time+=16 然后无操作 draw）→ 白耗 CPU。
    if (this._hasParticles(scene) && this.ctx) {
      this._animate();
    }
  }

  _hasParticles(scene) {
    // 所有场景都有氛围粒子（城镇/区域/BOSS）
    return true;
  }

  // ═══════════════════════════════════════════════
  // 氛围粒子系统（所有场景通用）
  // ═══════════════════════════════════════════════

  /** 获取场景氛围粒子配置 */
  _ambientConfig(scene) {
    const cfg = {
      // 城镇
      ashford:  { count: 14, color: '255,240,200', size: 2, speed: 0.02, sway: 0.05, fall: true,  glow: 0.4,  label: '光尘' },
      town:     { count: 14, color: '255,240,200', size: 2, speed: 0.02, sway: 0.05, fall: true,  glow: 0.4,  label: '光尘' },
      boulder:  { count: 16, color: '255,160,60',  size: 2, speed: 0.03, sway: 0.04, rise: true,  glow: 0.5,  label: '火星' },
      luminara: { count: 18, color: '200,180,255', size: 2, speed: 0.015, sway: 0.08, drift: true, glow: 0.5, label: '辉光尘' },
      capital:  { count: 16, color: '255,225,180', size: 2, speed: 0.02, sway: 0.05, fall: true,  glow: 0.4,  label: '金尘' },
      // 区域
      woods:    { count: 12, color: '180,255,150', size: 2, speed: 0.02, sway: 0.06, drift: true, glow: 0.5,  label: '萤火' },
      cavern:   { count: 20, color: '160,80,200',  size: 1, speed: 0.01, sway: 0.04, drift: true, glow: 0.3,  label: '暗晶尘' },
      plains:   { count: 12, color: '220,240,255', size: 1, speed: 0.05, sway: 0.1,  wind: true,  glow: 0.3,  label: '风尘' },
      city:     { count: 16, color: '255,225,180', size: 2, speed: 0.02, sway: 0.05, fall: true,  glow: 0.4,  label: '金尘' },
      battle:   { count: 14, color: '255,120,40',  size: 2, speed: 0.03, sway: 0.04, rise: true,  glow: 0.5,  label: '火星' },
      boss:     { count: 20, color: '255,60,30',   size: 2, speed: 0.04, sway: 0.03, rise: true,  glow: 0.6,  label: '余烬' },
      peak:     { count: 16, color: '200,220,240', size: 2, speed: 0.03, sway: 0.06, fall: true,  glow: 0.4,  label: '火山灰' }
    };
    return cfg[scene] || cfg.town;
  }

  /** 绘制氛围粒子 */
  _drawAmbient(ctx, w, h, time) {
    const cfg = this._ambientConfig(this.currentScene);
    if (!cfg) return;

    for (let i = 0; i < cfg.count; i++) {
      // 基于伪随机哈希的位置（稳定不跳变）
      const seed = i * 37.7 + 11.3;
      let x = (seed * 7.3) % w;
      let y = (seed * 13.7) % h;

      // 运动模式
      let ox = 0, oy = 0;
      const t = time * cfg.speed;
      if (cfg.fall) {
        y = (y + t * (30 + (i % 5) * 10)) % h;
        ox = Math.sin(t * 1.5 + i) * 15;
      } else if (cfg.rise) {
        y = (y - t * (25 + (i % 5) * 8) + h) % h;
        ox = Math.sin(t * 1.2 + i) * 10;
      } else if (cfg.wind) {
        x = (x + t * 60) % w;
        oy = Math.sin(t * 2 + i) * 8;
      } else { // drift
        ox = Math.sin(t * 0.8 + i * 2) * 20;
        oy = Math.cos(t * 0.6 + i * 1.7) * 12;
      }

      // 闪烁透明度
      const alpha = cfg.glow * (0.5 + Math.sin(time * 0.004 + i * 1.3) * 0.4);
      const px = x + ox;
      const py = y + oy;

      // 粒子核
      ctx.fillStyle = `rgba(${cfg.color},${Math.max(0, alpha)})`;
      ctx.beginPath(); ctx.arc(px, py, cfg.size, 0, Math.PI * 2); ctx.fill();
      // 辉光
      ctx.fillStyle = `rgba(${cfg.color},${Math.max(0, alpha * 0.25)})`;
      ctx.beginPath(); ctx.arc(px, py, cfg.size * 3.5, 0, Math.PI * 2); ctx.fill();
    }
  }

  _animate() {
    // 防护：canvas 未初始化（SceneBg.init 未接线）时不再空转循环
    if (!this.ctx) return;
    this.time += 16;
    this._draw(this.time);
    this.frameId = requestAnimationFrame(() => this._animate());
  }

  // ═══════════════════════════════════════════════
  // 通用绘制工具
  // ═══════════════════════════════════════════════

  _fillSky(ctx, topColor, bottomColor) {
    const grad = ctx.createLinearGradient(0, 0, 0, this.h * 0.7);
    grad.addColorStop(0, topColor);
    grad.addColorStop(1, bottomColor);
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, this.w, this.h * 0.7);
  }

  _fillGround(ctx, y, color) {
    ctx.fillStyle = color;
    ctx.fillRect(0, y, this.w, this.h - y);
  }

  _drawStars(ctx, count, time) {
    for (let i = 0; i < count; i++) {
      const x = (i * 137.5 + time * 0.02 * ((i % 3) + 1)) % this.w;
      const y = (i * 97 + Math.sin(time * 0.001 + i) * 3) % (this.h * 0.4);
      const alpha = 0.3 + Math.sin(time * 0.003 + i) * 0.3;
      const size = 1 + (i % 3);
      ctx.fillStyle = `rgba(255,255,240,${alpha})`;
      ctx.fillRect(x, y, size, size);
    }
  }

  // ═══════════════════════════════════════════════
  // 城镇场景
  // ═══════════════════════════════════════════════

  /** 获取当前季节色调覆盖（Canvas 色罩） */
  _getSeasonTint() {
    let season = 'spring';
    if (window.Game && window.Game.scheduleState) {
      season = window.Game.scheduleState.season || 'spring';
    }
    const tints = {
      spring:  { color: '255,215,160', alpha: 0.05, label: '春·暖阳' },
      summer:  { color: '255,240,200', alpha: 0.04, label: '夏·炽光' },
      autumn:  { color: '255,180,90',  alpha: 0.10, label: '秋·金晖' },
      winter:  { color: '160,190,230', alpha: 0.12, label: '冬·寒霜' }
    };
    return tints[season] || tints.spring;
  }

  /** 绘制季节色调覆盖层 */
  _drawSeasonTint(ctx, w, h) {
    const tint = this._getSeasonTint();
    ctx.fillStyle = `rgba(${tint.color},${tint.alpha})`;
    ctx.fillRect(0, 0, w, h);
    // 顶部微光（模拟天光）
    const topGlow = ctx.createLinearGradient(0, 0, 0, h * 0.35);
    topGlow.addColorStop(0, `rgba(${tint.color},${tint.alpha * 1.2})`);
    topGlow.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = topGlow;
    ctx.fillRect(0, 0, w, h * 0.35);
  }

  /** 景深雾效：上下缘渐变雾罩 + 地平线淡出 */
  _drawDepthFog(ctx, w, h, time) {
    // 底部雾（贴近地面，模拟空气透视）
    const baseAlpha = 0.22;
    const fogPulse = 0.02 * Math.sin(time * 0.0008);
    const bottomFog = ctx.createLinearGradient(0, h * 0.62, 0, h);
    bottomFog.addColorStop(0, 'rgba(180,190,200,0)');
    bottomFog.addColorStop(1, `rgba(180,190,200,${baseAlpha + fogPulse})`);
    ctx.fillStyle = bottomFog;
    ctx.fillRect(0, h * 0.62, w, h * 0.38);

    // 顶部暗角（景深压暗，聚焦中部）
    const topVignette = ctx.createLinearGradient(0, 0, 0, h * 0.25);
    topVignette.addColorStop(0, 'rgba(10,10,20,0.25)');
    topVignette.addColorStop(1, 'rgba(10,10,20,0)');
    ctx.fillStyle = topVignette;
    ctx.fillRect(0, 0, w, h * 0.25);

    // 底部暗角
    const bottomVignette = ctx.createLinearGradient(0, h * 0.85, 0, h);
    bottomVignette.addColorStop(0, 'rgba(10,10,20,0)');
    bottomVignette.addColorStop(1, 'rgba(10,10,20,0.2)');
    ctx.fillStyle = bottomVignette;
    ctx.fillRect(0, h * 0.85, w, h * 0.15);
  }

  /** 体积光柱（God Rays）——仅室外/城镇场景 */
  _drawGodRays(ctx, w, h, time) {
    const scene = this.currentScene;
    const indoor = ['cavern', 'capital_underground', 'boss'];
    if (indoor.includes(scene)) return;

    const rays = scene === 'woods' ? 3 : 5;
    const baseX = w * (scene === 'boulder' ? 0.55 : 0.35);

    ctx.save();
    for (let i = 0; i < rays; i++) {
      const rayX = baseX + i * 14 - 30;
      const sway = Math.sin(time * 0.0005 + i * 1.2) * 8;
      const alpha = 0.04 + 0.02 * Math.sin(time * 0.0008 + i * 2);

      // 用梯形渐变模拟从天而降的光柱
      const grad = ctx.createLinearGradient(0, 0, 0, h * 0.7);
      grad.addColorStop(0, `rgba(255,240,200,${alpha})`);
      grad.addColorStop(0.6, `rgba(255,230,180,${alpha * 0.5})`);
      grad.addColorStop(1, 'rgba(255,230,180,0)');

      ctx.fillStyle = grad;
      ctx.beginPath();
      ctx.moveTo(rayX + sway - 3, 0);
      ctx.lineTo(rayX + sway + 3, 0);
      ctx.lineTo(rayX + sway + 14, h * 0.7);
      ctx.lineTo(rayX + sway - 14, h * 0.7);
      ctx.closePath();
      ctx.fill();
    }
    ctx.restore();
  }

  _draw(time) {
    if (!this.ctx) return;
    const ctx = this.ctx;
    const w = this.w, h = this.h;
    ctx.clearRect(0, 0, w, h);

    // 真实背景贴图（城镇）——覆盖程序化绘制
    if (this._drawZoneImage(ctx, w, h)) {
      // 贴图模式下跳过程序化场景绘制，但保留氛围层
    } else {
      switch (this.currentScene) {
        case 'town':       this._drawTown(ctx, w, h, time); break;
        case 'ashford':    this._drawAshford(ctx, w, h, time); break;
        case 'boulder':    this._drawBoulder(ctx, w, h, time); break;
        case 'luminara':   this._drawLuminara(ctx, w, h, time); break;
        case 'capital':    this._drawCapital(ctx, w, h, time); break;
        case 'woods':      this._drawWoods(ctx, w, h, time); break;
        case 'cavern':     this._drawCavern(ctx, w, h, time); break;
        case 'plains':     this._drawPlains(ctx, w, h, time); break;
        case 'city':       this._drawCapital(ctx, w, h, time); break;
        case 'battle':     this._drawBattleGeneric(ctx, w, h, time); break;
        case 'boss':       this._drawBossArena(ctx, w, h, time); break;
        default:           this._drawTown(ctx, w, h, time); break;
      }
    }

    // 顶层氛围粒子（所有场景）
    this._drawAmbient(ctx, w, h, time);

    // 景深雾效 + 暗角（所有场景）
    this._drawDepthFog(ctx, w, h, time);

    // 体积光柱（室外/城镇）
    this._drawGodRays(ctx, w, h, time);

    // 季节色调覆盖（所有场景）
    this._drawSeasonTint(ctx, w, h);
  }

  // ═══════════════════════════════════════════════
  // 真实背景贴图（AI 生成资产）
  // ═══════════════════════════════════════════════

  /** 城镇背景贴图路径映射 */
  _zoneImageMap() {
    return {
      ashford:  'zones/ashford.png',
      town:     'zones/ashford.png',
      boulder:  'zones/boulder.png',
      luminara: 'zones/luminara.png',
      capital:  'zones/capital.png',
      city:     'zones/capital.png',
      woods:    'zones/woods.png',
      cavern:   'zones/cavern.png',
      plains:   'zones/plains.png',
      boss:     'zones/boss.png',
      boulder_pass: 'zones/boulder_pass.png',
      capital_underground: 'zones/capital_underground.png',
      peak:     'zones/peak.png'
    };
  }

  /** 绘制真实背景贴图（成功返回 true） */
  _drawZoneImage(ctx, w, h) {
    const map = this._zoneImageMap();
    const path = map[this.currentScene];
    if (!path) return false;

    if (!this._imgCache) this._imgCache = {};
    if (!this._imgCache[path]) {
      this._imgCache[path] = new Image();
      // Electron loadFile 下相对路径加载本地图片失败 → file:// 绝对路径
      var rel = 'DragonRidgeLegend_Data/StreamingAssets/assets/images/' + path;
      if (window.SpriteSys && window.SpriteSys._abs) {
        this._imgCache[path].src = window.SpriteSys._abs(rel);
      } else {
        this._imgCache[path].src = 'file:///E:/杂事/DragonRidgeLegend/' + rel;
      }
      return false; // 首帧等待加载
    }
    const img = this._imgCache[path];
    if (!img.complete || img.naturalWidth === 0) return false;

    // 覆盖绘制（居中裁切适应宽高比）
    const imgRatio = img.naturalWidth / img.naturalHeight;
    const canvasRatio = w / h;
    let sw, sh, sx, sy;
    if (imgRatio > canvasRatio) {
      sh = img.naturalHeight; sw = sh * canvasRatio; sx = (img.naturalWidth - sw) / 2; sy = 0;
    } else {
      sw = img.naturalWidth; sh = sw / canvasRatio; sx = 0; sy = (img.naturalHeight - sh) / 2;
    }
    ctx.drawImage(img, sx, sy, sw, sh, 0, 0, w, h);
    return true;
  }

  // ─── 阿什福德村 ──────────────────────────

  _drawAshford(ctx, w, h, time) {
    // 天空：清晨淡蓝
    this._fillSky(ctx, '#8ab4d8', '#c8dce8');
    // 远山
    ctx.fillStyle = '#7a9a6a';
    ctx.beginPath(); ctx.moveTo(0, h*0.55); ctx.quadraticCurveTo(w*0.3, h*0.42, w*0.5, h*0.48);
    ctx.quadraticCurveTo(w*0.8, h*0.55, w, h*0.5); ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    // 近山
    ctx.fillStyle = '#5a7a4a';
    ctx.beginPath(); ctx.moveTo(0, h*0.65); ctx.quadraticCurveTo(w*0.25, h*0.55, w*0.4, h*0.6);
    ctx.quadraticCurveTo(w*0.6, h*0.52, w*0.75, h*0.58); ctx.quadraticCurveTo(w*0.9, h*0.55, w, h*0.62);
    ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    // 地面
    this._fillGround(ctx, h*0.7, '#7ab04a');
    // 小路
    ctx.fillStyle = '#c8b078';
    ctx.beginPath(); ctx.moveTo(w*0.45, h*0.7); ctx.lineTo(w*0.5, h); ctx.lineTo(w*0.55, h); ctx.lineTo(w*0.48, h*0.7); ctx.fill();
    // 房屋
    this._drawHouse(ctx, w*0.15, h*0.6, '#d4a76a', '#8b5e3c');
    this._drawHouse(ctx, w*0.65, h*0.58, '#d4b87a', '#8b6e3c');
    this._drawHouse(ctx, w*0.78, h*0.62, '#c89860', '#7a4e2c');
    // 树木
    this._drawTree(ctx, w*0.08, h*0.55, 1.0);
    this._drawTree(ctx, w*0.88, h*0.52, 0.8);
    // 炊烟
    this._drawSmoke(ctx, w*0.15, h*0.38, time);
    this._drawSmoke(ctx, w*0.65, h*0.36, time + 1000);
  }

  _drawTown(ctx, w, h, time) { this._drawAshford(ctx, w, h, time); }

  // ─── 磐石镇 ──────────────────────────────

  _drawBoulder(ctx, w, h, time) {
    // 天空：傍晚橙灰
    this._fillSky(ctx, '#6a5a4a', '#8a7a6a');
    // 矿山背景
    ctx.fillStyle = '#5a4a3a';
    ctx.beginPath(); ctx.moveTo(0, h*0.5); ctx.quadraticCurveTo(w*0.2, h*0.3, w*0.4, h*0.35);
    ctx.quadraticCurveTo(w*0.6, h*0.25, w*0.8, h*0.4); ctx.quadraticCurveTo(w, h*0.35, w, h*0.45);
    ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    // 矿脉
    ctx.fillStyle = '#7a6a4a';
    ctx.beginPath(); ctx.moveTo(0, h*0.6); ctx.quadraticCurveTo(w*0.3, h*0.5, w*0.5, h*0.55);
    ctx.quadraticCurveTo(w*0.7, h*0.48, w, h*0.58); ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    // 地面
    this._fillGround(ctx, h*0.72, '#6a5a3a');
    // 锻造火光
    const glowX = w * 0.55, glowY = h * 0.6;
    const glowGrad = ctx.createRadialGradient(glowX, glowY, 5, glowX, glowY, 60);
    glowGrad.addColorStop(0, 'rgba(255,160,40,0.6)');
    glowGrad.addColorStop(0.5, 'rgba(255,100,20,0.2)');
    glowGrad.addColorStop(1, 'rgba(255,60,10,0)');
    ctx.fillStyle = glowGrad;
    ctx.fillRect(glowX - 60, glowY - 60, 120, 120);
    // 铁匠铺
    this._drawHouse(ctx, w*0.5, h*0.58, '#6a4a3a', '#3a2a1a');
    // 矿车
    ctx.fillStyle = '#5a3a2a';
    ctx.fillRect(w*0.3, h*0.68, 30, 18);
    ctx.fillStyle = '#3a2a1a';
    ctx.fillRect(w*0.3, h*0.68, 30, 3);
    // 矿石闪光点
    for (let i = 0; i < 15; i++) {
      const ox = (i * 63 + 30) % w;
      const oy = h * 0.68 + (i % 3) * 8;
      ctx.fillStyle = `rgba(255,200,100,${0.2 + Math.sin(time*0.005 + i)*0.15})`;
      ctx.fillRect(ox, oy, 3, 3);
    }
  }

  // ─── 辉石城 ──────────────────────────────

  _drawLuminara(ctx, w, h, time) {
    // 天空：琥珀色暮光
    this._fillSky(ctx, '#2a2040', '#4a3060');
    // 辉光
    const glowGrad = ctx.createRadialGradient(w*0.5, h*0.3, 10, w*0.5, h*0.3, w*0.8);
    glowGrad.addColorStop(0, 'rgba(240,200,120,0.3)');
    glowGrad.addColorStop(0.5, 'rgba(200,160,80,0.1)');
    glowGrad.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = glowGrad;
    ctx.fillRect(0, 0, w, h);
    // 城堡
    ctx.fillStyle = '#3a3050';
    ctx.fillRect(w*0.35, h*0.2, w*0.3, h*0.5);
    // 塔楼
    ctx.fillRect(w*0.3, h*0.15, w*0.08, h*0.55);
    ctx.fillRect(w*0.62, h*0.15, w*0.08, h*0.55);
    ctx.fillStyle = '#1a1020';
    ctx.fillRect(w*0.32, h*0.12, w*0.04, h*0.08);
    ctx.fillRect(w*0.64, h*0.12, w*0.04, h*0.08);
    // 辉光石（塔顶）
    const stoneGrad = ctx.createRadialGradient(w*0.34, h*0.13, 2, w*0.34, h*0.13, 20);
    stoneGrad.addColorStop(0, 'rgba(240,220,140,1)');
    stoneGrad.addColorStop(0.3, 'rgba(240,200,100,0.6)');
    stoneGrad.addColorStop(1, 'rgba(240,180,60,0)');
    ctx.fillStyle = stoneGrad;
    ctx.beginPath(); ctx.arc(w*0.34, h*0.13, 20, 0, Math.PI*2); ctx.fill();
    const stoneGrad2 = ctx.createRadialGradient(w*0.66, h*0.13, 2, w*0.66, h*0.13, 20);
    stoneGrad2.addColorStop(0, 'rgba(240,220,140,1)');
    stoneGrad2.addColorStop(0.3, 'rgba(240,200,100,0.6)');
    stoneGrad2.addColorStop(1, 'rgba(240,180,60,0)');
    ctx.fillStyle = stoneGrad2;
    ctx.beginPath(); ctx.arc(w*0.66, h*0.13, 20, 0, Math.PI*2); ctx.fill();
    // 城墙
    ctx.fillStyle = '#4a4060';
    ctx.fillRect(0, h*0.55, w, h*0.15);
    this._drawCrenellations(ctx, 0, h*0.55, w, h*0.1, 6);
    // 地面
    this._fillGround(ctx, h*0.7, '#2a2a3a');
  }

  // ─── 王都艾尔德兰 ────────────────────────

  _drawCapital(ctx, w, h, time) {
    this._fillSky(ctx, '#1a2030', '#2a3a4a');
    // 皇宫
    ctx.fillStyle = '#dad5c8';
    ctx.fillRect(w*0.3, h*0.2, w*0.4, h*0.45);
    // 穹顶
    ctx.fillStyle = '#c0b8a0';
    ctx.beginPath(); ctx.arc(w*0.5, h*0.2, w*0.12, Math.PI, 0); ctx.fill();
    // 尖塔
    ctx.fillStyle = '#d8d0b8';
    ctx.fillRect(w*0.48, h*0.05, w*0.04, h*0.15);
    ctx.beginPath(); ctx.moveTo(w*0.46, h*0.05); ctx.lineTo(w*0.5, h*0.0); ctx.lineTo(w*0.54, h*0.05); ctx.fill();
    // 王冠标志
    ctx.fillStyle = '#f0d060';
    ctx.font = `${h*0.1}px serif`; ctx.textAlign = 'center';
    ctx.fillText('👑', w*0.5, h*0.35);
    // 城墙
    ctx.fillStyle = '#b0a890';
    ctx.fillRect(0, h*0.55, w, h*0.12);
    this._drawCrenellations(ctx, 0, h*0.55, w, h*0.08, 8);
    // 街道
    this._fillGround(ctx, h*0.67, '#8a8a7a');
    // 房屋剪影
    ctx.fillStyle = '#9a9585';
    for (let i = 0; i < 5; i++) {
      ctx.fillRect(w*0.05 + i*w*0.18, h*0.6, w*0.08, h*0.07);
      ctx.fillStyle = '#a07050';
      ctx.beginPath(); ctx.moveTo(w*0.03 + i*w*0.18, h*0.6); ctx.lineTo(w*0.09 + i*w*0.18, h*0.55); ctx.lineTo(w*0.15 + i*w*0.18, h*0.6); ctx.fill();
      ctx.fillStyle = '#9a9585';
    }
  }

  // ═══════════════════════════════════════════════
  // 战斗区域场景
  // ═══════════════════════════════════════════════

  // ─── 低语森林 ────────────────────────────

  _drawWoods(ctx, w, h, time) {
    this._fillSky(ctx, '#2a3a1a', '#3a4a2a');
    // 树冠层
    ctx.fillStyle = '#1a2a10';
    for (let i = 0; i < 8; i++) {
      const tx = i * w * 0.14;
      ctx.beginPath(); ctx.arc(tx, h*0.25, w*0.12, 0, Math.PI); ctx.fill();
      ctx.beginPath(); ctx.arc(tx + w*0.06, h*0.2, w*0.1, 0, Math.PI); ctx.fill();
    }
    // 树干
    ctx.fillStyle = '#3a2a1a';
    for (let i = 0; i < 7; i++) {
      ctx.fillRect(w*0.05 + i*w*0.14, h*0.3, w*0.04, h*0.3);
    }
    // 地面
    this._fillGround(ctx, h*0.6, '#2a4a1a');
    ctx.fillStyle = '#3a5a2a';
    ctx.fillRect(0, h*0.6, w, h*0.05);
    // 萤火虫粒子
    for (let i = 0; i < 12; i++) {
      const fx = (i * 89 + time * 0.03 * ((i % 4) + 1)) % w;
      const fy = h*0.35 + Math.sin(time*0.004 + i*1.5) * h*0.15;
      const alpha = 0.2 + Math.sin(time*0.006 + i) * 0.3;
      ctx.fillStyle = `rgba(200,255,150,${alpha})`;
      ctx.beginPath(); ctx.arc(fx, fy, 2, 0, Math.PI*2); ctx.fill();
      ctx.fillStyle = `rgba(200,255,150,${alpha*0.3})`;
      ctx.beginPath(); ctx.arc(fx, fy, 6, 0, Math.PI*2); ctx.fill();
    }
  }

  // ─── 暗影洞窟 ────────────────────────────

  _drawCavern(ctx, w, h, time) {
    // 洞穴顶部
    ctx.fillStyle = '#0a0810';
    ctx.fillRect(0, 0, w, h*0.3);
    ctx.fillStyle = '#120e18';
    ctx.fillRect(0, h*0.3, w, h*0.2);
    // 石笋
    ctx.fillStyle = '#1a1418';
    for (let i = 0; i < 6; i++) {
      const sx = w*0.05 + i*w*0.16;
      ctx.beginPath(); ctx.moveTo(sx, h*0.3); ctx.lineTo(sx+8, h*0.45); ctx.lineTo(sx-8, h*0.45); ctx.fill();
    }
    // 暗紫色光
    const caveGlow = ctx.createRadialGradient(w*0.5, h*0.5, 5, w*0.5, h*0.5, w*0.6);
    caveGlow.addColorStop(0, 'rgba(80,20,120,0.4)');
    caveGlow.addColorStop(0.5, 'rgba(40,10,60,0.15)');
    caveGlow.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = caveGlow;
    ctx.fillRect(0, 0, w, h);
    // 暗晶
    for (let i = 0; i < 8; i++) {
      const cx = (i * 73 + 40) % w;
      const cy = h*0.3 + (i % 5) * h*0.08;
      const pulse = 0.3 + Math.sin(time*0.003 + i) * 0.2;
      ctx.fillStyle = `rgba(160,40,200,${pulse})`;
      ctx.beginPath(); ctx.moveTo(cx, cy-6); ctx.lineTo(cx+4, cy); ctx.lineTo(cx, cy+6); ctx.lineTo(cx-4, cy); ctx.fill();
      ctx.fillStyle = `rgba(200,100,240,${pulse*0.5})`;
      ctx.beginPath(); ctx.arc(cx, cy, 10, 0, Math.PI*2); ctx.fill();
    }
    this._fillGround(ctx, h*0.65, '#0a0810');
  }

  // ─── 辉石平原 ────────────────────────────

  _drawPlains(ctx, w, h, time) {
    this._fillSky(ctx, '#6080c0', '#80a0d0');
    // 远山
    ctx.fillStyle = '#8090a0';
    ctx.beginPath(); ctx.moveTo(0, h*0.5); ctx.quadraticCurveTo(w*0.3, h*0.4, w*0.5, h*0.45);
    ctx.quadraticCurveTo(w*0.8, h*0.38, w, h*0.48); ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    // 平原
    this._fillGround(ctx, h*0.6, '#8ab060');
    // 麦田纹理
    ctx.strokeStyle = '#7aa050';
    ctx.lineWidth = 1;
    for (let i = 0; i < w; i += 8) {
      const offset = Math.sin(i*0.1 + time*0.002) * 3;
      ctx.beginPath(); ctx.moveTo(i, h*0.6); ctx.lineTo(i+offset, h*0.55); ctx.stroke();
    }
    // 辉石城远景剪影
    ctx.fillStyle = '#6a6a8a';
    ctx.fillRect(w*0.35, h*0.35, w*0.3, h*0.15);
    ctx.fillRect(w*0.3, h*0.28, w*0.08, h*0.22);
    ctx.fillRect(w*0.62, h*0.28, w*0.08, h*0.22);
    // 风
    for (let i = 0; i < 3; i++) {
      const wx = (time * 0.05 * (i+1)) % (w + 60) - 30;
      ctx.strokeStyle = `rgba(200,220,240,0.1)`;
      ctx.lineWidth = 1;
      ctx.beginPath();
      for (let j = 0; j < 40; j++) {
        const px = wx + j * 4;
        ctx.lineTo(px, h*0.3 + i*15 + Math.sin(px*0.05) * 5);
      }
      ctx.stroke();
    }
  }

  // ─── 通用战斗背景 ────────────────────────

  _drawBattleGeneric(ctx, w, h, time) {
    // 暗红色暮光
    this._fillSky(ctx, '#2a1010', '#3a1818');
    // 荒野
    ctx.fillStyle = '#3a2020';
    ctx.beginPath(); ctx.moveTo(0, h*0.5); ctx.quadraticCurveTo(w*0.5, h*0.45, w, h*0.48);
    ctx.lineTo(w, h); ctx.lineTo(0, h); ctx.fill();
    this._fillGround(ctx, h*0.65, '#2a1510');
    // 枯树
    ctx.strokeStyle = '#1a0a0a'; ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(w*0.15, h*0.6); ctx.lineTo(w*0.12, h*0.45); ctx.lineTo(w*0.18, h*0.4); ctx.stroke();
    ctx.beginPath(); ctx.moveTo(w*0.85, h*0.58); ctx.lineTo(w*0.88, h*0.44); ctx.lineTo(w*0.82, h*0.38); ctx.stroke();
    // 火星
    for (let i = 0; i < 6; i++) {
      const sx = (i * 113 + 60) % w;
      const sy = h*0.3 + Math.sin(time*0.005 + i) * h*0.08;
      const alpha = 0.2 + Math.sin(time*0.004 + i) * 0.15;
      ctx.fillStyle = `rgba(255,100,30,${alpha})`;
      ctx.beginPath(); ctx.arc(sx, sy, 2, 0, Math.PI*2); ctx.fill();
    }
  }

  // ─── BOSS 竞技场 ─────────────────────────

  _drawBossArena(ctx, w, h, time) {
    // 暗红天空 + 暗影裂隙
    const skyGrad = ctx.createLinearGradient(0, 0, 0, h);
    skyGrad.addColorStop(0, '#100808');
    skyGrad.addColorStop(0.4, '#200a0a');
    skyGrad.addColorStop(0.7, '#301010');
    skyGrad.addColorStop(1, '#1a0a08');
    ctx.fillStyle = skyGrad;
    ctx.fillRect(0, 0, w, h);
    // 裂隙
    const riftPulse = 0.5 + Math.sin(time*0.003) * 0.3;
    ctx.strokeStyle = `rgba(200,30,60,${riftPulse})`;
    ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(w*0.45, 0); ctx.lineTo(w*0.48, h*0.3); ctx.lineTo(w*0.52, h*0.5); ctx.lineTo(w*0.5, h*0.7); ctx.stroke();
    ctx.strokeStyle = `rgba(255,60,30,${riftPulse*0.5})`;
    ctx.lineWidth = 1;
    ctx.beginPath(); ctx.moveTo(w*0.43, 0); ctx.lineTo(w*0.49, h*0.3); ctx.lineTo(w*0.53, h*0.5); ctx.lineTo(w*0.48, h*0.7); ctx.stroke();
    // 裂隙光芒
    const riftGlow = ctx.createRadialGradient(w*0.5, h*0.35, 0, w*0.5, h*0.35, w*0.3);
    riftGlow.addColorStop(0, `rgba(200,40,60,${riftPulse*0.4})`);
    riftGlow.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = riftGlow;
    ctx.fillRect(w*0.2, 0, w*0.6, h);
    // 地面
    this._fillGround(ctx, h*0.7, '#0a0808');
    // 岩浆裂纹
    ctx.strokeStyle = `rgba(255,80,20,${0.2 + Math.sin(time*0.004)*0.1})`;
    ctx.lineWidth = 1;
    for (let i = 0; i < 5; i++) {
      ctx.beginPath();
      const sx = w*0.1 + i*w*0.16;
      ctx.moveTo(sx, h*0.7);
      ctx.quadraticCurveTo(sx+10, h*0.8, sx-5, h);
      ctx.stroke();
    }
  }

  // ═══════════════════════════════════════════════
  // 绘制基元
  // ═══════════════════════════════════════════════

  _drawHouse(ctx, x, y, wallColor, roofColor) {
    // 墙体
    ctx.fillStyle = wallColor;
    ctx.fillRect(x, y, 30, 24);
    // 屋顶
    ctx.fillStyle = roofColor;
    ctx.beginPath(); ctx.moveTo(x-4, y); ctx.lineTo(x+15, y-16); ctx.lineTo(x+34, y); ctx.fill();
    // 窗户
    ctx.fillStyle = '#ffe8a0';
    ctx.fillRect(x+8, y+6, 6, 6);
  }

  _drawTree(ctx, x, y, scale) {
    ctx.fillStyle = '#3a2a1a';
    ctx.fillRect(x+8*scale, y, 4*scale, 20*scale);
    ctx.fillStyle = '#3a6a2a';
    ctx.beginPath(); ctx.arc(x+10*scale, y-4*scale, 12*scale, 0, Math.PI*2); ctx.fill();
    ctx.fillStyle = '#4a8a3a';
    ctx.beginPath(); ctx.arc(x+6*scale, y-8*scale, 9*scale, 0, Math.PI*2); ctx.fill();
    ctx.beginPath(); ctx.arc(x+14*scale, y-6*scale, 8*scale, 0, Math.PI*2); ctx.fill();
  }

  _drawSmoke(ctx, x, y, time) {
    for (let i = 0; i < 3; i++) {
      const offset = ((time*0.02 + i*500) % 2000) / 2000;
      const sy = y - offset * 30;
      const alpha = (1 - offset) * 0.3;
      const size = 3 + offset * 5;
      ctx.fillStyle = `rgba(200,200,200,${alpha})`;
      ctx.beginPath(); ctx.arc(x + Math.sin(offset*3)*5, sy, size, 0, Math.PI*2); ctx.fill();
    }
  }

  _drawCrenellations(ctx, x, y, w, h, count) {
    const segW = w / count;
    ctx.fillStyle = ctx.fillStyle; // keep current fill
    for (let i = 0; i < count; i++) {
      if (i % 2 === 0) {
        ctx.fillRect(x + i*segW, y - h, segW, h);
      }
    }
  }
}

DRL.register('SceneBg', new SceneBackgrounds());
