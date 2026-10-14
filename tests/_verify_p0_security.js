// _verify_p0_security.js — P0/P1 专项验证：路径安全 + 原子存档读写
// 直接 require('../ipc_utils') 测真实实现（不是桩）。
// 覆盖：
//   safeJoin            路径穿越拦截
//   assertSimpleDirName 单级名校验（modName / save-global key）
//   atomicWriteJson     原子写 + .bak 备份 + tmp 清理
//   readJsonWithRecovery 损坏恢复 / .corrupt 现场保留

const fs = require('fs');
const os = require('os');
const path = require('path');
const { safeJoin, assertSimpleDirName, atomicWriteJson, readJsonWithRecovery } = require('../ipc_utils');

let pass = 0, fail = 0;
const details = [];
function check(name, cond, extra) {
  if (cond) { pass++; details.push('  PASS  ' + name); }
  else { fail++; details.push('  FAIL  ' + name + (extra ? '  → ' + extra : '')); }
}

console.log('========================================');
console.log(' P0/P1 专项验证 — 路径安全 + 原子存档');
console.log('========================================');

// ── 临时工作目录 ─────────────────────────────────────
const root = fs.mkdtempSync(path.join(os.tmpdir(), 'drl_sec_'));
const rootTarget = path.join(root, 'StreamingAssets');

// ════════ safeJoin：路径穿越 ════════
console.log('\n【safeJoin】路径穿越拦截');
check('正常嵌套路径放行', safeJoin(rootTarget, 'GeneratedData/EnemyConfig.json') ===
  path.join(rootTarget, 'GeneratedData', 'EnemyConfig.json'));
check('多级嵌套放行', safeJoin(rootTarget, 'a/b/c/d.json') !== null);
check("'./x' 归一化放行", safeJoin(rootTarget, './x.json') === path.join(rootTarget, 'x.json'));

check("'../evil' 拦截", safeJoin(rootTarget, '../evil.json') === null);
check("'a/../../b' 拦截", safeJoin(rootTarget, 'a/../../b.json') === null);
check("'..' 拦截", safeJoin(rootTarget, '..') === null);
check('绝对路径拦截 (win)', safeJoin(rootTarget, 'C:\\Windows\\system.ini') === null);
check('绝对路径拦截 (unix)', safeJoin(rootTarget, '/etc/passwd') === null);
check('盘符相对拦截', safeJoin(rootTarget, 'E:\\secret.json') === null);
check('空串拦截', safeJoin(rootTarget, '') === null);
check('非字符串拦截', safeJoin(rootTarget, 12345) === null);
check('null root 拦截', safeJoin(null, 'x.json') === null);
check('超长输入拦截', safeJoin(rootTarget, 'x'.repeat(600)) === null);
check('同名前缀目录不逃逸 (root2 vs root)', safeJoin(rootTarget, '../StreamingAssetsX/evil') === null);

// ════════ assertSimpleDirName：单级名校验 ════════
console.log('【assertSimpleDirName】modName / key 校验');
check("'MyMod' 合法", assertSimpleDirName('MyMod') === true);
check("'示例Mod' 合法", assertSimpleDirName('示例Mod') === true);
check("'settings' 合法", assertSimpleDirName('settings') === true);
check("'..' 拦截", assertSimpleDirName('..') === false);
check("'.' 拦截", assertSimpleDirName('.') === false);
check("'a/b' 拦截", assertSimpleDirName('a/b') === false);
check("'a\\\\b' 拦截", assertSimpleDirName('a\\b') === false);
check("'../../evil' 拦截", assertSimpleDirName('../../evil') === false);
check("空串拦截", assertSimpleDirName('') === false);
check("含非法字符拦截 'a:b'", assertSimpleDirName('a:b') === false);
check('null 拦截', assertSimpleDirName(null) === false);
check('超长拦截', assertSimpleDirName('x'.repeat(200)) === false);

// ════════ atomicWriteJson：原子写 + 备份 ════════
console.log('【atomicWriteJson】原子写入 + .bak 备份');
const slotDir = path.join(root, 'Slot_1');
fs.mkdirSync(slotDir, { recursive: true });
const savePath = path.join(slotDir, 'save.json');

