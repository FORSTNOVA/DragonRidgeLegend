// _ico_check.js — ICO 结构校验（诊断工具）
// 校验 build/icon.ico 的 ICONDIR / ICONDIRENTRY 结构与各尺寸档位。
// electron-builder 要求 Windows 图标至少含 256x256 档，否则报
// "icon must be at least 256x256"。
const fs = require('fs');
const path = require('path');

const icoPath = path.join(__dirname, '..', 'build', 'icon.ico');
if (!fs.existsSync(icoPath)) {
  console.log('  ✗ build/icon.ico 不存在');
  process.exit(1);
}
const b = fs.readFileSync(icoPath);
const reserved = b.readUInt16LE(0);
const type = b.readUInt16LE(2);
const count = b.readUInt16LE(4);

let pass = 0, fail = 0;
function check(name, cond, extra) {
  if (cond) { pass++; console.log('  PASS  ' + name); }
  else { fail++; console.log('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('  ICONDIR: reserved=' + reserved + ' type=' + type + ' count=' + count + '  size=' + b.length + ' bytes');
check('ICONDIR reserved=0', reserved === 0);
check('ICONDIR type=1 (icon)', type === 1);
check('条目数 ≥ 1', count >= 1);

const sizes = [];
let allInRange = true;
for (let i = 0; i < count; i++) {
  const d = 6 + i * 16;
  const w = b.readUInt8(d), h = b.readUInt8(d + 1);
  const planes = b.readUInt16LE(d + 4);
  const bpp = b.readUInt16LE(d + 6);
  const bytes = b.readUInt32LE(d + 8);
  const off = b.readUInt32LE(d + 12);
  const size = (w === 0 ? 256 : w);
  const hSize = (h === 0 ? 256 : h);
  const inRange = off + bytes <= b.length;
  if (!inRange) allInRange = false;
  sizes.push(size);
  console.log('  entry' + i + ': ' + size + 'x' + hSize + '  bytes=' + bytes + '  offset=' + off +
    '  planes=' + planes + ' bpp=' + bpp + '  ' + (inRange ? '✓' : '✗ 越界'));
  if (inRange) {
    const dib = b.readUInt32LE(off);
    const iw = b.readInt32LE(off + 4);
    const ih = b.readInt32LE(off + 8);
    const dibBpp = b.readUInt16LE(off + 14);
    console.log('     DIB: headerSize=' + dib + ' w=' + iw + ' h=' + (ih / 2) + ' bpp=' + dibBpp);
    check('entry' + i + ' DIB 头合法(40)', dib === 40);
    check('entry' + i + ' DIB 尺寸匹配', iw === size && (ih / 2) === hSize);
    check('entry' + i + ' 32bpp', dibBpp === 32);
  }
}
check('所有条目偏移在文件范围内', allInRange);
check('含 256x256 档（electron-builder 硬性要求）', sizes.includes(256), '现有: ' + sizes.join(','));

console.log('  ──');
console.log('  PASS: ' + pass + '  FAIL: ' + fail);
process.exit(fail > 0 ? 1 : 0);
