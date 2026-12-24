// tools/_h3_download.js — 下载 H3 生成的视频并抽帧预览
// 用法：node tools/_h3_download.js <task_id> <url> [label]
const { spawnSync } = require('child_process');
const fs = require('fs');
const path = require('path');

const OUT = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'assets', 'skillvfx');
const FFMPEG = 'E:\\minimax\\bin\\ffmpeg.exe';
const FFPROBE = 'E:\\minimax\\bin\\ffprobe.exe';

const id = process.argv[2];
const url = process.argv[3];
const label = process.argv[4] || id;

if (!id || !url) { console.error('用法: node _h3_download.js <task_id> <url> [label]'); process.exit(1); }
fs.mkdirSync(OUT, { recursive: true });

const mp4 = path.join(OUT, `skill_${label}.mp4`);
console.log(`下载 ${label} → ${mp4}`);
const r = spawnSync('curl.exe', ['-s', '-L', '--max-time', '300', '-o', mp4, url], { encoding: 'utf8' });
if (!fs.existsSync(mp4)) { console.log('  ✗ 下载失败'); process.exit(1); }
const size = fs.statSync(mp4).size;
console.log(`  ✓ {0:N1} MB`, size / 1048576);

// 抽 4 帧预览
const frames = path.join(OUT, `preview_${label}`);
fs.mkdirSync(frames, { recursive: true });
for (const t of [0.4, 1.6, 3.0, 4.4]) {
  const f = path.join(frames, `f${String(t).replace('.', '_')}.jpg`);
  spawnSync(FFMPEG, ['-hide_banner', '-loglevel', 'error', '-y', '-ss', String(t), '-i', mp4, '-frames:v', '1', '-q:v', '3', f]);
}
const framesList = fs.readdirSync(frames).filter(f => f.endsWith('.jpg'));
console.log(`  ✓ 抽帧 ${framesList.length} 张 → ${path.basename(frames)}/`);

// 探测规格
const p = spawnSync(FFPROBE, ['-v', 'error', '-show_entries', 'stream=width,height,codec_name', '-show_entries', 'format=duration', '-of', 'default=nw=1', mp4], { encoding: 'utf8' });
console.log('  规格: ' + p.stdout.replace(/\r?\n/g, ' ').trim());
