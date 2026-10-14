// _data_audit.js — DragonRidgeLegend 数据引用完整性审计（只读，不修改任何文件）
// 用法: node _data_audit.js
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets');

// ── 加载全部 JSON ──
const configs = {};
(function walk(dir, prefix) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full, prefix + '/' + e.name);
    else if (e.name.endsWith('.json')) {
      const key = e.name.replace(/\.json$/, '');
      try { configs[key] = JSON.parse(fs.readFileSync(full, 'utf-8')); }
      catch (err) { console.log('PARSE ERROR', key, err.message); }
    }
  }
})(SA, '');

const issues = { high: [], med: [], low: [], info: [] };
function report(sev, cat, msg) { issues[sev].push(`[${cat}] ${msg}`); }
function table(name) { return configs[name]; }

// ── 0. 基础表存在性 ──
const REQUIRED = ['GameParams', 'HeroConfig', 'EnemyConfig', 'EnemyPoolConfig', 'WeaponConfig',
  'ArmorConfig', 'SkillConfig', 'SkillEffects', 'LevelCurve', 'ZoneConfig', 'QuestConfig',
  'ActivityConfig', 'ShopConfig', 'ConsumableConfig', 'InnConfig', 'TitleConfig',
  'FatigueMoodConfig', 'CalendarEvents', 'NpcConfig', 'NpcDialogue', 'NpcSchedule',
  'DialogueConfig', 'AchievementConfig', 'AchievementReward', 'LocalText_zh-CN', 'LocalText_en'];
for (const t of REQUIRED) if (!table(t)) report('high', '表缺失', t);

// ── 1. 本地化 key 收集 ──
const zh = table('LocalText_zh-CN') || {};
const en = table('LocalText_en') || {};
const zhKeys = new Set(Object.keys(zh));
const enKeys = new Set(Object.keys(en));
const missingInEn = [...zhKeys].filter(k => !enKeys.has(k));
const missingInZh = [...enKeys].filter(k => !zhKeys.has(k));
report('low', '本地化', `LocalText_en 缺失 ${missingInEn.length} 个 key（相对 zh-CN）`);
report('low', '本地化', `LocalText_zh-CN 缺失 ${missingInZh.length} 个 key（相对 en）`);
if (missingInEn.length > 0) report('low', '本地化', 'en 缺失示例: ' + missingInEn.slice(0, 40).join(', '));

// 递归收集所有配置中的本地化 *Key 字段引用
const LOC_KEY_FIELDS = ['nameKey', 'descKey', 'titleKey', 'textKey', 'greetingKey', 'greetingKeyLow',
  'greetingKeyNormal', 'tipKey', 'unlockDialogueKey', 'defaultTextKey'];
const locRefs = new Map(); // key -> [source]
function collectKeys(obj, source, pathStr) {
  if (Array.isArray(obj)) { obj.forEach((v, i) => collectKeys(v, source, pathStr + '[' + i + ']')); return; }
  if (obj && typeof obj === 'object') {
    for (const [k, v] of Object.entries(obj)) collectKeys(v, source, pathStr + '.' + k);
    return;
  }
  const field = pathStr.split('.').pop() || '';
  const isStoryKey = field === 'storyKey' && source === 'EnemyConfig';
  if (typeof obj === 'string' && (LOC_KEY_FIELDS.includes(field) || isStoryKey)) {
    // 修复（2026-10-10）：空串是本项目"该字段不适用"的占位约定
    // （如 HeroConfig 2-11 条 descKey:""），此前被算作"引用缺失 key"误报。
    if (obj.trim() === '') return;
    if (!locRefs.has(obj)) locRefs.set(obj, []);
    locRefs.get(obj).push(source + ':' + pathStr);
  }
}
for (const [name, data] of Object.entries(configs)) {
  if (name.startsWith('LocalText')) continue;
  collectKeys(data, name, name);
}
// 跨表引用字段（如 nameKey 引用的值）——去重后检查
let locOk = 0, locMiss = 0;
const locMissList = [];
for (const [k, srcs] of locRefs) {
  if (zhKeys.has(k) || enKeys.has(k)) locOk++;
  else { locMiss++; locMissList.push(`${k} (from ${srcs.slice(0, 2).join('; ')})`); }
}
report(locMiss > 0 ? 'med' : 'info', '本地化', `配置引用的本地化 key: ${locOk} 命中 / ${locMiss} 缺失`);
if (locMissList.length) report('med', '本地化缺失key', locMissList.join('\n    '));

