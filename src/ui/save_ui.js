// save_ui.js — 存档管理界面（卡片增强版）

const SaveUI = {
  async show() {
    const hero = window.Game.hero;
    const saves = window.SaveMgr ? await window.SaveMgr.listSaves() : [];
    const preactUI = (window.DRL && window.DRL.PreactUI) || window.PreactUI;
    if (preactUI && window.Renderer && typeof window.Renderer.mountComponent === 'function') {
      const heroTitle = window.LevelSys ? window.LevelSys.getTitleForLevel(hero.level) : '冒险者';
      const vnode = preactUI.h(preactUI.SavePanel, {
        hero: hero,
        heroTitle: heroTitle,
        saves: saves,
        onLoadSlot: function(s) { window.UI.loadSlot(s); },
        onSaveSlot: function(s) { window.UI.saveSlot(s); },
        onDeleteSlot: function(s) { window.UI.deleteSlot(s); },
        onBack: function() { TownUI.show(); }
      });
      if (window.Renderer.mountComponent('💾 存档管理', vnode)) return;
    }
    let html = '<p class="text-center mb-8 text-sm text-warm-dim">选择一个存档槽进行存档或读取</p>';

    // 当前角色信息条
    html += '<div class="flex gap-8 p-8" style="background:#14141e;border:1px solid #f0c060;border-radius:8px;margin-bottom:10px;align-items:center;">';
    html += '<span class="text-lg">⚔</span>';
    html += '<div class="flex-1 text-sm">';
    html += '<b class="text-gold">' + hero.name + '</b> Lv.' + hero.level + ' · ' + (window.LevelSys ? window.LevelSys.getTitleForLevel(hero.level) : '冒险者');
    html += '<br><span class="text-warm-dim text-xs">💰 ' + hero.gold + 'g · ❤ ' + hero.hp + '/' + hero.maxHp + ' · 药水 ×' + hero.potions + '</span>';
    html += '</div></div>';

    // 槽位0 = 自动存档
    const autoSave = saves.find(s => s.slot === 0);
    html += this._buildSlotCard(0, '💾 自动存档', autoSave, false);

    // 槽位1-4 = 手动存档
    for (let i = 1; i <= 4; i++) {
      const saveData = saves.find(s => s.slot === i);
      html += this._buildSlotCard(i, '📁 存档槽 ' + i, saveData, true);
    }

    html += '<div class="text-center mt-10"><button onclick="TownUI.show()">↩ 返回</button></div>';
    window.Renderer.setPanel('💾 存档管理', html);
  },

  _buildSlotCard(slot, label, data, canSave) {
    const isOccupied = !!data;
    const bgColor = isOccupied ? '#1a1a28' : '#12121a';
    const borderColor = isOccupied ? '#3a3528' : '#1a1a20';

    let infoHtml;
    if (isOccupied) {
      const title = data.level ? 'Lv.' + data.level + ' · ' + (data.playTime || '?') : '存档数据';
      infoHtml = '<span class="text-warm">' + title + '</span>';
    } else {
      infoHtml = '<span class="text-italic" style="color:#4a4a5a;">— 空 —</span>';
    }

    return '<div class="flex-between mb-6 p-10" style="background:' + bgColor + ';border:1px solid ' + borderColor + ';border-radius:8px;transition:all 0.2s;">' +
      '<div><b>' + label + '</b><br><small>' + infoHtml + '</small></div>' +
      '<div class="flex gap-4">' +
      (isOccupied ? '<button class="text-xs p-8" onclick="window.UI.loadSlot(' + slot + ')">📂 读取</button> ' +
       '<button class="text-xs p-8" style="background:#3a1a1a;border-color:#6a2a2a;color:#f06060;" onclick="window.UI.deleteSlot(' + slot + ')">🗑</button>' : '') +
      (canSave ? '<button class="text-xs p-8" style="background:#1a2a1a;border-color:#2a5a2a;color:#60c060;" onclick="window.UI.saveSlot(' + slot + ')">💾 保存</button>' : '') +
      '</div></div>';
  },

  async saveSlot(slot) {
    await window.Game.saveGame(slot);
    // 修复：槽位号 off-by-one（手动槽1 显示"槽位2"、自动存档显示"槽位1"）
    window.Game.addLog('💾 游戏已保存到' + (slot === 0 ? '自动存档' : '槽位' + slot), 'heal');
    window.Components.showSaveIndicator();
    if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_save');
    await this.show();
  },

  async loadSlot(slot) {
    const success = await window.Game.loadGame(slot);
    if (success) {
      window.Game.addLog('📂 从' + (slot === 0 ? '自动存档' : '槽位' + slot) + '读取存档成功！', 'heal');
      if (window.AudioSys) window.AudioSys.playSfx('sfx_ui_load');
      window.Renderer.renderStats();
      TownUI.show();
    } else {
      window.Game.addLog('该存档槽为空！', '');
      if (window.AudioSys) window.AudioSys.playSfx('sfx_error');
      await this.show();
    }
  },

  async deleteSlot(slot) {
    await window.SaveMgr.deleteSave(slot);
    // 修复：槽位号 off-by-one
    window.Game.addLog('🗑 ' + (slot === 0 ? '自动存档' : '槽位' + slot) + ' 已删除。', '');
    if (window.AudioSys) window.AudioSys.playSfx('sfx_error');
    await this.show();
  }
};