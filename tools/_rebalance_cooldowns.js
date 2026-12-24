// tools/_rebalance_cooldowns.js — 技能冷却重平衡（阶段3.1）
//
// 背景：原冷却 2-8 回合，而普通遭遇战只有 2-4 回合 → 玩家一场战斗放不出任何技能，
// 11 个主动技能 + 站位 + buff/debuff + 连击系统全部形同虚设。
// 战斗拉长到 8-15 回合后，冷却需同步下调，否则仍然放不出来。
//
// 原则：冷却 ≤ 战斗回合数的一半，且高等级技能保留一定限制感。
//   3→1  4→2  5→2  6→3  7→3  8→4
//
// 用法：node tools/_rebalance_cooldowns.js [--dry]

const fs = require('fs');
const path = require('path');

const FILE = path.join(__dirname, '..', 'src', 'engine', 'skill_system.js');
const DRY = process.argv.includes('--dry');

// 旧冷却 → 新冷却
const MAP = { 2: 1, 3: 1, 4: 2, 5: 2, 6: 3, 7: 3, 8: 4 };

const src = fs.readFileSync(FILE, 'utf8');
let count = 0;
const changes = [];

const out = src.replace(
  /(\w+):\s*\{(\s*key:\s*'[^']*',[\s\S]*?unlockLevel:\s*\d+,\s*cooldown:\s*)(\d)([,\s])/g,
  (m, name, head, oldCd, tail) => {
    const oldN = parseInt(oldCd, 10);
    const newN = MAP[oldN] !== undefined ? MAP[oldN] : oldN;
    if (newN === oldN) return m;
    count++;
    changes.push({ name, old: oldN, new: newN });
    return name + ': {' + head + newN + tail;
  }
);

if (count === 0) {
  console.log('[rebalance] 无需调整（冷却已是目标值或未匹配到）');
  process.exit(0);
}

console.log('[rebalance] 调整 ' + count + ' 个技能冷却:');
for (const c of changes) {
  console.log('  ' + c.name.padEnd(28) + c.old + ' → ' + c.new);
}

if (DRY) {
  console.log('[rebalance] --dry 模式，未写入');
} else {
  fs.writeFileSync(FILE, out, 'utf8');
  console.log('[rebalance] ✓ 已写入 ' + FILE);
}
