// _html_binding_check.js — 核对 index.html/test.html 内联事件绑定与全局/方法定义
const fs = require('fs');
const path = require('path');

const html = fs.readFileSync(path.join(__dirname, '..', 'src', 'index.html'), 'utf-8') + '\n' + fs.readFileSync(path.join(__dirname, '..', 'src', 'test.html'), 'utf-8');
const handlers = new Set();
for (const m of html.matchAll(/on(?:click|input|change)="([^"]+)"/g)) {
  for (const f of m[1].matchAll(/([A-Za-z_$][\w$]*)\s*\(/g)) handlers.add(f[1]);
  for (const f of m[1].matchAll(/([A-Za-z_$][\w$]*)\.[A-Za-z_$][\w$]*\s*\(/g)) handlers.add(f[1]);
}
console.log('HTML 内联处理器引用:', [...handlers].sort().join(', '));

const js = [];
(function walk(d) {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const f = path.join(d, e.name);
    if (e.isDirectory()) walk(f);
    else if (e.name.endsWith('.js')) js.push({ name: f, src: fs.readFileSync(f, 'utf-8') });
  }
})(path.join(__dirname, '..', 'src'));
const all = js.map(j => j.src).join('\n');

for (const h of handlers) {
  const definedAsGlobal = new RegExp('window\\.' + h + '\\s*=').test(all);
  if (!definedAsGlobal) {
    // 可能是 onclick 里直接用的裸全局函数（如 window._toggleLog）
    const bare = new RegExp('(^|\\n)' + h + '\\s*[:=]').test(all);
    if (!bare) console.log('!! 未定义全局:', h);
  }
}

// 检查 handler 里的 对象.方法 对
const pairs = new Set();
for (const m of html.matchAll(/on(?:click|input|change)="([^"]+)"/g)) {
  for (const p of m[1].matchAll(/([A-Za-z_$][\w$]*)\s*\.\s*([A-Za-z_$][\w$]*)\s*\(/g)) {
    pairs.add(p[1] + '.' + p[2]);
  }
}
for (const p of pairs) {
  const [obj, meth] = p.split('.');
  const found = new RegExp(meth + '\\s*\\(').test(all);
  if (!found) console.log('!! 可能缺失方法:', p);
}

// 收集 index.html 所有 id，与 js 中 getElementById 对比
const htmlIds = new Set();
for (const m of html.matchAll(/id="([^"]+)"/g)) htmlIds.add(m[1]);
const missingIds = new Map();
for (const j of js) {
  for (const m of j.src.matchAll(/getElementById\(['"]([^'"]+)['"]\)/g)) {
    if (!htmlIds.has(m[1])) {
      if (!missingIds.has(m[1])) missingIds.set(m[1], []);
      missingIds.get(m[1]).push(j.name);
    }
  }
}
console.log('\ngetElementById 引用但 HTML 中不存在的 id:');
for (const [id, files] of missingIds) console.log('  -', id, '<=', files.join(', '));
console.log('done');
