// tools/_build.js — 打包构建包装器
// 解决的问题（2026-10-20 实测）：
//   electron-builder 打包时需要从 GitHub 下载两类工具二进制：
//     1) Electron 发行包        → 已用 package.json 的 electronDist 指向本地 dist 解决（零下载）
//     2) winCodeSign / nsis 等    → 仍走 GitHub，网络抖动时直接构建失败
//        典型报错：dial tcp 20.205.243.166:443: connectex: A connection attempt failed ...
//
// 本脚本：
//   1) 预设国内镜像（ELECTRON_MIRROR / ELECTRON_BUILDER_BINARIES_MIRROR），
//      官方源不可达时自动回退
//   2) 构建失败且错误含网络下载特征时自动重试（最多 N 次，指数退避）
//   3) 打印清晰的失败原因（区分"网络下载失败"与"配置/代码错误"）
//
// 用法：node tools/_build.js --win portable
//       node tools/_build.js --win            （portable + nsis 双目标）

const { spawnSync } = require('child_process');
const path = require('path');
const fs = require('fs');

const ROOT = path.join(__dirname, '..');
const args = process.argv.slice(2);
if (args.length === 0) {
  console.error('用法: node tools/_build.js --win [portable|nsis]');
  process.exit(1);
}

// 国内镜像（npmmirror）。官方源优先，失败时手动改用镜像重试。
const MIRRORS = {
  ELECTRON_MIRROR: 'https://npmmirror.com/mirrors/electron/',
  ELECTRON_BUILDER_BINARIES_MIRROR: 'https://npmmirror.com/mirrors/electron-builder-binaries/'
};

const MAX_RETRY = 3;
const NETWORK_ERR = /connectex|ETIMEDOUT|ECONNRESET|ENOTFOUND|EAI_AGAIN|socket hang up|read ECONNRESET|context deadline|network is unreachable|Get "https:\/\/github/i;

/**
 * 探测系统代理并注入 http_proxy/https_proxy。
 *
 * 根因（2026-10-20 实测）：Windows 系统代理已开启（如 127.0.0.1:60658 的本地代理），
 * 但 http_proxy/https_proxy 环境变量未设置。electron-builder 内部的 Go 下载器
 * （app-builder.exe）走 net/http 默认的 ProxyFromEnvironment —— 只认环境变量，
 * **不读 Windows 的 Internet Settings**，于是直连 GitHub 超时：
 *   "dial tcp 20.205.243.166:443: connectex: A connection attempt failed ..."
 * 而 PowerShell 的 Invoke-WebRequest 会自动使用系统代理，所以手工探测下载源是通的。
 *
 * 覆盖优先级：DRL_BUILD_PROXY > 已有 http_proxy/https_proxy > 系统代理设置
 */
