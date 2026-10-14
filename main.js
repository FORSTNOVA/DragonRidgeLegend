// ═══════════════════════════════════════════════
// 龙脊传说 — Electron 主进程
// ═══════════════════════════════════════════════
const { app, BrowserWindow, ipcMain, dialog } = require('electron');
const path = require('path');
const fs = require('fs');
const { safeJoin, assertSimpleDirName, atomicWriteJson, readJsonWithRecovery } = require('./ipc_utils');

// ── 启动参数 ──────────────────────────────
let safeMode = false;
let debugMode = false;
let testMode = false;

for (const arg of process.argv) {
  if (arg === '--safe-mode') safeMode = true;
  if (arg === '--devtools') debugMode = true;
  if (arg === '--test') testMode = true;
}

// ── 路径工具 ──────────────────────────────
function getDataPath() {
  if (app.isPackaged) {
    return path.join(process.resourcesPath, 'DragonRidgeLegend_Data');
  }
  return path.join(__dirname, 'DragonRidgeLegend_Data');
}

function getUserDataPath() {
  // 使用 AppData 而不是项目目录（模仿鬼谷八荒/觅长生/WulinSH）
  return path.join(app.getPath('userData'));
}

function getSavesPath() {
  // 修复：--test 模式重定向到临时目录——此前测试直接读写真实用户存档，
  // 运行 test.html 会把真实 Slot_1 覆盖并删除（严重数据事故）。
  if (testMode) return path.join(app.getPath('temp'), 'drl_test_saves');
  return path.join(getUserDataPath(), 'Saves');
}

function getGlobalPath() {
  if (testMode) return path.join(app.getPath('temp'), 'drl_test_global');
  return path.join(getUserDataPath(), 'Global');
}

function getModsPath() {
  if (app.isPackaged) {
    return path.join(process.resourcesPath, '..', 'Mods');
  }
  return path.join(__dirname, 'Mods');
}

function getModDocPath() {
  if (app.isPackaged) {
    return path.join(process.resourcesPath, 'Mod');
  }
  return path.join(__dirname, 'Mod');
}

function ensureDir(dirPath) {
  if (!fs.existsSync(dirPath)) {
    fs.mkdirSync(dirPath, { recursive: true });
  }
}

// ── 窗口创建 ──────────────────────────────
let mainWindow = null;

function createWindow() {
  mainWindow = new BrowserWindow({
    width: 820,
    height: 900,
    minWidth: 400,
    minHeight: 600,
    title: '龙脊传说',
    icon: path.join(__dirname, 'build', 'icon.ico'),
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: false
    },
    autoHideMenuBar: true,
    backgroundColor: '#0d0d1a',
    show: false
  });

  mainWindow.loadFile(path.join(__dirname, 'src', testMode ? 'test.html' : 'index.html'));

  mainWindow.once('ready-to-show', () => {
    mainWindow.show();
    if (debugMode) {
      mainWindow.webContents.openDevTools();
    }
  });

  mainWindow.on('closed', () => {
    mainWindow = null;
  });
}

// ── IPC 处理器注册 ─────────────────────────

// 获取启动模式
ipcMain.handle('get-launch-mode', () => {
  // isPackaged：渲染层据此在生产包禁用调试台（--devtools 可解禁）
  return { safeMode, debugMode, isPackaged: app.isPackaged };
});

// 获取应用路径
ipcMain.handle('get-app-path', () => {
  return getDataPath();
});

// 返回项目根目录（__dirname），供前端构建绝对路径
ipcMain.handle('get-root-dir', () => {
  return __dirname;
});

ipcMain.handle('get-userdata-path', () => {
  return getUserDataPath();
});

// ── 配置加载 ──────────────────────────────
ipcMain.handle('load-config', (event, tablePath) => {
  try {
    // P1 修复：路径穿越校验——tablePath 来自渲染层/Mod，'../' 原可逃逸 StreamingAssets
    const baseDir = path.join(getDataPath(), 'StreamingAssets');
    const fullPath = safeJoin(baseDir, tablePath);
    if (!fullPath) return null;
    if (!fs.existsSync(fullPath)) return null;
    const raw = fs.readFileSync(fullPath, 'utf-8');
    return JSON.parse(raw);
  } catch (e) {
    if (debugMode) console.error('[Config Load Error]', tablePath, e.message);
    return null;
  }
});

