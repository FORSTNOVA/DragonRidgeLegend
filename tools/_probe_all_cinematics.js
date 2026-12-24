// _probe_all_cinematics.js — 验证三个大招的视频演出 + 专属粒子特效都真的触发
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.join(__dirname, '..');
const DATA_PATH = path.join(ROOT, 'DragonRidgeLegend_Data');
const TMP = path.join(os.tmpdir(), 'drl_allcine_' + Date.now());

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

  await run(`(function(){ try { TitleUI.startNewGame(); return 1; } catch(e){ return 'ERR'; } })()`);
  await new Promise(r => setTimeout(r, 700));
  await run(`(function(){ try { DialogUI.closeIntro(); return 1; } catch(e){ return 0; } })()`);
  await new Promise(r => setTimeout(r, 300));

  // 计数粒子发射，确认专属特效真的走了（而非 default）
  const counts = await run(`(function(){
    var emitCalls = [];
    var orig = window.VfxSys.emit.bind(window.VfxSys);
    window.VfxSys.emit = function(t, preset, opts){ emitCalls.push(preset + ':' + ((opts&&opts.count)||0)); return orig(t, preset, opts); };
    window.__emitCalls = emitCalls;
    return 'ok';
  })()`);

  const SKILLS = ['skill_power_strike','skill_whirlwind','skill_battle_cry','skill_last_stand',
    'skill_armor_break','skill_vital_strike','skill_pre_battle_rally','skill_dragon_awakening','skill_legend_strike'];

  console.log('  ═══ 技能特效分派（是否走专属分支而非 default）═══');
  for (const sk of SKILLS) {
    let info;
    try {
      await run(`(function(){
      // 清掉上一轮残留的 video 元素，避免误判
      var old = document.querySelectorAll('video.skill-cinematic');
      for (var i = 0; i < old.length; i++) old[i].parentNode.removeChild(old[i]);
      window.__emitCalls = [];
      var hero = window.Game.hero;
      hero.skills = ['${sk}'];
      var enemy = { hp: 9999, maxHp: 9999, atk: 1, def: 0, row: 'front', key: 'test' };
      window.BattleSys.currentEnemies = [enemy];
      window.BattleSys.inBattle = true;
      window.VfxSys._cinematicPlayed = {};
      window.VfxSys.hitSkill(document.getElementById('scene-area'), '${sk}');
      return 1;
    })()`);
    } catch (e) {
      console.log('  ' + sk.replace('skill_', '').padEnd(22) + ' ★EXCEPTION: ' + String(e.message).slice(0, 160));
      continue;
    }
    await new Promise(r => setTimeout(r, 900));   // 等 video.src 解析并开始加载
    try {
      info = await run(`(function(){
      var v = document.querySelector('video.skill-cinematic');
      return JSON.stringify({
        emits: window.__emitCalls,
        particles: document.querySelectorAll('#vfx-layer > *').length,
        video: v ? (v.src ? v.src.split('/').pop().split('?')[0] : '(src未设)') : null,
        videoReady: v ? v.readyState : null,
        videoErr: v && v.error ? v.error.code : null
      });
    })()`);
    } catch (e) {
      info = '★READ EXCEPTION: ' + String(e.message).slice(0, 140);
    }
    console.log('  ' + sk.replace('skill_', '').padEnd(22) + info);
  }

  console.log('');
  console.log('  ═══ 页面错误 (' + pageErrors.length + ') ═══');
  pageErrors.slice(0, 6).forEach(e => console.log('    ' + e));

  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});
app.on('window-all-closed', () => app.quit());
