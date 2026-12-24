// audio_sfx_bank.js — 音效合成方法库（阶段 2.7 从 audio_system.js 拆出）
// 全部 _synth* 纯合成方法（约 700 行），playSfx 的 if-else 分发与
// playDialogueTone / playComboSFX / playComboBreak 调度方法留在主文件。
// 通过 AudioSys 实例构造器挂回原型（同阶段 1 battle_boss_ai 的模式）。

class _SfxBank {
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
}
// 修复（2026-10-16）：Object.assign 只拷贝「可枚举自有属性」，而 class 方法
// enumerable=false —— 原写法 Object.assign(proto, _SfxBank.prototype) 是静默 no-op，
// 导致 71 个 _synth* 音效方法全部丢失（playSfx 分发时抛 "is not a function"，
// 连锁导致 TitleUI.startNewGame 中断、游戏无法开始）。
// 必须按自有属性名显式复制。
Object.getOwnPropertyNames(_SfxBank.prototype).forEach(function(k) {
  if (k === 'constructor') return;
  window.AudioSys.constructor.prototype[k] = _SfxBank.prototype[k];
});