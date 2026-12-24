// _verify_skill_vfx.js — 技能特效映射验证（阶段 3.2/3.3）
//
// 背景（2026-10-21 审查发现的真 bug）：
//   hitSkill() 的 switch case 全是**无前缀短名**（power_strike / whirlwind / …），
//   而实际传入的 key 来自 hero.skills，是**带前缀**的
//   （skill_power_strike / skill_whirlwind / …，见 skill_system.js 的 defs.key）。
//   → 全部 case 不匹配，所有技能都落到 default（8 个火花 + 轻微震屏）。
//   → 旋风斩的旋风光刃、战斗怒吼的战吼光环、绝地反击的火焰爆发
//      早已写好，却永远不会被触发。
//
// 验证点：
//   1. 每个实际存在的技能 key，在 hitSkill 的 switch 里都有专属分支（非 default）
//   2. 不存在"死分支"：switch 里的 case key 在技能表中确实有对应技能（或属已知兼容名单）
//   3. 视频演出配置的 key 与技能表 key 完全对齐（配置了但技能不存在 → 失效）
//   4. 技能表里每个技能都能被 getSkillDef 解析
'use strict';

const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

// ── 技能表：实际存在的技能 key ──
// defs 块内条目缩进为 6 空格（const defs = { 在 class 内）
const skillSrc = fs.readFileSync(path.join(ROOT, 'src', 'engine', 'skill_system.js'), 'utf8');
const defsStart = skillSrc.indexOf('const defs = {');
const defsSrc = defsStart >= 0 ? skillSrc.slice(defsStart) : skillSrc;
const skillKeys = new Set();
const passiveKeys = new Set();
const talentKeys = new Set();
{
  const re = /^\s{6}([a-z][a-z_0-9]*):\s*\{/gm;
  let m;
  while ((m = re.exec(defsSrc)) !== null) {
    const k = m[1];
    if (k === 'effects' || k === 'branches' || k === 'nodes' || k === 'ultimate') continue;
    if (k.indexOf('skill_') === 0) skillKeys.add(k);
    else if (k.indexOf('passive_') === 0) passiveKeys.add(k);
    else if (/^(str|agi|con|wil|int|cha)_t[123]_/.test(k)) talentKeys.add(k);
    else if (/^cross_/.test(k)) talentKeys.add(k);
  }
}

// ── hitSkill 的 switch case ──
const vfxSrc = fs.readFileSync(path.join(ROOT, 'src', 'engine', 'vfx_system.js'), 'utf8');
const hitSkillBlock = /hitSkill\(enemyEl, skillType\)\s*\{([\s\S]*?)\n  \}/m.exec(vfxSrc);
const cases = new Set();
if (hitSkillBlock) {
  const cre = /case '([a-z_0-9]+)':/g;
  let cm;
  while ((cm = cre.exec(hitSkillBlock[1])) !== null) cases.add(cm[1]);
}

// ── 视频演出配置 ──
const cfgPath = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData', 'SkillCinematicConfig.json');
const cfg = fs.existsSync(cfgPath) ? JSON.parse(fs.readFileSync(cfgPath, 'utf8')) : {};

console.log('========================================');
console.log(' 技能特效映射验证');
console.log('========================================');
console.log('  技能表: ' + skillKeys.size + ' 主动/升级 + ' + passiveKeys.size + ' 被动 + ' + talentKeys.size + ' 天赋');
console.log('  hitSkill case: ' + cases.size + ' 个');
console.log('  视频演出配置: ' + Object.keys(cfg).filter(k => !k.startsWith('_')).length + ' 个');
console.log('');

// 1) 每个主动技能都有专属分支
const activeSkills = [...skillKeys].filter(k => !passiveKeys.has(k));
const missing = activeSkills.filter(k => !cases.has(k));
check(`全部 ${activeSkills.length} 个主动技能在 hitSkill 都有专属分支`, missing.length === 0,
  '缺: ' + missing.join(', '));

// 2) case key 是否都对应真实技能（允许已知兼容短名名单）
const LEGACY_ALIAS = new Set([
  'power_strike', 'whirlwind', 'battle_cry', 'last_stand',
  'dragon_slash', 'dragon_breath', 'sword_array', 'dawn_light',
  'ice_lance', 'frost', 'ice_shard', 'holy_smite', 'holy', 'divine_light',
  'blood_strike', 'blood', 'execution'
]);
const deadCases = [...cases].filter(c =>
  !skillKeys.has(c) && !LEGACY_ALIAS.has(c) && !talentKeys.has(c));
check('不存在指向不存在技能的"死分支"', deadCases.length === 0, '死分支: ' + deadCases.join(', '));

// 3) 视频配置 key 与技能表对齐
const cfgKeys = Object.keys(cfg).filter(k => !k.startsWith('_'));
const cfgBad = cfgKeys.filter(k => !skillKeys.has(k));
check('视频演出的 key 都能在技能表中找到', cfgBad.length === 0, '无效: ' + cfgBad.join(', '));

// 4) 配置文件确实存在
const vfxDir = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets', 'assets', 'skillvfx');
const missingFiles = [];
for (const k of cfgKeys) {
  const f = cfg[k] && cfg[k].file;
  if (!f) { missingFiles.push(k + '(无 file 字段)'); continue; }
  if (!fs.existsSync(path.join(vfxDir, f))) missingFiles.push(k + ' → ' + f);
}
check('视频演出的资源文件都存在', missingFiles.length === 0, missingFiles.join(', '));

// 5) 三个大招都有视频（设计意图）
for (const k of ['skill_legend_strike', 'skill_dragon_awakening', 'skill_last_stand']) {
  check(`大招 ${k} 配置了视频演出`, cfgKeys.includes(k));
}

// 6) 技能表 key 与 getSkillDef 的 key 字段一致（防再次出现前缀错配）
const keyFieldMismatch = [];
for (const k of skillKeys) {
  const re = new RegExp('\\n\\s{4}' + k + ':\\s*\\{\\s*\\n?\\s*key:\\s*\'([^\']+)\'');
  const mm = re.exec(skillSrc);
  if (mm && mm[1] !== k) keyFieldMismatch.push(k + ' 的 key 字段=' + mm[1]);
}
check('技能表键与 defs.key 字段一致（前缀不混用）', keyFieldMismatch.length === 0,
  keyFieldMismatch.join(', '));

console.log('\n========================================');
details.forEach(d => console.log(d));
console.log('========================================');
console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
console.log('========================================');
process.exit(fail === 0 ? 0 : 1);