ipcMain.handle('load-all-configs', () => {
  const configRoot = path.join(getDataPath(), 'StreamingAssets');
  const result = {};
  function scanDir(dir, prefix = '') {
    if (!fs.existsSync(dir)) return;
    const entries = fs.readdirSync(dir, { withFileTypes: true });
    for (const entry of entries) {
      if (entry.isDirectory()) {
        scanDir(path.join(dir, entry.name), prefix + '/' + entry.name);
      } else if (entry.name.endsWith('.json')) {
        const key = prefix + '/' + entry.name;
        try {
          const raw = fs.readFileSync(path.join(dir, entry.name), 'utf-8');
          result[key] = JSON.parse(raw);
        } catch (e) {
          if (debugMode) console.error('[Config Parse Error]', key, e.message);
        }
      }
    }
  }
  scanDir(configRoot);
  return result;
});

// ── 存档系统 ──────────────────────────────
function validateSlot(slot) {
  if (slot === 'auto') return true;
  const num = parseInt(slot);
  return Number.isInteger(num) && num >= 0 && num <= 4;
}

ipcMain.handle('save-game', (event, slot, data) => {
  try {
    if (!validateSlot(slot)) return { success: false, error: 'Invalid slot' };
    const slotDir = path.join(getSavesPath(), slot === 'auto' ? 'AutoSave' : 'Slot_' + slot);
    ensureDir(slotDir);

    // P0 修复：原子写入 + 自动备份。
    // 原先直接 writeFileSync(save.json)，断电/崩溃会截断文件，
    // 且 load-game 的 JSON.parse 失败后 return null → 玩家存档"消失"。
    // 现在：save.json.tmp → 备份上一版到 save.json.bak → rename 原子替换。
    atomicWriteJson(path.join(slotDir, 'save.json'), data);

    // 同时写一份元数据 （用于存档列表展示）
    const meta = {
      timestamp: new Date().toISOString(),
      level: data.hero ? data.hero.level : 1,
      gold: data.hero ? data.hero.gold : 0,
      playTime: data.playTime || 0
    };
    atomicWriteJson(path.join(slotDir, 'metadata.json'), meta, { backup: false });

    return { success: true };
  } catch (e) {
    if (debugMode) console.error('[Save Error]', slot, e.message);
    return { success: false, error: e.message };
  }
});

ipcMain.handle('load-game', (event, slot) => {
  try {
    if (!validateSlot(slot)) return null;
    const slotDir = path.join(getSavesPath(), slot === 'auto' ? 'AutoSave' : 'Slot_' + slot);
    const savePath = path.join(slotDir, 'save.json');

    // P0 修复：带恢复的读取。
    // 主档损坏（JSON 解析失败）时自动回退 save.json.bak；
    // 双双损坏时把主档移到 save.json.corrupt 保留现场，不再静默丢档。
    const result = readJsonWithRecovery(savePath);
    if (!result) return null;
    if (result.recovered) {
      console.warn('[Load] save.json 损坏，已从 save.json.bak 恢复:', slot);
      if (result.data && typeof result.data === 'object') {
        result.data.__recovered = true;
      }
    }
    return result.data;
  } catch (e) {
    if (debugMode) console.error('[Load Error]', slot, e.message);
    return null;
  }
});

ipcMain.handle('list-saves', () => {
  const savesPath = getSavesPath();
  if (!fs.existsSync(savesPath)) return [];
  const entries = fs.readdirSync(savesPath, { withFileTypes: true });
  const saves = [];
  for (const entry of entries) {
    if (entry.isDirectory() && (entry.name.startsWith('Slot_') || entry.name === 'AutoSave')) {
      const slotNum = entry.name === 'AutoSave' ? 0 : parseInt(entry.name.replace('Slot_', '')) || 0;
      const metaPath = path.join(savesPath, entry.name, 'metadata.json');
      let level = '?', playTime = '?';
      if (fs.existsSync(metaPath)) {
        try {
          const meta = JSON.parse(fs.readFileSync(metaPath, 'utf-8'));
          level = meta.level || '?';
          // 修复：playTime 现在为分钟数，格式化为 "Xh Ym"（0 分钟显示 "0m"）
          const mins = parseInt(meta.playTime) || 0;
          playTime = Math.floor(mins / 60) + 'h ' + (mins % 60) + 'm';
        } catch (e) {}
      }
      saves.push({ slot: slotNum, level, playTime });
    }
  }
  return saves;
});

ipcMain.handle('delete-save', (event, slot) => {
  try {
    if (!validateSlot(slot)) return { success: false, error: 'Invalid slot' };
    const slotDir = path.join(getSavesPath(), slot === 'auto' ? 'AutoSave' : 'Slot_' + slot);
    if (fs.existsSync(slotDir)) {
      fs.rmSync(slotDir, { recursive: true, force: true });
    }
    return { success: true };
  } catch (e) {
    return { success: false, error: e.message };
  }
});

