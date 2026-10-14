# 龙脊传说 — Mod 目录

本目录随游戏发布，包含 Mod 制作模板与示例。

## ⚠️ 当前 Mod 能力边界（2026-10-14 核实）

| 能力 | 状态 |
|---|---|
| JSON 配置覆盖（`manifest.files` → `config/*.json`） | ✅ 可用 |
| 资源文件（`assets/`，经 `getModAssetPath` 暴露） | ✅ 可用 |
| Lua 脚本（`manifest.luaScripts`） | ❌ **未启用**——运行依赖 `lua-in-js` 库未内置，脚本会被收集但**不会执行**。勿在 Mod 中依赖 Lua。 |

## 目录结构

```
Mod/
├── MOD_TEMPLATE/   # 空模板：mod.manifest.json + config/ + lua/(预留) + assets/
├── 示例Mod/        # 示例（待补充）
└── 配置表头/       # 各配置表的字段说明（待补充）
```

## 运行时装载路径（与开发区分）

- 安装 Mod：把 Mod 文件夹放到游戏**安装目录的 `Mods/`**（与 exe 同级，不在本目录）。
- 本 `Mod/` 目录在打包后位于 `resources/` 内，仅作文档与模板，不参与扫描。

## 安全提示

Mod 可覆盖 `LocalText_*.json`，内容会进入 UI 的 `innerHTML` 拼接——
**只安装可信来源的 Mod**。所有 Mod 文件路径已经过 `safeJoin` 越界校验，
但内容本身等同于在页面内执行 HTML，无法从技术层面完全隔离。
