// audio_system.js — 龙脊传说 完整音频系统
// Web Audio API 合成音效 + 程序化BGM + 自适应音乐 + 环境音 + 混响
// v2.0 — 无需外部音频文件，全部合成

class AudioSystem {
  constructor() {
    this.ctx = null;
    this.masterGain = null;
    this.musicGain = null;
    this.sfxGain = null;
    this.ambienceGain = null;
    this.enabled = true;
    this.musicEnabled = true;
    this.sfxVolume = 0.7;
    this.musicVolume = 0.35;
    this.ambienceVolume = 0.25;
    this._initialized = false;
    this._basePath = '';

    // ── BGM 状态 ──
    this._bgmNodes = [];           // 当前BGM的振荡器节点
    this._bgmTimeout = null;       // BGM调度定时器
    this._currentBgmKey = null;
    this._bgmFadeTimer = null;

    // ── 自适应参数 ──
    this._params = {
      combatIntensity: 0,
      storyTension: 0,
      environmentDanger: 0,
      playerMood: 0.7,
      bossPhase: 0,
      playerHealth: 1.0
    };

    // ── 环境音 ──
    this._ambienceNodes = [];
    this._currentAmbienceKey = null;

    // ── 混响 ──
    this._currentReverb = null;
    this._reverbSend = null;

    // ── 心跳系统 ──
    this._heartbeatGain = null;
    this._heartbeatTimer = null;
    this._heartbeating = false;

    // ── Voice 管理 ──
    this._activeVoices = 0;
    this._maxVoices = 32;
    this._cleanupTimer = null;
  }

  // ═══════════════════════════════════════════════
  // 初始化
  // ═══════════════════════════════════════════════

  init(basePath) {
    if (this._initialized) return;
    try {
      this.ctx = new (window.AudioContext || window.webkitAudioContext)();

      this.masterGain = this.ctx.createGain();
      this.masterGain.gain.value = 0.8;
      this.masterGain.connect(this.ctx.destination);

      this.sfxGain = this.ctx.createGain();
      this.sfxGain.gain.value = this.sfxVolume;
      this.sfxGain.connect(this.masterGain);

      this.musicGain = this.ctx.createGain();
      this.musicGain.gain.value = this.musicVolume;
      this.musicGain.connect(this.masterGain);

      this.ambienceGain = this.ctx.createGain();
      this.ambienceGain.gain.value = this.ambienceVolume;
      this.ambienceGain.connect(this.masterGain);

      // 混响发送
      this._reverbSend = this.ctx.createGain();
      this._reverbSend.gain.value = 0;
      this._reverbSend.connect(this.masterGain);

      // 心跳专用增益（独立于 SFX）
      this._heartbeatGain = this.ctx.createGain();
      this._heartbeatGain.gain.value = 0;
      this._heartbeatGain.connect(this.masterGain);

      this._basePath = basePath || '';

      // ── 全局用户手势激活 AudioContext ──
      this._setupAutoResume();

      // ── Tab 隐藏时暂停音频 ──
      document.addEventListener('visibilitychange', () => {
        if (!this.ctx) return;
        if (document.hidden) {
          this.ctx.suspend().catch(() => {});
        } else {
          this.ctx.resume().catch(() => {});
        }
      });

      this._initialized = true;
      console.log('[AudioSys] 音频系统初始化完成 (Web Audio API)');
    } catch (e) {
      console.warn('[AudioSys] Web Audio API 不可用:', e.message);
      this.enabled = false;
    }
  }

  /** 确保 AudioContext 在用户交互后被激活（Chrome/Edge 要求） */
  _setupAutoResume() {
    if (!this.ctx) return;
    const resume = () => {
      if (this.ctx && this.ctx.state === 'suspended') {
        this.ctx.resume().catch(() => {});
      }
    };
    // 监听全局用户交互
    ['click', 'touchstart', 'keydown'].forEach(evt => {
      document.addEventListener(evt, resume, { once: true });
    });
    // 监听 AudioContext 状态变化
    this.ctx.addEventListener('statechange', () => {
      if (this.ctx && this.ctx.state === 'running') {
        console.log('[AudioSys] AudioContext 已激活');
      }
    });
  }

  resume() {
    if (this.ctx && this.ctx.state === 'suspended') {
      this.ctx.resume();
    }
  }

  // ═══════════════════════════════════════════════
  // 合成器基元
  // ═══════════════════════════════════════════════

  _createOsc(type, freq, gainVal = 0.3, startDelay = 0, dur = 0.1, dest = null) {
    const t = this.ctx.currentTime + startDelay;
    const osc = this.ctx.createOscillator();
    const g = this.ctx.createGain();
    osc.type = type;
    osc.frequency.value = freq;
    g.gain.setValueAtTime(gainVal, t);
    g.gain.exponentialRampToValueAtTime(0.001, t + dur);
    osc.connect(g);
    g.connect(dest || this.sfxGain);
    osc.start(t);
    osc.stop(t + dur);
    return { osc, gain: g };
  }

  _createNoise(dur = 0.1, gainVal = 0.2, hpFreq = 1000, dest = null) {
    // 修复：部分调用点误把"起始延迟"(数字) 当 dest 传入，导致 connect(数字) 抛 TypeError。
    // 兼容处理：第4参数为数字时按 startDelay 处理（与 _createOsc 第4参数语义对齐）。
    var startDelay = 0;
    if (typeof dest === 'number') { startDelay = dest; dest = null; }
    const bufferSize = Math.floor(this.ctx.sampleRate * dur);
    const buffer = this.ctx.createBuffer(1, bufferSize, this.ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < bufferSize; i++) {
      data[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / bufferSize, 2);
    }
    const source = this.ctx.createBufferSource();
    source.buffer = buffer;

    const g = this.ctx.createGain();
    const t0 = this.ctx.currentTime + startDelay;
    g.gain.setValueAtTime(gainVal, t0);
    g.gain.exponentialRampToValueAtTime(0.001, t0 + dur);

    if (hpFreq > 0) {
      const hpFilter = this.ctx.createBiquadFilter();
      hpFilter.type = 'highpass';
      hpFilter.frequency.value = hpFreq;
      source.connect(hpFilter);
      hpFilter.connect(g);
    } else {
      source.connect(g);
    }
    g.connect(dest || this.sfxGain);
    source.start(t0);
    return { source, gain: g };
  }

  _createLPF(freq, Q = 0.7) {
    const filter = this.ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.value = freq;
    filter.Q.value = Q;
    return filter;
  }

  // ═══════════════════════════════════════════════
  // 主播放接口
  // ═══════════════════════════════════════════════

