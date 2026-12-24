const fs = require('fs');
const KW = new Set(['if','for','while','switch','catch','else','return','function','class','do','try','new','typeof','case','default']);
const groups = [
  ['src/engine/audio_system.js', 'src/engine/audio_bgm.js', 'src/engine/audio_sfx_bank.js', 'src/engine/audio_ambience.js'],
  ['src/engine/battle_system.js', 'src/engine/battle_boss_ai.js'],
  ['src/ui/battle_ui.js', 'src/ui/battle_settlement.js', 'src/ui/battle_render.js'],
  ['src/ui/town_ui.js', 'src/ui/town_schedule.js'],
  ['src/ui/title_ui.js', 'src/ui/title_background.js'],
];
function methodNames(src) {
  const names = new Set();
  for (const m of src.matchAll(/^\s{2,}(\w+)\s*\([^)]*\)\s*\{/gm)) if (!KW.has(m[1])) names.add(m[1]);
  for (const m of src.matchAll(/^\s*(\w+)\.(\w+)\s*=\s*function/gm)) if (!KW.has(m[2])) names.add(m[2]);
  return names;
}
let totalDup = 0, totalM = 0;
for (const g of groups) {
  const [main, ...splits] = g;
  const mainNames = methodNames(fs.readFileSync(main, 'utf8'));
  for (const s of splits) {
    const splitNames = methodNames(fs.readFileSync(s, 'utf8'));
    totalM += splitNames.size;
    const dup = [...splitNames].filter(n => mainNames.has(n));
    console.log(`${s.padEnd(42)} 定义 ${String(splitNames.size).padStart(3)} 个` + (dup.length ? `  ⚠️ 重复: ${dup.join(', ')}` : '  ✓ 无重复'));
    totalDup += dup.length;
  }
}
console.log(`\n拆分方法总数 ${totalM}，与主文件重复 ${totalDup}`);
