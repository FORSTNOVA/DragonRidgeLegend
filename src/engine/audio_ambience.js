// audio_ambience.js — 环境音系统（阶段 2.8 补拆自 audio_system.js）
// 区域环境音调度 + 噪声/风/雨图层合成 + 鸟/滴/虫/蟋/枭调度 + 临界警报 + 停止。
// 用临时类容器原样搬运（类体语法方法间无逗号），挂回 AudioSys 原型。

class _AmbienceBank {
  // 环境音系统
  // ═══════════════════════════════════════════════

  playAmbience(zoneKey) {
    if (!this.enabled || !this.ctx) return;
    this.stopAmbience();
    this._currentAmbienceKey = zoneKey;
    const nodes = [];
    const t = this.ctx.currentTime;

    const ambMap = {
      ashford_village: { drone: 120, noiseGain: 0.015, noiseHP: 2000, birds: true, wind: 0.005 },
      ashford_village_rain: { drone: 110, noiseGain: 0.012, noiseHP: 1800, rain: true, wind: 0.003 },
      ashford_village_night: { drone: 100, noiseGain: 0.008, noiseHP: 1000, crickets: true, wind: 0.003, night: true },
      forest:          { drone: 80,  noiseGain: 0.02,  noiseHP: 3000, birds: true, wind: 0.01, rustle: true },
      forest_rain:     { drone: 70,  noiseGain: 0.015, noiseHP: 2000, rain: true, wind: 0.005 },
      forest_night:    { drone: 60,  noiseGain: 0.01,  noiseHP: 1500, crickets: true, wind: 0.008, night: true, owl: true },
      cavern:          { drone: 40,  noiseGain: 0.015, noiseHP: 500,  drip: true },
      mines:           { drone: 50,  noiseGain: 0.02,  noiseHP: 800,  metallic: true, wind: 0.008 },
      plains:          { drone: 90,  noiseGain: 0.015, noiseHP: 2500, wind: 0.015, insects: true },
      plains_rain:     { drone: 75,  noiseGain: 0.012, noiseHP: 1800, rain: true, wind: 0.01 },
      plains_night:    { drone: 70,  noiseGain: 0.008, noiseHP: 1200, crickets: true, wind: 0.01, night: true },
      ruins:           { drone: 30,  noiseGain: 0.01,  noiseHP: 400,  echo: true },
      city:            { drone: 100, noiseGain: 0.012, noiseHP: 1500, crowd: true, bells: true },
      underground:     { drone: 35,  noiseGain: 0.018, noiseHP: 300,  drip: true, rumble: true },
      peak:            { drone: 25,  noiseGain: 0.03,  noiseHP: 200,  wind: 0.04, rumble: true },
      boulder_town:    { drone: 110, noiseGain: 0.015, noiseHP: 1800, crowd: true, metallic: true },
      boulder_town_night:{ drone: 90, noiseGain: 0.008, noiseHP: 900, crickets: true, night: true },
      luminara_city:   { drone: 105, noiseGain: 0.012, noiseHP: 1600, crowd: true, bells: true, crystal: true },
      luminara_city_night:{ drone: 85, noiseGain: 0.007, noiseHP: 1000, crickets: true, wind: 0.005, night: true, crystal: true },
      capital:         { drone: 100, noiseGain: 0.01,  noiseHP: 1400, crowd: true, bells: true },
      capital_night:   { drone: 80,  noiseGain: 0.006, noiseHP: 900,  crickets: true, night: true },
      goddess_sanctum:  { drone: 160, noiseGain: 0.005, noiseHP: 3000, echo: true, crystal: true },
    };

    const a = ambMap[zoneKey] || ambMap['ashford_village'];

    // Drone 基音
    const droneOsc = this.ctx.createOscillator();
    const droneG = this.ctx.createGain();
    droneOsc.type = 'sine';
    droneOsc.frequency.value = a.drone;
    droneG.gain.setValueAtTime(0.02, t);
    droneOsc.connect(droneG);
    droneG.connect(this.ambienceGain);
    droneOsc.start(t);
    nodes.push(droneG);

    // 噪声层
    if (a.noiseGain > 0) {
      const noiseGen = this._createAmbientNoise(a.noiseGain, a.noiseHP, t);
      if (noiseGen) nodes.push(noiseGen);
    }

    // 风声
    if (a.wind > 0) {
      const windGen = this._createWindLayer(a.wind, t);
      if (windGen) nodes.push(windGen);
    }

    // 鸟鸣
    if (a.birds) {
      this._scheduleBirds(nodes);
    }

    // 水滴
    if (a.drip) {
      this._scheduleDrips(nodes);
    }

    // 虫鸣
    if (a.insects) {
      this._scheduleInsects(nodes);
    }

    // 蟋蟀（夜晚）
    if (a.crickets) {
      this._scheduleCrickets(nodes);
    }

    // 猫头鹰（深夜）
    if (a.owl) {
      this._scheduleOwl(nodes);
    }

    // 雨声
    if (a.rain) {
      const rainGen = this._createRainLayer(t);
      if (rainGen) nodes.push(rainGen);
    }

    this._ambienceNodes = nodes;
  }