  /**
   * 播放音效（50+ 合成音效）
   * @param {string} name - 音效名称
   */
  playSfx(name) {
    if (!this.enabled || !this.ctx) return;
    this.resume();

    // Voice 管理（修复：原 _activeVoices 自增后同步 done() 计数恒为 0，32 上限形同虚设。
    // 改为 300ms 滑动窗口限流，近似并发语音数控制）
    var vNow = (typeof performance !== 'undefined' && performance.now) ? performance.now() : Date.now();
    this._recentVoiceTimes = this._recentVoiceTimes || [];
    while (this._recentVoiceTimes.length > 0 && vNow - this._recentVoiceTimes[0] > 300) {
      this._recentVoiceTimes.shift();
    }
    if (this._recentVoiceTimes.length >= this._maxVoices) {
      return;
    }
    this._recentVoiceTimes.push(vNow);
    this._activeVoices++;

    const done = () => { this._activeVoices = Math.max(0, this._activeVoices - 1); };

    // ── 战斗音效 ──
    if (name === 'sfx_slash')       { this._synthSlash(); done(); }
    else if (name === 'sfx_crit')    { this._synthCrit(); done(); }
    else if (name === 'sfx_skill')   { this._synthSkill(); done(); }
    else if (name === 'sfx_hit')     { this._synthHit(); done(); }
    else if (name === 'sfx_heal')    { this._synthHeal(); done(); }
    else if (name === 'sfx_block')   { this._synthBlock(); done(); }
    else if (name === 'sfx_death')   { this._synthDeath(); done(); }
    else if (name === 'sfx_boss_death') { this._synthBossDeath(); done(); }
    else if (name === 'sfx_levelup') { this._synthLevelUp(); done(); }
    else if (name === 'sfx_victory') { this._synthVictory(); done(); }
    else if (name === 'sfx_boss_victory') { this._synthBossVictory(); done(); }
    else if (name === 'sfx_rare_drop') { this._synthRareDrop(); done(); }
    else if (name === 'sfx_quest_complete') { this._synthQuestComplete(); done(); }
    else if (name === 'sfx_skill_learn')  { this._synthSkillLearn(); done(); }
    else if (name === 'sfx_travel_whoosh'){ this._synthTravelWhoosh(); done(); }
    else if (name === 'sfx_equip_get')    { this._synthEquipGet(); done(); }
    else if (name === 'sfx_campfire')     { this._synthCampfire(); done(); }
    else if (name === 'sfx_blessing_fade'){ this._synthBlessingFade(); done(); }
    else if (name === 'sfx_first_blood')  { this._synthFirstBlood(); done(); }
    else if (name.startsWith('sfx_status_')) {
      this._synthStatusApply(name.replace('sfx_status_', '')); done();
    }
    else if (name === 'sfx_menu')    { this._synthMenu(); done(); }
    else if (name === 'sfx_error')   { this._synthError(); done(); }

    // ── 战斗扩展音效 ──
    else if (name === 'sfx_attack_hit')   { this._synthSlash(); done(); }
    else if (name === 'sfx_attack_crit')  { this._synthCrit(); done(); }
    else if (name === 'sfx_attack_miss')  { this._synthMiss(); done(); }
    else if (name === 'sfx_defend')       { this._synthBlock(); done(); }
    else if (name === 'sfx_potion_use')   { this._synthHeal(); done(); }
    else if (name === 'sfx_flee')         { this._synthFlee(); done(); }
    else if (name === 'sfx_flee_fail')    { this._synthFleeFail(); done(); }
    else if (name === 'sfx_player_hurt')  { this._synthPlayerHurt(); done(); }
    else if (name === 'sfx_player_death') { this._synthPlayerDeath(); done(); }
    else if (name === 'sfx_enemy_attack') { this._synthEnemyAttack(); done(); }
    else if (name === 'sfx_enemy_crit')   { this._synthEnemyCrit(); done(); }
    else if (name === 'sfx_enemy_death')  { this._synthDeath(); done(); }

    // ── 特殊攻击音效 ──
    else if (name === 'sfx_special_fire')      { this._synthFireAttack(); done(); }
    else if (name === 'sfx_special_shadow')    { this._synthShadowAttack(); done(); }
    else if (name === 'sfx_special_void')      { this._synthVoidAttack(); done(); }
    else if (name === 'sfx_special_dragon')    { this._synthDragonAttack(); done(); }
    else if (name === 'sfx_special_lightning') { this._synthLightning(); done(); }
    else if (name === 'sfx_special_poison')    { this._synthPoison(); done(); }
    else if (name === 'sfx_special_heal')      { this._synthSpecialHeal(); done(); }
    else if (name === 'sfx_special_ice')       { this._synthIce(); done(); }
    else if (name === 'sfx_special_earth')     { this._synthEarth(); done(); }

    // ── 战斗状态音效 ──
    else if (name === 'sfx_encounter')  { this._synthEncounter(); done(); }
    else if (name === 'sfx_defeat')     { this._synthDefeat(); done(); }
    else if (name === 'sfx_combo')      { this._synthCombo(); done(); }
    else if (name === 'sfx_combo_break'){ this._synthError(); done(); }

    // ── UI 音效 ──
    else if (name === 'sfx_ui_hover')     { this._synthUIHover(); done(); }
    else if (name === 'sfx_ui_confirm')   { this._synthUIConfirm(); done(); }
    else if (name === 'sfx_ui_cancel')    { this._synthUICancel(); done(); }
    else if (name === 'sfx_ui_menu_open') { this._synthUIMenuOpen(); done(); }
    else if (name === 'sfx_ui_menu_close'){ this._synthUIMenuClose(); done(); }
    else if (name === 'sfx_ui_item_get')  { this._synthUIItemGet(); done(); }
    else if (name === 'sfx_ui_gold_get')  { this._synthUIGoldGet(); done(); }
    else if (name === 'sfx_ui_achievement'){ this._synthAchievement(); done(); }
    else if (name === 'sfx_ui_save')      { this._synthUISave(); done(); }
    else if (name === 'sfx_ui_load')      { this._synthUILoad(); done(); }
    else if (name === 'sfx_ui_warning')   { this._synthUIWarning(); done(); }
    else if (name === 'sfx_ui_tab')       { this._synthUITab(); done(); }

    // ── 过场/剧情音效 ──
    else if (name === 'sfx_sword_draw')    { this._synthSwordDraw(); done(); }
    else if (name === 'sfx_magic_burst')   { this._synthMagicBurst(); done(); }
    else if (name === 'sfx_stone_door')    { this._synthStoneDoor(); done(); }
    else if (name === 'sfx_rift_expand')   { this._synthRiftExpand(); done(); }
    else if (name === 'sfx_hero_blade')    { this._synthHeroBlade(); done(); }

    // ── 技能音效[按名称映射] ──
    else if (name.startsWith('sfx_skill_')) {
      const skill = name.replace('sfx_skill_', '');
      this._synthSkillByName(skill);
      done();
    }
    // ── 探索/叙事音效 ──
    else if (name === 'sfx_zone_discovery') { this._synthZoneDiscovery(); done(); }
    else if (name === 'sfx_party_join')     { this._synthPartyJoin(); done(); }
    else if (name === 'sfx_battle_intro')   { this._synthBattleIntro(); done(); }
    else if (name === 'sfx_dragon_roar')   { this._synthDragonRoar(); done(); }
    else if (name === 'sfx_shield_break')  { this._synthShieldBreak(); done(); }
    else if (name === 'sfx_secret_found')  { this._synthSecretFound(); done(); }
    else if (name === 'sfx_title_start')  { this._synthTitleStart(); done(); }
    // ── 状态回合伤害音效 ──
    else if (name === 'sfx_tick_poison')   { this._synthPoisonTick(); done(); }
    else if (name === 'sfx_tick_burn')     { this._synthBurnTick(); done(); }
    else if (name === 'sfx_tick_bleed')    { this._synthBleedTick(); done(); }
    // 兜底
    else { this._synthMenu(); done(); }
  }

