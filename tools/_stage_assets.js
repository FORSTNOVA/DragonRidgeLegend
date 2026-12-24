// tools/_stage_assets.js — 把中间产物移出打包目录（不删除，可恢复）
// 背景：DragonRidgeLegend_Data 整目录被 extraResources 外置，
// 目录下任何文件都会进安装包。生成过程中的试片/抽帧/副本不应进包。
// 用法：node tools/_stage_assets.js
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
const VFX = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets', 'assets', 'skillvfx');
const STAGE = path.join(ROOT, '.tmp_ref', 'skillvfx_staging');

if (!fs.existsSync(VFX)) { console.log('[stage] 无 skillvfx 目录，跳过'); process.exit(0); }
fs.mkdirSync(STAGE, { recursive: true });

// 进入包体的只有终版（三个大招各一个）
const KEEP = [
  'skill_legend_strike_2k.mp4',
  'skill_dragon_awakening.mp4',
  'skill_last_stand.mp4'
];

let moved = 0, freed = 0;
for (const name of fs.readdirSync(VFX)) {
  if (KEEP.includes(name)) continue;
  const src = path.join(VFX, name);
  const dst = path.join(STAGE, name);
  try {
    if (fs.statSync(src).isDirectory()) {
      // 目录：逐文件移动
      fs.mkdirSync(dst, { recursive: true });
      for (const f of fs.readdirSync(src)) {
        const s2 = path.join(src, f), d2 = path.join(dst, f);
        freed += fs.statSync(s2).size;
        fs.renameSync(s2, d2);
        moved++;
      }
      fs.rmdirSync(src);
    } else {
      freed += fs.statSync(src).size;
      fs.renameSync(src, dst);
      moved++;
    }
  } catch (e) {
    console.log(`  ⚠ ${name}: ${e.message}`);
  }
}
console.log(`[stage] 已移出 ${moved} 项，${(freed / 1048576).toFixed(1)} MB`);
console.log(`[stage] 暂存目录: ${path.relative(ROOT, STAGE)}`);
console.log(`[stage] 保留在包内: ${KEEP.join(', ')}`);
