// _probe_turnbased.js — 在真实游戏里验证回合制改造（阶段3.1）
// 加载 index.html → 开新档 → 进入区域 → 触发战斗 → 采集能量/意图/回合数/战斗时长
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.join(__dirname, '..');
const DATA_PATH = path.join(ROOT, 'DragonRidgeLegend_Data');
const TMP = path.join(os.tmpdir(), 'drl_tbprobe_' + Date.now());

ipcMain.handle('get-launch-mode', () => ({ safeMode: false, debugMode: false, isPackaged: false }));
ipcMain.handle('get-app-path', () => DATA_PATH);
ipcMain.handle('get-root-dir', () => ROOT);
ipcMain.handle('get-userdata-path', () => TMP);
ipcMain.handle('load-config', (e, t) => {
  const f = path.join(DATA_PATH, 'StreamingAssets', t);
  return fs.existsSync(f) ? JSON.parse(fs.readFileSync(f, 'utf-8')) : null;
});
ipcMain.handle('load-all-configs', () => {
  const result = {};
  (function scan(dir, prefix) {
    if (!fs.existsSync(dir)) return;
    for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
      if (ent.isDirectory()) scan(path.join(dir, ent.name), prefix + '/' + ent.name);
      else if (ent.name.endsWith('.json')) {
        try { result[prefix + '/' + ent.name] = JSON.parse(fs.readFileSync(path.join(dir, ent.name), 'utf-8')); } catch (e) {}
      }
    }
  })(path.join(DATA_PATH, 'StreamingAssets'), '');
  return result;
});
ipcMain.handle('list-mods', () => []);
ipcMain.handle('get-mod-config', () => null);
ipcMain.handle('get-mod-asset-path', () => null);
ipcMain.handle('get-mod-lua', () => null);
ipcMain.handle('set-window-size', () => true);
ipcMain.handle('quit', () => { app.quit(); });
ipcMain.handle('save-game', () => ({ success: true }));
ipcMain.handle('load-game', () => null);
ipcMain.handle('list-saves', () => []);
ipcMain.handle('delete-save', () => ({ success: true }));
ipcMain.handle('save-global', () => ({ success: true }));
ipcMain.handle('load-global', () => null);

const pageErrors = [];
setTimeout(() => { console.error('PROBE WATCHDOG'); process.exit(2); }, 120000);

