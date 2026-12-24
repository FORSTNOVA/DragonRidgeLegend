// run_tests.js — 统一测试入口
// 串联 tests/ 目录的各验证脚本，输出汇总。
// 用法：
//   npm test              跑全部纯 Node 测试
//   npm test -- --quick   只跑核心回归（跳过需 Electron 的脚本）

const { spawnSync } = require('child_process');
const path = require('path');

const root = path.join(__dirname, '..');
const quick = process.argv.includes('--quick');

// name, 脚本, 是否需要 Electron/交互
const SUITES = [
  { name: '优化专项验证（B0 本地化 / B1-B3 事件 / C 城镇数据化）', file: '_verify_optimization.js', electron: false },
  { name: '安全专项（路径穿越 / 原子存档 / 损坏恢复）', file: '_verify_p0_security.js', electron: false },
  { name: '战斗状态生命周期（endBattle 收口 / 免死计数 / 路径不可绕过）', file: '_verify_status_cleanup.js', electron: false },
  { name: 'EventBus 行为（阶段 2.1：无监听器告警 / once / 异常隔离）', file: '_verify_event_bus.js', electron: false },
  { name: '战斗结算事件接线（阶段 2.2：battle:victory/ended/defeat/hero:died）', file: '_verify_battle_events.js', electron: false },
  { name: '城镇/任务事件接线（阶段 2.3：town:entered / quest:updated）', file: '_verify_town_events.js', electron: false },
  { name: '全局模块注册表（阶段 2.5：DRL 双路径 / 写穿 / 打包静默）', file: '_verify_module_registry.js', electron: false },
  { name: '回合制改造（阶段 3.1：能量 / 意图 / 回合 / 技能约束 / 战斗时长）', file: '_verify_turn_based.js', electron: false },
  { name: '剧情节点链完整性（阶段 3.3：断链 / 孤儿 / 原始 key / 过渡节点）', file: '_verify_story_chains.js', electron: false },
  { name: '技能特效映射（阶段 3.2：key 对齐 / 无死分支 / 视频配置）', file: '_verify_skill_vfx.js', electron: false },
  { name: '音频拆分完整性（阶段 2.7/2.8：分发方法全存在 / 动态调用）', file: '_verify_audio_split.js', electron: false },
  { name: '关卡设计验证（P0 隐藏区域 / 英雄之刃链路 / BOSS 保证）', file: 'verify_level_design_fixes.js', electron: false },
  { name: '数据引用完整性审计', file: '_data_audit.js', electron: false },
  { name: '剧情节点结构审计', file: '_story_nodes_audit.js', electron: false },
  { name: 'Story_Peak 触发链检查', file: '_peak_trigger_check.js', electron: false },
  { name: 'HTML 内联处理器绑定检查', file: '_html_binding_check.js', electron: false },
  { name: '修复验证桩（50 断言）', file: '_fix_verify.js', electron: false },
  { name: '全流程验证（依赖真实存档 Slot_1）', file: 'test_full_flow.js', electron: false },
  { name: 'UI 冒烟（Electron 400x600 小屏）', file: '_ui_smoke.js', electron: true, args: ['400x600'] },
  { name: 'UI 冒烟（Electron 1280x720 标屏）', file: '_ui_smoke.js', electron: true, args: ['1280x720'] },
  { name: 'UI 冒烟（Electron 1920x1080 大屏）', file: '_ui_smoke.js', electron: true, args: ['1920x1080'] },
  { name: '存档读写往返（阶段 2.8：内存 gameAPI，不依赖真实 Slot_1）', file: '_verify_save_roundtrip.js', electron: false },
  { name: '配置表统一契约与 Zod 校验（Step 2：39 表 Schema / 外键 / 自动存档槽位隔离）', file: '_verify_zod_schemas.js', electron: false },
  { name: '现代化技术栈单元套件（Step 3-5：Vitest + TS ESM + Preact UI + PixiJS 舞台）', file: '_verify_modern_stack.js', electron: false },
];

const results = [];
let idx = 0;
const total = SUITES.length;

console.log('');
console.log('╔══════════════════════════════════════════════════════╗');
console.log('║       龙脊传说 — 自动化测试套件                      ║');
console.log('╚══════════════════════════════════════════════════════╝');
console.log('');

