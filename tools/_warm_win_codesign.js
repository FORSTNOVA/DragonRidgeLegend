// tools/_warm_win_codesign.js — 预热 electron-builder 的 winCodeSign 缓存
//
// 解决的问题（2026-10-20 实测）：
//   electron-builder 打包 Windows 目标时需要 winCodeSign-2.6.0.7z 里的
//   rcedit.exe（用于给 exe 换图标/写版本信息）。该压缩包内含 darwin 的
//   .dylib **符号链接**，7za 解压时需真正创建符号链接，而 Windows 未开启
//   开发者模式时普通用户无此权限：
//     "ERROR: Cannot create symbolic link : 客户端没有所需的特权 :
//      ...\winCodeSign\<hash>\darwin\10.12\lib\libcrypto.dylib"
//   7za 因此返回非 0 → app-builder 判定解压失败 → 整个构建失败。
//   （macOS 的 dylib 对 Windows 打包毫无用处，真正需要的只有 rcedit-x64.exe）
//
// 处置：
//   1) 用 7za 解压到缓存目录（符号链接会失败，忽略）
//   2) 把失败的 2 个符号链接用其**目标文件的副本**补齐
//      （libcrypto.dylib ← libcrypto.1.0.0.dylib，libssl.dylib ← libssl.1.0.0.dylib）
//   3) 写 .state 标记（与 electron-builder 自身生成的格式一致）
//   4) 目录名使用 electron-builder 的命名规则 <name>-<version>-<hash8>
//      （见 app-builder-lib/out/binDownload.js: dirName = `${name}-${version}`）
//
// 幂等：已存在且有效则直接返回。

const fs = require('fs');
const path = require('path');
const { spawnSync } = require('child_process');

const ROOT = path.join(__dirname, '..');
const CACHE = path.join(process.env.LOCALAPPDATA || '', 'electron-builder', 'Cache', 'winCodeSign');
const NAME = 'winCodeSign-2.6.0';
const SEVEN_ZIP = path.join(ROOT, 'node_modules', '7zip-bin', 'win', 'x64', '7za.exe');

// 符号链接 → 目标文件（用副本替代）
const LINK_FIXUPS = [
  { link: 'darwin/10.12/lib/libcrypto.dylib', target: 'darwin/10.12/lib/libcrypto.1.0.0.dylib' },
  { link: 'darwin/10.12/lib/libssl.dylib',   target: 'darwin/10.12/lib/libssl.1.0.0.dylib' }
];

function countFiles(dir) {
  const files = [];
  (function walk(d) {
    let entries = [];
    try { entries = fs.readdirSync(d, { withFileTypes: true }); } catch (e) { return; }
    for (const e of entries) {
      const full = path.join(d, e.name);
      if (e.isDirectory()) walk(full);
      else files.push(full);
    }
  })(dir);
  return files;
}

function findArchive() {
  if (!fs.existsSync(CACHE)) return null;
  const cands = fs.readdirSync(CACHE).filter(f => f.endsWith('.7z'));
  if (!cands.length) return null;
  return path.join(CACHE, cands[0]);
}

function writeState(dir) {
  const files = countFiles(dir);
  const size = files.reduce((s, f) => { try { return s + fs.statSync(f).size; } catch (e) { return s; } }, 0);
  const epoch = new Date('1970-01-01T00:00:00Z').getTime();
  const state = {
    version: 1,
    state: 'complete',
    timestamp: Date.now() - epoch,
    fileCount: files.length,
    extractedSize: size
  };
  fs.writeFileSync(dir + '.state', JSON.stringify(state, null, 2), 'utf8');
  return state;
}

function main() {
  if (!process.env.LOCALAPPDATA) {
    console.log('[warm] 非 Windows 环境，跳过');
    return;
  }
  if (!fs.existsSync(SEVEN_ZIP)) {
    console.log('[warm] 7za 不可用，跳过');
    return;
  }
  const archive = findArchive();
  if (!archive) {
    console.log('[warm] 未找到 winCodeSign 压缩包（需先有一次下载）');
    return;
  }

  // 目标目录名遵循 electron-builder v24 的规则：<name>-<version>，**不带 hash**
  // （见 app-builder-lib/out/binDownload.js: dirName = `${name}-${version}`）
  // 带 hash 的目录名（旧版格式）不会被识别，会导致每次都重新解压 → 每次符号链接失败。
  const dest = path.join(CACHE, NAME);
  const statePath = dest + '.state';

  if (fs.existsSync(statePath) && fs.existsSync(path.join(dest, 'rcedit-x64.exe'))) {
    console.log('[warm] 缓存已就绪，跳过：' + path.basename(dest));
    return;
  }

  console.log('[warm] 解压 → ' + path.basename(dest));
  fs.mkdirSync(dest, { recursive: true });
  // 解压失败（符号链接）是预期内的，rcedit-x64.exe 才是关键
  spawnSync(SEVEN_ZIP, ['x', '-bd', archive, '-o' + dest], { encoding: 'utf8' });

  const rcedit = path.join(dest, 'rcedit-x64.exe');
  if (!fs.existsSync(rcedit)) {
    console.log('[warm] ✗ 未产出 rcedit-x64.exe，预热失败');
    return;
  }

  // 补齐失败的符号链接：用目标文件副本代替
  let fixed = 0;
  for (const fx of LINK_FIXUPS) {
    const linkPath = path.join(dest, fx.link);
    const targetPath = path.join(dest, fx.target);
    if (fs.existsSync(linkPath)) continue;
    if (!fs.existsSync(targetPath)) continue;
    try {
      fs.copyFileSync(targetPath, linkPath);
      fixed++;
    } catch (e) { /* 忽略 */ }
  }
  if (fixed) console.log(`[warm] 已用副本补齐 ${fixed} 个符号链接（macOS 专用，Windows 打包不需要）`);

  const st = writeState(dest);
  console.log(`[warm] ✓ 缓存就绪（${st.fileCount} 文件 / ${(st.extractedSize / 1048576).toFixed(1)} MB）`);
}

main();