function detectSystemProxy() {
  if (process.env.DRL_BUILD_PROXY) return process.env.DRL_BUILD_PROXY;
  if (process.env.https_proxy || process.env.HTTPS_PROXY) return null; // 用户已配好，不动
  try {
    const { execFileSync } = require('child_process');
    const out = execFileSync('reg', ['query',
      'HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings',
      '/v', 'ProxyServer'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
    const m = out.match(/ProxyServer\s+REG_SZ\s+(.+)/);
    if (!m) return null;
    const raw = m[1].trim();
    // 形式一： "http=1.2.3.4:7890;https=1.2.3.4:7890"   形式二： "1.2.3.4:7890"
    let hostPort = raw;
    if (raw.includes('=')) {
      const pairs = {};
      for (const seg of raw.split(';')) {
        const i = seg.indexOf('=');
        if (i > 0) pairs[seg.slice(0, i).trim().toLowerCase()] = seg.slice(i + 1).trim();
      }
      hostPort = pairs.https || pairs.http || pairs.all || '';
    }
    if (!hostPort) return null;
    return /^https?:\/\//i.test(hostPort) ? hostPort : 'http://' + hostPort;
  } catch (e) {
    return null; // 非 Windows 或无代理
  }
}

function buildEnv(useMirror) {
  const env = { ...process.env };
  if (useMirror) {
    for (const [k, v] of Object.entries(MIRRORS)) {
      // 允许外部显式覆盖
      if (!process.env[k]) env[k] = v;
    }
  }
  // 注入系统代理（Go 下载器只认环境变量）
  const proxy = detectSystemProxy();
  if (proxy) {
    env.http_proxy = proxy;
    env.https_proxy = proxy;
    env.HTTP_PROXY = proxy;
    env.HTTPS_PROXY = proxy;
    if (!env.no_proxy) env.no_proxy = 'localhost,127.0.0.1,::1';
  }
  return env;
}

/**
 * 预热 winCodeSign 缓存（解决 Windows 符号链接权限问题）。
 * 详细原理见 tools/_warm_win_codesign.js。
 */
function prepareWinCodeSignCache() {
  try {
    const r = spawnSync(process.execPath, [path.join(__dirname, '_warm_win_codesign.js')], {
      cwd: ROOT, encoding: 'utf8', timeout: 120000
    });
    const out = ((r.stdout || '') + (r.stderr || '')).trim();
    if (out) out.split('\n').forEach(l => console.log('  ' + l));
  } catch (e) {
    console.warn('[build] ⚠ 缓存预热异常：' + e.message);
  }
}

function run(useMirror) {
  const env = buildEnv(useMirror);
  const r = spawnSync('npx.cmd', ['electron-builder', ...args], {
    cwd: ROOT, encoding: 'utf8', timeout: 900000, env, shell: true
  });
  const out = ((r.stdout || '') + (r.stderr || '')).trim();
  return { status: r.status, out };
}

let attempt = 0;
let last = null;

// 构建前预热 winCodeSign 缓存（幂等：已存在则跳过）
prepareWinCodeSignCache();

while (attempt < MAX_RETRY) {
  attempt++;
  const useMirror = attempt > 1;   // 首次走官方源，失败后切镜像
  console.log('─'.repeat(60));
  console.log(`[build] 第 ${attempt}/${MAX_RETRY} 次尝试${useMirror ? '（使用国内镜像）' : '（官方源）'}`);
  console.log('─'.repeat(60));

  last = run(useMirror);
  const lines = last.out.split('\n');
  for (const l of lines) {
    if (/packaging|copying|building|⨯|error|artifact|blockmap|skipped|completed|warning/i.test(l)) {
      console.log('  ' + l.trim());
    }
  }

  if (last.status === 0) {
    console.log('');
    console.log('[build] ✅ 构建成功');
    process.exit(0);
  }

  const isNetwork = NETWORK_ERR.test(last.out);
  if (!isNetwork) {
    console.log('');
    console.error('[build] ❌ 构建失败（非网络原因，属配置/代码错误，请看上方完整输出）');
    console.error('[build] 完整日志末尾：');
    console.error(lines.slice(-12).join('\n'));
    process.exit(last.status || 1);
  }

  console.log('');
  console.warn(`[build] ⚠ 检测到网络下载失败（${attempt}/${MAX_RETRY}），${attempt < MAX_RETRY ? '准备重试' : '已达重试上限'}`);
  if (attempt < MAX_RETRY) {
    const wait = 5000 * attempt;
    console.warn(`[build] 等待 ${wait / 1000}s 后重试${attempt >= 1 ? '（下次将切换国内镜像）' : ''}`);
    // 同步等待（spawnSync 场景下保持简单可靠）
    Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, wait);
  }
}

console.log('');
console.error('[build] ❌ 连续 ' + MAX_RETRY + ' 次因网络失败');
console.error('[build] 可选处理：');
console.error('   1) 检查代理 / 防火墙是否放行 github.com');
console.error('   2) 手动预热缓存后重试（见 ARCHITECTURE.md「打包」）');
console.error('   3) 手动下载后放入 %LOCALAPPDATA%\\electron-builder\\Cache\\');
process.exit(last.status || 1);