app.whenReady().then(async () => {
  const win = new BrowserWindow({
    width: 1280, height: 800, show: false,
    webPreferences: { preload: path.join(ROOT, 'preload.js'), contextIsolation: true, nodeIntegration: false, sandbox: false }
  });
  win.webContents.on('console-message', (e, level, message, line, sourceId) => {
    if (level >= 3 && message.indexOf('[DRL]') === -1 && message.indexOf('Content-Security-Policy') === -1) {
      pageErrors.push(String(sourceId).split('/').pop() + ':' + line + ' ' + message.slice(0, 160));
    }
  });

  await win.loadFile(path.join(ROOT, 'src', 'index.html'));
  await new Promise(r => setTimeout(r, 2500));
  const run = (c) => win.webContents.executeJavaScript(c, true);

  // 开新档
  await run(`(function(){ try { TitleUI.startNewGame(); return 1; } catch(e){ return 'ERR:'+e.message; } })()`);
  await new Promise(r => setTimeout(r, 800));
  await run(`(function(){ try { DialogUI.closeIntro(); return 1; } catch(e){ return 0; } })()`);
  await new Promise(r => setTimeout(r, 400));

  // 给英雄等级与技能（Lv12 解锁终结技）
  const setup = await run(`(function(){
    var h = window.Game.hero;
    h.level = 14; h.xp = 0;
    h.skills = ['skill_power_strike','skill_whirlwind','skill_battle_cry','skill_last_stand','skill_legend_strike'];
    h.passives = []; h.talents = [];
    window.LevelSys.recalcCombatStats(h);
    h.hp = h.maxHp;
    return JSON.stringify({lvl:h.level, atk:h.baseAtk, maxHp:h.maxHp, skills:h.skills.length});
  })()`);
  console.log('  英雄准备: ' + setup);

  // 启动一场战斗
  const started = await run(`(function(){
    try {
      var r = window.BattleSys.startEncounter(0, 'boulder_mines', 'boulder');
      return r ? ('OK enemies=' + window.BattleSys.currentEnemies.length + ' energy=' + window.BattleSys.getEnergy()) : 'NULL';
    } catch(e) { return 'ERR:' + e.message; }
  })()`);
  console.log('  战斗启动: ' + started);
  await new Promise(r => setTimeout(r, 600));

  // 真实游戏流程由 zone_ui 调用 BattleUI.render() 渲染战斗界面
  // 注意：BattleUI 是顶层 const（非 window 属性），必须用裸引用
  const rendered = await run(`(function(){
    try { BattleUI.render(); return 'OK'; } catch(e) { return 'ERR:' + e.message; }
  })()`);
  console.log('  BattleUI.render(): ' + rendered);
  await new Promise(r => setTimeout(r, 400));

  // 检查 UI 是否渲染出能量条与意图
  const ui = await run(`JSON.stringify({
    energyBar: !!document.querySelector('.battle-energy-bar'),
    energyFillW: (document.querySelector('.battle-energy-fill')||{}).style ? document.querySelector('.battle-energy-fill').style.width : null,
    turnLabel: (document.querySelector('.battle-turn-count')||{}).textContent || null,
    intentCount: document.querySelectorAll('.enemy-intent').length,
    intentText: Array.from(document.querySelectorAll('.enemy-intent')).map(function(e){return e.textContent.trim();}),
    ultBtn: !!document.querySelector('.skill-btn.is-ultimate')
  })`);
  console.log('  UI 元素: ' + ui);

  // 模拟完整战斗：每回合普攻，记录回合数与技能使用
  const sim = await run(`(function(){
    var bs = window.BattleSys, hero = window.Game.hero;
    var turns = 0, skillUses = 0, skillLog = [];
    while (bs.getAllAlive().length > 0 && turns < 40) {
      turns++;
      bs.turnCount = turns;
      bs.refreshEnemyIntents();
      var used = false;
      for (var i = 0; i < hero.skills.length; i++) {
        var sk = hero.skills[i];
        var c = window.SkillSys.canUse(sk, hero, bs.currentEnemy);
        if (c.ok) {
          var r = window.SkillSys.execute(sk, hero, bs.currentEnemy, 0);
          skillUses++; skillLog.push(sk + '@T' + turns + '(E' + bs.getEnergy() + ')');
          used = true; break;
        }
      }
      if (!used) {
        var ar = bs.playerAttack(hero, 0);
        if (ar && ar.enemyDead) break;
      }
      if (bs.currentEnemies[0].hp <= 0) break;
      bs.enemyTurn(hero);
      if (hero.hp <= 0) break;
    }
    return JSON.stringify({
      turns: turns, skillUses: skillUses, skillLog: skillLog,
      heroHp: hero.hp, enemyHp: bs.currentEnemies[0] ? bs.currentEnemies[0].hp : 0,
      enemyMax: bs.currentEnemies[0] ? bs.currentEnemies[0].maxHp : 0,
      finalEnergy: bs.getEnergy()
    });
  })()`);
  console.log('  模拟战斗: ' + sim);

  // 终结技单独验证
  const ult = await run(`(function(){
    var bs = window.BattleSys, hero = window.Game.hero;
    bs.heroEnergy = 100;
    var before = bs.getEnergy();
    var c = window.SkillSys.canUse('skill_legend_strike', hero, bs.currentEnemy);
    if (!c.ok) return 'canUse拒绝: ' + c.reason;
    var r = window.SkillSys.execute('skill_legend_strike', hero, bs.currentEnemy, 0);
    return '能量 ' + before + ' → ' + bs.getEnergy() + '  伤害=' + (r && r.dmg);
  })()`);
  console.log('  终结技: ' + ult);

  console.log('');
  console.log('  页面错误 (' + pageErrors.length + '):');
  pageErrors.slice(0, 8).forEach(e => console.log('    ' + e));

  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});
app.on('window-all-closed', () => app.quit());
