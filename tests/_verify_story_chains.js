// tools/_verify_story_chains.js — 剧情节点链完整性验证
// 验证点：
//   1. 所有 next / trueNode / falseNode 指向的节点都存在（无断链）
//   2. 所有节点的 textKey 能在本地化表解析出来（无原始 key 外泄）
//   3. 无孤儿节点（没有任何入边且不是 startNode）
//   4. 每个 story 的 startNode 存在
//   5. set_dialogue 已被彻底移除（该 action 执行器是 no-op，用了就是丢台词）
//   6. 章节过渡存在（序章/森林/洞窟/龙脊峰 各自有离场或入场过渡节点）
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets');
const loc = JSON.parse(fs.readFileSync(path.join(SA, 'GeneratedData_Loc', 'LocalText_zh-CN.json'), 'utf8'));
const locKeys = new Set(Object.keys(loc));

function resolveKey(key) {
  if (locKeys.has(key)) return true;
  if (locKeys.has(key + '_text')) return true;
  const s = key.replace(/_text$/, '');
  return locKeys.has(s);
}

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

const stories = [];
for (const sub of ['StoryGraph', 'ScenarioGraph']) {
  const dir = path.join(SA, 'GeneratedData_Story', sub);
  if (!fs.existsSync(dir)) continue;
  for (const f of fs.readdirSync(dir)) {
    if (!f.endsWith('.json')) continue;
    const t = JSON.parse(fs.readFileSync(path.join(dir, f), 'utf8'));
    for (const [key, story] of Object.entries(t)) stories.push({ file: sub + '/' + f, key, story });
  }
}

console.log('========================================');
console.log(' 剧情节点链完整性验证');
console.log('========================================');

let totalNodes = 0, brokenLinks = [], missingText = [], orphans = [];

for (const { file, key, story } of stories) {
  const nodes = { ...(story.nodes || {}), ...(story.midNodes || {}) };
  totalNodes += Object.keys(nodes).length;

  // 1) 断链检查
  for (const [nid, n] of Object.entries(nodes)) {
    for (const field of ['next', 'trueNode', 'falseNode']) {
      const target = n[field];
      if (target && !nodes[target]) {
        brokenLinks.push(`${file} ${nid}.${field} → ${target} (不存在)`);
      }
    }
    // 分支选项目标
    if (n.choices) {
      for (const c of n.choices) {
        if (c.next && !nodes[c.next]) {
          brokenLinks.push(`${file} ${nid}.choice(${c.textKey || '?'}) → ${c.next} (不存在)`);
        }
      }
    }
    if (n.nextStory && n.nextStory && !stories.some(s => s.key === n.nextStory)) {
      brokenLinks.push(`${file} ${nid}.nextStory → ${n.nextStory} (故事不存在)`);
    }
  }
  // 2) textKey 解析
  for (const [nid, n] of Object.entries(nodes)) {
    if (n.textKey && !resolveKey(n.textKey)) missingText.push(`${file} ${nid}: ${n.textKey}`);
    if (n.choices) for (const c of n.choices) {
      if (c.textKey && !resolveKey(c.textKey)) missingText.push(`${file} ${nid}(choice): ${c.textKey}`);
    }
  }
  // 3) 孤儿节点
  // 注意：midNodes 里 type='condition' 且带 triggerType 的节点是**触发入口**
  // （由 level_up / enemy_defeated / achievement 等事件触发），天然没有入边，
  // 不算孤儿。只有既非入口、也无任何入边的节点才是真孤儿。
  const start = story.startNode;
  const targets = new Set();
  for (const n of Object.values(nodes)) {
    for (const f of ['next', 'trueNode', 'falseNode']) if (n[f]) targets.add(n[f]);
    // 分支选项的目标节点也是入边
    if (n.choices) for (const c of n.choices) if (c.next) targets.add(c.next);
  }
  for (const [nid, n] of Object.entries(nodes)) {
    if (nid === start) continue;
    if (n.triggerType && n.type === 'condition') continue;   // 事件触发入口
    if (!targets.has(nid)) orphans.push(`${file} ${nid}`);
  }
  // startNode 存在性
  if (!nodes[start]) brokenLinks.push(`${file} startNode → ${start} (不存在)`);
}

check(`全部节点链无断链（${totalNodes} 节点 / ${stories.length} 故事）`, brokenLinks.length === 0,
  brokenLinks.slice(0, 4).join(' | '));
check('所有 textKey 均可解析（游戏内不显示原始 key）', missingText.length === 0,
  missingText.slice(0, 4).join(' | '));
check('无孤儿节点', orphans.length === 0, orphans.slice(0, 4).join(' | '));

// 5) set_dialogue 已清除
let sd = [];
for (const { file, story } of stories) {
  for (const [nid, n] of Object.entries({ ...(story.nodes || {}), ...(story.midNodes || {}) })) {
    if (n.action && n.action.indexOf('set_dialogue') >= 0) sd.push(`${file} ${nid}`);
  }
}
check('set_dialogue 已彻底清除（该 action 执行器为 no-op，用则丢台词）', sd.length === 0, sd.join(', '));

// 6) 章节过渡节点存在
const hasNode = (storyKey, nodeId) => {
  const s = stories.find(x => x.key === storyKey);
  if (!s) return false;
  return !!(s.story.nodes || {})[nodeId] || !!(s.story.midNodes || {})[nodeId];
};
check('序章有离场过渡 node_departure', hasNode('story_prologue', 'node_departure'));
check('序章有艾伦叮嘱 node_elder_advice（补回被丢弃的台词）', hasNode('story_prologue', 'node_elder_advice'));
check('第一章有升级评语 node_elder_continue（补回被丢弃的台词）', hasNode('story_forest', 'node_elder_continue'));
check('第二章有离场过渡 node_cavern_exit', hasNode('story_cavern', 'node_cavern_exit'));

console.log('\n========================================');
details.forEach(d => console.log(d));
console.log('========================================');
console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
console.log('========================================');
process.exit(fail === 0 ? 0 : 1);
