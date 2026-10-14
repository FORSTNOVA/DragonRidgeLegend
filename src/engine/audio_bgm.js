// audio_bgm.js — 程序化 BGM 生成器 + 心跳系统 + 自适应参数
// 2026-10-14 从 audio_system.js 原样拆分（纯搬运，方法体零改动，
// 类体语法→Object.assign 对象字面量由脚本机械转换，仅补方法间逗号）。
// 加载顺序：必须在 audio_system.js 之后（依赖 AudioSystem 类已定义）。
// 通过 window 单例取构造函数挂原型：浏览器 <script> 与 Node require（_fix_verify 桩）均可用
Object.assign(window.AudioSys.constructor.prototype, {

  // ── 程序化 BGM 生成器 ──

  _startBgmGenerative(style, loop = true) {
    if (!this.ctx || !this.musicGain) return;
    const nodes = [];
    const t = this.ctx.currentTime;

    // ── 增强版风格映射：旋律+和弦进行+琶音 ──
    const styleMap = {
      warm_village:       { phraseA: [262,330,392,523,440,349,294,330], phraseB: [294,349,440,392,330,294,262,247], noteLen:0.6, wave:'triangle', gainBase:0.04, bass:[131,165,196], subBass:65,  chords:[[262,330,392],[294,349,440],[262,330,392],[196,262,330],[175,220,294],[196,262,330],[262,330,392],[196,262,330]] },
      lively_town:        { phraseA: [330,392,440,523,440,392,349,330], phraseB: [392,440,523,587,523,440,392,349], noteLen:0.45, wave:'triangle', gainBase:0.05, bass:[165,196,220], subBass:82,  chords:[[330,392,440],[392,440,523],[330,392,440],[262,330,392],[220,262,330],[262,330,392],[330,392,440],[262,330,392]] },
      majestic_city:      { phraseA: [392,440,523,587,659,523,440,392], phraseB: [440,523,659,784,659,587,523,440], noteLen:0.65, wave:'triangle', gainBase:0.05, bass:[196,220,261], subBass:98,  chords:[[392,523,659],[440,587,659],[392,523,659],[330,440,523],[262,392,440],[330,440,523],[392,523,659],[330,440,523]] },
      grand_palace:       { phraseA: [440,523,587,659,784,659,523,440], phraseB: [523,587,659,784,880,784,659,587], noteLen:0.75, wave:'triangle', gainBase:0.05, bass:[220,261,293], subBass:110, chords:[[440,587,784],[523,659,784],[440,587,784],[392,523,659],[349,440,587],[392,523,659],[440,587,784],[392,523,659]] },
      mystery_forest:     { phraseA: [294,349,392,440,349,330,294,262], phraseB: [330,392,349,294,262,247,220,262], noteLen:0.55, wave:'sine',    gainBase:0.03, bass:[147,174,196], subBass:73,  chords:[[294,349,440],[330,392,440],[294,349,440],[262,330,392],[220,294,349],[262,330,392],[294,349,440],[262,330,392]] },
      dark_cave:          { phraseA: [196,220,262,220,247,196,175,196], phraseB: [175,196,220,196,175,165,147,175], noteLen:0.8,  wave:'sine',    gainBase:0.025,bass:[98,110,131],  subBass:49,  chords:[[196,247,294],[220,262,330],[196,247,294],[175,220,262],[165,196,247],[175,220,262],[196,247,294],[175,220,262]] },
      industrial_tension: { phraseA: [220,262,330,262,294,330,262,220], phraseB: [262,330,392,330,349,330,294,262], noteLen:0.45, wave:'square',  gainBase:0.025,bass:[110,131,165], subBass:55,  chords:[[220,330,392],[262,330,392],[220,330,392],[196,262,330],[175,220,294],[196,262,330],[220,330,392],[196,262,330]] },
      open_fields:        { phraseA: [330,392,440,523,440,392,349,330], phraseB: [392,440,523,587,523,440,392,349], noteLen:0.6,  wave:'triangle', gainBase:0.04, bass:[165,196,220], subBass:82,  chords:[[330,440,523],[392,440,523],[330,440,523],[294,392,440],[262,330,392],[294,392,440],[330,440,523],[294,392,440]] },
      ancient_ruins:      { phraseA: [262,294,349,294,262,247,220,262], phraseB: [220,262,294,262,247,220,196,220], noteLen:0.85, wave:'sine',    gainBase:0.025,bass:[131,147,174], subBass:65,  chords:[[262,349,440],[294,349,440],[262,349,440],[220,294,349],[196,262,330],[220,294,349],[262,349,440],[220,294,349]] },
      battle_driven:      { phraseA: [330,392,440,523,440,392,349,330], phraseB: [392,440,523,587,523,440,392,349], noteLen:0.32, wave:'sawtooth',gainBase:0.04, bass:[165,196,220,196], subBass:82, chords:[[330,392,440],[392,440,523],[330,392,440],[262,330,392],[262,330,392],[330,392,440],[392,440,523],[330,392,440]] },
      boss_intense:       { phraseA: [262,294,349,392,349,330,294,262], phraseB: [294,349,392,440,392,349,330,294], noteLen:0.28, wave:'sawtooth',gainBase:0.05, bass:[131,147,174,196], subBass:65, chords:[[262,349,392],[294,349,392],[262,349,392],[220,294,349],[196,262,330],[220,294,349],[262,349,392],[220,294,349]] },
      final_battle:       { phraseA: [392,440,523,587,659,587,523,440], phraseB: [440,523,659,784,880,784,659,587], noteLen:0.36, wave:'sawtooth',gainBase:0.06, bass:[196,220,261,293], subBass:98, chords:[[392,523,659],[440,587,659],[392,523,659],[330,440,523],[330,440,523],[392,523,659],[440,587,659],[392,523,659]] },
      piano_sad:          { phraseA: [262,294,330,349,330,294,262,247], phraseB: [247,262,294,330,294,262,247,220], noteLen:1.1,  wave:'triangle', gainBase:0.06, bass:[131,147,165], subBass:65,  chords:[[262,330,392],[294,349,440],[262,330,392],[220,294,349],[196,247,330],[220,294,349],[262,330,392],[220,294,349]] },
      tension_reveal:     { phraseA: [220,262,294,330,294,262,247,220], phraseB: [196,247,294,262,247,220,196,175], noteLen:0.95, wave:'sine',    gainBase:0.03, bass:[110,131,147], subBass:55,  chords:[[220,294,349],[262,330,392],[220,294,349],[196,262,330],[175,220,294],[196,262,330],[220,294,349],[175,220,294]] },
      epic_final:         { phraseA: [392,440,523,659,784,659,523,440], phraseB: [440,523,659,784,1047,880,784,659],noteLen:0.55, wave:'triangle', gainBase:0.05, bass:[196,220,261,329], subBass:98, chords:[[392,523,784],[440,587,784],[392,523,784],[330,440,523],[330,440,523],[392,523,784],[440,587,784],[392,523,784]] },
      heroic_mystery:     { phraseA: [262,330,349,440,349,330,294,262], phraseB: [294,349,440,523,494,440,349,330], noteLen:0.95, wave:'sine', gainBase:0.035, bass:[131,165,175,196], subBass:65,  chords:[[262,330,392],[294,349,440],[262,330,392],[175,220,294],[165,196,247],[175,220,294],[262,330,392],[196,247,330]], title:true },
    };

    const s = styleMap[style] || styleMap['warm_village'];
    let barIdx = 0;
    let phraseToggle = false; // false=A, true=B

    const playBar = () => {
      if (!this.ctx || !this.musicGain || this._currentBgmKey === null) return;

      // 每8个音符一个乐句（A/B交替）
      const barStart = (barIdx % 8) === 0;
      if (barStart) phraseToggle = !phraseToggle;
      const notes = phraseToggle ? (s.phraseB || s.phraseA) : s.phraseA;
      const note = notes[barIdx % 8];
      const dur = s.noteLen;
      const now = this.ctx.currentTime;

      // ── 主旋律（带人性化微调） ──
      const jitter = 1 + (Math.random() - 0.5) * 0.008; // ±0.8% 微小抖动
      const osc = this.ctx.createOscillator();
      const g = this.ctx.createGain();
      osc.type = s.wave;
      osc.frequency.value = note * jitter;
      g.gain.setValueAtTime(0, now);
      g.gain.linearRampToValueAtTime(s.gainBase, now + 0.02);
      g.gain.setValueAtTime(s.gainBase, now + dur * 0.65);
      g.gain.linearRampToValueAtTime(0.0001, now + dur);
      osc.connect(g);
      g.connect(this.musicGain);
      osc.start(now);
      osc.stop(now + dur + 0.03);
      nodes.push(g);

      // ── 泛音 ──
      const o2 = this.ctx.createOscillator();
      const g2 = this.ctx.createGain();
      o2.type = 'sine';
      o2.frequency.value = note * 2 * jitter;
      g2.gain.setValueAtTime(0, now);
      g2.gain.linearRampToValueAtTime(s.gainBase * 0.25, now + 0.02);
      g2.gain.setValueAtTime(s.gainBase * 0.25, now + dur * 0.45);
      g2.gain.linearRampToValueAtTime(0.0001, now + dur);
      o2.connect(g2);
      g2.connect(this.musicGain);
      o2.start(now);
      o2.stop(now + dur + 0.03);
      nodes.push(g2);

      // ── 和弦琶音（每拍一个和弦音） ──
      if (s.chords && s.chords[barIdx % 8]) {
        const chord = s.chords[barIdx % 8];
        // 在两个 16分音符上播放和弦琶音
        const arpDelay = dur * 0.15;
        for (let ci = 0; ci < chord.length; ci++) {
          const arpOsc = this.ctx.createOscillator();
          const arpG = this.ctx.createGain();
          arpOsc.type = 'sine';
          arpOsc.frequency.value = chord[ci];
          arpG.gain.setValueAtTime(0, now + ci * arpDelay);
          arpG.gain.linearRampToValueAtTime(s.gainBase * 0.12, now + ci * arpDelay + 0.02);
          arpG.gain.setValueAtTime(s.gainBase * 0.12, now + ci * arpDelay + arpDelay * 0.6);
          arpG.gain.linearRampToValueAtTime(0.0001, now + ci * arpDelay + arpDelay);
          arpOsc.connect(arpG);
          arpG.connect(this.musicGain);
          arpOsc.start(now + ci * arpDelay);
          arpOsc.stop(now + ci * arpDelay + arpDelay + 0.02);
          nodes.push(arpG);
        }
      }

      barIdx++;
      if (loop || barIdx < Math.max(s.phraseA.length, s.phraseB ? s.phraseB.length : 0) * 4) {
        this._bgmTimeout = setTimeout(() => playBar(), dur * 1000);
      }
    };

    // ── Bass 行走低音 ──
    s.bass.forEach((freq, i) => {
      const bassOsc = this.ctx.createOscillator();
      const bassG = this.ctx.createGain();
      bassOsc.type = 'sine';
      bassOsc.frequency.value = freq;
      bassG.gain.setValueAtTime(0.008, t + i * s.noteLen * 0.95);
      bassG.gain.linearRampToValueAtTime(s.gainBase * 0.5, t + i * s.noteLen * 0.95 + 0.02);
      bassG.gain.setValueAtTime(s.gainBase * 0.5, t + i * s.noteLen * 0.95 + s.noteLen * 0.7);
      bassG.gain.linearRampToValueAtTime(0.004, t + i * s.noteLen * 0.95 + s.noteLen);
      bassOsc.connect(bassG);
      bassG.connect(this.musicGain);
      bassOsc.start(t + i * s.noteLen * 0.95);
      bassOsc.stop(t + i * s.noteLen * 0.95 + s.noteLen + 0.05);
      nodes.push(bassG);
    });

    // Sub-bass
    const subOsc = this.ctx.createOscillator();
    const subG = this.ctx.createGain();
    subOsc.type = 'sine';
    subOsc.frequency.value = s.subBass;
    subG.gain.setValueAtTime(0.005, t);
    subG.gain.linearRampToValueAtTime(s.gainBase * 0.3, t + 1.0);
    subOsc.connect(subG);
    const subLPF = this.ctx.createBiquadFilter();
    subLPF.type = 'lowpass';
    subLPF.frequency.value = 100;
    subG.connect(subLPF);
    subLPF.connect(this.musicGain);
    subOsc.start(t);
    nodes.push({ gain: subG, oscillator: subOsc, _sustained: true });

    // ── Pad 持续（柔和弦底色） ──
    s.chords[0].forEach(freq => {
      const padOsc = this.ctx.createOscillator();
      const padG = this.ctx.createGain();
      padOsc.type = 'sine';
      padOsc.frequency.value = freq;
      padG.gain.setValueAtTime(0.002, t);
      padG.gain.linearRampToValueAtTime(s.gainBase * 0.18, t + 1.5);
      padOsc.connect(padG);
      padG.connect(this.musicGain);
      padOsc.start(t);
      nodes.push({ gain: padG, oscillator: padOsc, _sustained: true });
    });

    // ── 标题BGM：戏剧化序奏（长和弦渐入）──
    if (s.title) {
      const introNotes = [262, 330, 392, 523];
      introNotes.forEach((freq, i) => {
        const osc = this.ctx.createOscillator();
        const g = this.ctx.createGain();
        osc.type = 'sine';
        osc.frequency.value = freq;
        g.gain.setValueAtTime(0, t + i * 0.25);
        g.gain.linearRampToValueAtTime(s.gainBase * 0.3, t + i * 0.25 + 0.3);
        g.gain.linearRampToValueAtTime(s.gainBase * 0.15, t + i * 0.25 + 1.5);
        osc.connect(g);
        g.connect(this.musicGain);
        osc.start(t + i * 0.25);
        osc.stop(t + i * 0.25 + 2.0);
        nodes.push(g);
      });
      // 序奏期间延迟主旋律
      setTimeout(() => playBar(), 1800);
    } else {
      playBar();
    }

    // ── 反疲劳：BGM 调性极慢漂移（±5音分，周期~60秒）──
    const detuneOsc = this.ctx.createOscillator();
    const detuneG = this.ctx.createGain();
    detuneOsc.type = 'sine';
    detuneOsc.frequency.value = 1/60; // 0.0167Hz → 60秒周期
    detuneG.gain.value = 4; // ±4音分
    // 连接到 musicGain 的音调控制（通过直接调制主增益频率为不可能，改为调整全局 playbackRate）
    // 简化：用一个微弱的 LFO 动态调整所有振荡器的 detune
    // 实际实现：通过定时器周期性全局微调
    nodes.push(detuneG);

    // 启动反疲劳定时器
    let driftPhase = 0;
    const driftInterval = setInterval(() => {
      if (this._currentBgmKey === null || !this.ctx) {
        clearInterval(driftInterval);
        return;
      }
      driftPhase += 0.1;
      // 对 BGM 中的所有振荡器节点施加微调
      // 通过调整 musicGain 之后添加一个极窄的带通来实现 "变调感"
      // 简化：不做复杂移调，改为定期微调 musicGain 的音量来模拟呼吸感
      if (this.musicGain && this.ctx) {
        const breathe = 1 + Math.sin(driftPhase) * 0.03; // ±3% 音量呼吸
        this.musicGain.gain.linearRampToValueAtTime(
          this.musicVolume * breathe,
          this.ctx.currentTime + 2
        );
      }
    }, 5000); // 每5秒微调一次
    nodes.push({ gain: detuneG, _cleanup: () => clearInterval(driftInterval) });

    // 修复：直接引用同一数组（原 concat 快照导致 playBar 后续 push 的节点不被追踪，
    // 清理阈值永不触发、stopBGM 无法淡出旋律/琶音节点）
    this._bgmNodes = nodes;
    if (this._bgmNodes.length > 60) this._periodicCleanup();
  },

  // ── 心跳系统（低血量反馈）──

  _startHeartbeat() {
    if (this._heartbeating || !this.ctx || !this._heartbeatGain) return;
    this._heartbeating = true;
    this._heartbeatGain.gain.setValueAtTime(0.35, this.ctx.currentTime);
    this._scheduleHeartbeat();
  },

  _stopHeartbeat() {
    this._heartbeating = false;
    clearTimeout(this._heartbeatTimer);
    if (this._heartbeatGain && this.ctx) {
      this._heartbeatGain.gain.linearRampToValueAtTime(0, this.ctx.currentTime + 0.3);
    }
  },

  _scheduleHeartbeat() {
    if (!this._heartbeating || !this.ctx) return;
    const p = this._params.playerHealth;
    // 血量越低跳越快：0.3→1200ms, 0.05→500ms
    const interval = 500 + (Math.max(0.05, p)) * 2500;
    this._playHeartbeatPulse();
    this._heartbeatTimer = setTimeout(() => this._scheduleHeartbeat(), interval);
  },

  _playHeartbeatPulse() {
    if (!this.ctx || !this._heartbeatGain) return;
    const t = this.ctx.currentTime;
    // 低频重击 → 模拟心跳
    const osc1 = this.ctx.createOscillator();
    const g1 = this.ctx.createGain();
    osc1.type = 'sine';
    osc1.frequency.setValueAtTime(40, t);
    osc1.frequency.exponentialRampToValueAtTime(30, t + 0.15);
    g1.gain.setValueAtTime(1, t);
    g1.gain.exponentialRampToValueAtTime(0.001, t + 0.2);
    osc1.connect(g1);
    g1.connect(this._heartbeatGain);
    osc1.start(t);
    osc1.stop(t + 0.25);

    // 二次回响（弱）
    const osc2 = this.ctx.createOscillator();
    const g2 = this.ctx.createGain();
    osc2.type = 'sine';
    osc2.frequency.setValueAtTime(30, t + 0.08);
    osc2.frequency.exponentialRampToValueAtTime(20, t + 0.2);
    g2.gain.setValueAtTime(0.5, t + 0.08);
    g2.gain.exponentialRampToValueAtTime(0.001, t + 0.25);
    osc2.connect(g2);
    g2.connect(this._heartbeatGain);
    osc2.start(t + 0.08);
    osc2.stop(t + 0.3);
  },

  // ── 自适应参数 ──

  setParam(name, value) {
    this._params[name] = value;
    this._applyAdaptiveParams();
  },

  _applyAdaptiveParams() {
    const p = this._params;

    // 🔴 心跳：血量 < 0.3 → 启动，越低越急促
    if (p.playerHealth < 0.3 && !this._heartbeating) {
      this._startHeartbeat();
    } else if (p.playerHealth >= 0.3 && this._heartbeating) {
      this._stopHeartbeat();
    }

    // ⚠ 危急警报：血量 < 0.15 → 每秒报警（仅在战斗中且心跳已激活）
    if (p.playerHealth < 0.15 && this._heartbeating) {
      if (!this._alarmTimer) {
        this._alarmTimer = setInterval(() => {
          if (this._params.playerHealth >= 0.15 || !this._heartbeating) {
            clearInterval(this._alarmTimer);
            this._alarmTimer = null;
          } else {
            this.playCriticalAlarm();
          }
        }, 1000 + Math.random() * 500); // 1~1.5秒随机间隔
      }
    }

    // PlayerHealth < 0.3 → 对所有音乐应用低通滤波+音量微升（危机感）
    if (p.playerHealth < 0.3 && !this._healthLPF && this.musicGain) {
      this._healthLPF = this.ctx.createBiquadFilter();
      this._healthLPF.type = 'lowpass';
      this._healthLPF.frequency.value = 600 + p.playerHealth * 600;
      this._healthLPF.Q.value = 0.5;
      this.musicGain.disconnect();
      this.musicGain.connect(this._healthLPF);
      this._healthLPF.connect(this.masterGain);
      // 略微提升 BGM 音量营造紧张感
      this.musicGain.gain.linearRampToValueAtTime(this.musicVolume * 1.1, this.ctx.currentTime + 0.3);
    } else if (p.playerHealth >= 0.3 && this._healthLPF) {
      this._healthLPF.disconnect();
      this.musicGain.disconnect();
      this.musicGain.connect(this.masterGain);
      this.musicGain.gain.linearRampToValueAtTime(this.musicVolume, this.ctx.currentTime + 0.5);
      this._healthLPF = null;
    }

    // BOSS 阶段 → 提升音乐音量和低频
    if (p.bossPhase > 0 && this.musicGain && this.ctx) {
      const boost = 1 + p.bossPhase * 0.3;
      this.musicGain.gain.linearRampToValueAtTime(this.musicVolume * boost, this.ctx.currentTime + 0.5);
    }

    // 心情参数 → 音乐亮度调整（模拟 EQ）
    if (p.playerMood < 0.3 && this.musicGain && !this._moodLPF) {
      // 心情低落时压暗音乐
      this._moodLPF = this.ctx.createBiquadFilter();
      this._moodLPF.type = 'lowpass';
      this._moodLPF.frequency.value = 2000;
      this._moodLPF.Q.value = 0.3;
      const lpfTarget = this._healthLPF || this.masterGain;
      this.musicGain.disconnect();
      this.musicGain.connect(this._moodLPF);
      this._moodLPF.connect(lpfTarget);
    } else if (p.playerMood >= 0.3 && this._moodLPF) {
      this._moodLPF.disconnect();
      this.musicGain.disconnect();
      const target = this._healthLPF || this.masterGain;
      this.musicGain.connect(target);
      this._moodLPF = null;
    }

    // 故事张力 → 调整混响发送
    if (p.storyTension > 0.5 && this._reverbSend) {
      this._reverbSend.gain.linearRampToValueAtTime((p.storyTension - 0.5) * 0.35, this.ctx.currentTime + 0.3);
    } else if (this._reverbSend && p.storyTension <= 0.5) {
      this._reverbSend.gain.linearRampToValueAtTime(0, this.ctx.currentTime + 0.5);
    }

    // 暗影腐蚀 → 环境音变闷（环境危险度 > 0.5）
    if (this.ambienceGain) {
      if (p.environmentDanger > 0.5 && !this._darkLPF) {
        this._darkLPF = this.ctx.createBiquadFilter();
        this._darkLPF.type = 'lowpass';
        this._darkLPF.frequency.value = 1500 - (p.environmentDanger - 0.5) * 2000;
        this._darkLPF.Q.value = 0.4;
        this.ambienceGain.disconnect();
        this.ambienceGain.connect(this._darkLPF);
        this._darkLPF.connect(this.masterGain);
      } else if (p.environmentDanger <= 0.5 && this._darkLPF) {
        this._darkLPF.disconnect();
        this.ambienceGain.disconnect();
        this.ambienceGain.connect(this.masterGain);
        this._darkLPF = null;
      }
    }
  }

  // ═══════════════════════════════════════════════
});
