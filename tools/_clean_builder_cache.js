// tools/_clean_builder_cache.js — 清理 electron-builder 构建缓存垃圾
//
// 背景（2026-10-20 实测）：winCodeSign 解压失败时，electron-builder 每次尝试
// 都会在缓存里留下一个随机 hash 目录 + 一个重复的 7z 包。
// 20 次失败尝试可累积 395 MB 垃圾。
//
// 保留：electron-builder 实际认用的缓存目录（<name>-<version> 且带 .state）
//       + 一个 7z 包（避免下次重新下载）
//
// 用法：node tools/_clean_builder_cache.js [--dry]
//       --dry 只统计不删除

const fs = require('fs');
const path = require('path');
const os = require('os');

const DRY = process.argv.includes('--dry');
const CACHE_ROOT = path.join(process.env.LOCALAPPDATA || '', 'electron-builder', 'Cache');

if (!process.env.LOCALAPPDATA || !fs.existsSync(CACHE_ROOT)) {
  console.log('[clean] 非 Windows 或无缓存目录，跳过');
  process.exit(0);
}

function dirSize(dir) {
  let total = 0;
  (function walk(d) {
    let entries = [];
    try { entries = fs.readdirSync(d, { withFileTypes: true }); } catch (e) { return; }
    for (const e of entries) {
      const full = path.join(d, e.name);
      if (e.isDirectory()) walk(full);
      else { try { total += fs.statSync(full).size; } catch (e2) {} }
    }
  })(dir);
  return total;
}

// 判定"被 electron-builder 认用"的缓存：<name>-<version> 目录 + 同名 .state
function isValidCacheDir(dirName) {
  const dir = path.join(CACHE_ROOT, dirName);
  const state = dir + '.state';
  if (!fs.existsSync(state)) return false;
  try {
    const s = JSON.parse(fs.readFileSync(state, 'utf8'));
    return s && s.state === 'complete';
  } catch (e) { return false; }
}

let removed = 0, freed = 0;
const targets = [];

// 1) 各子包目录下的随机 hash 目录
for (const sub of fs.readdirSync(CACHE_ROOT, { withFileTypes: true })) {
  if (!sub.isDirectory()) continue;
  const subPath = path.join(CACHE_ROOT, sub.name);
  for (const item of fs.readdirSync(subPath, { withFileTypes: true })) {
    if (!item.isDirectory()) continue;
    if (isValidCacheDir(item.name)) continue;          // 保留：被认用的
    if (/^\d+$/.test(item.name)) {                     // 随机 hash 目录 → 垃圾
      targets.push(path.join(subPath, item.name));
    }
  }
  // 2) 同一子包下的重复 7z（保留一个）
  const sevens = fs.readdirSync(subPath).filter(f => f.endsWith('.7z'));
  for (let i = 1; i < sevens.length; i++) {
    targets.push(path.join(subPath, sevens[i]));
  }
}

for (const t of targets) {
  const size = dirSize(t);
  if (DRY) {
    console.log(`  [dry] ${path.basename(t)}  ${(size / 1048576).toFixed(1)} MB`);
  } else {
    try {
      fs.rmSync(t, { recursive: true, force: true });
      removed++;
      freed += size;
    } catch (e) {
      console.log(`  ⚠ 删除失败 ${path.basename(t)}: ${e.message}`);
    }
  }
}

if (DRY) {
  const total = targets.reduce((s, t) => s + dirSize(t), 0);
  console.log(`[clean] 将可回收 ${(total / 1048576).toFixed(1)} MB（${targets.length} 项）——加 --apply 实际执行`);
} else {
  console.log(`[clean] ✓ 已清理 ${removed} 项，回收 ${(freed / 1048576).toFixed(1)} MB`);
}
