// tools/_crop_watermark.js — 裁掉立绘右下角 "AI生成 WORKBUDD" 水印
// 用途：H3 I2VA 首帧带水印会影响生成质量与角色一致性。
// 做法：PNG 无损重编码，逐行复制像素，把水印区域替换为相邻行内容。
// 用法：node tools/_crop_watermark.js
const fs = require('fs');
const os = require('os');
const path = require('path');
const zlib = require('zlib');

const SRC_DIR = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'assets', 'images', 'npc');
// 2026-12-14：产物改为输出到系统临时目录。原输出目录 images/npc_clean 在游戏代码里零引用
// （立绘走 images/npc/，见 src/engine/sprite_system.js:48），且会被 electron-builder 一起打进包，
// 已从资源树删除。此脚本保留作去水印工具的备份实现，不要再往 assets/ 里写。
const OUT_DIR = path.join(os.tmpdir(), 'dragonridge_npc_clean');

// ── 最小 PNG 读写（仅支持 8-bit RGBA / RGB，不做滤波）──
function readPNG(file) {
  const buf = fs.readFileSync(file);
  if (buf.readUInt32BE(0) !== 0x89504e47) throw new Error('not png');
  let pos = 8, width = 0, height = 0, bitDepth = 0, colorType = 0;
  const idat = [];
  while (pos < buf.length) {
    const len = buf.readUInt32BE(pos);
    const type = buf.toString('ascii', pos + 4, pos + 8);
    const data = buf.slice(pos + 8, pos + 8 + len);
    if (type === 'IHDR') {
      width = data.readUInt32BE(0); height = data.readUInt32BE(4);
      bitDepth = data[8]; colorType = data[9];
      if (data[12] !== 0) throw new Error('interlaced not supported');
    } else if (type === 'IDAT') idat.push(data);
    else if (type === 'IEND') break;
    pos += 12 + len;
  }
  if (bitDepth !== 8) throw new Error('bitDepth ' + bitDepth + ' not supported');
  const channels = colorType === 6 ? 4 : colorType === 2 ? 3 : null;
  if (!channels) throw new Error('colorType ' + colorType + ' not supported');
  const raw = zlib.inflateSync(Buffer.concat(idat));
  const stride = width * channels;
  const out = Buffer.alloc(height * stride);
  let rp = 0;
  for (let y = 0; y < height; y++) {
    const filter = raw[rp++];
    const line = raw.slice(rp, rp + stride); rp += stride;
    const cur = out.slice(y * stride, (y + 1) * stride);
    const prev = y > 0 ? out.slice((y - 1) * stride, y * stride) : Buffer.alloc(stride);
    for (let x = 0; x < stride; x++) {
      const a = x >= channels ? cur[x - channels] : 0;
      const b = prev[x];
      const c = x >= channels ? prev[x - channels] : 0;
      let v = line[x];
      if (filter === 1) v += a;
      else if (filter === 2) v += b;
      else if (filter === 3) v += (a + b) >> 1;
      else if (filter === 4) {
        const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c);
        v += (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
      }
      cur[x] = v & 0xff;
    }
  }
  return { width, height, channels, pixels: out };
}

function writePNG(file, img) {
  const { width, height, channels, pixels } = img;
  const stride = width * channels;
  const raw = Buffer.alloc(height * (stride + 1));
  for (let y = 0; y < height; y++) {
    raw[y * (stride + 1)] = 0;
    pixels.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride);
  }
  const chunk = (type, data) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(data.length, 0);
    const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td) >>> 0, 0);
    return Buffer.concat([len, td, crc]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0); ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; ihdr[9] = channels === 4 ? 6 : 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
  fs.writeFileSync(file, Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', ihdr),
    chunk('IDAT', zlib.deflateSync(raw, { level: 9 })),
    chunk('IEND', Buffer.alloc(0))
  ]));
}

let CRC_T = null;
function crc32(buf) {
  if (!CRC_T) {
    CRC_T = new Int32Array(256);
    for (let n = 0; n < 256; n++) {
      let c = n;
      for (let k = 0; k < 8; k++) c = (c & 1) ? (0xedb88320 ^ (c >>> 1)) : (c >>> 1);
      CRC_T[n] = c;
    }
  }
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = CRC_T[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

// 水印位于右下角；把它下方的行整体上移覆盖，覆盖区域用上方干净行填充
function cropWatermark(img, box) {
  const { width, height, channels, pixels } = img;
  const stride = width * channels;
  const copyRow = (dstY, srcY) => {
    pixels.copy(pixels, dstY * stride, srcY * stride, (srcY + 1) * stride);
  };
  // 从下往上，把 box 内的行用 box 顶行之上的内容覆盖
  for (let y = height - 1; y >= box.y; y--) {
    if (y < box.y + box.h) {
      // 该行在裁剪区：用裁剪区上方第一行做纵向拉伸填充
      copyRow(y, box.y - 1);
    }
  }
  return img;
}

fs.mkdirSync(OUT_DIR, { recursive: true });
const targets = fs.readdirSync(SRC_DIR).filter(f => f.startsWith('npc_rio') && f.endsWith('.png'));
for (const f of targets) {
  const src = path.join(SRC_DIR, f);
  const dst = path.join(OUT_DIR, f);
  try {
    const img = readPNG(src);
    // 水印在右下角约 x>=800, y>=950 区域；裁掉底部 78px 并用上方内容拉伸
    const box = { x: 0, y: img.height - 78, h: 78 };
    cropWatermark(img, box);
    writePNG(dst, img);
    console.log('  ✓ ' + f + '  ' + img.width + 'x' + img.height + '  → ' + path.basename(OUT_DIR) + '/' + f);
  } catch (e) {
    console.log('  ✗ ' + f + ': ' + e.message);
  }
}
console.log('[crop] 输出目录: ' + OUT_DIR);
