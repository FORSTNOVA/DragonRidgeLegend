// _verify_module_registry.js — 全局模块注册表验证（阶段 2.5）
// 背景：31 个 window 全局名收敛到 window.DRL.register。兼容期策略：
//   读 window.<Name> → 开发环境首次打印一次 deprecation 提示，值与 DRL.<Name> 一致
//   写 window.<Name> → 静默写穿到注册表（测试桩 window.X = {...} 依赖）
//
// 验证点：
//   1. register 挂载：DRL.<Name> 与 window.<Name> 同值
//   2. 兼容读：dev 环境首次访问 console.warn 恰好一次，二次访问不再 warn
//   3. 写穿：window.<Name> = v 后 DRL.<Name> 同步更新
//   4. names()/has() 清单正确
//   5. 打包环境（__isPackaged=true）访问不 warn

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' 全局模块注册表验证（阶段 2.5）');
console.log('========================================');

// ── 桩环境 ──
global.window = global;
const warns = [];
const origWarn = console.warn;
console.warn = (...a) => { warns.push(a.join(' ')); };   // 从一开始就捕获，register 后的首次读取会计数

require('../src/engine/module_registry.js');
const DRL = window.DRL;

check('module_registry 加载并创建 window.DRL', DRL && typeof DRL.register === 'function');

// ── 1. register 挂载：DRL 路径可读 ──
{
  const fake = { ping: 1 };
  DRL.register('TestMod', fake);
  check('DRL.TestMod 可读且同值', DRL.TestMod === fake);
}

// ── 2. 兼容读：dev 首次 warn 一次 ──
{
  console.warn = (...a) => { warns.push(a.join(' ')); };
  warns.length = 0;
  window.__isPackaged = false;
  const val = window.TestMod;    // 第一次读（window 路径，期望值同 fake）
  const firstCount = warns.filter(m => m.includes('TestMod')).length;
  void window.TestMod; void window.TestMod;  // 第二三次读
  const totalCount = warns.filter(m => m.includes('TestMod')).length;
  console.warn = origWarn;
  check('window.TestMod 与注册值同值（兼容路径）', val && val.ping === 1);
  check('dev 首次访问 warn 恰好一次', firstCount === 1, '实际 ' + firstCount);
  check('后续访问不再 warn', totalCount === 1, '实际 ' + totalCount);
  check('warn 内容指向 DRL.TestMod', warns[0] && warns[0].includes('window.DRL.TestMod'), warns[0]);
}

// ── 3. 写穿：window.X = v 同步注册表 ──
{
  const stub = { ping: 2 };
  window.TestMod = stub;
  check('window.TestMod = v 写穿到 DRL', DRL.TestMod === stub);
}

// ── 4. 清单 ──
{
  check('has(TestMod) 为 true', DRL.has('TestMod') === true);
  check('has(NeverRegistered) 为 false', DRL.has('NeverRegistered') === false);
  check('names() 含 TestMod', DRL.names().includes('TestMod'));
}

// ── 5. 打包环境不 warn ──
{
  console.warn = (...a) => { warns.push(a.join(' ')); };
  warns.length = 0;
  window.__isPackaged = true;
  DRL.register('PkgMod', {});
  void window.PkgMod;
  const n = warns.filter(m => m.includes('PkgMod')).length;
  console.warn = origWarn;
  window.__isPackaged = false;
  check('打包环境访问不 warn', n === 0, '实际 ' + n);
}

console.log(details.join('\n'));
console.log('----------------------------------------');
console.log('PASS: ' + pass + '  FAIL: ' + fail);
process.exit(fail > 0 ? 1 : 0);