  _createAmbientNoise(gainVal, hpFreq, t) {
    const bufferSize = this.ctx.sampleRate * 4;
    const buffer = this.ctx.createBuffer(1, bufferSize, this.ctx.sampleRate);
    const data = buffer.getChannelData(0);
    let last = 0;
    for (let i = 0; i < bufferSize; i++) {
      last += (Math.random() - 0.5) * 0.02;
      last = Math.max(-1, Math.min(1, last));
      data[i] = last;
    }
    const source = this.ctx.createBufferSource();
    source.buffer = buffer;
    source.loop = true;
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(gainVal, t);
    if (hpFreq > 0) {
      const hp = this.ctx.createBiquadFilter();
      hp.type = 'highpass';
      hp.frequency.value = hpFreq;
      source.connect(hp);
      hp.connect(g);
    } else {
      source.connect(g);
    }
    g.connect(this.ambienceGain);
    source.start(t);
    return g;
  }

  _createWindLayer(gainVal, t) {
    const bufferSize = this.ctx.sampleRate * 6;
    const buffer = this.ctx.createBuffer(1, bufferSize, this.ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < bufferSize; i++) {
      data[i] = Math.sin(i * 0.001 + Math.sin(i * 0.003) * 3) * (Math.random() * 0.3 + 0.7);
    }
    const source = this.ctx.createBufferSource();
    source.buffer = buffer;
    source.loop = true;
    const bp = this.ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.value = 400;
    bp.Q.value = 0.3;
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(gainVal, t);
    source.connect(bp);
    bp.connect(g);
    g.connect(this.ambienceGain);
    source.start(t);
    return g;
  }

  _createRainLayer(t) {
    // 雨声——白噪声 + 高频过滤
    const bufferSize = this.ctx.sampleRate * 4;
    const buffer = this.ctx.createBuffer(1, bufferSize, this.ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < bufferSize; i++) {
      data[i] = (Math.random() * 2 - 1) * 0.3;
    }
    const source = this.ctx.createBufferSource();
    source.buffer = buffer;
    source.loop = true;
    const hp = this.ctx.createBiquadFilter();
    hp.type = 'highpass';
    hp.frequency.value = 3000;
    hp.Q.value = 0.4;
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(0.012, t);
    source.connect(hp);
    hp.connect(g);
    g.connect(this.ambienceGain);
    source.start(t);
    return g;
  }

  // 危急血量警报（<15%，每秒1次）
  playCriticalAlarm() {
    if (!this.ctx) return;
    this._createOsc('square', 800, 0.06, 0, 0.08, this.sfxGain);
    this._createOsc('square', 1000, 0.04, 0.03, 0.06, this.sfxGain);
  }

