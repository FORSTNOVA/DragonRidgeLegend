// vfx_system.js — 龙脊传说 VFX 核心系统
// DOM-based 粒子发射器 + 屏幕特效 + 战斗运镜 + 场景转场
// 设计原则：零 Canvas 依赖，纯 CSS 动画 + DOM 操作，兼容 Electron 28

class VfxSystem {
  constructor() {
    this.container = null;
    this.particlePool = [];
    this.maxParticles = 40;
    this.activeEffects = new Set();
    this._boundCleanup = this._cleanupFinishedParticles.bind(this);
  }

  // ═══════════════════════════════════════════════
  // 初始化
  // ═══════════════════════════════════════════════

  init() {
    // 创建 VFX 覆盖层容器（在 game 容器内，覆盖所有内容）
    this.container = document.getElementById('vfx-layer');
    if (!this.container) {
      this.container = document.createElement('div');
      this.container.id = 'vfx-layer';
      this.container.style.cssText = 'position:absolute;top:0;left:0;width:100%;height:100%;pointer-events:none;z-index:100;overflow:hidden;';
      const game = document.getElementById('game');
      if (game) game.appendChild(this.container);
    }
  }

  ensureContainer() {
    if (!this.container || !document.body.contains(this.container)) {
      this.init();
    }
  }

  // ═══════════════════════════════════════════════
  // 技能演出动画（视频）— 阶段 3.2
  // ═══════════════════════════════════════════════
  //
  // 用途：终结技等大招有专属的 H3 生成的视频演出动画，播放为覆盖层。
  //
  // 设计要点：
  // 1. **配置驱动**：哪些技能有视频由 SkillCinematicConfig.json 声明，
  //    未配置或文件缺失时静默跳过——不引入运行时依赖。
  // 2. **非阻塞**：视频与战斗逻辑并行播放，不 wait 播完。
  //    理由：阻塞会让玩家在等待演出时无法操作，且打断回合节奏；
  //    行业做法（星铁等）是演出与结算并行、演出结束后做一次余韵。
  // 3. **一次性**：同一技能在一次战斗中只播一次，避免重复触发刷屏。
  // 4. **体积控制**：仅终结技级技能配视频，其余技能沿用轻量粒子系统。

  /** 读取技能演出配置（带缓存） */
  _getCinematicConfig() {
    if (this._cinematicCfg !== undefined) return this._cinematicCfg;
    this._cinematicCfg = null;
    if (window.Config && window.Config.getTable) {
      const t = window.Config.getTable('SkillCinematicConfig');
      if (t && Object.keys(t).length) this._cinematicCfg = t;
    }
    return this._cinematicCfg;
  }

  /** 技能演出动画的资源根路径（与 sprite_system 同一模式：运行时异步解析绝对前缀）
   *  返回值恒为 Promise（路径就绪后 resolve 为字符串）——避免"首次 Promise / 之后字符串"
   * 的返回类型不一致（该不一致曾导致第二个及之后的视频大招无法播放）。 */
  _getCinematicAssetRoot() {
    if (this._cinematicRootReady) return Promise.resolve(this._cinematicRoot);
    if (!this._cinematicRootPromise) {
      const self = this;
      this._cinematicRootPromise = new Promise(function(resolve) {
        if (window.gameAPI && window.gameAPI.getRootDir) {
          window.gameAPI.getRootDir().then(function(root) {
            self._cinematicRoot = 'file:///' + String(root).replace(/\\/g, '/') +
              '/DragonRidgeLegend_Data/StreamingAssets/assets/skillvfx/';
            self._cinematicRootReady = true;
            resolve(self._cinematicRoot);
          }).catch(function() {
            self._cinematicRoot = '../DragonRidgeLegend_Data/StreamingAssets/assets/skillvfx/';
            self._cinematicRootReady = true;
            resolve(self._cinematicRoot);
          });
        } else {
          self._cinematicRoot = '../DragonRidgeLegend_Data/StreamingAssets/assets/skillvfx/';
          self._cinematicRootReady = true;
          resolve(self._cinematicRoot);
        }
      });
    }
    return this._cinematicRootPromise;
  }

