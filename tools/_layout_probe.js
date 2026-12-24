// _layout_probe.js — 布局几何探针（诊断工具）
// 用途：在指定窗口尺寸下启动游戏，dump 关键元素几何数据，定位溢出源。
// 运行：electron.exe tools\_layout_probe.js 1280x720
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.join(__dirname, '..');
const DATA_PATH = path.join(ROOT, 'DragonRidgeLegend_Data');
const DIMS = String(process.argv[2] || '1280x720').split('x').map(Number);
const TMP = path.join(os.tmpdir(), 'drl_probe_' + Date.now());

// ── 最小 IPC 桩（与 _ui_smoke 等价） ──
ipcMain.handle('get-launch-mode', () => ({ safeMode: false, debugMode: false }));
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

setTimeout(() => { console.error('PROBE WATCHDOG'); process.exit(2); }, 90000);

app.whenReady().then(async () => {
  const win = new BrowserWindow({
    width: DIMS[0], height: DIMS[1], show: false,
    webPreferences: {
      preload: path.join(ROOT, 'preload.js'),
      contextIsolation: true, nodeIntegration: false, sandbox: false
    }
  });

  await win.loadFile(path.join(ROOT, 'src', 'index.html'));
  await new Promise(r => setTimeout(r, 2500));
  const run = (c) => win.webContents.executeJavaScript(c, true);
  await run(`(function(){ try { TitleUI.startNewGame(); } catch(e){} try { DialogUI.closeIntro(); } catch(e){} return true; })()`);
  await new Promise(r => setTimeout(r, 500));
  await run(`(function(){ try { TownUI.showScheduleBoard(); } catch(e){} return true; })()`);
  await new Promise(r => setTimeout(r, 300));

  const dump = await run(`JSON.stringify((function(){
    function rect(sel) {
      var el = document.querySelector(sel);
      if (!el) return null;
      var r = el.getBoundingClientRect();
      var cs = getComputedStyle(el);
      return { top: Math.round(r.top), bottom: Math.round(r.bottom), h: Math.round(r.height),
               minH: cs.minHeight, maxH: cs.maxHeight, overflowY: cs.overflowY, display: cs.display };
    }
    return {
      inner: { w: window.innerWidth, h: window.innerHeight },
      scroll: { body: document.body.scrollHeight, doc: document.documentElement.scrollHeight },
      body: rect('body'),
      game: rect('#game'),
      topBar: rect('#top-bar'),
      layout: rect('#game-layout'),
      mainStage: rect('#main-stage'),
      actionBar: rect('#action-bar'),
      actionContent: rect('#action-content'),
      logArea: rect('#log-area')
    };
  })())`);
  console.log('GEOMETRY ' + DIMS.join('x') + ': ' + dump);
  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});
app.on('window-all-closed', () => app.quit());
