// tools/_content_audit.js — 内容密度审计（诊断工具）
// 量化「系统规模 vs 内容体量」，用于评估游戏还缺什么。
const fs = require('fs');
const path = require('path');

const SA = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets');
function tbl(rel) {
  const p = path.join(SA, rel);
  return fs.existsSync(p) ? JSON.parse(fs.readFileSync(p, 'utf8')) : null;
}
function count(t) { return t ? Object.keys(t).length : 0; }

console.log('═══ 1. 内容体量 ═══');
const enemies = tbl('GeneratedData/EnemyConfig.json');
const pools = tbl('GeneratedData/EnemyPoolConfig.json');
console.log('  敌人模板:        ' + count(enemies));

// 统计每个区域敌人池里的**不同敌人数**（去重）
let poolTotal = 0;
const perZone = [];
for (const [zid, z] of Object.entries(pools || {})) {
  const set = new Set();
  if (z.formations) {
    for (const f of z.formations) {
      for (const k of (f.front || [])) set.add(k);
      for (const k of (f.back || [])) set.add(k);
    }
  } else if (z.enemies) {
    const parts = z.enemies.split('|');
    for (let i = 0; i < parts.length; i += 2) set.add(parts[i]);
  }
  poolTotal += set.size;
  perZone.push([zid, set.size]);
}
console.log('  区域敌人数合计:  ' + poolTotal + ' 个槽位 / ' + perZone.length + ' 区域');
perZone.sort((a, b) => a[1] - b[1]).forEach(([z, n]) => console.log('     ' + z.padEnd(22) + n + ' 种'));

// 敌人模板实际被多少区域复用
const usedIn = new Map();
for (const [zid, z] of Object.entries(pools || {})) {
  const set = new Set();
  if (z.formations) {
    for (const f of z.formations) { (f.front || []).forEach(k => set.add(k)); (f.back || []).forEach(k => set.add(k)); }
  } else if (z.enemies) {
    const parts = z.enemies.split('|');
    for (let i = 0; i < parts.length; i += 2) set.add(parts[i]);
  }
  for (const k of set) { if (!usedIn.has(k)) usedIn.set(k, []); usedIn.get(k).push(zid); }
}
const multi = [...usedIn.values()].filter(v => v.length > 1);
console.log('  被多区域复用的敌人: ' + multi.length + ' / ' + usedIn.size + ' 种模板');

console.log('');
console.log('═══ 2. 系统规模 ═══');
console.log('  技能:            ' + count(tbl('GeneratedData/SkillConfig.json')));
console.log('  技能效果:        ' + count(tbl('GeneratedData/SkillEffects.json')));
console.log('  武器:            ' + count(tbl('GeneratedData/WeaponConfig.json')));
console.log('  防具:            ' + count(tbl('GeneratedData/ArmorConfig.json')));
console.log('  消耗品:          ' + count(tbl('GeneratedData/ConsumableConfig.json')));
console.log('  成就:            ' + count(tbl('GeneratedData_Achievement/AchievementConfig.json')));
console.log('  活动:            ' + count(tbl('GeneratedData/ActivityConfig.json')));
console.log('  任务:            ' + count(tbl('GeneratedData_Story/QuestConfig.json')));
console.log('  NPC:             ' + count(tbl('GeneratedData_Npc/NpcConfig.json')));
console.log('  日历事件:        ' + count(tbl('GeneratedData/CalendarEvents.json')));
console.log('  剧情节点:        ' + (function () {
  let n = 0;
  const d = path.join(SA, 'GeneratedData_Story');
  for (const f of fs.readdirSync(d, { withFileTypes: true })) {
    if (!f.isDirectory()) continue;
    for (const g of fs.readdirSync(path.join(d, f.name))) {
      if (!g.endsWith('.json')) continue;
      const t = JSON.parse(fs.readFileSync(path.join(d, f.name, g), 'utf8'));
      for (const v of Object.values(t)) {
        n += Object.keys(v.nodes || {}).length + Object.keys(v.midNodes || {}).length;
      }
    }
  }
  return n;
})());

console.log('');
console.log('═══ 3. 美术与音频资产 ═══');
function walk(dir, out) {
  out = out || [];
  if (!fs.existsSync(dir)) return out;
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full, out);
    else out.push(full);
  }
  return out;
}
const assets = walk(path.join(SA, 'assets'));
console.log('  assets 实体文件:  ' + assets.length + ' 个');
const byExt = {};
for (const f of assets) { const e = path.extname(f) || '(无)'; byExt[e] = (byExt[e] || 0) + 1; }
console.log('  按类型:           ' + (Object.keys(byExt).length ? JSON.stringify(byExt) : '（全空）'));

const sb = fs.readFileSync(path.join(__dirname, '..', 'src', 'engine', 'scene_backgrounds.js'), 'utf8');
console.log('  场景背景:         程序化绘制 ' + (sb.match(/\.fillRect|\.createLinearGradient|\.arc\(|\.bezierCurveTo|\.fillText/g) || []).length +
  ' 处，引用位图 ' + (sb.match(/\.(png|jpg|jpeg|webp)/g) || []).length + ' 处');

console.log('');
console.log('═══ 4. 文本体量 vs 代码体量 ═══');
const loc = tbl('GeneratedData_Loc/LocalText_zh-CN.json');
let chars = 0, nonempty = 0;
for (const e of Object.values(loc || {})) {
  const s = (e && e['zh-CN']) || '';
  if (s) { chars += s.length; nonempty++; }
}
console.log('  本地化条目:        ' + count(loc) + ' 条（非空 ' + nonempty + '）');
console.log('  正文字数:          ' + chars.toLocaleString() + ' 字');

let codeChars = 0, codeLines = 0;
for (const f of walk(path.join(__dirname, '..', 'src')).filter(f => f.endsWith('.js'))) {
  const c = fs.readFileSync(f, 'utf8');
  codeChars += c.length;
  codeLines += c.split('\n').length;
}
console.log('  代码:              ' + codeLines.toLocaleString() + ' 行 / ' + codeChars.toLocaleString() + ' 字符');
console.log('  → 代码:正文 字符比 ≈ ' + Math.round(codeChars / chars) + ' : 1');

console.log('');
console.log('═══ 5. 引导/教学 ═══');
const tutPatterns = [/tutorial/gi, /引导/g, /新手/g, /教学/g];
let tutHits = 0;
for (const f of walk(path.join(__dirname, '..', 'src')).filter(f => f.endsWith('.js'))) {
  const c = fs.readFileSync(f, 'utf8');
  for (const p of tutPatterns) tutHits += (c.match(p) || []).length;
}
console.log('  引导相关代码引用:  ' + tutHits + ' 处');
