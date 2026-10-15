// _audit_direct_calls.js — 跨模块直调分类审计（阶段 2.4，一次性工具）
// 背景：全项目 355 处 window.<Module>.<method>() 直调。事件迁移判定规则（EVENTS.md §2）：
//   迁：不需要返回值（fire-and-forget）+ 发射方不关心谁接收 + 不在热路径内层循环
//   留：查询型（需要返回值）/ 恰好一个订阅者且发射方依赖其副作用 / 语义未收敛的多态调用
//
// 本脚本用静态启发式把全部调用点分成三类：
//   QUERY    — 返回值被使用（赋值/条件/返回/参与表达式）→ 保留直调
//   NOTIFY   — 裸语句调用（返回值丢弃）→ 迁移候选，附方法名启发式二次分级
//   GUARDED  — 出现在 if 条件里的调用 → 查询型（条件依赖返回值），保留
// 判定不了的一律标 REVIEW。输出按被调模块分组，供人工逐条确认后批量迁移。
//
// 用法：node tools/_audit_direct_calls.js [--json]

const fs = require('fs');
const path = require('path');

const root = path.join(__dirname, '..');
const SRC = path.join(root, 'src');

// 扫描范围：引擎 + UI + 根级 js（排除 node_modules / build）
const files = [];
(function walk(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    if (e.name === 'node_modules' || e.name === 'build' || e.name.startsWith('.')) continue;
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p);
    else if (e.name.endsWith('.js')) files.push(p);
  }
})(SRC);
for (const f of ['app.js', 'ipc_utils.js', 'main.js', 'preload.js']) {
  const p = path.join(root, f);
  if (fs.existsSync(p)) files.push(p);
}

// 通知型方法名启发式：动作词开头的方法大概率是通知（返回值无意义）
const NOTIFY_RE = /^(set|play|sfx|switch|show|hide|render|draw|update|clear|reset|add|earn|check|save|stop|start|emit|push|remove|flush|resume|trigger|earn|recalc|apply|open|close|closeAll|init|destroy|log|warn|notify|refresh|repaint|resumeAfter|clearQueue|flushQueue|screenFlash|screenShake|hitPlayer|enemyDefeat|bossDefeat|sceneTransition|switchTownBGM|switchAmbience|switchZoneBGM|playSfx|playBGM)\w*/i;
// 查询型方法名启发式：get/is/can/has/check 类（check 例外多，保守归 REVIEW）
const QUERY_RE = /^(get|is|has|can|find|calc|resolve|list|count)\w*/i;

const calls = [];
for (const file of files) {
  const rel = path.relative(root, file).replace(/\\/g, '/');
  const lines = fs.readFileSync(file, 'utf8').split('\n');
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    // 匹配 window.Module.method( 形式；排除定义侧 window.X = / window.X.y =
    const re = /window\.([A-Z][A-Za-z0-9]*)\.([a-zA-Z_$][\w$]*)\s*\(/g;
    let m;
    while ((m = re.exec(line))) {
      if (/window\.[A-Z][\w$]*\s*=/.test(line) && !/\)\s*;?\s*$/.test(line.split('=')[1] || '')) continue;
      const [, mod, meth] = m;
      const stmt = line.trim();
      let cls;
      const before = line.slice(0, m.index).trim();
      const usedInCondition = /(if\s*\(|while\s*\(|\?\s*|&&\s*|\|\|\s*|===\s*|!==?\s*|return\s+)$/.test(before);
      const assigned = /(=|=>|return\s+|await\s+)$/.test(before) || /[=(]\s*await\s*$/.test(before);
      if (usedInCondition) cls = 'GUARDED';
      else if (assigned) cls = 'QUERY';
      else if (/^window\./.test(stmt) && /;?\s*$/.test(stmt) && !/\)\s*[+*/<>&|?:.]/.test(stmt)) {
        // 裸语句：整行基本就是这次调用
        cls = NOTIFY_RE.test(meth) ? 'NOTIFY' : (QUERY_RE.test(meth) ? 'QUERY?' : 'REVIEW');
      } else {
        cls = 'REVIEW';
      }
      calls.push({ file: rel, line: i + 1, mod, meth, cls, stmt: stmt.slice(0, 160) });
    }
  }
}

// 汇总
const byCls = {};
for (const c of calls) byCls[c.cls] = (byCls[c.cls] || 0) + 1;
const byMod = {};
for (const c of calls) {
  byMod[c.mod] = byMod[c.mod] || { total: 0, NOTIFY: 0 };
  byMod[c.mod].total++;
  if (c.cls === 'NOTIFY') byMod[c.mod].NOTIFY++;
}

console.log('════════ 跨模块直调分类审计（阶段 2.4） ════════');
console.log('扫描文件: ' + files.length + ' 个，调用点: ' + calls.length + ' 处\n');
console.log('按分类:');
for (const [k, v] of Object.entries(byCls).sort((a, b) => b[1] - a[1])) {
  console.log('  ' + k.padEnd(8) + v);
}
console.log('\n按被调模块（仅列 NOTIFY 候选 >0 的模块）:');
for (const [mod, v] of Object.entries(byMod).sort((a, b) => b[1].NOTIFY - a[1].NOTIFY)) {
  if (v.NOTIFY > 0) console.log('  ' + mod.padEnd(14) + ' NOTIFY候选 ' + String(v.NOTIFY).padStart(3) + ' / 共 ' + v.total);
}

const json = process.argv.includes('--json');
if (json) {
  console.log('\n════ NOTIFY 候选明细 ════');
  for (const c of calls.filter(x => x.cls === 'NOTIFY')) {
    console.log(JSON.stringify(c));
  }
  console.log('\n════ REVIEW 明细 ════');
  for (const c of calls.filter(x => x.cls === 'REVIEW')) {
    console.log(JSON.stringify(c));
  }
} else {
  console.log('\n详细清单: node tools/_audit_direct_calls.js --json');
}