  /**
   * 播放技能演出动画（若该技能配置了视频）
   * @param {string} skillKey - 技能 key
   * @returns {boolean} 是否实际发起了播放
   */
  playSkillCinematic(skillKey) {
    if (!skillKey) return false;
    const cfg = this._getCinematicConfig();
    if (!cfg) return false;
    const entry = cfg[skillKey];
    if (!entry || !entry.file) return false;

    // 一次战斗内同技能只播一次
    if (!this._cinematicPlayed) this._cinematicPlayed = {};
    if (this._cinematicPlayed[skillKey]) return false;
    this._cinematicPlayed[skillKey] = true;

    this.ensureContainer();
    if (!this.container) return false;

    const self = this;
    const video = document.createElement('video');
    video.className = 'skill-cinematic';
    video.autoplay = true;
    video.muted = !!entry.muted;
    video.loop = false;
    video.playsInline = true;
    video.preload = 'auto';
    // 先用相对路径立即加载（开发环境 index.html 在 src/，故用 ../ 开头）；
    // 绝对路径解析完成后再升级一次，避免开发/打包环境路径不一致导致 404。
    video.src = '../DragonRidgeLegend_Data/StreamingAssets/assets/skillvfx/' + entry.file;
    video.style.cssText = 'position:absolute;top:0;left:0;width:100%;height:100%;object-fit:cover;pointer-events:none;z-index:120;opacity:0;transition:opacity 0.18s ease-out;';
    this.container.appendChild(video);

    // 叠加屏幕特效（配置可选）——立即触发，不等视频加载
    if (entry.flash) this.screenFlash(entry.flash, entry.flashDuration || 400);
    if (entry.shake) this.screenShake(entry.shake);
    if (entry.freeze) this.hitFreeze(entry.freeze);

    // 播完移除
    const cleanup = () => {
      if (video.parentNode) video.parentNode.removeChild(video);
      try { video.pause(); video.removeAttribute('src'); video.load(); } catch (e) {}
    };
    video.addEventListener('ended', cleanup);
    video.addEventListener('error', cleanup);
    // 兜底：12 秒后强制移除，防止解码失败留下残影
    setTimeout(cleanup, 12000);

    // 绝对路径就绪后升级 src（打包环境必需；开发环境相对路径已可用）
    // 修复（2026-10-21）：_getCinematicAssetRoot() 首次返回 Promise、之后返回字符串
    // （`if (_cinematicRootReady) return this._cinematicRoot`）——返回类型不一致，
    // 直接 .then() 会抛 "then is not a function"，导致**第二个及之后的视频大招
    // 完全无法播放**（只有第一个碰巧能播）。此处用 Promise.resolve 统一处理两种返回。
    Promise.resolve(this._getCinematicAssetRoot()).then(function(root) {
      if (!video.parentNode) return;   // 已被清理
      var abs = root + entry.file;
      if (abs && abs !== video.src) {
        video.src = abs;
        var p = video.play();
        if (p && p.catch) p.catch(function() {});
      }
    });

    var play0 = video.play();
    if (play0 && play0.catch) play0.catch(function() { /* 自动播放策略阻止时忽略 */ });
    requestAnimationFrame(function() { video.style.opacity = '1'; });

    return true;
  }

  /** 战斗结束时清空演出播放记录（供下一场战斗重播） */
  resetCinematics() {
    this._cinematicPlayed = {};
  }

  // ═══════════════════════════════════════════════
  // 粒子系统
  // ═══════════════════════════════════════════════

