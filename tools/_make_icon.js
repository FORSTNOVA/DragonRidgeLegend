// _make_icon.js — 生成 build/icon.ico（32x32 + 16x16，32bpp BGRA）
// 修复：main.js / package.json 引用 build/icon.ico 但文件缺失 → build:win 失败
const fs = require('fs');
const path = require('path');

function drawSword(size) {
  // RGBA 像素数组（先按 top-down 便于绘制，最后翻转为 bottom-up）
  const px = new Uint8Array(size * size * 4); // 全透明
  const set = (x, y, r, g, b, a) => {
    if (x < 0 || y < 0 || x >= size || y >= size) return;
    const i = (y * size + x) * 4;
    px[i] = b; px[i + 1] = g; px[i + 2] = r; px[i + 3] = a;
  };
  const cx = size / 2 - 0.5;
  const bladeW = Math.max(1, Math.round(size * 0.09));
  const bladeTop = Math.round(size * 0.05);
  const guardY = Math.round(size * 0.62);
  const hiltY = Math.round(size * 0.70);
  const pommelY = Math.round(size * 0.90);
  const gold = [240, 192, 96, 255];
  const lite = [255, 236, 180, 255];
  const dark = [120, 84, 40, 255];

  // 剑身（金色 + 中心高光）
  for (let y = bladeTop; y <= guardY; y++) {
    for (let dx = -bladeW; dx <= bladeW; dx++) {
      const x = Math.round(cx + dx);
      const edge = Math.abs(dx) === bladeW;
      const c = edge ? gold : lite;
      set(x, y, ...c);
    }
  }
  // 剑尖
  for (let t = 0; t <= bladeW * 2; t++) {
    const y = bladeTop - t;
    const half = Math.max(0, Math.round(bladeW * (1 - t / (bladeW * 2))));
    for (let dx = -half; dx <= half; dx++) set(Math.round(cx + dx), y, ...lite);
  }
  // 护手
  for (let dx = -Math.round(size * 0.22); dx <= Math.round(size * 0.22); dx++) {
    set(Math.round(cx + dx), guardY, ...gold);
    set(Math.round(cx + dx), guardY + 1, ...gold);
  }
  // 握柄
  for (let y = hiltY; y <= pommelY - 1; y++) {
    for (let dx = -1; dx <= 1; dx++) set(Math.round(cx + dx), y, ...dark);
  }
  // 圆头
  const pr = Math.max(1, Math.round(size * 0.05));
  for (let dy = -pr; dy <= pr; dy++) {
    for (let dx = -pr; dx <= pr; dx++) {
      if (dx * dx + dy * dy <= pr * pr) set(Math.round(cx + dx), pommelY + dy, ...gold);
    }
  }
  // 背景暗色圆角底（深蓝紫圆盘，衬托图标）
  const bgR = size / 2 - 1;
  const bgC = [20, 16, 34, 255];
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const dx = x - cx, dy = y - cx;
      if (dx * dx + dy * dy <= bgR * bgR) {
        const i = (y * size + x) * 4;
        if (px[i + 3] === 0) { px[i] = bgC[2]; px[i + 1] = bgC[1]; px[i + 2] = bgC[0]; px[i + 3] = bgC[3]; }
      }
    }
  }
  // 转 bottom-up BGRA + AND mask
  const rowSize = size * 4;
  const img = Buffer.alloc(size * rowSize);
  for (let y = 0; y < size; y++) {
    const srcY = size - 1 - y;
    Buffer.from(px.buffer, srcY * rowSize, rowSize).copy(img, y * rowSize);
  }
  const andRow = Math.ceil(size / 32) * 4;
  const andMask = Buffer.alloc(andRow * size, 0);
  return { width: size, height: size, bmp: Buffer.concat([img, andMask]) };
}

// 尺寸档位：256 为 electron-builder 的硬性要求（"icon must be at least 256x256"），
// 另含 Windows 资源管理器/任务栏常用的 48/32/16。
// 256 在 ICONDIRENTRY 中宽度字节写 0（ICO 规范：0 表示 256），下方 dir 写入处已处理。
const sizes = [256, 48, 32, 16];
const entries = sizes.map(s => drawSword(s));
const count = entries.length;
const header = Buffer.alloc(6);
header.writeUInt16LE(0, 0);
header.writeUInt16LE(1, 2);
header.writeUInt16LE(count, 4);
const dirSize = 16 * count;
const dir = Buffer.alloc(dirSize);
let offset = 6 + dirSize;
const chunks = [];
entries.forEach((e, i) => {
  const bmpInfo = Buffer.alloc(40);
  bmpInfo.writeUInt32LE(40, 0);
  bmpInfo.writeInt32LE(e.width, 4);
  bmpInfo.writeInt32LE(e.height * 2, 8);
  bmpInfo.writeUInt16LE(1, 12);
  bmpInfo.writeUInt16LE(32, 14);
  bmpInfo.writeUInt32LE(0, 16);
  bmpInfo.writeUInt32LE(e.bmp.length, 20);
  const data = Buffer.concat([bmpInfo, e.bmp]);
  const d = i * 16;
  dir.writeUInt8(e.width === 256 ? 0 : e.width, d);
  dir.writeUInt8(e.height === 256 ? 0 : e.height, d + 1);
  dir.writeUInt8(0, d + 2);
  dir.writeUInt8(0, d + 3);
  dir.writeUInt16LE(1, d + 4);
  dir.writeUInt16LE(32, d + 6);
  dir.writeUInt32LE(data.length, d + 8);
  dir.writeUInt32LE(offset, d + 12);
  chunks.push(data);
  offset += data.length;
});
const outDir = path.join(__dirname, '..', 'build');
if (!fs.existsSync(outDir)) fs.mkdirSync(outDir, { recursive: true });
const out = path.join(outDir, 'icon.ico');
fs.writeFileSync(out, Buffer.concat([header, dir, ...chunks]));
console.log('generated', out, fs.statSync(out).size, 'bytes');
