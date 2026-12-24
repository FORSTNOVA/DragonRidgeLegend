// tools/_combat_depth.js — 战斗决策密度分析（诊断工具）
// 回答："一场战斗里玩家真正能做几次有意义的决策？"
const fs = require('fs');
const path = require('path');

const SA = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets');
const R = (p) => JSON.parse(fs.readFileSync(path.join(SA, p), 'utf8'));

const enemies = R('GeneratedData/EnemyConfig.json');
const curve = R('GeneratedData/LevelCurve.json');
const skills = R('GeneratedData/SkillConfig.json');
const levels = R('GeneratedData/LevelCurve.json');

console.log('═══ 敌人配置字段 ═══');
const first = Object.values(enemies)[0];
console.log('  字段: ' + Object.keys(first).join(', '));
console.log('  样例: ' + JSON.stringify(first));

console.log('');
console.log('═══ LevelCurve 字段 ═══');
const cf = Object.values(curve)[0];
console.log('  字段: ' + Object.keys(cf).join(', '));

console.log('');
const curveMap = {};
for (const [lv, v] of Object.entries(curve)) curveMap[parseInt(lv)] = v;

function pick(obj, names) {
  for (const n of names) if (obj[n] !== undefined) return parseFloat(obj[n]) || 0;
  return 0;
}

console.log('═══ 英雄数值公式（level_system.js:168-170）═══');
console.log('  maxHp = 50 + CON×1.5 + (Lv-1)×8    baseAtk = 5 + STR×0.7    baseDef = CON×0.3');
console.log('');

console.log('═══ 战斗回合数估算 ═══');
// 英雄数值公式（level_system.js recalcCombatStats，注释在 168-170 行）：
//   maxHp   = 50 + CON×1.5 + (Lv-1)×8
//   baseAtk = 5  + STR×0.7
//   baseDef = CON×0.3
// 起始六维均为 5；成长点主要投在 hpGain/atkGain（LevelCurve）与天赋。
function heroAt(lv) {
  const c = curveMap[lv] || {};
  // 粗略成长模型：属性随等级小幅上升（每级 +0.4），另加曲线成长
  const stat = 5 + Math.floor((lv - 1) * 0.4);
  const str = stat, con = stat;
  return {
    hp: 50 + Math.floor(con * 1.5) + (lv - 1) * 8 + pick(c, ['hpGain']),
    atk: 5 + Math.floor(str * 0.7) + pick(c, ['atkGain']),
    def: Math.floor(con * 0.3) + pick(c, ['defGain'])
  };
}

console.log('  等级 | 英雄HP | 英雄ATK');
for (const lv of [1, 5, 10, 15, 20]) {
  const h = heroAt(lv);
  console.log('   L' + String(lv).padEnd(3) + '| ' + String(h.hp).padEnd(7) + '| ' + h.atk);
}

console.log('');
console.log('  敌人 | HP | ATK');
const rows = [];
for (const [k, v] of Object.entries(enemies)) {
  const hp = pick(v, ['baseHp', 'hp', 'maxHp']);
  const atk = pick(v, ['baseAtk', 'atk', 'attack']);
  const def = pick(v, ['baseDef', 'def', 'defense']);
  rows.push([k, hp, atk, def]);
  console.log('  ' + k.padEnd(24) + '| ' + String(hp).padEnd(4) + '| ' + String(atk).padEnd(4) + '| def=' + def);
}

console.log('');
console.log('═══ 决策密度：一场典型遭遇能打几个回合 ═══');
// 假设：英雄普通攻击 = atk（1 回合 1 次），敌人每回合打玩家 hp/def
// 玩家回血有限、药水 3 瓶
for (const lv of [1, 5, 10, 15, 20]) {
  const h = heroAt(lv);
  // 取该等级附近的敌人
  const zoneEnemy = lv <= 3 ? rows.find(r => r[0].includes('slime')) :
                    lv <= 8 ? rows.find(r => r[0].includes('goblin_warrior')) :
                    lv <= 13 ? rows.find(r => r[0].includes('dark_mage')) :
                    lv <= 17 ? rows.find(r => r[0].includes('dark_knight')) :
                    rows.find(r => r[0].includes('dragon_boss'));
  const ehp = zoneEnemy[1], eatk = zoneEnemy[2];
  // 玩家理论 DPS：普通攻击 atk/回合 + 技能（cd 3-6 回合，假设各 1.3x 伤害且能放）
  const rps = h.atk * 1.35;   // 粗略：含技能平均贡献
  const turnsToKill = Math.ceil(ehp / Math.max(1, rps));
  // 玩家能承受几次敌方攻击（def 减免 30%）
  const dmgTaken = Math.max(1, eatk - h.def * 0.3);
  const turnsToDie = Math.ceil(h.hp / dmgTaken);
  const cdList = Object.values(skills).map(s => parseInt(s.cooldown) || 3);
  const avgCd = cdList.reduce((a, b) => a + b, 0) / cdList.length;
  console.log(`  L${String(lv).padEnd(2)} vs ${zoneEnemy[0].padEnd(22)}: 杀敌 ${String(turnsToKill).padStart(2)} 回合 / 被打死 ${String(turnsToDie).padStart(2)} 回合` +
    ` → 技能可用约 ${Math.floor(turnsToKill / avgCd)} 次（平均CD ${avgCd.toFixed(1)}）`);
}

console.log('');
console.log('═══ 技能冷却分布 ═══');
const cds = Object.values(skills).map(s => parseInt(s.cooldown) || 0);
console.log('  冷却值: ' + cds.join(', ') + '  （单位：回合）');
console.log('  → 平均 ' + (cds.reduce((a, b) => a + b, 0) / cds.length).toFixed(1) +
  ' 回合；战斗通常 3-6 回合 → 一场最多放 1-2 个技能');