// ── 2. EnemyPoolConfig 编队引用检查 ──
const enemyCfg = table('EnemyConfig') || {};
const poolCfg = table('EnemyPoolConfig') || {};
const tmplKeys = new Set(['shadow_slime','forest_boar','goblin_scout','shadow_ranger','shadow_wolf_pup',
  'goblin_warrior','skeleton_guard','dark_mage','dark_cultist','shadow_wolf','rock_golem','shadow_whelp',
  'bandit_scout','corrupt_knight','shadow_stalker','corrupted_mage','shadow_beast','ancient_guardian',
  'dragon_spirit','shadow_knight','royal_traitor','shadow_elite','dark_bishop','void_knight','void_voice',
  'netharion','venom_spider','forest_spirit','wild_guardian','dragon_tooth_soldier','rift_creature',
  'dragon_blood_berserker','ancient_dragon_golem','memory_of_selvator','mountain_bandit','wind_drake',
  'shadow_assassin','corrupt_priest','flesh_golem','crystal_scorpion','void_spawn','fire_lizard']);
for (const [zone, pool] of Object.entries(poolCfg)) {
  if (pool.formations) {
    pool.formations.forEach((fm, i) => {
      const all = [...(fm.front || []), ...(fm.back || [])];
      if (all.length === 0) report('med', '编队', `${zone}[${i}] 空编队`);
      all.forEach(ek => {
        if (!tmplKeys.has(ek) && !enemyCfg[ek]) report('med', '编队', `${zone}[${i}] 引用未知敌人 '${ek}'`);
      });
    });
  }
}
// ZoneConfig.enemyPoolKey -> EnemyPoolConfig
const zoneCfg = table('ZoneConfig') || {};
for (const [id, zc] of Object.entries(zoneCfg)) {
  if (zc.enemyPoolKey && !poolCfg[zc.enemyPoolKey]) report('med', 'ZoneConfig', `${id} enemyPoolKey='${zc.enemyPoolKey}' 在 EnemyPoolConfig 中不存在`);
  if (zc.key) {
    const expectId = 'zone_' + zc.key;
    if (expectId !== id) report('low', 'ZoneConfig', `${id} 的 inner key=${zc.key} 与 id 不一致`);
  }
}
// EnemyConfig 的 nameKey/storyKey
for (const [id, e] of Object.entries(enemyCfg)) {
  if (e.nameKey && !zhKeys.has(e.nameKey) && !enKeys.has(e.nameKey)) report('low', 'EnemyConfig', `${id} nameKey='${e.nameKey}' 无本地化`);
  if (e.storyKey && !zhKeys.has(e.storyKey) && !enKeys.has(e.storyKey)) report('low', 'EnemyConfig', `${id} storyKey='${e.storyKey}' 无本地化`);
}

// ── 3. ShopConfig 商品池引用 ──
const weaponCfg = table('WeaponConfig') || {};
const armorCfg = table('ArmorConfig') || {};
const consumCfg = table('ConsumableConfig') || {};
const shopCfg = table('ShopConfig') || {};
for (const [id, shop] of Object.entries(shopCfg)) {
  for (const [poolName, tbl] of [['weaponPool', weaponCfg], ['armorPool', armorCfg], ['consumablePool', consumCfg]]) {
    const pipe = shop[poolName] || '';
    pipe.split('|').forEach(pid => {
      if (pid && !tbl[pid]) report('med', 'ShopConfig', `${id} ${poolName} 引用 '${pid}' 在 ${poolName === 'weaponPool' ? 'WeaponConfig' : poolName === 'armorPool' ? 'ArmorConfig' : 'ConsumableConfig'} 中不存在`);
    });
  }
  if (shop.npcKey && !table('NpcConfig')[shop.npcKey]) report('med', 'ShopConfig', `${id} npcKey='${shop.npcKey}' 不在 NpcConfig`);
}
// 装备/消耗品的 nameKey
for (const [id, w] of Object.entries(weaponCfg)) if (w.nameKey && !zhKeys.has(w.nameKey) && !enKeys.has(w.nameKey)) report('low', 'WeaponConfig', `${id} nameKey='${w.nameKey}' 无本地化`);
for (const [id, a] of Object.entries(armorCfg)) if (a.nameKey && !zhKeys.has(a.nameKey) && !enKeys.has(a.nameKey)) report('low', 'ArmorConfig', `${id} nameKey='${a.nameKey}' 无本地化`);
for (const [id, c] of Object.entries(consumCfg)) if (c.nameKey && !zhKeys.has(c.nameKey) && !enKeys.has(c.nameKey)) report('low', 'ConsumableConfig', `${id} nameKey='${c.nameKey}' 无本地化`);

