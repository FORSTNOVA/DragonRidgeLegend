// mood_system.js — 心情与疲劳阈值系统
// 5段制 × 2维度 = 25种状态组合，乘法叠加影响属性获取

class MoodSystem {

  // ── 疲劳阈值 ──────────────────────────
  getFatigueTier(fatigue) {
    if (fatigue >= 80) return { tier: 5, key: 'exhausted', label: '体力透支', eff: 0.3, canExplore: false, canTrain: false, color: '#c06060', warning: '必须休息！无法进行任何活动。' };
    if (fatigue >= 60) return { tier: 4, key: 'drained',  label: '精疲力竭', eff: 0.5, canExplore: false, canTrain: true,  color: '#c09060', warning: '疲劳正在累积……无法探索。' };
    if (fatigue >= 40) return { tier: 3, key: 'tired',    label: '疲惫',     eff: 0.8, canExplore: true,  canTrain: true,  color: '#c0b090', warning: null };
    if (fatigue >= 20) return { tier: 2, key: 'weary',    label: '略感疲惫', eff: 1.0, canExplore: true,  canTrain: true,  color: '#90c060', warning: null };
    return                  { tier: 1, key: 'fresh',    label: '精力充沛', eff: 1.2, canExplore: true,  canTrain: true,  color: '#60c060', warning: null };
  }

  // ── 心情阈值 ──────────────────────────
  getMoodTier(mood) {
    if (mood >= 80) return { tier: 5, key: 'elated',    label: '振奋', eff: 1.2, xpMult: 1.2, apBonus: 2,  color: '#60c060' };
    if (mood >= 60) return { tier: 4, key: 'happy',     label: '愉悦', eff: 1.1, xpMult: 1.1, apBonus: 1,  color: '#90c060' };
    if (mood >= 40) return { tier: 3, key: 'calm',      label: '平静', eff: 1.0, xpMult: 1.0, apBonus: 0,  color: '#c0b090' };
    if (mood >= 20) return { tier: 2, key: 'downcast',  label: '消沉', eff: 0.8, xpMult: 0.8, apBonus: -1, color: '#c09060' };
    return                 { tier: 1, key: 'depressed', label: '低落', eff: 0.6, xpMult: 0.6, apBonus: -2, color: '#c06060' };
  }

  // ── 组合效果（向后兼容旧接口） ──────────
  getMoodEffects(schedule) {
    var m = this.getMoodTier(schedule.mood);
    return { xpMultiplier: m.xpMult, apBonus: m.apBonus, label: m.label, color: m.color, tier: m.tier, key: m.key, eff: m.eff };
  }

  getFatigueEffects(schedule) {
    var f = this.getFatigueTier(schedule.fatigue);
    return { canExplore: f.canExplore, canTrain: f.canTrain, label: f.label, warning: f.warning, color: f.color, tier: f.tier, key: f.key, eff: f.eff };
  }

  // ── 属性获取乘数（乘法叠加） ──────────
  getStatGainMultiplier(schedule) {
    var f = this.getFatigueTier(schedule.fatigue);
    var m = this.getMoodTier(schedule.mood);
    return f.eff * m.eff;
  }

  // ── 战斗结果对心情的影响 ──────────────
  onBattleResult(schedule, won, wasBoss) {
    if (won) {
      schedule.mood = Math.min(100, schedule.mood + (wasBoss ? 10 : 3));
    } else {
      schedule.mood = Math.max(0, schedule.mood - 15);
      schedule.darkValue = Math.min(150, (schedule.darkValue || 0) + 5);
    }
    if (window.AudioSys) {
      window.AudioSys.setParam('playerMood', schedule.mood / 100);
      // 暗影值 → 环境危险度（影响环境音暗度）
      window.AudioSys.setParam('environmentDanger', (schedule.darkValue || 0) / 150);
    }
  }

  // ── 事件对心情的影响 ──────────────────
  applyEvent(schedule, eventType) {
    switch (eventType) {
      case 'good_dream':    schedule.mood = Math.min(100, schedule.mood + 10); break;
      case 'bad_dream':     schedule.mood = Math.max(0, schedule.mood - 10); break;
      case 'npc_conflict':  schedule.mood = Math.max(0, schedule.mood - 8); break;
      case 'found_treasure': schedule.mood = Math.min(100, schedule.mood + 5); break;
    }
  }

  // ── 每周自然衰减 ──────────────────────
  applyWeeklyDecay(schedule) {
    schedule.fatigue = Math.max(0, schedule.fatigue - 5);
    // 心情向50回归
    if (schedule.mood > 50) {
      schedule.mood = Math.max(50, schedule.mood - 2);
    } else if (schedule.mood < 50) {
      schedule.mood = Math.min(50, schedule.mood + 2);
    }
  }
}

DRL.register('MoodSys', new MoodSystem());
