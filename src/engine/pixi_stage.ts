// pixi_stage.ts — PixiJS v8 战斗舞台 GPU 粒子与特效加速层（Step 4：PixiJS 战斗舞台）
//
// 设计原则：
// 1. 专攻战斗舞台特效（粒子爆发、剑气斩击光束、暴击星芒、能量冲击波），与 VfxSystem 无缝协同。
// 2. 渐进增强（Progressive Enhancement）：
//    - 在具备 WebGL/WebGPU 的浏览器/Electron 环境中，可初始化透明背景的 PixiJS Application，
//      挂载到 `#vfx-layer` 之上，以 60fps Ticker 驱动 GPU 粒子池；
//    - 在无 WebGL 的 Headless/Node 测试桩环境中，自动降级为纯数学粒子状态模拟，不抛任何异常，
//      且粒子物理轨迹、生命周期与爆发池计数依然可被 Vitest 精确断言测试！

import * as PIXI from 'pixi.js';

export interface StageParticle {
  id: number;
  x: number;
  y: number;
  vx: number;
  vy: number;
  size: number;
  color: number;
  alpha: number;
  life: number;
  maxLife: number;
  shape: 'circle' | 'slash' | 'spark';
  gfx?: any;
}

export interface BurstOptions {
  x?: number;
  y?: number;
  count?: number;
  colors?: Array<number | string>;
  speedMin?: number;
  speedMax?: number;
  sizeMin?: number;
  sizeMax?: number;
  durationMs?: number;
  shape?: 'circle' | 'slash' | 'spark';
}

export function parseHexColor(c: number | string): number {
  if (typeof c === 'number') return c;
  if (typeof c === 'string') {
    const clean = c.trim().replace(/^#/, '');
    if (/^[0-9a-fA-F]{6}$/.test(clean)) {
      return parseInt(clean, 16);
    }
    if (/^[0-9a-fA-F]{3}$/.test(clean)) {
      const r = clean[0] + clean[0];
      const g = clean[1] + clean[1];
      const b = clean[2] + clean[2];
      return parseInt(r + g + b, 16);
    }
  }
  return 0xf0c060;
}

export class PixiBattleStage {
  public app: PIXI.Application | null = null;
  public particles: StageParticle[] = [];
  public maxParticles = 120;
  public initialized = false;
  public webglReady = false;
  private _nextId = 1;

  /**
   * 尝试初始化 PixiJS v8 Application 并挂载到目标容器（如 #vfx-layer）
   * 若处于 Node/无 WebGL 环境，则安全进入轻量模拟模式（initialized = true, webglReady = false）
   */
  async init(container?: HTMLElement | null, width = 800, height = 450): Promise<boolean> {
    if (this.initialized) return this.webglReady;
    this.initialized = true;

    if (typeof window === 'undefined' || typeof document === 'undefined' || !container) {
      this.webglReady = false;
      return false;
    }

    try {
      const app = new PIXI.Application();
      await app.init({
        width,
        height,
        backgroundAlpha: 0,
        antialias: true,
        autoDensity: true
      });
      if (app.canvas && container.appendChild) {
        app.canvas.style.cssText = 'position:absolute;top:0;left:0;width:100%;height:100%;pointer-events:none;z-index:105;';
        container.appendChild(app.canvas);
      }
      app.ticker.add((ticker) => {
        this.step((ticker.deltaMS || 16.67) / 1000);
      });
      this.app = app;
      this.webglReady = true;
      return true;
    } catch (e) {
      // 无 WebGL/Canvas 上下文时平滑回退，不影响 DOM VFX
      this.app = null;
      this.webglReady = false;
      return false;
    }
  }

  /**
   * 发射粒子爆发（支持 slash 剑气、spark 暴击火花、circle 魔法/治疗粒子）
   */
  emitBurst(opts: BurstOptions = {}): StageParticle[] {
    const cx = opts.x ?? 400;
    const cy = opts.y ?? 225;
    const count = Math.min(opts.count ?? 16, 60);
    const palette = (opts.colors && opts.colors.length > 0 ? opts.colors : [0xf0c060, 0xffec8b, 0xff6040]).map(parseHexColor);
    const speedMin = opts.speedMin ?? 60;
    const speedMax = opts.speedMax ?? 220;
    const sizeMin = opts.sizeMin ?? 3;
    const sizeMax = opts.sizeMax ?? 8;
    const maxLife = (opts.durationMs ?? 550) / 1000;
    const shape = opts.shape ?? 'spark';

    // 超出容量时淘汰最早的粒子
    if (this.particles.length + count > this.maxParticles) {
      const overflow = this.particles.length + count - this.maxParticles;
      this._removeOldest(overflow);
    }

    const spawned: StageParticle[] = [];
    for (let i = 0; i < count; i++) {
      const angle = (Math.PI * 2 * i) / count + (Math.random() - 0.5) * 0.5;
      const speed = speedMin + Math.random() * (speedMax - speedMin);
      const size = sizeMin + Math.random() * (sizeMax - sizeMin);
      const color = palette[i % palette.length];

      const p: StageParticle = {
        id: this._nextId++,
        x: cx,
        y: cy,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - speed * 0.15,
        size,
        color,
        alpha: 1,
        life: 0,
        maxLife: maxLife * (0.8 + Math.random() * 0.4),
        shape
      };

      if (this.webglReady && this.app && this.app.stage) {
        try {
          const gfx = new PIXI.Graphics();
          if (shape === 'slash') {
            gfx.poly([-size * 2, 0, 0, -size * 0.6, size * 2, 0, 0, size * 0.6]).fill(color);
          } else {
            gfx.circle(0, 0, size).fill(color);
          }
          gfx.x = p.x;
          gfx.y = p.y;
          this.app.stage.addChild(gfx);
          p.gfx = gfx;
        } catch (e) {}
      }

      this.particles.push(p);
      spawned.push(p);
    }

    return spawned;
  }

  /**
   * 推进一帧粒子物理状态（dt 单位：秒）
   */
  step(dt: number): void {
    if (dt <= 0) return;
    const gravity = 140; // 轻微重力下坠感
    const alive: StageParticle[] = [];

    for (let i = 0; i < this.particles.length; i++) {
      const p = this.particles[i];
      p.life += dt;
      if (p.life >= p.maxLife) {
        this._destroyParticleGfx(p);
        continue;
      }
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.vy += gravity * dt;
      p.alpha = Math.max(0, 1 - p.life / p.maxLife);

      if (p.gfx) {
        p.gfx.x = p.x;
        p.gfx.y = p.y;
        p.gfx.alpha = p.alpha;
      }
      alive.push(p);
    }
    this.particles = alive;
  }

  clear(): void {
    for (const p of this.particles) {
      this._destroyParticleGfx(p);
    }
    this.particles = [];
  }

  private _removeOldest(count: number): void {
    const removed = this.particles.splice(0, count);
    for (const p of removed) {
      this._destroyParticleGfx(p);
    }
  }

  private _destroyParticleGfx(p: StageParticle): void {
    if (p.gfx) {
      try {
        if (p.gfx.parent) p.gfx.parent.removeChild(p.gfx);
        if (typeof p.gfx.destroy === 'function') p.gfx.destroy();
      } catch (e) {}
      p.gfx = undefined;
    }
  }
}

export const PixiStage = new PixiBattleStage();

const g: any = typeof window !== 'undefined' ? window : globalThis;
if (g && g.DRL && typeof g.DRL.register === 'function') {
  g.DRL.register('PixiStage', PixiStage, PixiBattleStage);
} else if (g) {
  g.PixiStage = PixiStage;
}
