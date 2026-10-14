// ipc_utils.js — 主进程工具：路径安全 + 原子存档读写
// 仅由 main.js（CommonJS）与测试脚本使用；渲染层不加载本文件。
//
// 存在原因（2026-10-09 审查 P0/P1）：
//   1. save.json 直接 writeFileSync，断电/崩溃截断后 JSON.parse 失败 →
//      loadGame 返回 null，玩家看到"存档消失"。本模块改为：
//      tmp → 备份上一版 .bak → rename 原子替换；读取失败自动回退 .bak，
//      双双失败把损坏文件移到 .corrupt 保留现场。
//   2. IPC 的 tablePath/modName/assetPath/luaPath/key 原样 path.join，
//      '../' 可逃逸目标目录。本模块的 safeJoin 在逃逸时返回 null。

const fs = require('fs');
const path = require('path');

/**
 * 校验单级目录名/键名：拒绝路径分隔符、驱动器号、'..'、超长输入。
 * 用于 modName 与 save-global 的 key（它们会被拼进文件路径）。
 */
function assertSimpleDirName(name) {
  if (typeof name !== 'string') return false;
  if (name.length === 0 || name.length > 128) return false;
  if (name === '.' || name === '..') return false;
  if (name !== path.basename(name)) return false;
  if (/[\\/:*?"<>|]/.test(name)) return false;
  return true;
}

/**
 * 安全拼接：rel 解析后必须仍在 root 内部，否则返回 null（防路径穿越）。
 * - 拒绝绝对路径、'../'、'a/../../b' 等逃逸
 * - 允许正常嵌套 'GeneratedData/EnemyConfig.json'
 */
function safeJoin(root, rel) {
  if (typeof root !== 'string' || typeof rel !== 'string') return null;
  if (rel.length === 0 || rel.length > 512) return null;
  const rootAbs = path.resolve(root);
  const joined = path.resolve(rootAbs, rel);
  if (joined === rootAbs) return joined; // 允许解析回根本身
  if (!joined.startsWith(rootAbs + path.sep)) return null;
  return joined;
}

/**
 * 原子写 JSON：
 *   1. 写入 filePath.tmp（失败不破坏原档）
 *   2. 备份：若原档存在且 backup !== false，复制为 filePath.bak（覆盖旧备份）
 *   3. rename tmp → filePath（原子替换，断电最多丢 tmp，原档完好）
 */
function atomicWriteJson(filePath, obj, opts) {
  const backup = !opts || opts.backup !== false;
  const tmp = filePath + '.tmp';
  fs.writeFileSync(tmp, JSON.stringify(obj, null, 2), 'utf-8');
  if (backup && fs.existsSync(filePath)) {
    fs.copyFileSync(filePath, filePath + '.bak');
  }
  fs.renameSync(tmp, filePath);
}

/**
 * 读 JSON，带损坏恢复：
 *   - 主档完好   → { data, recovered: false }
 *   - 主档损坏   → 回退 .bak → { data, recovered: true }
 *   - 双双损坏   → 主档移到 filePath.corrupt（保留现场，防后续写入覆盖）→ null
 *   - 两者都不存在 → null
 */
function readJsonWithRecovery(filePath) {
  const tryParse = (p) => {
    if (!fs.existsSync(p)) return undefined;
    try {
      return JSON.parse(fs.readFileSync(p, 'utf-8'));
    } catch (e) {
      return undefined;
    }
  };

  const primary = tryParse(filePath);
  if (primary !== undefined) return { data: primary, recovered: false };

  const bak = tryParse(filePath + '.bak');
  if (bak !== undefined) return { data: bak, recovered: true };

  // 主档存在但解析失败（确定损坏）：移开保留，避免下次保存覆盖唯一现场
  if (fs.existsSync(filePath)) {
    try {
      fs.renameSync(filePath, filePath + '.corrupt');
    } catch (e) { /* 保留失败也继续，不能因此崩溃 */ }
  }
  return null;
}

module.exports = { assertSimpleDirName, safeJoin, atomicWriteJson, readJsonWithRecovery };