  _scheduleBirds(nodes) {
    const schedule = () => {
      if (this._currentAmbienceKey === null) return;
      const delay = 2000 + Math.random() * 6000;
      setTimeout(() => {
        if (!this.ctx || this._currentAmbienceKey === null) return;
        const freq = 2000 + Math.random() * 2000;
        const dur = 0.06 + Math.random() * 0.1;
        this._createOsc('sine', freq, 0.03, 0, dur, this.ambienceGain);
        if (Math.random() < 0.4) {
          this._createOsc('sine', freq + 200, 0.02, 0.02, dur, this.ambienceGain);
        }
        schedule();
      }, delay);
    };
    schedule();
  }

  _scheduleDrips(nodes) {
    const schedule = () => {
      if (this._currentAmbienceKey === null) return;
      const delay = 1500 + Math.random() * 5000;
      setTimeout(() => {
        if (!this.ctx || this._currentAmbienceKey === null) return;
        this._createOsc('sine', 800, 0.06, 0, 0.04, this.ambienceGain);
        this._createOsc('sine', 1200, 0.03, 0.03, 0.03, this.ambienceGain);
        schedule();
      }, delay);
    };
    schedule();
  }

  _scheduleInsects(nodes) {
    const schedule = () => {
      if (this._currentAmbienceKey === null) return;
      const delay = 3000 + Math.random() * 4000;
      setTimeout(() => {
        if (!this.ctx || this._currentAmbienceKey === null) return;
        const freq = 3000 + Math.random() * 1000;
        for (let i = 0; i < 3; i++) {
          this._createOsc('square', freq + i * 50, 0.01, i * 0.05, 0.08, this.ambienceGain);
        }
        schedule();
      }, delay);
    };
    schedule();
  }

  // 蟋蟀（夜晚）
  _scheduleCrickets(nodes) {
    const schedule = () => {
      if (this._currentAmbienceKey === null) return;
      const delay = 800 + Math.random() * 2000;
      setTimeout(() => {
        if (!this.ctx || this._currentAmbienceKey === null) return;
        const freq = 2000 + Math.random() * 500;
        this._createOsc('square', freq, 0.015, 0, 0.06, this.ambienceGain);
        this._createOsc('square', freq + 80, 0.01, 0.03, 0.05, this.ambienceGain);
        schedule();
      }, delay);
    };
    schedule();
  }

  // 猫头鹰（深夜森林）
  _scheduleOwl(nodes) {
    const schedule = () => {
      if (this._currentAmbienceKey === null) return;
      const delay = 8000 + Math.random() * 12000;
      setTimeout(() => {
        if (!this.ctx || this._currentAmbienceKey === null) return;
        this._createOsc('sine', 300, 0.05, 0, 0.15, this.ambienceGain);
        this._createOsc('sine', 350, 0.04, 0.05, 0.12, this.ambienceGain);
        schedule();
      }, delay);
    };
    schedule();
  }

  stopAmbience() {
    this._currentAmbienceKey = null;
    if (this._ambienceNodes.length > 0) {
      this._ambienceNodes.forEach(n => {
        try {
          if (n.oscillator) { n.oscillator.stop(); n.oscillator.disconnect(); }
          if (n.source) { n.source.stop(); n.source.disconnect(); }
          try { n.disconnect(); } catch(e) {}
        } catch(e) {}
      });
      this._ambienceNodes = [];
    }
  }

  // ═══════════════════════════════════════════════
  // 混响 / 空间效果
  // ═══════════════════════════════════════════════

}
// 修复（2026-10-16）：同 audio_sfx_bank —— class 方法不可枚举，
// Object.assign(proto, _AmbienceBank.prototype) 是静默 no-op，
// 11 个环境音方法（playAmbience 等）全部丢失。改为显式按名复制。
Object.getOwnPropertyNames(_AmbienceBank.prototype).forEach(function(k) {
  if (k === 'constructor') return;
  window.AudioSys.constructor.prototype[k] = _AmbienceBank.prototype[k];
});
