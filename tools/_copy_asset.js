// tools/_copy_asset.js — 复制文件（绕过 PowerShell 写盘限制）
// 用法：node tools/_copy_asset.js <src> <dst>
const fs = require('fs');
const path = require('path');
const [src, dst] = process.argv.slice(2);
if (!src || !dst) { console.error('用法: node _copy_asset.js <src> <dst>'); process.exit(1); }
fs.mkdirSync(path.dirname(dst), { recursive: true });
fs.copyFileSync(src, dst);
console.log(`  ✓ ${path.basename(dst)}  {0:N1} MB`.replace('{0:N1}', (fs.statSync(dst).size / 1048576).toFixed(1)));
