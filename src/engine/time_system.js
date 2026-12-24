// time_system.js — 时间推进引擎
// 管理年月周日历，触发季节事件、全局剧情

class TimeSystem {
  constructor() {
    this.monthNames = ['', '一月', '二月', '三月', '四月', '五月', '六月', '七月', '八月', '九月', '十月', '十一月', '十二月'];
    this.seasonMap = {
      3: 'spring', 4: 'spring', 5: 'spring',
      6: 'summer', 7: 'summer', 8: 'summer',
      9: 'autumn', 10: 'autumn', 11: 'autumn',
      12: 'winter', 1: 'winter', 2: 'winter'
    };
  }

  getSeason(month) { return this.seasonMap[month]; }

  getWeekDisplay(schedule) {
    return '第 ' + schedule.year + ' 年 · ' + this.monthNames[schedule.month] + ' · 第 ' + schedule.week + ' 周';
  }

  advanceWeek(schedule) {
    schedule.week++;
    schedule.totalWeeks++;

    if (schedule.week > 4) {
      schedule.week = 1;
      schedule.month++;
      this._onMonthStart(schedule);
    }
    if (schedule.month > 12) {
      schedule.month = 1;
      schedule.year++;
      this._onYearStart(schedule);
    }

    schedule.season = this.getSeason(schedule.month);
    this.refreshActionPoints(schedule);
    schedule.activitiesDone = [];
    schedule.npcInteractWeek = {}; // 每周重置 NPC 互动次数（社交上限）
    return this.checkGlobalEvents(schedule);
  }

  refreshActionPoints(schedule) {
    const base = 10;
    const moodBonus = schedule.mood >= 80 ? 2 : schedule.mood >= 50 ? 0 : -2;
    const fatiguePenalty = Math.floor(schedule.fatigue / 30);
    schedule.actionPoints = Math.max(3, base + moodBonus - fatiguePenalty);
    schedule.patiencePoints = 3;
  }

  _onMonthStart(schedule) {
    schedule.fatigue = Math.max(0, schedule.fatigue - 10);
    schedule.mood = Math.min(100, schedule.mood + 5);
  }

  _onYearStart(schedule) {
    schedule.talentPoints += 2;
  }

  checkGlobalEvents(schedule) {
    var events = [];

    // ── 硬编码事件（向后兼容） ──
    if (schedule.year === 1 && schedule.month === 3 && schedule.week === 2) {
      events.push('event_academy_entrance');
    }
    if (schedule.month === 6 && schedule.week === 2) {
      events.push('event_birthday');
    }
    if (schedule.totalWeeks === 12) {
      events.push('event_first_season_end');
    }
    if (schedule.totalWeeks === 48) {
      events.push('event_first_year_end');
    }

    // ── 考核系统 ──
    var examWeeks = { 4: 'D', 8: 'C', 12: 'B', 16: 'A', 20: 'S' };
    if (examWeeks[schedule.totalWeeks]) {
      events.push('exam_' + examWeeks[schedule.totalWeeks]);
    }

    // ── JSON 配置事件（动态加载，与硬编码合并去重） ──
    if (window.Config) {
      var eventTable = window.Config.getTable('CalendarEvents');
      if (eventTable) {
        var flags = window.Game ? window.Game.storyState : null;
        for (var id in eventTable) {
          var ev = eventTable[id];
          if (!ev || !ev.trigger) continue;
          var t = ev.trigger;
          // 条件匹配
          var match = true;
          if (t.year !== undefined && schedule.year !== t.year) match = false;
          if (t.month !== undefined && schedule.month !== t.month) match = false;
          if (t.week !== undefined && schedule.week !== t.week) match = false;
          if (t.season !== undefined && schedule.season !== t.season) match = false;
          if (t.season !== undefined && t.month === undefined && t.week !== undefined) {
            var seasonFirstMonth = { spring: 3, summer: 6, autumn: 9, winter: 12 };
            if (schedule.month !== seasonFirstMonth[t.season]) match = false;
          }
          if (t.totalWeeks !== undefined && schedule.totalWeeks !== t.totalWeeks) match = false;
          // Flag门控
          if (ev.conditionFlag && flags && !flags[ev.conditionFlag]) match = false;
          // 随机概率
          if (ev.trigger.probability !== undefined && Math.random() > ev.trigger.probability) match = false;

          if (match && !events.includes(ev.key) && !events.includes('event_' + ev.key)) {
            events.push(ev.key);
          }
        }
      }
    }

    return events;
  }
}

DRL.register('TimeSys', new TimeSystem());