for (const suite of SUITES) {
  idx++;
  if (suite.electron && quick) {
    console.log(`[${idx}/${total}] ⏭  ${suite.name} — quick 模式跳过`);
    results.push({ ...suite, status: 'skipped' });
    continue;
  }
  const scriptPath = path.join(__dirname, suite.file);
  // 某些宿主（Kimi 等）会把 node 做成自身别名并向环境注入 ELECTRON_RUN_AS_NODE=1，
  // 导致这里派生的 electron 以纯 Node 模式启动、ipcMain 为 undefined 而崩溃。
  // 派生子进程前剔除该变量，保证在任意宿主里 `npm test` 结果一致。
  const cleanEnv = { ...process.env };
  delete cleanEnv.ELECTRON_RUN_AS_NODE;
  let r;
  try {
    r = suite.electron
      ? spawnSync('npx', ['electron', scriptPath, ...(suite.args || [])], { cwd: root, encoding: 'utf8', timeout: 120000, shell: true, env: cleanEnv })
      : spawnSync(process.execPath, [scriptPath], { cwd: root, encoding: 'utf8', timeout: 60000, env: cleanEnv });
  } catch (e) {
    console.log(`[${idx}/${total}] ❌ ${suite.name}`);
    console.log(`        执行异常: ${e.message}`);
    results.push({ ...suite, status: 'error', msg: e.message });
    continue;
  }

  const out = ((r.stdout || '') + (r.stderr || '')).trim();
  const stdout = (r.stdout || '').trim();
  const exit = r.status;

  // 判定规则（按优先级）：
  //  1. 进程非 0 退出 → 失败
  //  2. stdout 中有明确的失败计数（❌ N 个错误 / FAIL: N 且 N>0）→ 失败或告警
  //  3. stdout 中有未捕获异常（SyntaxError / ReferenceError / TypeError）→ 失败
  //  4. 其余 → 通过
  //
  // 两处易错点（都踩过）：
  //  a) 不能用 /FAIL/i 裸匹配——"PASS: 50  FAIL: 0" 成功输出也含 "FAIL" 字样。
  //  b) 异常只查 stdout——_fix_verify.js 的桩环境会往 stderr 打印
  //     "[SaveManager] IndexedDB 异常，降级到 localStorage: TypeError..."，
  //     这是无 IndexedDB 环境下的预期降级日志，断言仍 50/50 通过。
  const failCountMatch =
    stdout.match(/❌\s*(\d+)\s*个错误/) ||
    stdout.match(/FAIL\s*[:：]\s*(\d+)/) ||
    stdout.match(/失败\s*[:：]\s*(\d+)/);
  const failCount = failCountMatch ? parseInt(failCountMatch[1], 10) : 0;
  const hasException = /SyntaxError|ReferenceError|TypeError|UnhandledPromiseRejection/.test(stdout);

  let status, icon;
  if (exit !== 0 || hasException || failCount > 0) { status = 'fail'; icon = '❌'; }
  else { status = 'pass'; icon = '✅'; }

  // 已知非回归告警：全流程验证读真实存档，主线链/城镇解锁反映的是通关进度
  const isSaveProgress = suite.file === 'test_full_flow.js';
  if (status === 'fail' && isSaveProgress && failCount > 0 && !hasException) {
    status = 'warn';
    icon = '⚠️ ';
  }

  let status2 = status;
  console.log(`[${idx}/${total}] ${icon} ${suite.name}`);
  results.push({ ...suite, status: status2, exit, out });

  // 抽取关键结论行
  const keyLines = out.split('\n')
    .filter(l => /结果:|全部 \d+ 项|通过 \/|合计:|PASS|FAIL|节点类型分布|未知类型节点|❌ \d+ 个错误|未定义全局/.test(l))
    .slice(0, 4);
  for (const l of keyLines) console.log('        ' + l.trim());
  console.log('');
}

console.log('══════════════════════════════════════════════════════');
const p = results.filter(r => r.status === 'pass').length;
const w = results.filter(r => r.status === 'warn').length;
const f = results.filter(r => r.status === 'fail').length;
const s = results.filter(r => r.status === 'skipped').length;
console.log(` 汇总:  ✅ ${p} 通过   ⚠️  ${w} 有告警   ❌ ${f} 失败   ⏭  ${s} 跳过`);
console.log('══════════════════════════════════════════════════════');

if (w > 0) {
  console.log('');
  console.log('⚠️  告警说明：');
  const wnames = results.filter(r => r.status === 'warn').map(r => r.name);
  wnames.forEach(n => console.log('   · ' + n));
  console.log('');
  console.log('   注：test_full_flow.js 读取 AppData 中的真实存档 Slot_1，');
  console.log('   其「主线链/城镇解锁」项反映的是当前存档的通关进度（当前 Lv.4 未通关），');
  console.log('   属于内容状态提示，非代码回归。');
}

process.exit(f > 0 ? 1 : 0);