// 第一次写入：无备份（原档不存在）
atomicWriteJson(savePath, { hero: { level: 1 }, version: 1 });
check('首次写入成功', fs.existsSync(savePath));
check('首次写入无 .bak', !fs.existsSync(savePath + '.bak'));
check('无 .tmp 残留', !fs.existsSync(savePath + '.tmp'));
let d = JSON.parse(fs.readFileSync(savePath, 'utf-8'));
check('内容正确', d.hero.level === 1 && d.version === 1);

// 第二次写入：备份上一版
atomicWriteJson(savePath, { hero: { level: 2 }, version: 2 });
check('覆盖写入成功', JSON.parse(fs.readFileSync(savePath, 'utf-8')).hero.level === 2);
check('.bak 备份上一版', fs.existsSync(savePath + '.bak') &&
  JSON.parse(fs.readFileSync(savePath + '.bak', 'utf-8')).hero.level === 1);
check('仍无 .tmp 残留', !fs.existsSync(savePath + '.tmp'));

// backup:false 时不产生备份
atomicWriteJson(savePath, { hero: { level: 3 } }, { backup: false });
check('backup:false 不新建 .bak（保留旧的）',
  JSON.parse(fs.readFileSync(savePath + '.bak', 'utf-8')).hero.level === 1);

// ════════ readJsonWithRecovery：损坏恢复 ════════
console.log('【readJsonWithRecovery】损坏恢复');
// 主档完好
let r = readJsonWithRecovery(savePath);
check('主档完好直接读取', r && r.recovered === false && r.data.hero.level === 3);

// 主档损坏 → 回退 .bak（level 1）
fs.writeFileSync(savePath, '{ hero: 截断的损坏JSON', 'utf-8');
r = readJsonWithRecovery(savePath);
check('主档损坏回退 .bak', r && r.recovered === true);
check('.bak 内容正确', r && r.data.hero.level === 1);
check('恢复标记 __recovered 由 main.js 加（此处不加）', r && !r.data.__recovered);

// 主档损坏且 .bak 也损坏 → 移到 .corrupt，返回 null
fs.writeFileSync(savePath, 'also corrupt {{', 'utf-8');
fs.writeFileSync(savePath + '.bak', 'bak corrupt {{', 'utf-8');
r = readJsonWithRecovery(savePath);
check('双双损坏返回 null', r === null);
check('损坏主档保留为 .corrupt', fs.existsSync(savePath + '.corrupt'));
check('.corrupt 内容是损坏现场', fs.readFileSync(savePath + '.corrupt', 'utf-8') === 'also corrupt {{');

// 主档不存在 → null
r = readJsonWithRecovery(path.join(slotDir, 'nonexistent.json'));
check('不存在返回 null', r === null);

// 主档不存在但 .bak 存在（rename 间隙）→ 回退 .bak
fs.writeFileSync(path.join(slotDir, 'gap.json.bak'), '{"hero":{"level":9}}', 'utf-8');
r = readJsonWithRecovery(path.join(slotDir, 'gap.json'));
check('主档缺失时回退 .bak', r && r.recovered === true && r.data.hero.level === 9);

// ════════ 综合：模拟 main.js save-game → load-game 全链路 ════════
console.log('【链路】save → 损坏 → load 恢复');
const chainPath = path.join(slotDir, 'chain.json');
atomicWriteJson(chainPath, { hero: { level: 42 }, playTime: 120 });
atomicWriteJson(chainPath, { hero: { level: 43 }, playTime: 130 }); // 备份 42
fs.writeFileSync(chainPath, '{"hero":{"level":', 'utf-8');        // 模拟断电截断
const rec = readJsonWithRecovery(chainPath);
check('截断场景恢复到上一版 Lv.42', rec && rec.recovered === true && rec.data.hero.level === 42);
check('playTime 也随备份恢复', rec && rec.data.playTime === 120);

// 清理
try { fs.rmSync(root, { recursive: true, force: true }); } catch (e) {}

// ════════ 汇总 ════════
console.log('\n========================================');
details.forEach(d => console.log(d));
console.log('========================================');
console.log(` 结果: ${pass} 通过 / ${fail} 失败`);
console.log('========================================');
process.exit(fail === 0 ? 0 : 1);