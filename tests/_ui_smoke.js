// _ui_smoke.js — UI 冒烟测试：离屏加载 index.html，自动遍历全部面板验证无异常、返回键可用
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');

// ── 与 main.js 等价的 IPC 处理器（供冒烟窗口使用；存档写入临时目录） ──
const DATA_PATH = path.join(__dirname, '..', 'DragonRidgeLegend_Data');
const TMP_SAVES = path.join(require('os').tmpdir(), 'drl_smoke_saves');
const TMP_GLOBAL = path.join(require('os').tmpdir(), 'drl_smoke_global');
function ensureDir(d) { if (!fs.existsSync(d)) fs.mkdirSync(d, { recursive: true }); }
ensureDir(TMP_SAVES); ensureDir(TMP_GLOBAL);

ipcMain.handle('get-launch-mode', () => ({ safeMode: false, debugMode: false }));
ipcMain.handle('get-app-path', () => DATA_PATH);
ipcMain.handle('get-root-dir', () => path.join(__dirname, '..'));
ipcMain.handle('get-userdata-path', () => require('os').tmpdir());
ipcMain.handle('load-config', (e, tablePath) => {
  const full = path.join(DATA_PATH, 'StreamingAssets', tablePath);
  return fs.existsSync(full) ? JSON.parse(fs.readFileSync(full, 'utf-8')) : null;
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
function validateSlot(slot) { if (slot === 'auto') return true; const n = parseInt(slot); return Number.isInteger(n) && n >= 0 && n <= 4; }
ipcMain.handle('save-game', (e, slot, data) => {
  if (!validateSlot(slot)) return { success: false };
  const dir = path.join(TMP_SAVES, slot === 'auto' ? 'AutoSave' : 'Slot_' + slot);
  ensureDir(dir);
  fs.writeFileSync(path.join(dir, 'save.json'), JSON.stringify(data));
  fs.writeFileSync(path.join(dir, 'metadata.json'), JSON.stringify({ timestamp: Date.now(), level: data.hero ? data.hero.level : 1, playTime: data.playTime || 0 }));
  return { success: true };
});
ipcMain.handle('load-game', (e, slot) => {
  if (!validateSlot(slot)) return null;
  const p = path.join(TMP_SAVES, slot === 'auto' ? 'AutoSave' : 'Slot_' + slot, 'save.json');
  return fs.existsSync(p) ? JSON.parse(fs.readFileSync(p, 'utf-8')) : null;
});
ipcMain.handle('list-saves', () => {
  if (!fs.existsSync(TMP_SAVES)) return [];
  const saves = [];
  for (const ent of fs.readdirSync(TMP_SAVES, { withFileTypes: true })) {
    if (ent.isDirectory() && (ent.name.startsWith('Slot_') || ent.name === 'AutoSave')) {
      const slotNum = ent.name === 'AutoSave' ? 0 : parseInt(ent.name.replace('Slot_', '')) || 0;
      let level = 1, playTime = 0;
      const mp = path.join(TMP_SAVES, ent.name, 'metadata.json');
      if (fs.existsSync(mp)) { try { const m = JSON.parse(fs.readFileSync(mp, 'utf-8')); level = m.level || 1; playTime = m.playTime || 0; } catch (e) {} }
      saves.push({ slot: slotNum, level, playTime });
    }
  }
  return saves;
});
ipcMain.handle('delete-save', (e, slot) => {
  if (!validateSlot(slot)) return { success: false };
  const dir = path.join(TMP_SAVES, slot === 'auto' ? 'AutoSave' : 'Slot_' + slot);
  if (fs.existsSync(dir)) fs.rmSync(dir, { recursive: true, force: true });
  return { success: true };
});
ipcMain.handle('save-global', (e, key, data) => { fs.writeFileSync(path.join(TMP_GLOBAL, key + '.json'), JSON.stringify(data)); return { success: true }; });
ipcMain.handle('load-global', (e, key) => { const p = path.join(TMP_GLOBAL, key + '.json'); return fs.existsSync(p) ? JSON.parse(fs.readFileSync(p, 'utf-8')) : null; });
ipcMain.handle('list-mods', () => []);
ipcMain.handle('get-mod-config', () => null);
ipcMain.handle('get-mod-asset-path', () => null);
ipcMain.handle('get-mod-lua', () => null);
ipcMain.handle('set-window-size', () => true);
ipcMain.handle('quit', () => { app.quit(); });

// ── 防挂死护栏（2026-10-16）──
// 背景：曾因页面异常（audio 拆分丢失方法 → TitleUI.startNewGame 抛错）导致
// executeJavaScript 返回的 Promise 拒绝无人处理 → 脚本挂死、套件永不完成、
// 且孤儿子进程占住 spawnSync 的输出管道。现在：
//   未处理拒绝 → 立刻失败退出（码 3）；看门狗 → 90s 未完成强制失败退出（码 2）。
process.on('unhandledRejection', (e) => {
  console.error('SMOKE UNHANDLED REJECTION: ' + ((e && e.stack) || e));
  process.exit(3);
});
const WATCHDOG_MS = 90000;
setTimeout(() => {
  console.error('SMOKE WATCHDOG: 超过 ' + (WATCHDOG_MS / 1000) + 's 未完成，强制失败退出');
  process.exit(2);
}, WATCHDOG_MS);

app.whenReady().then(async () => {
  const dims = String(process.argv[2] || '820x900').split('x').map(Number);
  const win = new BrowserWindow({
    width: dims[0] || 820, height: dims[1] || 900, show: false,
    webPreferences: {
      preload: path.join(__dirname, '..', 'preload.js'),
      contextIsolation: true, nodeIntegration: false, sandbox: false,
      backgroundThrottling: false
    }
  });
  const errs = [];
  win.webContents.on('console-message', (e, level, message) => {
    // CSP 安全警告为 Electron 开发期标准提示，非应用错误
    if (level >= 2 && message.indexOf('Content-Security-Policy') === -1
        // [DRL] 兼容期弃用提示（阶段 2.5 有意设计：开发环境每种全局名提示一次，
        // 指引迁移到 window.DRL.X）。属预期输出，冒烟不视其为回归；
        // 阶段 3 全部迁移到 DRL.* 后此白名单应连同提示一起移除。
        && message.indexOf('[DRL]') === -1) errs.push(message.slice(0, 200));
  });
  await win.loadFile(path.join(__dirname, '..', 'src', 'index.html'));
  // 安装错误捕获
  await win.webContents.executeJavaScript(
    `window.__smokeErrors=[]; window.addEventListener('error', function(ev){ window.__smokeErrors.push(String(ev.message)); }); true`, true);
  await new Promise(r => setTimeout(r, 3000));

  const run = (code) => win.webContents.executeJavaScript(code, true);
  const log = (s) => console.log(s);
  let fails = 0;

  log('state1(title/game): ' + await run(`JSON.stringify({title: document.getElementById('title-screen').style.display, game: document.getElementById('game').style.display})`));
  // 启动步骤包页内 try/catch：失败时输出可读原因（而非让 Promise 拒绝挂死脚本）
  const bootRes = await run(`(function(){ try { TitleUI.startNewGame(); return 'OK'; } catch(e) { return 'ERR: ' + e.message; } })()`);
  log('startNewGame: ' + bootRes);
  if (bootRes !== 'OK') { fails++; log('BOOT FAIL(startNewGame)'); }
  await new Promise(r => setTimeout(r, 600));
  log('state2(intro): ' + await run(`document.getElementById('intro-overlay').style.display`));
  const introRes = await run(`(function(){ try { DialogUI.closeIntro(); return 'OK'; } catch(e) { return 'ERR: ' + e.message; } })()`);
  log('closeIntro: ' + introRes);
  if (introRes !== 'OK') { fails++; log('BOOT FAIL(closeIntro)'); }
  await new Promise(r => setTimeout(r, 300));

  const panels = [
    ['公会', `TownUI._showGuildHall()`],
    ['学院', `TownUI._showAcademy()`],
    ['天赋分支', `TownUI._showTalentBranch('str')`],
    ['王宫', `TownUI._showPalace()`],
    ['队伍', `TownUI._showPartyPanel()`],
    ['商店', `ShopUI.show('weapon')`],
    ['装备', `ShopUI.showEquipment()`],
    ['旅店', `ShopUI.showInn()`],
    ['存档', `await SaveUI.show()`],
    ['成就', `DialogUI.showAchievements()`],
    ['女神像', `GoddessUI.show()`],
    ['区域选择', `ZoneUI.show()`],
    ['社交分类', `TownUI.showCategory('social')`],
    ['互动选项', `TownUI.showNPCInteractions('npc_elder_allen')`],
    ['确认结束周', `TownUI.confirmEndWeek()`],
    ['日程板', `TownUI.showScheduleBoard()`]
  ];
  for (const [name, code] of panels) {
    const res = await run(`(async function(){ try { ${code}; return 'OK'; } catch(e){ return 'ERR: ' + e.message; } })()`);
    const panel = await run(`(function(){ var el=document.getElementById('panel-title'); return el ? el.textContent : '?'; })()`);
    log(`[${name}] ${res} | panel="${panel}"`);
    if (res !== 'OK') fails++;
    await new Promise(r => setTimeout(r, 120));
  }
  // 通用返回键：先结束任何进行中的故事，再验证从学院一键回日程板
  await run(`if (window.StoryUI && window.StoryUI._active) window.StoryUI.end(); true`);
  await run(`TownUI._showAcademy(); true`);
  const backRes = await run(`(function(){ try { window.UI.goBack(); return 'OK'; } catch(e){ return 'ERR: ' + e.message; } })()`);
  const backPanel = await run(`document.getElementById('panel-title').textContent`);
  log('goBack from academy: ' + backRes + ' | panel="' + backPanel + '"');
  if (backRes !== 'OK' || backPanel.indexOf('周') === -1) fails++;
  // Esc 键跳过故事
  log('story debug: ' + await run(`JSON.stringify({woodsEntered: window.Game.storyState.woods_entered, inBattle: window.BattleSys.inBattle, active: window.StoryUI._active})`));
  await run(`window.Game.triggerStory('zone_enter|woods|first'); true`);
  await new Promise(r => setTimeout(r, 200));
  const storyActive = await run(`window.StoryUI._active`);
  log('story after trigger: ' + storyActive + ' | node=' + await run(`window.StoryUI._node ? window.StoryUI._node.type + ':' + (window.StoryUI._node.textKey||'') : 'null'`));
  await run(`window.UI.goBack(); window.StoryUI._active`);
  log('story active before/after goBack: ' + storyActive + '/' + await run(`window.StoryUI._active`));
  // 窗口尺寸下拉已接线
  log('window-size-select wired: ' + await run(`(document.getElementById('window-size-select').getAttribute('onchange')||'')`));
  // 布局在不同尺寸下的完整性（用 executeJavaScript 检查 action-bar 是否可滚动可见）
  log('action-bar scrollable: ' + await run(`(function(){ var el=document.getElementById('action-content'); return getComputedStyle(el).overflowY; })()`));
  // 布局完整性：返回键可见、操作栏/对话框在视口内（任何分辨率下可完成全部操作）
  const layout = await run(`JSON.stringify((function(){
    var ab = document.getElementById('action-bar').getBoundingClientRect();
    var bb = document.getElementById('back-btn').getBoundingClientRect();
    return {innerW: window.innerWidth, innerH: window.innerHeight, actionBottom: Math.round(ab.bottom), backVisible: bb.width > 0 && bb.height > 0};
  })())`);
  log('layout@' + dims.join('x') + ': ' + layout);
  const layoutObj = JSON.parse(layout);
  if (!layoutObj.backVisible || layoutObj.actionBottom > layoutObj.innerH + 2) {
    log('LAYOUT FAIL at ' + dims.join('x'));
    fails++;
  }
  const pageErrs = await run(`window.__smokeErrors.length`);
  log('page errors: ' + pageErrs + ' ' + JSON.stringify(await run(`window.__smokeErrors`)));
  fails += pageErrs;
  log('console warnings/errors: ' + errs.length);
  errs.forEach(e => log('  [console] ' + e));
  fails += errs.length;
  log(fails === 0 ? 'SMOKE PASS' : 'SMOKE FAIL: ' + fails);
  win.destroy();
  app.quit();
  setTimeout(() => process.exit(fails === 0 ? 0 : 1), 500);
});
