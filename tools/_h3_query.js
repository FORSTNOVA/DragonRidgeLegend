#!/usr/bin/env node
// tools/_h3_query.js — 批量查询 H3 视频任务
// 用法：node tools/_h3_query.js <model> <task_id> [task_id...]
const { spawnSync } = require('child_process');
const fs = require('fs');
const path = require('path');
const os = require('os');

const model = process.argv[2] || 'MiniMax-H3-Max';
const ids = process.argv.slice(3);
if (!ids.length) { console.error('用法: node _h3_query.js <model> <task_id...>'); process.exit(1); }

for (const id of ids) {
  const argsFile = path.join(os.tmpdir(), `h3q_${id}.json`);
  fs.writeFileSync(argsFile, JSON.stringify({ task_id: id, model }), 'utf8');
  const r = spawnSync('mcode-tools.cmd', ['connector', 'call', 'connector__matrix__query_video_generation', '--args-file', argsFile], {
    encoding: 'utf8', shell: true
  });
  const out = ((r.stdout || '') + (r.stderr || '')).trim();
  // 取出最后一行 JSON
  const lines = out.split('\n').filter(l => l.trim().startsWith('{'));
  let j = null;
  try { j = JSON.parse(lines[lines.length - 1]); } catch (e) { /* 解析失败则打印原文 */ }
  if (j) {
    console.log(`  [${id}] status=${j.status}`);
    if (j.video_url) console.log(`      url: ${j.video_url}`);
    if (j.file_id) console.log(`      file_id: ${j.file_id}`);
    if (j.error) console.log(`      error: ${j.error}`);
    if (j.description) console.log(`      desc: ${String(j.description).slice(0, 300)}`);
  } else {
    console.log(`  [${id}] 原始输出: ${out.slice(-400)}`);
  }
}
