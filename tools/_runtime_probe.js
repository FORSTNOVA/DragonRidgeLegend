// _runtime_probe.js — 运行时错误探针（诊断工具）
// 用途：真实启动游戏，捕获页面内所有 console 错误与未捕获异常，
//       并主动走一遍主要交互路径（标题→新游戏→城镇→面板→战斗入口）。
// 运行：electron.exe tools\_runtime_probe.js
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.join(__dirname, '..');
const DATA_PATH = path.join(ROOT, 'DragonRidgeLegend_Data');
const TMP = path.join(os.tmpdir(), 'drl_rprobe_' + Date.now());

const pageErrors = [];
const consoleMsgs = [];

// ── IPC 桩（等价 main.js） ──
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

setTimeout(() => { console.error('PROBE WATCHDOG'); process.exit(2); }, 120000);

app.whenReady().then(async () => {
  const win = new BrowserWindow({
    width: 1280, height: 800, show: false,
    webPreferences: {
      preload: path.join(ROOT, 'preload.js'),
      contextIsolation: true, nodeIntegration: false, sandbox: false
    }
  });

  win.webContents.on('console-message', (e, level, message, line, sourceId) => {
    const src = String(sourceId || '').split('/').pop();
    consoleMsgs.push({ level, message, src, line });
  });

  await win.loadFile(path.join(ROOT, 'src', 'index.html'));
  await new Promise(r => setTimeout(r, 2500));
  const run = (c) => win.webContents.executeJavaScript(c, true);

  // 捕获页面内未捕获异常
  await run(`window.__probeErrors=[]; window.addEventListener('error', function(ev){ window.__probeErrors.push('ERROR: '+ev.message+' @'+ev.filename+':'+ev.lineno); }); window.addEventListener('unhandledrejection', function(ev){ window.__probeErrors.push('REJECT: '+(ev.reason&&ev.reason.message||ev.reason)); }); true`);

  const steps = [
    ['newGame', `TitleUI.startNewGame()`],
    ['closeIntro', `DialogUI.closeIntro()`],
    ['scheduleBoard', `TownUI.showScheduleBoard()`],
    ['shop', `ShopUI.show('weapon')`],
    ['equipment', `ShopUI.showEquipment()`],
    ['inn', `ShopUI.showInn()`],
    ['save', `SaveUI.show()`],
    ['achievements', `DialogUI.showAchievements()`],
    ['goddess', `GoddessUI.show()`],
    ['zoneSelect', `ZoneUI.show()`],
    ['townSocial', `TownUI.showCategory('social')`],
    ['npcInteract', `TownUI.showNPCInteractions('npc_elder_allen')`],
    ['endWeekConfirm', `TownUI.confirmEndWeek()`],
    ['storyTrigger', `window.Game.triggerStory('zone_enter|woods|first')`],
    ['questUpdate', `window.Game.updateQuest('quest_forest_continue')`],
    ['travel', `window.Game.travelTo('boulder')`],
    ['levelUp', `window.Game.hero.xp = 99999; window.LevelSys.addXp ? window.LevelSys.addXp(window.Game.hero, 99999) : 0`],
    ['newGamePlus', `DialogUI.newGamePlus ? DialogUI.newGamePlus() : 0`]
  ];

  const stepResults = [];
  for (const [name, code] of steps) {
    const before = pageErrors.length + consoleMsgs.length;
    let r;
    try {
      r = await run(`(function(){ try { ${code}; return 'OK'; } catch(e) { return 'ERR: ' + e.message; } })()`);
    } catch (e) {
      r = 'THREW: ' + e.message;
    }
    await new Promise(res => setTimeout(res, 250));
    const newConsole = consoleMsgs.slice(before).filter(m => m.level >= 3 && m.message.indexOf('[DRL]') === -1);
    stepResults.push({ name, r, consoleErrors: newConsole.map(m => m.src + ':' + m.line + ' ' + m.message.slice(0, 160)) });
  }

  const pageErrs = await run(`window.__probeErrors`);

  console.log('═══ 步骤结果 ═══');
  stepResults.forEach(s => {
    const flag = s.r === 'OK' && s.consoleErrors.length === 0 ? '✅' : '❌';
    console.log(flag + ' ' + s.name + ' → ' + s.r);
    s.consoleErrors.forEach(c => console.log('     [console] ' + c));
  });
  console.log('');
  console.log('═══ 页面未捕获异常 (' + (pageErrs ? pageErrs.length : 0) + ') ═══');
  (pageErrs || []).forEach(e => console.log('  ' + e));
  console.log('');
  console.log('═══ 全部 level>=3 控制台消息 ═══');
  consoleMsgs.filter(m => m.level >= 3).forEach(m => console.log('  [' + m.level + '] ' + m.src + ':' + m.line + '  ' + m.message.slice(0, 200)));

  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});
app.on('window-all-closed', () => app.quit());
