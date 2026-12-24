// tools/_add_loc_entries.js — 追加本地化条目（阶段3.1 回合制改造）
// 用途：为新增的 GameParams 参数补 descKey 文案，避免 UI 显示原始 key。
// 用法：node tools/_add_loc_entries.js [--dry]

const fs = require('fs');
const path = require('path');

const SA = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData_Loc');
const ZH = path.join(SA, 'LocalText_zh-CN.json');
const EN = path.join(SA, 'LocalText_en.json');
const DRY = process.argv.includes('--dry');

const ENTRIES = [
  { key: 'param_desc_energy_max',    zh: '能量上限',                 en: 'Energy cap' },
  { key: 'param_desc_energy_start',  zh: '战斗初始能量',             en: 'Energy at battle start' },
  { key: 'param_desc_energy_atk',    zh: '普攻获得能量',             en: 'Energy gained per attack' },
  { key: 'param_desc_energy_hit',    zh: '受击获得能量比例',         en: 'Energy gained per damage taken (ratio)' },
  { key: 'param_desc_energy_hit_max',zh: '单次受击能量上限',         en: 'Max energy per hit' },
  { key: 'param_desc_energy_cost',   zh: '主动技能能量消耗',         en: 'Energy cost of active skills' },
  { key: 'param_desc_charge_chance', zh: '敌人蓄力概率',             en: 'Enemy charge-up chance' }
];

function load(p) {
  return fs.existsSync(p) ? JSON.parse(fs.readFileSync(p, 'utf8')) : {};
}
const zh = load(ZH);
const en = load(EN);

let added = 0;
for (const e of ENTRIES) {
  if (!zh[e.key]) {
    zh[e.key] = { 'zh-CN': e.zh };
    added++;
  }
  if (!en[e.key]) {
    en[e.key] = { en: e.en };
  }
}

console.log('[loc] 新增 ' + added + ' 条中文文案（共 ' + ENTRIES.length + ' 条待检查）');
console.log('[loc] zh-CN 总条目: ' + Object.keys(zh).length + '   en 总条目: ' + Object.keys(en).length);

if (DRY) {
  console.log('[loc] --dry 模式，未写入');
} else {
  fs.writeFileSync(ZH, JSON.stringify(zh, null, 2) + '\n', 'utf8');
  fs.writeFileSync(EN, JSON.stringify(en, null, 2) + '\n', 'utf8');
  console.log('[loc] ✓ 已写入 zh-CN 与 en');
}
