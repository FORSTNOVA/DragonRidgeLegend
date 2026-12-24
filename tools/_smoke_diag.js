// _smoke_diag.js — 冒烟挂起根因诊断（临时工具）
// 复现路径：加载 index.html → 捕获页面 console/错误 → 逐步探测 TitleUI.startNewGame
// 运行：electron.exe <本文件>
const { app, BrowserWindow } = require('electron');
const path = require('path');

const ROOT = 'E:\\杂事\\DragonRidgeLegend';
const logs = [];
function log(s) { logs.push(s); console.log(s); }

app.whenReady().then(async () => {
  const win = new BrowserWindow({
    width: 800, height: 900, show: false,
    webPreferences: { contextIsolation: false, nodeIntegration: false, sandbox: false }
  });

  win.webContents.on('console-message', (e, level, message, line, sourceId) => {
    log('[page-console][' + level + '] ' + message + '  @' + String(sourceId).split('/').pop() + ':' + line);
  });

  try {
    await win.loadFile(path.join(ROOT, 'src', 'index.html'));
    log('loadFile OK');
  } catch (e) {
    log('loadFile FAILED: ' + e.message);
  }
  await new Promise(r => setTimeout(r, 3000));

  async function probe(label, code) {
    try {
      const res = await win.webContents.executeJavaScript(code, true);
      log('PROBE ' + label + ' => ' + JSON.stringify(res));
    } catch (e) {
      log('PROBE ' + label + ' !! THREW: ' + e.message);
    }
  }

  await probe('typeof TitleUI', 'typeof TitleUI');
  await probe('typeof TownUI', 'typeof TownUI');
  await probe('typeof Game', 'typeof window.Game');
  await probe('DRL names count', 'window.DRL ? window.DRL.names().length : -1');
  await probe('TitleUI key methods', 'typeof TitleUI !== "undefined" ? Object.keys(TitleUI).slice(0,40) : null');
  await probe('startNewGame typeof', 'typeof TitleUI !== "undefined" ? typeof TitleUI.startNewGame : "NO_TitleUI"');
  // 关键探针：页内 try/catch 捕获真实错误与栈
  await probe('run startNewGame', `(function(){
    try { TitleUI.startNewGame(); return 'OK'; }
    catch(e) { return 'THREW: ' + e.message + ' || stack: ' + String(e.stack||'').split('\\n').slice(0,6).join(' <<< '); }
  })()`);
  await probe('after: game display', `document.getElementById('game').style.display`);
  await probe('after: intro display', `document.getElementById('intro-overlay').style.display`);
  await probe('gameAPI loaded', 'typeof window.gameAPI');

  log('--- diag done ---');
  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});

app.on('window-all-closed', () => app.quit());