// ── 全局数据（跨存档） ──────────────────────
ipcMain.handle('save-global', (event, key, data) => {
  try {
    // P1 修复：key 会拼进文件路径，校验单级名防穿越（如 key = '../evil'）
    if (!assertSimpleDirName(key)) return { success: false, error: 'Invalid key' };
    const globalDir = getGlobalPath();
    ensureDir(globalDir);
    atomicWriteJson(path.join(globalDir, key + '.json'), data, { backup: false });
    return { success: true };
  } catch (e) {
    return { success: false, error: e.message };
  }
});

ipcMain.handle('load-global', (event, key) => {
  try {
    if (!assertSimpleDirName(key)) return null;
    const filePath = path.join(getGlobalPath(), key + '.json');
    if (!fs.existsSync(filePath)) return null;
    return JSON.parse(fs.readFileSync(filePath, 'utf-8'));
  } catch (e) {
    return null;
  }
});

// ── Mod 管理 ──────────────────────────────
ipcMain.handle('list-mods', () => {
  if (safeMode) return [];
  const modsPath = getModsPath();
  if (!fs.existsSync(modsPath)) return [];
  const entries = fs.readdirSync(modsPath, { withFileTypes: true });
  const mods = [];
  for (const entry of entries) {
    if (entry.isDirectory()) {
      const manifestPath = path.join(modsPath, entry.name, 'mod.manifest.json');
      if (fs.existsSync(manifestPath)) {
        try {
          const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf-8'));
          mods.push({ name: entry.name, manifest });
        } catch (e) {
          if (debugMode) console.error('[Mod Manifest Error]', entry.name, e.message);
        }
      }
    }
  }
  return mods;
});

ipcMain.handle('get-mod-config', (event, modName, tablePath) => {
  // P1 修复：modName 防 '../'，tablePath 逃逸校验
  if (!assertSimpleDirName(modName)) return null;
  const baseDir = path.join(getModsPath(), modName, 'config');
  const fullPath = safeJoin(baseDir, tablePath);
  if (!fullPath || !fs.existsSync(fullPath)) return null;
  try {
    return JSON.parse(fs.readFileSync(fullPath, 'utf-8'));
  } catch (e) {
    return null;
  }
});

ipcMain.handle('get-mod-asset-path', (event, modName, assetPath) => {
  if (!assertSimpleDirName(modName)) return null;
  const baseDir = path.join(getModsPath(), modName, 'assets');
  const fullPath = safeJoin(baseDir, assetPath);
  if (fullPath && fs.existsSync(fullPath)) return fullPath;
  return null;
});

ipcMain.handle('get-mod-lua', (event, modName, luaPath) => {
  if (!assertSimpleDirName(modName)) return null;
  const baseDir = path.join(getModsPath(), modName, 'lua');
  const fullPath = safeJoin(baseDir, luaPath);
  if (!fullPath || !fs.existsSync(fullPath)) return null;
  try {
    return fs.readFileSync(fullPath, 'utf-8');
  } catch (e) {
    return null;
  }
});

// ── 应用控制 ──────────────────────────────
ipcMain.handle('quit', () => {
  app.quit();
});

// 修复：设置面板的窗口大小选项此前无任何 IPC → 选择后窗口从不变化。
// 按档位调整 BrowserWindow 实际尺寸，保证任意分辨率下界面都可完整操作。
const WINDOW_SIZES = {
  small:  [520, 720],
  medium: [640, 800],
  large:  [820, 900],
  full:   [960, 1040]
};
ipcMain.handle('set-window-size', (event, size) => {
  const dims = WINDOW_SIZES[size] || WINDOW_SIZES.large;
  if (!mainWindow) return false;
  mainWindow.setSize(dims[0], dims[1], true);
  mainWindow.center();
  return true;
});

// ── 测试报告 ──────────────────────────────
ipcMain.handle('test-report', (event, results) => {
  console.log('=== TEST REPORT ===');
  console.log('Total: ' + results.total + ' Pass: ' + results.pass + ' Fail: ' + results.fail);
  if (results.details) {
    for (const d of results.details) {
      console.log((d.ok ? 'PASS' : 'FAIL') + ': ' + d.msg);
    }
  }
  // Auto-quit after tests
  setTimeout(() => app.quit(), 500);
  return { received: true };
});

// ── 应用生命周期 ──────────────────────────
app.whenReady().then(() => {
  // 确保必要目录存在
  ensureDir(getSavesPath());
  ensureDir(getGlobalPath());
  ensureDir(path.join(getUserDataPath(), 'Logs'));

  createWindow();

  app.on('activate', () => {
    if (BrowserWindow.getAllWindows().length === 0) {
      createWindow();
    }
  });
});

app.on('window-all-closed', () => {
  if (process.platform !== 'darwin') {
    app.quit();
  }
});

app.on('quit', () => {
  // 退出前可做最后自动存档
  if (debugMode) console.log('[App] Quitting...');
});