  // ═══════════════════════════════════════════════
  // 战斗音效合成
  // ═══════════════════════════════════════════════

  _synthSlash() {
    const t = this.ctx.currentTime;
    this._createNoise(0.12, 0.25, 800);
    this._createOsc('sawtooth', 600, 0.15, 0, 0.08);
    this._createOsc('square', 300, 0.08, 0, 0.06);
  }

  _synthCrit() {
    const t = this.ctx.currentTime;
    this._createNoise(0.18, 0.4, 600);
    this._createOsc('sawtooth', 800, 0.22, 0, 0.12);
    this._createOsc('triangle', 80, 0.18, 0.02, 0.14);
    this._createOsc('sine', 55, 0.35, 0, 0.18);
    // 回声
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sawtooth', 400, 0.08, 0, 0.06);
    }, 120);
  }

  _synthSkill() {
    const notes = [400, 500, 600, 800];
    notes.forEach((freq, i) => {
      this._createOsc('sine', freq, 0.12, i * 0.04, 0.12);
      this._createNoise(0.06, 0.05, 2000);
    });
    this._createOsc('triangle', 1200, 0.08, 0.1, 0.15);
  }

  _synthHit() {
    this._createOsc('sine', 100, 0.25, 0, 0.12);
    this._createOsc('triangle', 200, 0.1, 0, 0.08);
    this._createNoise(0.08, 0.12, 400);
  }

  _synthHeal() {
    const notes = [523, 659, 784, 1047];
    notes.forEach((freq, i) => {
      this._createOsc('sine', freq, 0.08, i * 0.08, 0.5);
    });
    this._createNoise(0.6, 0.03, 800);
  }

  _synthBlock() {
    this._createOsc('square', 1200, 0.12, 0, 0.05);
    this._createOsc('triangle', 3000, 0.08, 0, 0.03);
    this._createOsc('sine', 200, 0.1, 0.02, 0.12);
    this._createNoise(0.04, 0.06, 2000);
  }

  _synthDeath() {
    this._createNoise(0.3, 0.2, 400);
    this._createOsc('sawtooth', 400, 0.12, 0, 0.25);
    this._createOsc('triangle', 200, 0.08, 0.1, 0.2);
  }

  _synthBossDeath() {
    this._createNoise(0.6, 0.3, 300);
    this._createOsc('sawtooth', 600, 0.15, 0, 0.5);
    this._createOsc('sine', 30, 0.4, 0, 0.7);
    for (let i = 0; i < 6; i++) {
      this._createOsc('square', 2000 + Math.random() * 3000, 0.04, i * 0.1, 0.06);
    }
  }

  _synthLevelUp() {
    const notes = [262, 330, 392, 523, 659, 784, 1047];
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.15, i * 0.07, 0.4);
    });
    this._createOsc('sine', 1568, 0.06, 0.42, 0.6);
  }

  _synthVictory() {
    const notes = [392, 523, 659, 784, 1047];
    notes.forEach((freq, i) => {
      const dur = i === 4 ? 0.8 : 0.3;
      this._createOsc('triangle', freq, 0.12, i * 0.1, dur);
      this._createOsc('sine', freq * 2, 0.04, i * 0.1 + 0.02, dur);
    });
  }

  _synthBossVictory() {
    // BOSS 胜利——更长的号角 + 低频鼓点 + 合唱般泛音
    const notes = [262, 330, 392, 523, 659, 784, 1047]; // C4→C6
    notes.forEach((freq, i) => {
      const dur = i >= 5 ? 1.0 : i >= 3 ? 0.6 : 0.35;
      this._createOsc('triangle', freq, 0.14, i * 0.12, dur);
      this._createOsc('sine', freq * 2, 0.05, i * 0.12 + 0.03, dur);
      // 加第五度泛音（更辉煌）
      if (i >= 3) {
        this._createOsc('sine', freq * 1.5, 0.04, i * 0.12 + 0.06, dur * 0.6);
      }
    });
    // 定音鼓收束
    this._createOsc('sine', 40, 0.2, 0.6, 0.8);
    this._createOsc('sine', 35, 0.15, 0.7, 0.6);
    // 低频重击
    for (let i = 0; i < 3; i++) {
      this._createOsc('triangle', 60, 0.08, i * 0.25, 0.15);
    }
  }

  _synthRareDrop() {
    // 稀有掉落——高频星光+上升琶音
    const notes = [784, 1047, 1318, 1568]; // G5→G6 九和弦
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, i * 0.08, 0.4);
      this._createOsc('sine', freq * 1.25, 0.04, i * 0.08 + 0.03, 0.3);
    });
    // 星光闪烁
    for (let i = 0; i < 4; i++) {
      this._createOsc('sine', 2000 + Math.random() * 2000, 0.02, 0.2 + i * 0.1, 0.08);
    }
  }

  _synthQuestComplete() {
    const notes = [523, 659, 784, 1047]; // C5-E5-G5-C6
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, i * 0.08, 0.35);
    });
    this._createOsc('sine', 1318, 0.06, 0.24, 0.4);
    this._createOsc('sine', 50, 0.08, 0.3, 0.2);
  }

  _synthSkillLearn() {
    // 技能学习——辉煌上升音阶 + 高亮泛音
    const notes = [523, 659, 784, 1047, 1318]; // C5-E5-G5-C6-E6
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.12, i * 0.1, 0.45);
    });
    // 魔法爆发泛音
    this._createOsc('sine', 1568, 0.06, 0.4, 0.5);
    this._createOsc('sine', 2093, 0.03, 0.45, 0.4);
    // 低频力量感
    this._createOsc('sine', 80, 0.12, 0.2, 0.35);
  }

  _synthStatusApply(type) {
    switch (type) {
      case 'poison':
        // 腐蚀声 + 气泡
        for (let i = 0; i < 4; i++) {
          this._createOsc('sine', 300 + Math.random() * 200, 0.04, i * 0.1, 0.08);
        }
        this._createNoise(0.2, 0.06, 1000);
        break;
      case 'burn':
        // 火焰爆裂
        this._createNoise(0.15, 0.12, 300);
        this._createOsc('sawtooth', 200, 0.1, 0, 0.1);
        this._createOsc('sawtooth', 100, 0.08, 0.05, 0.08);
        break;
      case 'stun':
        // 眩晕——高频冲击 + 共鸣
        this._createOsc('square', 1200, 0.08, 0, 0.06);
        this._createOsc('square', 800, 0.05, 0.04, 0.06);
        this._createOsc('sine', 60, 0.1, 0.08, 0.15);
        break;
      case 'bleed':
        // 流血——低频闷击 + 滴落
        this._createOsc('sine', 60, 0.15, 0, 0.12);
        this._createOsc('triangle', 150, 0.08, 0.05, 0.1);
        for (let i = 0; i < 3; i++) {
          this._createOsc('sine', 800, 0.02, 0.1 + i * 0.12, 0.03);
        }
        break;
      case 'buff':
        // 增益——明亮上升
        this._createOsc('triangle', 523, 0.08, 0, 0.25);
        this._createOsc('triangle', 659, 0.06, 0.08, 0.2);
        this._createOsc('sine', 1047, 0.04, 0.15, 0.2);
        break;
      default:
        this._createOsc('sine', 400, 0.06, 0, 0.1);
    }
  }

  _synthPoisonTick() {
    // 中毒扣血——短促气泡破裂
    this._createOsc('sine', 300, 0.03, 0, 0.05);
    this._createOsc('sine', 200, 0.02, 0.03, 0.04);
  }

  _synthBurnTick() {
    // 灼烧扣血——火焰嘶声
    this._createNoise(0.04, 0.04, 2000);
    this._createOsc('sawtooth', 150, 0.03, 0, 0.04);
  }

  _synthBleedTick() {
    // 流血扣血——低沉滴落
    this._createOsc('sine', 80, 0.04, 0, 0.06);
    this._createOsc('triangle', 120, 0.02, 0.03, 0.04);
  }

  _synthTravelWhoosh() {
    // 旅行过渡——风呼啸 + 快速音高 sweep
    this._createNoise(0.3, 0.15, 500);
    this._createOsc('sine', 600, 0.08, 0, 0.2);
    this._createOsc('sine', 300, 0.05, 0.05, 0.15);
    // 二次回响
    setTimeout(() => {
      if (!this.ctx) return;
      this._createNoise(0.15, 0.08, 1000);
    }, 150);
  }

  _synthEquipGet() {
    // 装备获得——低音力量感 + 高亮闪光
    this._createOsc('sine', 60, 0.2, 0, 0.25);
    const notes = [330, 392, 523, 659];
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, 0.15 + i * 0.08, 0.3);
    });
    this._createOsc('sine', 1047, 0.05, 0.4, 0.35);
  }

  _synthCampfire() {
    // 篝火噼啪 —— 短噪声爆破 + 低频暖意
    for (let i = 0; i < 6; i++) {
      this._createNoise(0.03 + Math.random() * 0.04, 0.04, 2000 + Math.random() * 3000);
    }
    this._createOsc('sine', 60, 0.04, 0, 0.3);
  }

  _synthBlessingFade() {
    // 祝福消退——微光渐暗
    this._createOsc('triangle', 1047, 0.05, 0, 0.3);
    this._createOsc('triangle', 784, 0.03, 0.05, 0.25);
    this._createOsc('sine', 523, 0.02, 0.1, 0.2);
  }

  _synthFirstBlood() {
    // 首击——利落斩切 + 清脆高亮
    this._createNoise(0.06, 0.1, 3000);
    this._createOsc('square', 1200, 0.06, 0, 0.05);
    this._createOsc('sine', 600, 0.04, 0.02, 0.04);
  }

  _synthComboBreak(count) {
    // 连击断——失落碎音（音高随连击数反向）
    const pitch = 400 - Math.min(count * 30, 250);
    this._createOsc('sawtooth', pitch, 0.08, 0, 0.12);
    this._createOsc('triangle', pitch * 0.5, 0.05, 0.04, 0.1);
    // 碎片散落
    for (let i = 0; i < 3; i++) {
      this._createOsc('square', 2000 + Math.random() * 1000, 0.02, 0.06 + i * 0.04, 0.04);
    }
  }

  _synthZoneDiscovery() {
    // 区域发现——探索号角 + 上升和弦
    const notes = [262, 330, 392, 523, 659]; // C4-D4-G4-C5-E5
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, i * 0.12, 0.5);
    });
    this._createOsc('sine', 784, 0.06, 0.5, 0.6);
    // 低频 "发现" 感
    this._createOsc('sine', 50, 0.15, 0.3, 0.6);
  }

  _synthPartyJoin() {
    // 队友加入——双音和弦 + 温暖低频
    const notes = [392, 523, 659, 784]; // G4-C5-E5-G5
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, i * 0.1, 0.45);
      this._createOsc('sine', freq * 1.25, 0.04, i * 0.1 + 0.03, 0.35);
    });
    this._createOsc('sine', 60, 0.12, 0.3, 0.5);
  }

  _synthBattleIntro() {
    // 战斗序奏——短促紧张鼓点 + 低频预兆
    for (let i = 0; i < 3; i++) {
      this._createOsc('sine', 80, 0.1, i * 0.15, 0.12);
    }
    this._createNoise(0.12, 0.08, 500);
    this._createOsc('sawtooth', 150, 0.08, 0.3, 0.15);
    this._createOsc('sine', 40, 0.15, 0.35, 0.3);
  }

  _synthDragonRoar() {
    // 龙吼——低频震颤 + 高次谐波
    this._createOsc('sawtooth', 40, 0.3, 0, 0.6);
    this._createOsc('sawtooth', 60, 0.2, 0.1, 0.5);
    this._createOsc('sine', 20, 0.4, 0, 0.8);
    // 高次谐波龙吟
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 300, 0.08, 0, 0.3);
      this._createOsc('sine', 450, 0.05, 0.05, 0.25);
    }, 150);
    // 尾声低频
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 25, 0.15, 0, 0.4);
    }, 400);
  }

  _synthShieldBreak() {
    // 护盾破碎——水晶碎裂 + 空灵回响
    for (let i = 0; i < 5; i++) {
      this._createOsc('sine', 2000 + Math.random() * 3000, 0.04, i * 0.06, 0.06);
    }
    this._createOsc('triangle', 400, 0.08, 0.1, 0.15);
    this._createOsc('sine', 60, 0.1, 0.15, 0.3);
    // 空灵残响
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 800, 0.03, 0, 0.2);
    }, 200);
  }

  _synthSecretFound() {
    const notes = [330, 392, 523, 659, 784]; // E4-G4-C5-E5-G5 神秘上行
    notes.forEach((freq, i) => {
      this._createOsc('sine', freq, 0.08, i * 0.1, 0.5);
    });
    this._createOsc('sine', 1318, 0.04, 0.4, 0.6);
    this._createOsc('sine', 1568, 0.03, 0.5, 0.5);
    this._createOsc('triangle', 60, 0.1, 0.3, 0.6);
  }

  _synthTitleStart() {
    // 标题开始——低音定音鼓 + 号角 crescendo
    this._createOsc('sine', 40, 0.25, 0, 0.35);
    this._createOsc('sine', 55, 0.15, 0.05, 0.3);
    const notes = [392, 523, 659, 784]; // G4-C5-E5-G5
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, 0.15 + i * 0.08, 0.4);
    });
    this._createOsc('sine', 1047, 0.06, 0.4, 0.5); // C6 延长
  }

  /** NPC 对话音色暗示——根据角色类型微调音色 */
  playDialogueTone(npcName) {
    if (!this.enabled || !this.ctx) return;
    this.resume();
    // 角色→音色映射（频率+波形）
    const toneMap = {
      elder:    { freq: 180, wave: 'sine',   gain: 0.015, dur: 0.08 },  // 老者低沉
      male:     { freq: 250, wave: 'triangle', gain: 0.012, dur: 0.06 },  // 成年男
      female:   { freq: 400, wave: 'sine',   gain: 0.01,  dur: 0.05 },  // 成年女
      young:    { freq: 500, wave: 'triangle', gain: 0.008, dur: 0.04 },  // 少年
      girl:     { freq: 600, wave: 'sine',   gain: 0.006, dur: 0.04 },  // 少女
      monster:  { freq: 100, wave: 'sawtooth',gain: 0.02,  dur: 0.1 },   // 怪物/暗影
      dragon:   { freq: 40,  wave: 'sawtooth',gain: 0.025, dur: 0.15 },  // 龙族
      divine:   { freq: 800, wave: 'sine',   gain: 0.008, dur: 0.06 },  // 神圣
    };
    // 按名字匹配角色类型
    let tone = toneMap['male'];
    const nameMap = {
      '艾伦': 'elder', '长老': 'elder', '老伊森': 'elder',
      '艾琳娜': 'female', '艾尔莎': 'female', '卡珊德拉': 'female',
      '莉莲': 'girl', '塞西莉亚': 'girl', '米娅': 'girl', '艾薇': 'girl',
      '莫德雷德': 'male', '艾德里安': 'male', '艾德蒙': 'male',
      '梅林': 'elder', '赛德': 'male', '克劳德': 'male',
      '银翼': 'dragon', '奈萨里奥': 'dragon',
      '虚空之声': 'monster', '暗影': 'monster',
      '女神': 'divine', '艾瑟琳': 'divine',
      '里奥': 'young',
    };
    for (const [k, v] of Object.entries(nameMap)) {
      if (npcName && npcName.includes(k)) { tone = toneMap[v]; break; }
    }
    this._createOsc(tone.wave, tone.freq, tone.gain, 0, tone.dur, this.sfxGain);
  }

  _synthMenu() {
    this._createOsc('sine', 880, 0.08, 0, 0.06);
    this._createOsc('sine', 660, 0.05, 0.04, 0.06);
  }

  _synthError() {
    this._createOsc('square', 200, 0.1, 0, 0.15);
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('square', 130, 0.05, 0, 0.08);
    }, 80);
  }

  // ── 扩展战斗音效 ──

  _synthMiss() {
    // 风声 + 划过空气
    this._createNoise(0.1, 0.08, 3000);
    this._createOsc('sine', 1200, 0.04, 0, 0.06);
  }

  _synthFlee() {
    // 急促脚步声→渐远
    for (let i = 0; i < 4; i++) {
      this._createOsc('sine', 150, 0.08, i * 0.12, 0.06);
      this._createNoise(0.04, 0.04, 200, i * 0.12);
    }
  }

  _synthFleeFail() {
    this._createNoise(0.15, 0.2, 600);
    this._createOsc('square', 300, 0.15, 0, 0.1);
    this._createOsc('sine', 100, 0.12, 0.05, 0.15);
  }

  _synthPlayerHurt() {
    this._createOsc('sine', 150, 0.2, 0, 0.12);
    this._createNoise(0.06, 0.08, 300);
  }

  _synthPlayerDeath() {
    this._createNoise(0.4, 0.25, 200);
    this._createOsc('sawtooth', 300, 0.18, 0, 0.35);
    this._createOsc('sine', 40, 0.3, 0.1, 0.6);
    // 心跳停止
    this._createOsc('sine', 60, 0.2, 0, 0.2);
    this._createOsc('sine', 60, 0.15, 0.3, 0.1);
    this._createOsc('sine', 60, 0.05, 0.6, 0.05);
  }

  _synthEnemyAttack() {
    this._createOsc('sawtooth', 200, 0.2, 0, 0.1);
    this._createNoise(0.08, 0.15, 500);
  }

  _synthEnemyCrit() {
    this._createNoise(0.2, 0.35, 400);
    this._createOsc('sawtooth', 500, 0.25, 0, 0.14);
    this._createOsc('sine', 60, 0.3, 0, 0.16);
  }

  // ── 特殊攻击音效 ──

  _synthFireAttack() {
    this._createNoise(0.3, 0.25, 200);
    this._createOsc('sawtooth', 200, 0.15, 0, 0.25);
    this._createOsc('sawtooth', 100, 0.1, 0.05, 0.2);
    // 火焰爆裂
    for (let i = 0; i < 4; i++) {
      this._createNoise(0.08, 0.06, 3000, 0.1 + i * 0.06);
    }
  }

  _synthShadowAttack() {
    // 低沉暗影，反向回响
    this._createNoise(0.4, 0.2, 100);
    this._createOsc('sine', 50, 0.3, 0, 0.35);
    this._createOsc('sawtooth', 150, 0.12, 0.1, 0.25);
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 35, 0.15, 0, 0.3);
    }, 200);
  }

  _synthVoidAttack() {
    // 虚空撕裂
    this._createNoise(0.5, 0.3, 50);
    this._createOsc('sawtooth', 60, 0.4, 0, 0.6);
    this._createOsc('sawtooth', 90, 0.25, 0.1, 0.4);
    // 碎片音
    for (let i = 0; i < 8; i++) {
      this._createOsc('square', 1500 + Math.random() * 3000, 0.03, i * 0.08, 0.05);
    }
  }

  _synthDragonAttack() {
    // 龙啸 + 低频地震
    this._createNoise(0.6, 0.35, 100);
    this._createOsc('sawtooth', 80, 0.4, 0, 0.6);
    this._createOsc('sine', 25, 0.5, 0, 0.8);
    this._createOsc('triangle', 300, 0.12, 0.1, 0.3);
    // 高次谐波龙吟
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 600, 0.08, 0, 0.2);
      this._createOsc('sine', 900, 0.05, 0.05, 0.15);
    }, 100);
  }

  _synthLightning() {
    this._createNoise(0.15, 0.35, 2000);
    this._createOsc('square', 2000, 0.15, 0, 0.08);
    this._createOsc('square', 1000, 0.1, 0.03, 0.06);
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 30, 0.2, 0, 0.3);
    }, 50);
  }

  _synthPoison() {
    // 液体气泡 + 腐蚀声
    for (let i = 0; i < 5; i++) {
      this._createOsc('sine', 400 + Math.random() * 200, 0.05, i * 0.12, 0.08);
    }
    this._createNoise(0.3, 0.1, 1000);
    this._createOsc('triangle', 80, 0.1, 0.1, 0.3);
  }

  _synthSpecialHeal() {
    // 更辉煌的治愈
    const notes = [392, 523, 659, 784, 1047, 1318];
    notes.forEach((freq, i) => {
      this._createOsc('sine', freq, 0.1, i * 0.1, 0.6);
      this._createOsc('triangle', freq * 2, 0.04, i * 0.1 + 0.03, 0.5);
    });
  }

  _synthIce() {
    // 冰晶碎裂
    for (let i = 0; i < 6; i++) {
      this._createOsc('sine', 2000 + Math.random() * 4000, 0.06, i * 0.06, 0.08);
    }
    this._createOsc('triangle', 400, 0.1, 0, 0.3);
  }

  _synthEarth() {
    // 地面震动
    this._createOsc('sine', 30, 0.35, 0, 0.4);
    this._createNoise(0.3, 0.2, 50);
    for (let i = 0; i < 4; i++) {
      this._createOsc('triangle', 60, 0.1, i * 0.2, 0.12);
    }
  }

  // ── 战斗状态音效 ──

  _synthEncounter() {
    // 警报感 + 暗影声
    this._createNoise(0.2, 0.15, 600);
    this._createOsc('square', 400, 0.12, 0, 0.08);
    this._createOsc('square', 300, 0.1, 0.08, 0.12);
    this._createOsc('sine', 80, 0.2, 0, 0.25);
  }

  _synthDefeat() {
    // 沉重失败
    this._createNoise(0.4, 0.2, 100);
    this._createOsc('sawtooth', 200, 0.2, 0, 0.4);
    this._createOsc('sine', 40, 0.3, 0.1, 0.6);
  }

  _synthCombo() {
    this._createOsc('sine', 600, 0.08, 0, 0.08);
    this._createOsc('triangle', 900, 0.05, 0.03, 0.06);
  }

  /** 连击递进音效——combo 越高音调越高 */
  playComboSFX(count) {
    if (!this.enabled || !this.ctx) return;
    this.resume();
    // 基础音高 C5→每级+1半音
    const baseFreq = 523;
    const semitone = Math.pow(2, 1/12);
    const pitch = baseFreq * Math.pow(semitone, Math.min(count - 1, 12));
    const volume = 0.06 + Math.min(count - 1, 7) * 0.01;
    this._createOsc('triangle', pitch, volume, 0, 0.08);
    this._createOsc('sine', pitch * 1.5, volume * 0.6, 0.02, 0.06);
    // combo >= 5: 加低频重击
    if (count >= 5) {
      this._createOsc('sine', 80, 0.12, 0, 0.1);
    }
    // combo >= 7: 加金属泛音
    if (count >= 7) {
      this._createOsc('square', pitch * 2, 0.04, 0, 0.04);
    }
  }

  /** 连击断——连击数越高碎得越狠 */
  playComboBreak(count) {
    if (!this.enabled || !this.ctx) return;
    this.resume();
    this._synthComboBreak(Math.max(1, count));
  }

  // ── 技能按名称 ──

  _synthSkillByName(name) {
    switch (name) {
      case 'power_strike':
      case 'PowerStrike':
        this._synthSlash();
        this._createOsc('sine', 80, 0.3, 0.05, 0.15);
        break;
      case 'whirlwind_slash':
      case 'WhirlwindSlash':
        this._synthSlash();
        setTimeout(() => { if (this.ctx) this._synthSlash(); }, 80);
        setTimeout(() => { if (this.ctx) this._synthSlash(); }, 160);
        break;
      case 'battle_cry':
      case 'BattleCry':
        this._createNoise(0.3, 0.3, 200);
        this._createOsc('sawtooth', 150, 0.25, 0, 0.25);
        break;
      case 'last_stand':
      case 'LastStand':
        this._synthHeroBlade();
        break;
      case 'dragon_qi':
      case 'DragonQiSlash':
        this._synthSlash();
        this._synthDragonAttack();
        break;
      case 'dragon_breath':
      case 'DragonBreathSlash':
        this._synthSlash();
        this._synthFireAttack();
        break;
      case 'blade_guard':
      case 'BladeGuard':
        this._synthBlock();
        for (let i = 0; i < 3; i++) {
          this._createOsc('sine', 600 + i * 200, 0.06, i * 0.1, 0.3);
        }
        break;
      case 'dawn_blade':
      case 'DawnBladeLight':
        this._synthHeroBlade();
        this._createOsc('sine', 1047, 0.1, 0.3, 0.6);
        this._createOsc('sine', 1318, 0.06, 0.4, 0.5);
        break;
      default:
        this._synthSkill();
    }
  }

  // ── UI 音效 ──

  _synthUIHover() {
    this._createOsc('sine', 1000, 0.04, 0, 0.04);
  }

  _synthUIConfirm() {
    this._createOsc('sine', 880, 0.08, 0, 0.06);
    this._createOsc('sine', 1100, 0.05, 0.04, 0.06);
  }

  _synthUICancel() {
    this._createOsc('sine', 500, 0.06, 0, 0.06);
    this._createOsc('sine', 400, 0.04, 0.04, 0.05);
  }

  _synthUIMenuOpen() {
    // 羊皮纸展开
    this._createNoise(0.1, 0.06, 3000);
    this._createOsc('sine', 600, 0.06, 0, 0.15);
    this._createOsc('sine', 800, 0.04, 0.05, 0.1);
  }

  _synthUIMenuClose() {
    this._createNoise(0.08, 0.05, 3000);
    this._createOsc('sine', 700, 0.05, 0, 0.1);
  }

  _synthUIItemGet() {
    const notes = [523, 659, 784];
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.1, i * 0.06, 0.3);
    });
  }

  _synthUIGoldGet() {
    for (let i = 0; i < 5; i++) {
      this._createOsc('sine', 2000 + Math.random() * 1000, 0.04, i * 0.04, 0.05);
    }
  }

  _synthAchievement() {
    // 辉煌号角
    const notes = [392, 523, 659, 784, 1047];
    notes.forEach((freq, i) => {
      this._createOsc('triangle', freq, 0.12, i * 0.12, 0.5);
      this._createOsc('sine', freq * 2, 0.04, i * 0.12 + 0.03, 0.4);
    });
    // 超时后自动降低音乐避让（模拟Ducking）
    this._duckMusic(0.5, 0.8);
  }

  // ═══════════════════════════════════════════════
  // 内存管理
  // ═══════════════════════════════════════════════

  _periodicCleanup() {
    if (this._bgmNodes.length > 50) {
      // 修剪超过50个节点的旧BGM节点（跳过持续音节点，否则会杀掉 Bass/Pad 底噪）
      const sustained = this._bgmNodes.filter(n => n._sustained);
      const transient = this._bgmNodes.filter(n => !n._sustained);
      const toRemove = transient.splice(0, Math.max(0, transient.length - 50));
      this._bgmNodes = sustained.concat(transient);
      toRemove.forEach(n => {
        try { if (n.oscillator) n.oscillator.stop(); } catch(e) {}
        try { if (n._cleanup) n._cleanup(); } catch(e) {}
        try { n.disconnect(); } catch(e) {}
      });
    }
  }

  _synthUISave() {
    // 羽毛笔书写
    this._createNoise(0.15, 0.05, 5000);
    this._createOsc('sine', 800, 0.05, 0, 0.2);
    this._createOsc('sine', 1000, 0.03, 0.1, 0.15);
  }

  _synthUILoad() {
    // 书页翻动
    this._createNoise(0.1, 0.04, 3000);
    this._createNoise(0.1, 0.04, 3000, 0.08);
  }

  _synthUIWarning() {
    this._createOsc('square', 600, 0.1, 0, 0.08);
    this._createOsc('square', 400, 0.08, 0.1, 0.1);
  }

  _synthUITab() {
    this._createOsc('sine', 1200, 0.03, 0, 0.03);
  }

  // ── 过场/剧情音效 ──

  _synthSwordDraw() {
    this._createNoise(0.2, 0.12, 2000);
    this._createOsc('sawtooth', 1200, 0.1, 0, 0.1);
    this._createOsc('sine', 200, 0.06, 0.05, 0.15);
  }

  _synthMagicBurst() {
    this._createNoise(0.25, 0.3, 800);
    this._createOsc('sawtooth', 300, 0.2, 0, 0.25);
    this._createOsc('sine', 100, 0.15, 0.05, 0.2);
  }

  _synthStoneDoor() {
    this._createOsc('sine', 40, 0.3, 0, 0.5);
    this._createNoise(0.4, 0.15, 100);
  }

  _synthRiftExpand() {
    this._createNoise(0.6, 0.3, 50);
    this._createOsc('sawtooth', 50, 0.4, 0, 0.8);
    this._createOsc('sine', 25, 0.4, 0.2, 0.6);
  }

  _synthHeroBlade() {
    // 英雄之刃共鸣
    this._createNoise(0.3, 0.2, 600);
    this._createOsc('sine', 600, 0.12, 0, 0.35);
    this._createOsc('sine', 800, 0.08, 0.1, 0.3);
    this._createOsc('triangle', 1200, 0.06, 0.2, 0.4);
    setTimeout(() => {
      if (!this.ctx) return;
      this._createOsc('sine', 1047, 0.1, 0, 0.6);
    }, 300);
  }

  // ═══════════════════════════════════════════════
  // BGM 系统 — 程序化生成（无外部音频文件）
  // ═══════════════════════════════════════════════

  /**
   * 播放 BGM（程序化合成）
   * @param {string} bgmKey — bgm_town_ashford / bgm_battle_normal / bgm_zone_forest ...
   */
  playBGM(bgmKey, crossFade = 1.5) {
    if (!this.enabled || !this.ctx || !this.musicEnabled) return;
    this.resume();

    // 如果已经是同一首 BGM 且正在播放，忽略
    if (this._currentBgmKey === bgmKey && this._bgmNodes.length > 0) return;

    const oldNodes = this._bgmNodes;
    this._bgmNodes = [];
    clearTimeout(this._bgmTimeout);
    this._currentBgmKey = bgmKey;

    if (oldNodes.length > 0) {
      // 立即停止旧振荡器 + 淡出
      oldNodes.forEach(n => {
        try {
          if (n.oscillator) { n.oscillator.stop(); n.oscillator.disconnect(); }
          if (n.source) { n.source.stop(); n.source.disconnect(); }
          try { n.disconnect(); } catch(e) {}
        } catch(e) {}
      });
    }

    // 根据 key 选择不同的生成器
    switch (bgmKey) {
      case 'bgm_title':
        this._startBgmGenerative('heroic_mystery', true); break;
      case 'bgm_town_ashford':
        this._startBgmGenerative('warm_village', true); break;
      case 'bgm_town_boulder':
        this._startBgmGenerative('lively_town', true); break;
      case 'bgm_town_luminara':
        this._startBgmGenerative('majestic_city', true); break;
      case 'bgm_town_capital':
        this._startBgmGenerative('grand_palace', true); break;
      case 'bgm_zone_forest':
        this._startBgmGenerative('mystery_forest', true); break;
      case 'bgm_zone_cavern':
        this._startBgmGenerative('dark_cave', true); break;
      case 'bgm_zone_mines':
        this._startBgmGenerative('industrial_tension', true); break;
      case 'bgm_zone_plains':
        this._startBgmGenerative('open_fields', true); break;
      case 'bgm_zone_ruins':
        this._startBgmGenerative('ancient_ruins', true); break;
      case 'bgm_zone_underground':
        this._startBgmGenerative('dark_cave', true); break;
      case 'bgm_zone_peak':
        this._startBgmGenerative('epic_final', true); break;
      case 'bgm_battle_normal':
        this._startBgmGenerative('battle_driven', true); break;
      case 'bgm_battle_boss':
        this._startBgmGenerative('boss_intense', true); break;
      case 'bgm_battle_final':
        this._startBgmGenerative('final_battle', true); break;
      case 'bgm_story_sacrifice':
        this._startBgmGenerative('piano_sad', false); break;
      case 'bgm_story_revelation':
        this._startBgmGenerative('tension_reveal', false); break;
      default:
        this._startBgmGenerative('warm_village', true);
    }
  }

  /** 停止 BGM */
  stopBGM(fadeOut = 1.0) {
    if (this._bgmNodes.length > 0) {
      // 调用节点的清理回调（如 drift interval）
      this._bgmNodes.forEach(n => {
        if (n._cleanup) n._cleanup();
      });
      this._fadeOutNodes(this._bgmNodes, fadeOut);
      this._bgmNodes = [];
    }
    clearTimeout(this._bgmTimeout);
    this._currentBgmKey = null;
  }

  _fadeOutNodes(nodes, dur) {
    if (!this.ctx) return;
    const t = this.ctx.currentTime;
    nodes.forEach(g => {
      try {
        if (!g.gain || g.gain.value === undefined) return;
        g.gain.cancelScheduledValues(t);
        g.gain.setValueAtTime(g.gain.value || 0.01, t);
        g.gain.linearRampToValueAtTime(0.0001, t + dur);
        setTimeout(() => {
          try { if (g.gain) g.gain.value = 0; } catch(e) {}
          try { g.disconnect(); } catch(e) {}
          try { if (g.gain) g.gain.disconnect(); } catch(e) {}
        }, dur * 1000 + 200);
      } catch(e) {}
    });
    // 强制停止所有关联的 oscillator/buffer source（含 {gain, oscillator} 包装节点）
    nodes.forEach(n => {
      try {
        if (n.oscillator) { n.oscillator.stop(); n.oscillator.disconnect(); }
        if (n.source) { n.source.stop(); n.source.disconnect(); }
        if (n._cleanup) n._cleanup(); // 清理漂移定时器等附属资源
      } catch(e) {}
    });
  }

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
  }

  // ── 心跳系统（低血量反馈）──

  _startHeartbeat() {
    if (this._heartbeating || !this.ctx || !this._heartbeatGain) return;
    this._heartbeating = true;
    this._heartbeatGain.gain.setValueAtTime(0.35, this.ctx.currentTime);
    this._scheduleHeartbeat();
  }

  _stopHeartbeat() {
    this._heartbeating = false;
    clearTimeout(this._heartbeatTimer);
    if (this._heartbeatGain && this.ctx) {
      this._heartbeatGain.gain.linearRampToValueAtTime(0, this.ctx.currentTime + 0.3);
    }
  }

  _scheduleHeartbeat() {
    if (!this._heartbeating || !this.ctx) return;
    const p = this._params.playerHealth;
    // 血量越低跳越快：0.3→1200ms, 0.05→500ms
    const interval = 500 + (Math.max(0.05, p)) * 2500;
    this._playHeartbeatPulse();
    this._heartbeatTimer = setTimeout(() => this._scheduleHeartbeat(), interval);
  }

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
  }

  // ── 自适应参数 ──

  setParam(name, value) {
    this._params[name] = value;
    this._applyAdaptiveParams();
  }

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

  /** 设置混响类型（用延迟网络模拟） */
  setReverb(type) {
    if (!this.ctx) return;
    // 简单实现：调整主环境的低通滤波模拟空间感
    if (!this._reverbFilter) {
      this._reverbFilter = this.ctx.createBiquadFilter();
      this._reverbFilter.type = 'lowpass';
      this._reverbFilter.Q.value = 0.7;
      this.ambienceGain.disconnect();
      this.ambienceGain.connect(this._reverbFilter);
      this._reverbFilter.connect(this.masterGain);
    }

    const reverbMap = {
      outdoor:   15000,  // 几乎不过滤
      indoor:    5000,   // 轻微衰减
      hall:      3000,   // 中低频
      cave:      1500,   // 低频为主
      ruins:     1200,
      peak:      800,    // 极低
      none:      20000   // 关闭
    };
    const cutoff = reverbMap[type] || 15000;
    this._reverbFilter.frequency.setValueAtTime(cutoff, this.ctx.currentTime);
  }

  // ═══════════════════════════════════════════════
  // Ducking / Sidechain
  // ═══════════════════════════════════════════════

  _duckMusic(reduction = 0.4, dur = 0.5) {
    if (!this.ctx || !this.musicGain) return;
    const t = this.ctx.currentTime;
    const targetVol = this.musicVolume * (1 - reduction);
    this.musicGain.gain.setValueAtTime(this.musicGain.gain.value, t);
    this.musicGain.gain.linearRampToValueAtTime(targetVol, t + 0.05);
    setTimeout(() => {
      if (!this.ctx || !this.musicGain) return;
      const t2 = this.ctx.currentTime;
      this.musicGain.gain.linearRampToValueAtTime(this.musicVolume, t2 + dur);
    }, dur * 1000 + 100);
  }

  // ═══════════════════════════════════════════════
  // 音量控制
  // ═══════════════════════════════════════════════

  setMasterVolume(vol) {
    if (this.masterGain) this.masterGain.gain.value = Math.max(0, Math.min(1, vol));
  }

  setMusicVolume(vol) {
    this.musicVolume = Math.max(0, Math.min(1, vol));
    if (this.musicGain) this.musicGain.gain.value = this.musicVolume;
  }

  setSfxVolume(vol) {
    this.sfxVolume = Math.max(0, Math.min(1, vol));
    if (this.sfxGain) this.sfxGain.gain.value = this.sfxVolume;
  }

  setAmbienceVolume(vol) {
    this.ambienceVolume = Math.max(0, Math.min(1, vol));
    if (this.ambienceGain) this.ambienceGain.gain.value = this.ambienceVolume;
  }

  toggleMusic() {
    this.musicEnabled = !this.musicEnabled;
    if (this.musicGain) this.musicGain.gain.value = this.musicEnabled ? this.musicVolume : 0;
    return this.musicEnabled;
  }

  toggleSfx() {
    this.enabled = !this.enabled;
    return this.enabled;
  }

  getParams() { return { ...this._params }; }

  // ═══════════════════════════════════════════════
  // 销毁
  // ═══════════════════════════════════════════════

  destroy() {
    this.stopBGM(0.01);
    this.stopAmbience();
    clearTimeout(this._bgmTimeout);
    this._bgmNodes = [];
    this._ambienceNodes = [];

    // 断开所有增益节点
    [this.sfxGain, this.musicGain, this.ambienceGain, this._reverbSend, this._reverbFilter]
      .forEach(g => { try { g && g.disconnect(); } catch(e) {} });

    if (this.masterGain) try { this.masterGain.disconnect(); } catch(e) {}
    if (this.ctx) {
      this.ctx.close().catch(() => {});
      this.ctx = null;
    }
    this._initialized = false;
    this._healthLPF = null;
    this._reverbFilter = null;
    this._reverbSend = null;
    this._darkLPF = null;
    this._moodLPF = null;
    this._heartbeatGain = null;
    console.log('[AudioSys] 音频系统已销毁');
  }
}

window.AudioSys = new AudioSystem();