  /**
   * 在目标元素上发射粒子
   * @param {HTMLElement} targetEl - 粒子发射源 DOM 元素
   * @param {string} preset - 预设名称: 'slash' | 'spark' | 'fire' | 'heal' | 'dark' | 'lightning' | 'impact'
   * @param {object} opts - 覆盖预设参数
   */
  emit(targetEl, preset, opts = {}) {
    this.ensureContainer();
    if (!targetEl) return;
    if (this.particlePool.length >= this.maxParticles) {
      this._trimPool(5);
    }

    // 修复：此前只透传 opts.count/offsetX/offsetY——调用方传入的 colors/spreadAngle/
    // distMin/distMax/durMin/durMax 等覆盖被整体丢弃，自定义粒子效果全部失效。
    var defs = this._presets[preset] || this._presets.slash;
    if (opts.colors || opts.sizeMin || opts.sizeMax || opts.distMin || opts.distMax ||
        opts.durMin || opts.durMax || opts.spreadAngle !== undefined || opts.opacityStart ||
        opts.opacityEnd || opts.scaleEnd) {
      defs = Object.assign({}, defs, opts);
    }
    const count = opts.count || defs.count || 8;
    const rect = targetEl.getBoundingClientRect();
    const containerRect = this.container.getBoundingClientRect();

    const cx = (rect.left + rect.width / 2) - containerRect.left + (opts.offsetX || 0);
    const cy = (rect.top + rect.height / 2) - containerRect.top + (opts.offsetY || 0);

    // Step 4：若 PixiStage 已挂载，同步驱动 GPU 战斗舞台粒子爆发
    var pixiStage = (window.DRL && window.DRL.PixiStage) || window.PixiStage;
    if (pixiStage && typeof pixiStage.emitBurst === 'function') {
      pixiStage.emitBurst({
        x: cx,
        y: cy,
        count: count,
        colors: defs.colors,
        sizeMin: defs.sizeMin,
        sizeMax: defs.sizeMax,
        durationMs: defs.durMax || 500,
        shape: preset === 'slash' ? 'slash' : 'spark'
      });
    }

    for (let i = 0; i < count; i++) {
      this._spawnParticle(cx, cy, defs, i, count);
    }
  }

  _spawnParticle(x, y, defs, index, total) {
    const particle = document.createElement('div');
    particle.className = 'vfx-particle';

    const colors = defs.colors || ['#f0c060'];
    const color = colors[index % colors.length];
    const size = defs.sizeMin + Math.random() * (defs.sizeMax - defs.sizeMin);
    const angle = (Math.PI * 2 * index / total) + (Math.random() - 0.5) * defs.spreadAngle;
    const dist = defs.distMin + Math.random() * (defs.distMax - defs.distMin);
    const dur = defs.durMin + Math.random() * (defs.durMax - defs.durMin);

    const dx = Math.cos(angle) * dist;
    const dy = Math.sin(angle) * dist - dist * 0.3; // 轻微上升偏向

    const shape = defs.shapes ? defs.shapes[Math.floor(Math.random() * defs.shapes.length)] : 'circle';

    particle.style.cssText = `
      position: absolute;
      left: ${x}px; top: ${y}px;
      width: ${size}px; height: ${size}px;
      background: ${shape === 'circle' ? color : 'transparent'};
      border-radius: ${shape === 'circle' ? '50%' : shape === 'square' ? '2px' : '0'};
      ${shape === 'slash' ? `border-top: ${size/2}px solid transparent; border-bottom: ${size/2}px solid transparent; border-right: ${size}px solid ${color}; width:0; height:0; background:transparent;` : ''}
      box-shadow: 0 0 ${size * 2}px ${color}, 0 0 ${size * 4}px ${color};
      opacity: ${defs.opacityStart || 1};
      animation: vfx-particle-fly ${dur}ms ease-out forwards;
      --vfx-dx: ${dx}px;
      --vfx-dy: ${dy}px;
      --vfx-rot: ${(Math.random() - 0.5) * 360}deg;
      --vfx-end-opacity: ${defs.opacityEnd || 0};
      --vfx-end-scale: ${defs.scaleEnd || 0.2};
    `;

    this.container.appendChild(particle);
    this.particlePool.push(particle);

    const timeout = setTimeout(() => {
      this._removeParticle(particle);
    }, dur + 100);
    particle._vfxTimeout = timeout;
  }

