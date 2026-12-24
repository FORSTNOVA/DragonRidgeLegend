// tools/_rebalance_enemies.js — 敌人数值配比重平衡（阶段3.1）
//
// 背景（实测）：原配比下普通遭遇战只有 2-4 回合，而敌人 ATK 相对英雄 HP 极低
//   （L1 史莱姆 ATK 4 vs 英雄 HP 57 → 要打 16 回合才死）
// 后果：① 技能 CD 放不出来  ② 无资源管理压力，纯点攻击即可通关
//
// 调整：
//   baseHp  × 2.6   → 战斗拉长到 8-15 回合
//   baseAtk × 1.6   → 防御/药水/闪避产生意义
//   baseDef × 1.3   → 站位与破防有意义
//   xpReward / gold 略增（战斗变长，收益匹配）
//
// 用法：node tools/_rebalance_enemies.js [--dry]

const fs = require('fs');
const path = require('path');

const FILE = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData', 'EnemyConfig.json');
const DRY = process.argv.includes('--dry');

const HP_MUL = 2.6, ATK_MUL = 1.6, DEF_MUL = 1.3, XP_MUL = 1.35;

const data = JSON.parse(fs.readFileSync(FILE, 'utf8'));
const changes = [];

for (const [id, e] of Object.entries(data)) {
  const before = { hp: e.baseHp, atk: e.baseAtk, def: e.baseDef, xp: e.xpReward };
  const nh = Math.round(parseInt(e.baseHp, 10) * HP_MUL);
  const na = Math.round(parseInt(e.baseAtk, 10) * ATK_MUL);
  const nd = Math.round(parseInt(e.baseDef, 10) * DEF_MUL);
  const nx = Math.round(parseInt(e.xpReward, 10) * XP_MUL);
  if (nh !== parseInt(e.baseHp, 10) || na !== parseInt(e.baseAtk, 10) ||
      nd !== parseInt(e.baseDef, 10) || nx !== parseInt(e.xpReward, 10)) {
    changes.push({ id, before, after: { hp: nh, atk: na, def: nd, xp: nx } });
    e.baseHp = String(nh);
    e.baseAtk = String(na);
    e.baseDef = String(nd);
    e.xpReward = String(nx);
  }
}

console.log('[rebalance] 敌人数值调整 ' + changes.length + ' 种:');
console.log('  ' + '敌人'.padEnd(26) + 'HP'.padStart(12) + 'ATK'.padStart(10) + 'DEF'.padStart(8));
for (const c of changes) {
  console.log('  ' + c.id.padEnd(26)
    + (c.before.hp + '→' + c.after.hp).padStart(12)
    + (c.before.atk + '→' + c.after.atk).padStart(10)
    + (c.before.def + '→' + c.after.def).padStart(8));
}

if (DRY) {
  console.log('[rebalance] --dry 模式，未写入');
} else {
  fs.writeFileSync(FILE, JSON.stringify(data, null, 2) + '\n', 'utf8');
  console.log('[rebalance] ✓ 已写入 ' + FILE);
}
