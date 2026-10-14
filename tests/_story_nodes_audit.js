// _story_nodes_audit.js — 盘点故事节点类型（临时）
const fs = require('fs');
const path = require('path');
const dir = path.join(__dirname, '..', 'DragonRidgeLegend_Data', 'StreamingAssets', 'GeneratedData_Story');
const typeCount = {};
const choiceNodes = [];
const unknownNodes = [];
function walk(d) {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const f = path.join(d, e.name);
    if (e.isDirectory()) walk(f);
    else if (e.name.endsWith('.json')) {
      const j = JSON.parse(fs.readFileSync(f, 'utf-8'));
      for (const g of Object.values(j)) {
        const all = Object.assign({}, g.midNodes || {}, g.nodes || {});
        for (const [nid, n] of Object.entries(all)) {
          typeCount[n.type] = (typeCount[n.type] || 0) + 1;
          if (n.choices) choiceNodes.push(nid + ': type=' + n.type + ' choices=' + JSON.stringify(n.choices).slice(0, 220));
          if (['dialogue', 'cutscene', 'action', 'condition', 'battle', 'end', 'branch'].indexOf(n.type) === -1) unknownNodes.push(nid + '=' + n.type);
        }
      }
    }
  }
}
walk(dir);
console.log('节点类型分布:', JSON.stringify(typeCount));
console.log('选择节点:');
choiceNodes.forEach(c => console.log('  ' + c));
console.log('未知类型节点:', unknownNodes.join(', ') || '(无)');
