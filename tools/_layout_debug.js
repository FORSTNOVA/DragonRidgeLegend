// _layout_debug.js — 离屏 dump 400x600 下各区块几何
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
app.whenReady().then(async () => {
  const win = new BrowserWindow({ width: 400, height: 600, show: false,
    webPreferences: { preload: path.join(__dirname, '..', 'preload.js'), contextIsolation: true, nodeIntegration: false, sandbox: false } });
  const DATA = path.join(__dirname, '..', 'DragonRidgeLegend_Data');
  ipcMain.handle('load-all-configs', () => {
    const r = {};
    (function scan(d, p) { if (!fs.existsSync(d)) return; for (const e of fs.readdirSync(d, { withFileTypes: true })) { if (e.isDirectory()) scan(path.join(d, e.name), p + '/' + e.name); else if (e.name.endsWith('.json')) { try { r[p + '/' + e.name] = JSON.parse(fs.readFileSync(path.join(d, e.name), 'utf-8')); } catch (x) {} } } })(path.join(DATA, 'StreamingAssets'), '');
    return r;
  });
  ipcMain.handle('get-root-dir', () => path.join(__dirname, '..'));
  ipcMain.handle('get-launch-mode', () => ({ safeMode: false, debugMode: false }));
  ipcMain.handle('list-mods', () => []);
  ipcMain.handle('get-mod-config', () => null);
  ipcMain.handle('get-mod-asset-path', () => null);
  ipcMain.handle('get-mod-lua', () => null);
  const TMP = path.join(require('os').tmpdir(), 'drl_dbg');
  fs.mkdirSync(path.join(TMP, 'Global'), { recursive: true });
  ipcMain.handle('load-global', () => null);
  ipcMain.handle('save-global', () => ({ success: true }));
  ipcMain.handle('save-game', () => ({ success: true }));
  ipcMain.handle('load-game', () => null);
  ipcMain.handle('list-saves', () => []);
  ipcMain.handle('delete-save', () => ({ success: true }));
  ipcMain.handle('set-window-size', () => true);
  ipcMain.handle('quit', () => app.quit());
  await win.loadFile(path.join(__dirname, '..', 'src', 'index.html'));
  await new Promise(r => setTimeout(r, 3000));
  const run = (c) => win.webContents.executeJavaScript(c, true);
  await run(`TitleUI.startNewGame(); true`);
  await new Promise(r => setTimeout(r, 500));
  await run(`DialogUI.closeIntro(); true`);
  await new Promise(r => setTimeout(r, 300));
  const dump = await run(`JSON.stringify((function(){
    var ids = ['game','top-bar','game-layout','char-card','main-stage','scene-area','dialog-box','dialog-choices','action-bar','log-area'];
    var out = {};
    ids.forEach(function(id){ var el = document.getElementById(id); if(!el) return; var r = el.getBoundingClientRect(); out[id] = {top: Math.round(r.top), bottom: Math.round(r.bottom), h: Math.round(r.height)}; });
    out.innerH = window.innerHeight; out.innerW = window.innerWidth;
    out.gameOverflow = getComputedStyle(document.getElementById('game')).overflowY;
    out.layoutOverflow = getComputedStyle(document.getElementById('game-layout')).overflowY;
    out.actionMaxH = getComputedStyle(document.getElementById('action-bar')).maxHeight;
    out.actionH = getComputedStyle(document.getElementById('action-bar')).height;
    return out;
  })())`);
  console.log(dump);
  win.destroy(); app.quit(); setTimeout(() => process.exit(0), 300);
});