  _removeParticle(el) {
    if (el._vfxTimeout) clearTimeout(el._vfxTimeout);
    if (el.parentNode) el.remove();
    const idx = this.particlePool.indexOf(el);
    if (idx >= 0) this.particlePool.splice(idx, 1);
  }

  _trimPool(count) {
    for (let i = 0; i < count && this.particlePool.length > 0; i++) {
      this._removeParticle(this.particlePool[0]);
    }
  }

  _cleanupFinishedParticles() {
    this.particlePool = this.particlePool.filter(p => p.parentNode);
  }

  // ═══════════════════════════════════════════════
  // 屏幕特效
  // ═══════════════════════════════════════════════

  /**
   * 屏幕闪光（受击 / 暴击 / 治疗）
   */
  screenFlash(color = '#ffffff', duration = 150) {
    this.ensureContainer();
    const flash = document.createElement('div');
    flash.className = 'vfx-screen-flash';
    flash.style.cssText = `
      position: absolute; top: 0; left: 0; width: 100%; height: 100%;
      background: ${color}; pointer-events: none; z-index: 200;
      animation: vfx-flash ${duration}ms ease-out forwards;
    `;
    this.container.appendChild(flash);
    setTimeout(() => flash.remove(), duration + 50);
  }

  /**
   * 屏幕震动（强度 1-5）
   */
  screenShake(intensity = 1) {
    const el = document.getElementById('game');
    if (!el) return;
    const strengths = {
      1: { x: 3, y: 2, dur: 200 },
      2: { x: 6, y: 3, dur: 300 },
      3: { x: 10, y: 5, dur: 400 },
      4: { x: 15, y: 8, dur: 500 },
      5: { x: 22, y: 12, dur: 600 },
      6: { x: 30, y: 16, dur: 700 }
    };
    const s = strengths[intensity] || strengths[Math.max(1, Math.min(5, intensity))] || strengths[1];
    el.style.setProperty('--vfx-shake-x', s.x + 'px');
    el.style.setProperty('--vfx-shake-y', s.y + 'px');
    el.style.setProperty('--vfx-shake-dur', s.dur + 'ms');
    el.classList.remove('vfx-shake');
    void el.offsetWidth;
    el.classList.add('vfx-shake');
    setTimeout(() => el.classList.remove('vfx-shake'), s.dur + 50);
    // 高强度震动 → 低频隆隆声
    if (intensity >= 3 && window.AudioSys) {
      window.AudioSys.playSfx('sfx_special_earth');
    }
  }

  /**
   * 画面边缘压暗（低 HP 时触发）
   */
  setVignette(enabled) {
    const el = document.getElementById('game');
    if (!el) return;
    if (enabled) {
      el.classList.add('vfx-vignette');
    } else {
      el.classList.remove('vfx-vignette');
    }
  }

  /**
   * 缓动冻结（暴击慢镜头效果）
   */
  hitFreeze(duration = 150) {
    const el = document.getElementById('game');
    if (!el) return;
    el.classList.add('vfx-freeze');
    setTimeout(() => el.classList.remove('vfx-freeze'), duration);
  }

  /**
   * 全屏过渡（淡入淡出）
   */
  async sceneTransition(type = 'fade', duration = 400) {
    this.ensureContainer();
    const overlay = document.createElement('div');
    overlay.className = 'vfx-scene-overlay';

    if (type === 'fade') {
      overlay.style.cssText = `
        position: absolute; top: 0; left: 0; width: 100%; height: 100%;
        background: #000; pointer-events: none; z-index: 300;
        animation: vfx-fade-in ${duration/2}ms ease-out forwards;
      `;
    } else if (type === 'circle') {
      overlay.style.cssText = `
        position: absolute; top: 50%; left: 50%; transform: translate(-50%,-50%);
        width: 0; height: 0; border-radius: 50%;
        background: #0a0a16; pointer-events: none; z-index: 300;
        animation: vfx-circle-in ${duration}ms ease-out forwards;
      `;
    }

    this.container.appendChild(overlay);
    return new Promise(resolve => {
      setTimeout(() => {
        overlay.remove();
        resolve();
      }, duration + 50);
    });
  }

