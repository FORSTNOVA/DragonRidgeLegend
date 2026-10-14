// _peak_trigger_check.js — 临时检查 Story_Peak midNodes 的 triggerType
const fs = require('fs');
const path = require('path');
const g = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData_Story', 'StoryGraph', 'Story_Peak.json'), 'utf-8')).story_peak;
console.log('=== Story_Peak midNodes ===');
for (const [nid, n] of Object.entries(g.midNodes || {})) {
  console.log(nid, '| type=', n.type, '| triggerType=', n.triggerType || '-', '| next=', n.next || '-', '| enemyKey=', n.enemyKey || '-');
}
console.log('=== Story_Peak nodes 链 ===');
let cur = g.startNode; let i = 0;
while (cur && i < 30) {
  const n = g.nodes[cur];
  if (!n) break;
  console.log(cur, '| type=', n.type, '| next=', n.next || '-', '| action=', (n.action || '').slice(0, 80));
  cur = n.next; i++;
}
// obtained_hero_blade 在哪个图的哪个节点？
const dir = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData_Story');
function walk(d) {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const f = path.join(d, e.name);
    if (e.isDirectory()) walk(f);
    else if (e.name.endsWith('.json')) {
      const j = JSON.parse(fs.readFileSync(f, 'utf-8'));
      for (const gv of Object.values(j)) {
        const all = Object.assign({}, gv.midNodes || {}, gv.nodes || {});
        for (const [nid, n] of Object.entries(all)) {
          if ((n.action || '').indexOf('obtained_hero_blade') !== -1) console.log('obtained_hero_blade 出现在:', e.name, '->', nid);
          if ((n.action || '').indexOf('intro_shown') !== -1) console.log('intro_shown 出现在:', e.name, '->', nid);
        }
      }
    }
  }
}
walk(dir);