// ── 4. SkillConfig / SkillEffects ──
const skillCfg = table('SkillConfig') || {};
const skillFx = table('SkillEffects') || {};
for (const [id, s] of Object.entries(skillCfg)) {
  if (s.effectKey && !skillFx[s.effectKey]) report('med', 'SkillConfig', `${id} effectKey='${s.effectKey}' 不在 SkillEffects`);
  if (s.nameKey && !zhKeys.has(s.nameKey) && !enKeys.has(s.nameKey)) report('low', 'SkillConfig', `${id} nameKey='${s.nameKey}' 无本地化`);
}

// ── 5. QuestConfig 链 ──
const questCfg = table('QuestConfig') || {};
const questIds = new Set(Object.keys(questCfg));
for (const [id, q] of Object.entries(questCfg)) {
  if (q.nextQuest && !questIds.has(q.nextQuest)) report('med', 'QuestConfig', `${id} nextQuest='${q.nextQuest}' 不存在`);
}

// ── 6. Story / Scenario 图检查 ──
const npcCfg = table('NpcConfig') || {};
const npcIds = new Set(Object.keys(npcCfg));
const knownSpeakers = new Set(['narrator', 'hero', 'rio', 'leo', 'player', ...npcIds]);
const graphFlags = new Set();   // 图中引用/设置的 flag
const graphQuests = new Map();  // questId -> source
const graphDialogues = new Map(); // dialogueId -> source
function parsePipe(str) {
  const parts = String(str || '').split('|');
  const pairs = [];
  for (let i = 0; i + 1 < parts.length; i += 2) pairs.push([parts[i], parts[i + 1]]);
  return pairs;
}
function checkNodeRef(gname, nid, n, allNodeIds, pathStr) {
  for (const [field, target] of [['next', n.next], ['trueNode', n.trueNode], ['falseNode', n.falseNode]]) {
    if (target && !allNodeIds.has(target)) report('high', gname, `node '${nid}' ${pathStr}${field}='${target}' 目标节点不存在（死链）`);
  }
  if (n.speaker && !knownSpeakers.has(n.speaker)) report('med', gname, `node '${nid}' speaker='${n.speaker}' 不在 NpcConfig/内置列表`);
  if (n.textKey && !zhKeys.has(n.textKey) && !enKeys.has(n.textKey) && !dialogueCfg[n.textKey]) report('med', gname, `node '${nid}' textKey='${n.textKey}' 无本地化且非DialogueConfig id`);
  if (n.enemyKey) {
    if (!tmplKeys.has(n.enemyKey) && !enemyCfg[n.enemyKey]) report('med', gname, `node '${nid}' enemyKey='${n.enemyKey}' 无对应敌人`);
  }
  if (Array.isArray(n.choices)) {
    n.choices.forEach((c, i) => {
      if (c.next && !allNodeIds.has(c.next)) report('high', gname, `node '${nid}' choice[${i}] next='${c.next}' 目标节点不存在`);
      if (c.textKey && !zhKeys.has(c.textKey) && !enKeys.has(c.textKey)) report('low', gname, `node '${nid}' choice[${i}] textKey='${c.textKey}' 无本地化`);
    });
  }
  for (const pair of parsePipe(n.action)) {
    const [op, val] = pair;
    if (op === 'set_flag' || op === 'setFlag') graphFlags.add(val);
    else if (op === 'clear_flag') graphFlags.add(val);
    else if (op === 'set_quest' || op === 'setQuest') { if (!questIds.has(val)) report('med', gname, `node '${nid}' action set_quest='${val}' 不在 QuestConfig`); }
    else if (op === 'set_dialogue' || op === 'setDialogue') { if (!dialogueCfg[val]) report('med', gname, `node '${nid}' action set_dialogue='${val}' 不在 DialogueConfig`); }
  }
  for (const pair of parsePipe(n.condition)) {
    if (pair[0] === 'flag' || pair[0] === 'not_flag' || pair[0] === 'notFlag') graphFlags.add(pair[1]);
  }
}
function checkGraph(g, gname) {
  const nodes = g.nodes || {};
  const mids = g.midNodes || {};
  const allNodes = { ...mids, ...nodes };
  const allNodeIds = new Set(Object.keys(allNodes));
  if (g.startNode && !allNodeIds.has(g.startNode)) report('med', gname, `startNode='${g.startNode}' 不存在于节点集合`);
  for (const [nid, n] of Object.entries(allNodes)) checkNodeRef(gname, nid, n, allNodeIds, '');
  for (const pair of parsePipe(g.triggerCondition)) {
    if (['flag', 'not_flag', 'notFlag'].includes(pair[0])) graphFlags.add(pair[1]);
  }
}
const dialogueCfg = table('DialogueConfig') || {};
for (const [name, data] of Object.entries(configs)) {
  if (!/^(Story_|Scenario_)/.test(name)) continue;
  for (const g of Object.values(data)) checkGraph(g, name);
}
// ── 6b. 代码中使用的 flag 集合（从 src 提取 story.xxx / setFlag('xxx')） ──
const codeFlags = new Set();
(function scanCode(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) { if (e.name !== 'node_modules') scanCode(full); continue; }
    if (!/\.(js|html)$/.test(e.name)) continue;
    const src = fs.readFileSync(full, 'utf-8');
    for (const m of src.matchAll(/['"](\w+_\w+)['"]\s*[:=]/g)) { /* skip */ }
    for (const m of src.matchAll(/\b(?:story|flags|storyState)\s*\[['"](\w+)['"]\]|\bsetFlag\(['"](\w+)['"]\)|\bflags\.(\w+)|\bstoryState\.(\w+)/g)) {
      const f = m[1] || m[2] || m[3] || m[4];
      if (f) codeFlags.add(f);
    }
  }
})(path.join(ROOT, 'src'));
// 图中的 flag 与代码 flag 对照（仅报告代码中从未出现的图 flag）
const orphanGraphFlags = [...graphFlags].filter(f => !codeFlags.has(f));
report('info', 'Story图', `图中引用 flag ${graphFlags.size} 个，代码中出现 ${codeFlags.size} 个；图中独有 ${orphanGraphFlags.length}: ${orphanGraphFlags.join(', ')}`);

// ── 7. Npc 相关 ──
const npcDialogue = table('NpcDialogue') || {};
const npcSched = table('NpcSchedule') || {};
for (const [id, nd] of Object.entries(npcDialogue)) {
  if (nd.npcKey && !npcIds.has(nd.npcKey)) report('med', 'NpcDialogue', `${id} npcKey='${nd.npcKey}' 不在 NpcConfig`);
  if (nd.defaultTextKey && !zhKeys.has(nd.defaultTextKey) && !enKeys.has(nd.defaultTextKey)) report('low', 'NpcDialogue', `${id} defaultTextKey='${nd.defaultTextKey}' 无本地化`);
  for (const [cond, dkey] of Object.entries(nd.conditionalDialogues || {})) {
    if (!dialogueCfg[dkey]) report('med', 'NpcDialogue', `${id} 条件对话 '${dkey}' 不在 DialogueConfig`);
  }
}
for (const [id, ns] of Object.entries(npcSched)) {
  if (ns.npcKey && !npcIds.has(ns.npcKey)) report('med', 'NpcSchedule', `${id} npcKey='${ns.npcKey}' 不在 NpcConfig`);
}
for (const [id, d] of Object.entries(dialogueCfg)) {
  if (d.speakerKey && !knownSpeakers.has(d.speakerKey)) report('med', 'DialogueConfig', `${id} speakerKey='${d.speakerKey}' 不在 NpcConfig`);
}
// NpcConfig 的立绘
const npcImgs = new Set((fs.existsSync(path.join(SA, 'assets/images/npc')) ? fs.readdirSync(path.join(SA, 'assets/images/npc')) : []).map(f => f.replace(/\.png$/, '')));
for (const [id, n] of Object.entries(npcCfg)) {
  if (n.portraitKey) {
    const mapped = 'npc_' + n.portraitKey.replace(/^portrait_/, '');
    if (!npcImgs.has(mapped)) report('low', 'NpcConfig', `${id} portraitKey='${n.portraitKey}' 无立绘文件 ${mapped}.png`);
  }
}

// ── 8. Inn / 成就 ──
const innCfg = table('InnConfig') || {};
for (const [id, inn] of Object.entries(innCfg)) {
  if (inn.npcKey && !npcIds.has(inn.npcKey)) report('med', 'InnConfig', `${id} npcKey='${inn.npcKey}' 不在 NpcConfig`);
}
const achCfg = table('AchievementConfig') || {};
const achReward = table('AchievementReward') || {};
const achIds = new Set(Object.keys(achCfg));
for (const [id, r] of Object.entries(achReward)) {
  if (r.achieveKey && !achIds.has(r.achieveKey)) report('med', 'AchievementReward', `${id} achieveKey='${r.achieveKey}' 不在 AchievementConfig`);
}
// 奖励缺失的成就
const rewarded = new Set(Object.values(achReward).map(r => r.achieveKey));
const unrewarded = [...achIds].filter(a => !rewarded.has(a));
report('info', '成就', `${unrewarded.length} 个成就无奖励条目: ${unrewarded.join(', ')}`);

// ── 9. GameParams ──
const gp = table('GameParams') || {};
const gpKeys = new Set(Object.values(gp).map(e => e.key));
// 从代码提取 getParam('xxx') / getParamNum('xxx')
const codeParams = new Set();
(function scan2(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) { scan2(full); continue; }
    if (!/\.js$/.test(e.name)) continue;
    const src = fs.readFileSync(full, 'utf-8');
    for (const m of src.matchAll(/getParam(?:Num)?\(['"]([A-Za-z0-9_]+)['"]/g)) codeParams.add(m[1]);
  }
})(path.join(ROOT, 'src'));
const missingParams = [...codeParams].filter(p => !gpKeys.has(p));
const unusedParams = [...gpKeys].filter(p => !codeParams.has(p));
report(missingParams.length ? 'med' : 'info', 'GameParams', `代码引用参数 ${codeParams.size} 个；GameParams.json 缺失: ${missingParams.join(', ') || '无'}`);
report('info', 'GameParams', `GameParams.json 中代码从未引用（疑似死配置）: ${unusedParams.join(', ') || '无'}`);

// ── 10. LevelCurve 覆盖 ──
const lc = table('LevelCurve') || {};
const lcMax = Math.max(...Object.values(lc).map(e => parseInt(e.level) || 0));
const maxLevel = gpKeys.has('maxLevel') ? parseInt(gp[Object.keys(gp).find(k => gp[k].key === 'maxLevel')].value) : NaN;
report('med', 'LevelCurve', `LevelCurve 覆盖 Lv.1-${lcMax}，但 GameParams.maxLevel=${maxLevel} —— 超出部分无曲线数据（若代码无 fallback 将出问题）`);

// ── 11. 活动 / 日历事件 ──
const actCfg = table('ActivityConfig') || {};
const calCfg = table('CalendarEvents') || {};
for (const [id, a] of Object.entries(actCfg)) {
  if (a.nameKey && !zhKeys.has(a.nameKey) && !enKeys.has(a.nameKey)) report('low', 'ActivityConfig', `${id} nameKey='${a.nameKey}' 无本地化`);
  for (const sk of Object.keys((a.rewards || {}).stats || {})) {
    if (!['STR','AGI','CON','INT','CHA','WIL'].includes(sk)) report('med', 'ActivityConfig', `${id} rewards.stats 未知属性 '${sk}'`);
  }
}
for (const [id, ce] of Object.entries(calCfg)) {
  if (ce.nameKey && !zhKeys.has(ce.nameKey) && !enKeys.has(ce.nameKey)) report('low', 'CalendarEvents', `${id} nameKey='${ce.nameKey}' 无本地化`);
  if (ce.key && id !== 'event_' + ce.key) report('low', 'CalendarEvents', `${id} inner key='${ce.key}' 与 id 前缀不一致`);
}

// ── 输出 ──
console.log('══════════════ 数据引用完整性审计 ══════════════');
for (const sev of ['high', 'med', 'low', 'info']) {
  console.log(`\n── ${sev.toUpperCase()} (${issues[sev].length}) ──`);
  for (const line of issues[sev]) console.log(line);
}
console.log('\n合计: high=' + issues.high.length + ' med=' + issues.med.length + ' low=' + issues.low.length + ' info=' + issues.info.length);
