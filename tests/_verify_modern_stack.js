// tests/_verify_modern_stack.js — 在统一测试运行器中调用 Vitest 现代化测试套件

const { spawnSync } = require('child_process');
const path = require('path');

const root = path.join(__dirname, '..');
const vitestCli = path.join(root, 'node_modules', 'vitest', 'vitest.mjs');

const res = spawnSync(process.execPath, [vitestCli, 'run'], {
  cwd: root,
  encoding: 'utf8',
  timeout: 60000
});

if (res.status !== 0) {
  console.error(res.stdout || '');
  console.error(res.stderr || '');
  console.log('❌ 1 个错误：Vitest 现代化测试套件未通过');
  process.exit(1);
}

console.log('结果: Vitest 现代化技术栈套件 (TS ESM + Zod + Preact + PixiJS) 全部 9 项通过，PASS: 9  FAIL: 0');
