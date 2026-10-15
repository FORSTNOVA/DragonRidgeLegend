// npc_relation_system.js — NPC 关系深度系统

class NPCRelationSystem {
  async init(game) {
    game.npcRelations = game.npcRelations || {};
    const npcTable = window.Config ? window.Config.getTable('NpcConfig') : {};
    for (const npcKey of Object.keys(npcTable)) {
      if (!game.npcRelations[npcKey]) {
        game.npcRelations[npcKey] = {
          affection: 0,
          affinity: 0.0,
          unlockedEvents: [],
          romanceUnlocked: false,
          lastInteractWeek: 0,
          meetCount: 0
        };
      }
    }
    // 旧存档迁移：favor/stage → affection/affinity
    for (const npcKey of Object.keys(game.npcRelations)) {
      const rel = game.npcRelations[npcKey];
      if (rel.affection === undefined) {
        rel.affection = (rel.favor !== undefined) ? Math.min(200, rel.favor * 2) : 0;
        if (rel.favor !== undefined) delete rel.favor;
      }
      if (rel.affinity === undefined) {
        rel.affinity = (rel.stage !== undefined) ? Math.min(5.0, rel.stage) : 0.0;
        if (rel.stage !== undefined) delete rel.stage;
      }
      if (rel.unlockedEvents === undefined) rel.unlockedEvents = [];
      if (rel.romanceUnlocked === undefined) rel.romanceUnlocked = false;
      if (rel.lastInteractWeek === undefined) rel.lastInteractWeek = 0;
      if (rel.meetCount === undefined) rel.meetCount = 0;
    }
  }

  getRelation(npcKey, game) {
    return game.npcRelations[npcKey] || null;
  }

  getAffectionLevel(affection) {
    if (affection >= 100) return { level: 5, title: '灵魂伴侣', color: '#f0c060' };
    if (affection >= 70) return { level: 4, title: '亲密无间', color: '#e0a060' };
    if (affection >= 40) return { level: 3, title: '志同道合', color: '#c0a0f0' };
    if (affection >= 20) return { level: 2, title: '相识相知', color: '#90c0e0' };
    if (affection > 0) return { level: 1, title: '初识', color: '#90c0a0' };
    return { level: 0, title: '陌生', color: '#888' };
  }

  canInteract(npcKey, game) {
    const rel = this.getRelation(npcKey, game);
    if (!rel) return false;
    // 修复：原按 activitiesDone 计数，但其中存的是通用活动 id（不含 npcKey）→ 恒 0 恒 true。
    // 改为按"本周已互动次数"计数（每周由 TimeSys.advanceWeek 重置）。
    var sch = game.scheduleState;
    sch.npcInteractWeek = sch.npcInteractWeek || {};
    var count = sch.npcInteractWeek[npcKey] || 0;
    return count < 2;
  }

  recordInteraction(npcKey, game) {
    if (!game || !game.scheduleState) return;
    var sch = game.scheduleState;
    sch.npcInteractWeek = sch.npcInteractWeek || {};
    sch.npcInteractWeek[npcKey] = (sch.npcInteractWeek[npcKey] || 0) + 1;
  }

  getAvailableInteractions(npcKey, game) {
    const rel = this.getRelation(npcKey, game);
    if (!rel) return [];

    const interactions = [];
    interactions.push({ id: 'act_social_chat', name: '闲聊', costAP: 1, costPatience: 1, unlockAffection: 0 });
    interactions.push({ id: 'act_social_gift', name: '送礼', costAP: 1, costPatience: 1, unlockAffection: 10, requiresItem: true });
    interactions.push({ id: 'act_social_date', name: '邀约', costAP: 2, costPatience: 2, unlockAffection: 20 });
    interactions.push({ id: 'act_social_confide', name: '倾诉心事', costAP: 1, costPatience: 2, unlockAffection: 35 });
    interactions.push({ id: 'act_social_adventure', name: '共同冒险', costAP: 3, costPatience: 1, unlockAffection: 50 });

    return interactions.filter(function(i) { return rel.affection >= i.unlockAffection; });
  }

  checkRelationEvents(npcKey, game) {
    const rel = this.getRelation(npcKey, game);
    if (!rel) return [];
    const events = [];

    if (rel.affection >= 20 && rel.unlockedEvents.indexOf('event_first_memory') === -1) {
      rel.unlockedEvents.push('event_first_memory');
      events.push({ type: 'memory', npcKey: npcKey, text: '你们共同回忆起了第一次相遇的场景……' });
    }
    if (rel.affection >= 50 && rel.unlockedEvents.indexOf('event_confession') === -1) {
      rel.unlockedEvents.push('event_confession');
      events.push({ type: 'confession', npcKey: npcKey, text: '对方似乎有什么话想对你说……' });
    }

    return events;
  }
}

DRL.register('NPCRelSys', new NPCRelationSystem());
