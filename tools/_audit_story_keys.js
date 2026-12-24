// tools/_audit_story_keys.js — 审计剧情节点 textKey 与本地化表的真实匹配情况
// 目的：查清"剧情显示原始 key"的根因——是 key 完全不存在，还是后缀/前缀不一致。
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, '..');
const SA = path.join(ROOT, 'DragonRidgeLegend_Data', 'StreamingAssets');
const loc = JSON.parse(fs.readFileSync(path.join(SA, 'GeneratedData_Loc', 'LocalText_zh-CN.json'), 'utf8'));
const locKeys = new Set(Object.keys(loc));

// 收集所有剧情里引用的 textKey
const refs = [];
function walkStory(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) { walkStory(full); continue; }
    if (!e.name.endsWith('.json')) continue;
    const t = JSON.parse(fs.readFileSync(full, 'utf8'));
    for (const [storyKey, story] of Object.entries(t)) {
      for (const [nodeId, node] of Object.entries({ ...(story.nodes || {}), ...(story.midNodes || {}) })) {
        if (node.textKey) refs.push({ file: e.name, storyKey, nodeId, textKey: node.textKey });
        if (node.choices) {
          for (const c of node.choices) if (c.textKey) refs.push({ file: e.name, storyKey, nodeId: nodeId + '(choice)', textKey: c.textKey });
        }
      }
    }
  }
}
walkStory(path.join(SA, 'GeneratedData_Story'));

// 模拟 config_loader.get() 的完整 fallback 链（当前实现）
function resolve(key) {
  if (locKeys.has(key)) return { ok: true, via: '精确命中' };
  if (locKeys.has(key + '_text')) return { ok: true, via: 'fallback: key+_text' };
  const stripped = key.replace(/_text$/, '');
  if (locKeys.has(stripped)) return { ok: true, via: 'fallback: 去_text后缀' };
  return { ok: false, via: '未命中' };
}

const buckets = { '精确命中': [], 'fallback: key+_text': [], 'fallback: 去_text后缀': [], '未命中': [] };
for (const r of refs) {
  const res = resolve(r.textKey);
  buckets[res.via].push(Object.assign({}, r, { via: res.via }));
}

console.log('═══ 剧情 textKey 解析结果（共 ' + refs.length + ' 处引用）═══');
for (const [k, list] of Object.entries(buckets)) {
  console.log('  ' + k.padEnd(24) + list.length + ' 处');
}

if (buckets['未命中'].length) {
  console.log('');
  console.log('═══ 未命中的 key（游戏内会显示原始 key）═══');
  for (const r of buckets['未命中']) {
    console.log('  ' + r.file.padEnd(24) + r.textKey);
  }
  console.log('');
  console.log('═══ 候选修正（去掉 dialogue_ 前缀 + _text 后缀 是否存在于表）═══');
  for (const r of buckets['未命中']) {
    const cand = r.textKey.replace(/^dialogue_/, '').replace(/_text$/, '') + '_text';
    console.log('  ' + r.textKey.padEnd(36) + '→ ' + cand.padEnd(34) + (locKeys.has(cand) ? '✓ 表中存在' : '✗ 不存在'));
  }
}

if (buckets['fallback: 去_text后缀'].length) {
  console.log('');
  console.log('═══ 靠"去_text后缀" fallback 命中的（脆弱：依赖前缀完全一致）═══');
  for (const r of buckets['fallback: 去_text后缀']) {
    console.log('  ' + r.file.padEnd(24) + r.textKey + '  →  ' + r.textKey.replace(/_text$/, ''));
  }
}
