// tools/_probe_cinematic.js — 验证技能演出动画（视频）在真实游戏里能播放
// 流程：加载 index.html → 开新档 → 触发终结技 → 检查 <video> 覆盖层是否出现并播放
const { app, BrowserWindow, ipcMain } = require('electron');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.join(__dirname, '..');
const DATA_PATH = path.join(ROOT, 'DragonRidgeLegend_Data');
const TMP = path.join(os.tmpdir(), 'drl_cinprobe_' + Date.now());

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
      pageErrors.push(String(sourceId).split('/').pop() + ':' + line + ' ' + message.slice(0, 200));
    }
  });

  await win.loadFile(path.join(ROOT, 'src', 'index.html'));
  await new Promise(r => setTimeout(r, 2500));
  const run = (c) => win.webContents.executeJavaScript(c, true);

  await run(`(function(){ try { TitleUI.startNewGame(); return 1; } catch(e){ return 'ERR:'+e.message; } })()`);
  await new Promise(r => setTimeout(r, 700));
  await run(`(function(){ try { DialogUI.closeIntro(); return 1; } catch(e){ return 0; } })()`);
  await new Promise(r => setTimeout(r, 300));

  // 准备：给满能量 + 学终结技 + 开战斗
  const setup = await run(`(function(){
    var h = window.Game.hero;
    h.level = 14; h.skills = ['skill_power_strike','skill_whirlwind','skill_battle_cry','skill_last_stand','skill_legend_strike'];
    window.LevelSys.recalcCombatStats(h);
    h.hp = h.maxHp;
    window.BattleSys.startEncounter(0, 'boulder_mines', 'boulder');
    window.BattleSys.heroEnergy = 100;
    BattleUI.render();
    return 'OK enemies=' + window.BattleSys.currentEnemies.length;
  })()`);
  console.log('  准备: ' + setup);
  await new Promise(r => setTimeout(r, 400));

  // 检查配置读取
  const cfgInfo = await run(`(function(){
    var t = window.Config ? window.Config.getTable('SkillCinematicConfig') : null;
    return JSON.stringify({ hasCfg: !!t, keys: t ? Object.keys(t) : [], entry: t && t.skill_legend_strike ? t.skill_legend_strike.file : null });
  })()`);
  console.log('  配置表: ' + cfgInfo);

  // 触发终结技
  const trig = await run(`(function(){
    window.__vidDiag = [];
    try {
      var orig = window.VfxSys.playSkillCinematic.bind(window.VfxSys);
      var ok = orig('skill_legend_strike');
      var v = document.querySelector('video.skill-cinematic');
      if (v) {
        v.addEventListener('error', function(){
          window.__vidDiag.push('ERROR code=' + (v.error ? v.error.code : '?') + ' msg=' + (v.error ? v.error.message : '?') +
            ' netState=' + v.networkState + ' readyState=' + v.readyState + ' src=' + v.src);
        });
        window.__vidDiag.push('init src=' + v.src);
      } else {
        window.__vidDiag.push('no video element created');
      }
      return 'called=' + ok;
    } catch(e) { return 'ERR:' + e.message; }
  })()`);
  console.log('  触发: ' + trig);
  await new Promise(r => setTimeout(r, 1200));

  const diag = await run(`JSON.stringify(window.__vidDiag)`);
  console.log('  诊断: ' + diag);

  // 检查 <video> 覆盖层
  const vid = await run(`(function(){
    var v = document.querySelector('video.skill-cinematic');
    if (!v) return JSON.stringify({ found: false });
    return JSON.stringify({
      found: true, src: v.src ? v.src.split('/').pop().split('?')[0] : null,
      opacity: v.style.opacity, paused: v.paused,
      readyState: v.readyState, duration: v.duration,
      currentTime: v.currentTime, w: v.videoWidth, h: v.videoHeight,
      error: v.error ? v.error.code : null
    });
  })()`);
  console.log('  video 元素: ' + vid);

  // 等待播放推进
  await new Promise(r => setTimeout(r, 1500));
  const vid2 = await run(`(function(){
    var v = document.querySelector('video.skill-cinematic');
    if (!v) return '已移除(播完)';
    return 'currentTime=' + v.currentTime.toFixed(2) + ' paused=' + v.paused + ' readyState=' + v.readyState;
  })()`);
  console.log('  1.5s 后: ' + vid2);

  // 二次触发应被拒绝（一次战斗只播一次）
  const second = await run(`(function(){
    return 'second=' + window.VfxSys.playSkillCinematic('skill_legend_strike');
  })()`);
  console.log('  二次触发: ' + second);

  // 重置后应可重播
  const reset = await run(`(function(){
    window.VfxSys.resetCinematics();
    return 'afterReset=' + window.VfxSys.playSkillCinematic('skill_legend_strike');
  })()`);
  console.log('  重置后: ' + reset);

  console.log('');
  console.log('  页面错误 (' + pageErrors.length + '):');
  pageErrors.slice(0, 6).forEach(e => console.log('    ' + e));

  win.destroy();
  app.quit();
  setTimeout(() => process.exit(0), 300);
});
app.on('window-all-closed', () => app.quit());