  // ═══════════════════════════════════════════════
  // 战斗 VFX 预设
  // ═══════════════════════════════════════════════

  /** 普通攻击命中 */
  hitSlash(enemyEl) {
    this.emit(enemyEl, 'slash', { count: 6 });
    if (Math.random() < 0.3) {
      this.emit(enemyEl, 'spark', { count: 3 });
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_slash');
  }

  /** 暴击命中 */
  hitCrit(enemyEl) {
    this.emit(enemyEl, 'slash', { count: 10 });
    this.emit(enemyEl, 'spark', { count: 8 });
    this.screenFlash('rgba(255,240,200,0.15)', 180);
    this.hitFreeze(150);
    this.screenShake(3);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_crit');
  }

  /** 技能命中 */
  hitSkill(enemyEl, skillType) {
    if (window.AudioSys) window.AudioSys.playSfx('sfx_skill');
    // 阶段 3.2：若该技能配置了视频演出动画，叠加播放（不阻塞回合流程）
    this.playSkillCinematic(skillType);
    switch (skillType) {
      // ══════════════════════════════════════════════
      // 本项目实际技能（key 带 skill_ 前缀，来自 skill_system.js 的 defs）
      // 修复（2026-10-21）：原 switch 的 case 全是无前缀短名
      // （power_strike / whirlwind / …），而实际传入的是带前缀的
      // skill_power_strike / skill_whirlwind / … → **全部不匹配**，
      // 所有技能都落到 default（8 个火花 + 轻微震屏）。
      // 旋风斩的旋风光刃、战斗怒吼的战吼光环、绝地反击的火焰爆发
      // 早已写好，却永远不会被触发。现按真实 key 重新映射。
      // ══════════════════════════════════════════════
      case 'skill_power_strike':   // 强力一击
        this.emit(enemyEl, 'impact', { count: 12 });
        this.screenShake(2);
        break;
      case 'skill_power_strike_ii':   // 强力一击·强化（Lv7 替换基础技能）
        this.emit(enemyEl, 'impact', { count: 18 });
        this.emit(enemyEl, 'spark', { count: 8 });
        this.screenShake(3);
        this.hitFreeze(120);
        break;
      case 'skill_whirlwind':      // 旋风斩
        this.emit(enemyEl, 'slash', { count: 14, spreadAngle: Math.PI * 1.5 });
        this.emit(enemyEl, 'spark', { count: 6 });
        break;
      case 'skill_whirlwind_ii':      // 旋风斩·强化（Lv9）
        this.emit(enemyEl, 'slash', { count: 22, spreadAngle: Math.PI * 2 });
        this.emit(enemyEl, 'spark', { count: 10 });
        this.screenShake(3);
        break;
      case 'skill_battle_cry':     // 战斗怒吼
        this.screenFlash('rgba(255,160,60,0.1)', 200);
        this.emit(enemyEl, 'impact', { count: 5, offsetX: 0, offsetY: -30 });
        break;
      case 'skill_battle_cry_ii':     // 战斗怒吼·强化（Lv11）
        this.screenFlash('rgba(255,160,60,0.2)', 300);
        this.emit(enemyEl, 'impact', { count: 10, offsetX: 0, offsetY: -30 });
        this.emit(enemyEl, 'spark', { count: 8, spreadAngle: Math.PI * 2 });
        break;
      case 'skill_last_stand':     // 绝地反击
        this.screenFlash('rgba(255,60,30,0.25)', 250);
        this.emit(enemyEl, 'fire', { count: 16 });
        this.emit(enemyEl, 'spark', { count: 10 });
        this.screenShake(5);
        this.hitFreeze(200);
        break;
      case 'skill_last_stand_ii':     // 绝地反击·强化（Lv13）
        this.screenFlash('rgba(255,60,30,0.35)', 320);
        this.emit(enemyEl, 'fire', { count: 24 });
        this.emit(enemyEl, 'spark', { count: 14 });
        this.screenShake(6);
        this.hitFreeze(280);
        break;
      case 'skill_armor_break':    // 破甲
        this.emit(enemyEl, 'impact', { count: 14, spreadAngle: Math.PI * 2 });
        this.emit(enemyEl, 'spark', { count: 8 });
        this.screenFlash('rgba(200,200,220,0.14)', 200);
        this.screenShake(3);
        break;
      case 'skill_vital_strike':   // 致命一击
        this.bloodBurst(enemyEl);
        this.screenFlash('rgba(180,20,20,0.28)', 240);
        this.screenShake(4);
        this.hitFreeze(180);
        break;
      case 'skill_pre_battle_rally':  // 战前集结
        this.emit(enemyEl, 'impact', { count: 10, offsetX: 0, offsetY: -30 });
        this.emit(enemyEl, 'spark', { count: 8, spreadAngle: Math.PI * 2 });
        this.screenFlash('rgba(240,192,96,0.16)', 260);
        break;
      case 'skill_dragon_awakening':  // 龙血觉醒
        this.emit(enemyEl, 'fire', { count: 18 });
        this.emit(enemyEl, 'lightning', { count: 10 });
        this.screenFlash('rgba(240,192,96,0.26)', 320);
        this.screenShake(5);
        this.hitFreeze(220);
        break;
      case 'skill_legend_strike':  // 传说一击（终结技）
        this.emit(enemyEl, 'fire', { count: 22 });
        this.emit(enemyEl, 'spark', { count: 16, spreadAngle: Math.PI * 2 });
        this.screenFlash('rgba(255,235,170,0.4)', 420);
        this.screenShake(6);
        this.hitFreeze(300);
        break;

      // ── 旧短名分支（保留兼容；这些 key 在本项目技能表中不存在，保留以防外部调用）──
      case 'power_strike':
        this.emit(enemyEl, 'impact', { count: 12 });
        this.screenShake(2);
        break;
      case 'whirlwind':
        this.emit(enemyEl, 'slash', { count: 14, spreadAngle: Math.PI * 1.5 });
        this.emit(enemyEl, 'spark', { count: 6 });
        break;
      case 'battle_cry':
        this.screenFlash('rgba(255,160,60,0.1)', 200);
        this.emit(enemyEl, 'impact', { count: 5, offsetX: 0, offsetY: -30 });
        break;
      case 'last_stand':
        this.screenFlash('rgba(255,60,30,0.25)', 250);
        this.emit(enemyEl, 'fire', { count: 16 });
        this.emit(enemyEl, 'spark', { count: 10 });
        this.screenShake(5);
        this.hitFreeze(200);
        break;
      case 'dragon_slash':   // 龙气斩
        this.emit(enemyEl, 'lightning', { count: 10 });
        this.screenShake(3);
        this.screenFlash('rgba(240,192,96,0.12)', 180);
        break;
      case 'dragon_breath':  // 龙息斩
        this.emit(enemyEl, 'fire', { count: 18 });
        this.screenFlash('rgba(255,160,30,0.2)', 220);
        this.screenShake(4);
        this.hitFreeze(120);
        break;
      case 'sword_array':    // 剑阵·守护
        this.emit(enemyEl, 'lightning', { count: 8 });
        this.emit(enemyEl, 'spark', { count: 6 });
        this.screenFlash('rgba(160,160,240,0.15)', 200);
        break;
      case 'dawn_light':     // 黎明剑光
        this.emit(enemyEl, 'spark', { count: 20, spreadAngle: Math.PI * 2 });
        this.screenFlash('rgba(255,255,200,0.3)', 300);
        this.screenShake(4);
        this.hitFreeze(180);
        break;
      // ── 新预设技能 ──
      case 'ice_lance':      // 冰霜长枪
      case 'frost':          // 冰霜
      case 'ice_shard':
        this.frostBurst(enemyEl);
        break;
      case 'holy_smite':     // 神圣审判
      case 'holy':           // 神圣
      case 'divine_light':
        this.holyLight(enemyEl);
        break;
      case 'blood_strike':   // 血刃斩
      case 'blood':          // 鲜血
      case 'execution':
        this.bloodBurst(enemyEl);
        break;
      default:
        this.emit(enemyEl, 'spark', { count: 8 });
        this.screenShake(2);
    }
  }

  /** 玩家受击 */
  hitPlayer() {
    this.screenFlash('rgba(255,40,40,0.12)', 120);
    this.screenShake(1);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_hit');
  }

  /** 暴击受击 */
  hitPlayerCrit() {
    this.screenFlash('rgba(255,20,20,0.25)', 200);
    this.screenShake(3);
    this.hitFreeze(100);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_crit');
  }

  /** 治疗 */
  healEffect(targetEl) {
    this.emit(targetEl, 'heal', { count: 10 });
    this.screenFlash('rgba(80,255,120,0.08)', 180);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_heal');
  }

  /** 防御/格挡 */
  blockEffect(targetEl) {
    this.emit(targetEl, 'spark', { count: 6, colors: ['#80c8ff', '#ffffff'] });
    this.screenShake(1);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_block');
  }

  /** 敌人死亡 */
  enemyDefeat(enemyEl) {
    this.emit(enemyEl, 'fire', { count: 15, durMin: 400, durMax: 800 });
    this.emit(enemyEl, 'spark', { count: 8 });
    this.screenFlash('rgba(240,192,96,0.1)', 300);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_death');
  }

  /** BOSS 死亡（更华丽的特效） */
  bossDefeat(enemyEl) {
    this.emit(enemyEl, 'fire', { count: 25, durMin: 500, durMax: 1000 });
    this.emit(enemyEl, 'lightning', { count: 12, durMin: 500, durMax: 900 });
    this.emit(enemyEl, 'spark', { count: 18 });
    this.screenFlash('rgba(240,192,96,0.2)', 500);
    this.screenShake(5);
    this.hitFreeze(250);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_boss_death');
  }

  /** BOSS 出场特效 */
  bossAppear() {
    this.screenFlash('rgba(100,20,30,0.3)', 500);
    this.screenShake(3);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_crit');
    // 暗红色光晕扩散
    this.ensureContainer();
    const aura = document.createElement('div');
    aura.style.cssText = `
      position: absolute; top: 50%; left: 50%; width: 0; height: 0;
      border-radius: 50%; transform: translate(-50%,-50%);
      box-shadow: 0 0 120px 60px rgba(200,30,30,0.4), 0 0 240px 120px rgba(160,20,20,0.2);
      pointer-events: none; z-index: 99;
      animation: vfx-boss-aura 0.8s ease-out forwards;
    `;
    this.container.appendChild(aura);
    setTimeout(() => aura.remove(), 900);
  }

  // ═══════════════════════════════════════════════
  // 粒子预设库
  // ═══════════════════════════════════════════════

  get _presets() {
    return {
      slash: {
        colors: ['#f0c060', '#f8d888', '#e0a040'],
        shapes: ['slash'],
        count: 6, sizeMin: 4, sizeMax: 8,
        distMin: 30, distMax: 70, spreadAngle: 0.8,
        durMin: 400, durMax: 700,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0.3
      },
      spark: {
        colors: ['#ffffff', '#ffe8c0', '#ffffc0'],
        count: 6, sizeMin: 2, sizeMax: 5,
        distMin: 20, distMax: 60, spreadAngle: Math.PI * 2,
        durMin: 300, durMax: 600,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0
      },
      fire: {
        colors: ['#ff6030', '#ffa040', '#ffd060', '#ffff80'],
        count: 10, sizeMin: 3, sizeMax: 8,
        distMin: 25, distMax: 80, spreadAngle: 1.2,
        durMin: 500, durMax: 900,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0.5
      },
      heal: {
        colors: ['#60ff80', '#80ffaa', '#a0ffcc', '#ffffff'],
        count: 8, sizeMin: 3, sizeMax: 6,
        distMin: 20, distMax: 50, spreadAngle: Math.PI * 2,
        durMin: 600, durMax: 1000,
        opacityStart: 0.9, opacityEnd: 0, scaleEnd: 1.5
      },
      dark: {
        colors: ['#6040a0', '#402080', '#8060c0'],
        count: 8, sizeMin: 4, sizeMax: 10,
        distMin: 30, distMax: 70, spreadAngle: 1.0,
        durMin: 500, durMax: 800,
        opacityStart: 0.8, opacityEnd: 0, scaleEnd: 0.1
      },
      lightning: {
        colors: ['#f0c060', '#ffe8a0', '#ffffff'],
        count: 6, sizeMin: 2, sizeMax: 5,
        distMin: 15, distMax: 55, spreadAngle: 0.4,
        durMin: 200, durMax: 400,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0
      },
      impact: {
        colors: ['#ffffff', '#e0d0b0', '#c0a080'],
        count: 8, sizeMin: 5, sizeMax: 12,
        distMin: 10, distMax: 50, spreadAngle: Math.PI * 1.5,
        durMin: 350, durMax: 600,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0.1
      },
      frost: {
        colors: ['#80d0ff', '#b0e8ff', '#ffffff', '#c0f0ff'],
        count: 10, sizeMin: 2, sizeMax: 6,
        distMin: 25, distMax: 75, spreadAngle: Math.PI * 2,
        durMin: 500, durMax: 900,
        opacityStart: 1, opacityEnd: 0, scaleEnd: 0.2
      },
      holy: {
        colors: ['#fff8c0', '#ffe8a0', '#ffffff', '#fff0b0'],
        count: 14, sizeMin: 2, sizeMax: 5,
        distMin: 15, distMax: 60, spreadAngle: Math.PI * 2,
        durMin: 700, durMax: 1200,
        opacityStart: 0.9, opacityEnd: 0, scaleEnd: 2.2
      },
      blood: {
        colors: ['#c02020', '#e04040', '#ff6060', '#a02020'],
        count: 10, sizeMin: 3, sizeMax: 7,
        distMin: 15, distMax: 55, spreadAngle: Math.PI * 1.8,
        durMin: 500, durMax: 900,
        opacityStart: 0.9, opacityEnd: 0, scaleEnd: 0.4
      }
    };
  }

  // ═══════════════════════════════════════════════
  // 新VFX辅助方法
  // ═══════════════════════════════════════════════

  /** 冰霜爆发（冰冻类技能） */
  frostBurst(targetEl) {
    this.emit(targetEl, 'frost', { count: 16 });
    this.screenFlash('rgba(140,210,255,0.15)', 250);
    this.screenShake(2);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_skill');
  }

  /** 神圣之光（治疗/祝福类技能） */
  holyLight(targetEl) {
    this.emit(targetEl, 'holy', { count: 20 });
    this.screenFlash('rgba(255,248,200,0.18)', 350);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_heal');
  }

  /** 鲜血飞溅（流血/处决类技能） */
  bloodBurst(targetEl) {
    this.emit(targetEl, 'blood', { count: 14 });
    this.screenFlash('rgba(180,30,30,0.12)', 200);
    if (window.AudioSys) window.AudioSys.playSfx('sfx_slash');
  }
}

DRL.register('VfxSys', new VfxSystem());
