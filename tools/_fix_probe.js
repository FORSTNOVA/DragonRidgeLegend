// tools/_fix_probe.js — 删除探针脚本中的残片行（临时工具）
const fs = require('fs');
const path = require('path');
const F = path.join(__dirname, '_probe_all_cinematics.js');
let lines = fs.readFileSync(F, 'utf8').split('\n');
// 找到残片起点：从 "}.stringify({" 开始的行
const start = lines.findIndex(l => l.includes('}.stringify({'));
if (start < 0) { console.log('[fix] 无残片'); process.exit(0); }
// 找到残片终点：第二个 "console.log('  ' + sk.replace" 之后的一行
let end = -1;
for (let i = start + 1; i < lines.length; i++) {
  if (lines[i].includes("console.log('  ' + sk.replace") && i > start + 2) { end = i; break; }
}
if (end < 0) { console.log('[fix] 未定位终点'); process.exit(1); }
console.log('[fix] 删除行 ' + (start + 1) + ' .. ' + (end + 1));
const before = lines.length;
lines.splice(start, end - start + 1);
fs.writeFileSync(F, lines.join('\n'), 'utf8');
console.log('[fix] 行数 ' + before + ' → ' + lines.length);
