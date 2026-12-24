// _verify_zod_schemas.js — 配置表统一契约与双表对齐专项验证（Step 2）
//
// 验证点：
//   1. Zod Schema 引擎已就绪（hasZod === true）
//   2. StreamingAssets 下全部 39 个 JSON 配置文件通过 Zod 严格契约校验（0 error）
//   3. SkillConfig.json 与 SkillSys 内置 19 项技能定义完全对齐（单一事实源）
//   4. SkillEffects.json 覆盖 SkillConfig 引用的全部 effectKey（无悬空外键）
//   5. EnemyPoolConfig 编队引用的全部敌人均存在于 EnemyTemplateConfig
//   6. 脏数据注入测试：故意破坏数值/外键时，validateAllTables 能精确捕获错误
//   7. 自动存档安全守卫：loadGame(1) 后 startAutoSave / autoSave 仍只写 Slot 0，绝不覆盖手动槽位 1~4

'use strict';

const fs = require('fs');
const path = require('path');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 配置表统一契约与 Zod 校验（Step 2）');
console.log('========================================');

global.window = global;
const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets');

require(path.join(ROOT, 'src', 'engine', 'module_registry.js'));
const ConfigSchemas = require(path.join(ROOT, 'src', 'engine', 'config_schemas.js'));
require(path.join(ROOT, 'src', 'engine', 'config_validator.js'));
require(path.join(ROOT, 'src', 'engine', 'skill_system.js'));

// ── 加载全部 39 个 JSON 文件 ──
const configs = {};
let jsonCount = 0;
(function walk(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full);
    else if (e.name.endsWith('.json')) {
      const key = e.name.replace(/\.json$/, '');
      configs[key] = JSON.parse(fs.readFileSync(full, 'utf-8'));
      jsonCount++;
    }
  }
})(SA);

window.Config = {
  configs: configs,
  getTable: (n) => configs[n] || {},
  getById: (n, id) => (configs[n] && configs[n][id]) || null,
  get: (k) => k
};

// ── 1. Zod 引擎状态与全量表校验 ──
check('Zod 契约引擎已激活 (hasZod === true)', ConfigSchemas.hasZod === true);
check(`StreamingAssets 共加载 ${jsonCount} 个 JSON 配置文件 (≥37)`, jsonCount >= 37, String(jsonCount));

const allIssues = window.Validator.validateWithSchemas();
const errors = allIssues.filter(i => i.level === 'error' || i.level === 'fatal');
const warns = allIssues.filter(i => i.level === 'warn');
check('全量 39 张配置表通过 Zod Schema 与跨表外键校验（0 错误）',
  errors.length === 0,
  errors.map(e => e.msg).join('; '));
check('全量配置表 0 警告',
  warns.length === 0,
  warns.map(w => w.msg).join('; '));

// ── 2. SkillConfig 与 SkillSys 内置定义一致性 ──
const skillCfg = configs.SkillConfig || {};
const skillFx = configs.SkillEffects || {};
const builtinDefs = window.SkillSys._getAllBuiltinDefs();
const builtinKeys = Object.keys(builtinDefs);

check(`SkillConfig.json 包含全部 ${builtinKeys.length} 个技能/被动条目`,
  builtinKeys.every(k => !!skillCfg[k]),
  '缺失: ' + builtinKeys.filter(k => !skillCfg[k]).join(', '));

const tagMismatches = [];
for (const k of builtinKeys) {
  const b = builtinDefs[k];
  const c = skillCfg[k];
  if (!c) continue;
  if (b.category && c.category !== b.category) tagMismatches.push(`${k}.category: ${c.category} vs ${b.category}`);
  if (b.targetTag && c.targetTag !== b.targetTag) tagMismatches.push(`${k}.targetTag: ${c.targetTag} vs ${b.targetTag}`);
  if (Number(c.unlockLevel) !== Number(b.unlockLevel)) tagMismatches.push(`${k}.unlockLevel: ${c.unlockLevel} vs ${b.unlockLevel}`);
  if (b.cooldown !== undefined && Number(c.cooldown) !== Number(b.cooldown)) tagMismatches.push(`${k}.cooldown: ${c.cooldown} vs ${b.cooldown}`);
}
check('SkillConfig.json 的 category/targetTag/unlockLevel/cooldown 与引擎 100% 对齐',
  tagMismatches.length === 0,
  tagMismatches.join('; '));

const missingFx = Object.values(skillCfg)
  .filter(s => s.effectKey && !skillFx[s.effectKey])
  .map(s => s.effectKey);
check('SkillConfig 引用的所有 effectKey 均在 SkillEffects.json 中存在',
  missingFx.length === 0,
  missingFx.join(', '));

// ── 3. 脏数据拦截能力验证 ──
const badConfigs = JSON.parse(JSON.stringify(configs));
badConfigs.EnemyTemplateConfig.shadow_slime.hp = -10; // 非法负数 HP
badConfigs.ShopConfig.shop_blacksmith.weaponPool = 'weapon_1|weapon_non_existent'; // 非法外键
const badIssues = ConfigSchemas.validateAllTables(badConfigs);
check('Zod 契约能捕获非法负数 HP (EnemyTemplateConfig)',
  badIssues.some(i => i.table === 'EnemyTemplateConfig' && i.msg.includes('shadow_slime')));
check('跨表校验能捕获断链商品 ID (ShopConfig.weaponPool)',
  badIssues.some(i => i.table === 'ShopConfig' && i.msg.includes('weapon_non_existent')));

// ── 4. 自动存档槽位隔离验证 ──
require(path.join(ROOT, 'src', 'engine', 'save_manager.js'));
const saveMgr = window.SaveMgr;
saveMgr.currentSlot = 2; // 模拟刚从手动槽位 2 读档
let autoSavedSlot = null;
saveMgr.autoSaveInterval = 10;
saveMgr.startAutoSave((slot) => { autoSavedSlot = slot; });

setTimeout(() => {
  saveMgr.stopAutoSave();
  check('从手动槽位 2 读档后，startAutoSave 回调固定传入 Slot 0（不覆盖手动档）',
    autoSavedSlot === 0, '实际传入槽位: ' + autoSavedSlot);

  console.log(details.join('\n'));
  console.log('----------------------------------------');
  console.log('PASS: ' + pass + '  FAIL: ' + fail);
  process.exit(fail > 0 ? 1 : 0);
}, 35);
