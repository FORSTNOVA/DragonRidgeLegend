// goddess_ui.js — 女神像界面（复活 & 祈福）Canvas增强版

const GoddessUI = {
  canvas: null,
  ctx: null,
  animFrame: null,
  time: 0,

  show() {
    const hero = window.Game.hero;
    const battles = hero.blessingStacks || 0;
    const cost = 10;
    const canAfford = hero.gold >= cost;

    // 女神像空灵氛围
    if (window.AudioSys) window.AudioSys.playAmbience('goddess_sanctum');

    const preactUI = (window.DRL && window.DRL.PreactUI) || window.PreactUI;
    if (preactUI && window.Renderer && typeof window.Renderer.mountComponent === 'function') {
      const vnode = preactUI.h(preactUI.GoddessPanel, {
        blessingStacks: battles,
        canAfford: canAfford,
        cost: cost,
        onBless: function() { window.UI.goddessBless(); },
        onBack: function() { TownUI.show(); }
      });
      if (window.Renderer.mountComponent('🗿 女神像 — 艾瑟琳的庇佑', vnode)) {
        setTimeout(() => this._initCanvas(), 100);
        return;
      }
    }

    const desc = battles > 0
      ? '女神艾瑟琳的恩赐笼罩着你。<br>当前祈福：<span style="color:#f0c060;font-size:18px;font-weight:bold;">剩余 ' + battles + ' 场战斗</span>（每场攻击力 +10%）'
      : '女神艾瑟琳静静伫立，她的目光温柔而深邃。传说她在远古时代守护着这片土地，用神圣之力庇佑每一位勇敢的冒险者。';

    window.Renderer.setPanel('🗿 女神像 — 艾瑟琳的庇佑', `
      <div style="text-align:center;padding:10px 0;position:relative;">
        <canvas id="goddess-canvas" width="200" height="120" style="width:100%;max-width:200px;height:120px;display:block;margin:0 auto 8px;border-radius:8px;"></canvas>
        <p style="color:#c0b090;font-size:13px;line-height:1.8;margin-bottom:12px;">
          ${desc}
        </p>
        <div style="background:#1a1a28;border:1px solid #3a3028;border-radius:6px;padding:12px;margin-bottom:12px;">
          <p style="color:#f0c060;font-size:14px;margin-bottom:6px;">✨ 祈福（战斗祝福）</p>
          <p style="color:#8a7a5a;font-size:12px;margin-bottom:8px;">
            消耗 <span class="gold">10 金币</span>，获得1场战斗的祝福<br>
            有祝福时：<span style="color:#f0a040;">整场战斗攻击力 +10%</span>（可叠加场次）
          </p>
          <button class="primary" onclick="window.UI.goddessBless()" ${canAfford ? '' : 'disabled'}>
            🙏 祈福（10g）${battles > 0 ? ' — 剩余' + battles + '场' : ''}
          </button>
          ${!canAfford ? '<p style="color:#f06060;font-size:12px;margin-top:6px;">💰 金币不足，无法祈福</p>' : ''}
        </div>
        <p style="color:#8a7a5a;font-size:11px;margin-bottom:4px;">💀 战败后，女神像会在此处将你复活</p>
        <p style="color:#f06060;font-size:11px;">⚠ 复活将失去所有金币与装备</p>
        <div style="margin-top:12px;">
          <button onclick="TownUI.show()">↩ 返回村庄</button>
        </div>
      </div>
    `);

    // Canvas女神像渲染
    setTimeout(() => this._initCanvas(), 100);
  },

  _initCanvas() {
    if (this.animFrame) cancelAnimationFrame(this.animFrame);
    this.canvas = document.getElementById('goddess-canvas');
    if (!this.canvas) return;
    this.ctx = this.canvas.getContext('2d');
    this.time = 0;
    this._animate();
  },

  _animate() {
    if (!this.canvas || !this.ctx) return;
    this.time += 0.016;
    const ctx = this.ctx;
    const w = this.canvas.width, h = this.canvas.height;
    ctx.clearRect(0, 0, w, h);

    // 背景光
    const aura = ctx.createRadialGradient(w/2, h*0.35, 5, w/2, h*0.35, 80);
    aura.addColorStop(0, 'rgba(240,210,140,0.3)');
    aura.addColorStop(0.5, 'rgba(240,200,120,0.08)');
    aura.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = aura;
    ctx.fillRect(0, 0, w, h);

    // 光柱
    const lightBeam = ctx.createLinearGradient(w/2, 0, w/2, h);
    lightBeam.addColorStop(0, 'rgba(255,240,200,0)');
    lightBeam.addColorStop(0.3, 'rgba(255,240,200,0.12)');
    lightBeam.addColorStop(0.5, 'rgba(255,240,200,0.05)');
    lightBeam.addColorStop(1, 'rgba(255,240,200,0)');
    ctx.fillStyle = lightBeam;
    ctx.fillRect(w*0.35, 0, w*0.3, h);

    // 女神像剪影
    this._drawStatue(ctx, w/2, h*0.38, Math.min(w,h)*0.15);

    // 光粒子飘浮
    for (let i = 0; i < 12; i++) {
      const px = w/2 + Math.sin(this.time*1.2 + i*0.7) * 35;
      const py = h*0.1 + ((this.time*30 + i*25) % (h*0.5));
      const alpha = 0.2 + Math.sin(this.time*2 + i) * 0.15;
      ctx.fillStyle = `rgba(255,240,200,${alpha})`;
      ctx.beginPath(); ctx.arc(px, py, 1.5 + i%2, 0, Math.PI*2); ctx.fill();
    }

    this.animFrame = requestAnimationFrame(() => this._animate());
  },

  _drawStatue(ctx, x, y, size) {
    // 底座
    ctx.fillStyle = '#1a1520';
    ctx.fillRect(x-size*0.4, y+size*0.6, size*0.8, size*0.15);
    ctx.fillStyle = '#0a0810';
    ctx.fillRect(x-size*0.5, y+size*0.75, size, size*0.1);

    // 身体（长袍）
    ctx.fillStyle = '#181528';
    ctx.beginPath(); ctx.moveTo(x-size*0.3, y+size*0.6); ctx.lineTo(x-size*0.15, y-size*0.3);
    ctx.lineTo(x+size*0.15, y-size*0.3); ctx.lineTo(x+size*0.3, y+size*0.6); ctx.fill();

    // 头
    ctx.fillStyle = '#1a1528';
    ctx.beginPath(); ctx.arc(x, y-size*0.45, size*0.15, 0, Math.PI*2); ctx.fill();

    // 光环
    const haloGlow = ctx.createRadialGradient(x, y-size*0.45, size*0.05, x, y-size*0.45, size*0.3);
    const haloAlpha = 0.4 + Math.sin(this.time*1.5) * 0.2;
    haloGlow.addColorStop(0, `rgba(255,240,200,${haloAlpha})`);
    haloGlow.addColorStop(0.5, `rgba(240,200,140,${haloAlpha*0.3})`);
    haloGlow.addColorStop(1, 'rgba(240,200,140,0)');
    ctx.fillStyle = haloGlow;
    ctx.beginPath(); ctx.arc(x, y-size*0.45, size*0.3, 0, Math.PI*2); ctx.fill();

    // 光环圈
    ctx.strokeStyle = `rgba(240,210,150,${haloAlpha*0.6})`;
    ctx.lineWidth = 1;
    ctx.beginPath(); ctx.arc(x, y-size*0.45, size*0.3, 0, Math.PI*2); ctx.stroke();
  },

  bless() {
    const hero = window.Game.hero;
    const cost = 10;

    if (hero.gold < cost) {
      window.Game.addLog('💰 金币不足，无法祈福！需要10金币。', '');
      this.show();
      return;
    }

    hero.gold -= cost;
    hero.blessingStacks = (hero.blessingStacks || 0) + 1;

    // VFX金光闪烁
    if (window.VfxSys) {
      const game = document.getElementById('game');
      if (game) window.VfxSys.screenFlash('rgba(255,240,180,0.2)', 400);
    }
    if (window.AudioSys) window.AudioSys.playSfx('sfx_heal');

    // 恢复城镇 BGM（如果是从死亡状态恢复）
    if (window.GameAudio && window.Game) {
      window.GameAudio.switchTownBGM(window.Game.currentTown);
    }

    window.Game.addLog('🙏 在女神像前祈福！消耗10金币，接下来 ' + hero.blessingStacks + ' 场战斗攻击力 +10%', 'heal');
    window.Renderer.setStory('你跪在女神像前，闭上眼睛。温暖的光芒从石像中涌出，流入你的体内。你感到一股神圣的力量在血液中沸腾——<br><br><span style="color:#f0c060;">"勇敢的孩子，愿我的祝福护佑你的剑锋。"</span><br><br>当前祝福：<span style="color:#f0a040;">接下来 ' + hero.blessingStacks + ' 场战斗攻击力 +10%</span>');

    window.Renderer.renderStats();
    this.show();
  },

  /** 离开女神像页面时停止Canvas动画，释放资源 */
  hide() {
    if (this.animFrame) {
      cancelAnimationFrame(this.animFrame);
      this.animFrame = null;
    }
    this.canvas = null;
    this.ctx = null;
  }
};