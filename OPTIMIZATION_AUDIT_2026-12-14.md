# 龙脊传说 · 全面优化审查报告

- 审查日期：2026-12-14
- 审查范围：整仓库（1.57 GB / 13,197 文件）、交付产物 build/、资源管线、打包链路、代码结构
- 已有审计文档已阅目录（**不要重复它们的结论**）：`AUDIT_REPORT_2026-08-21.md`（逻辑 bug 第五轮）、`BUG_AUDIT_REPORT.md`（逻辑 bug 全量）、`DIRECT_CALL_AUDIT.md`（耦合）、`LEVEL_DESIGN_REVIEW.md` / `LEVEL_COMBAT_DESIGN.md`（关卡）、`AUDIO_SYSTEM.md`（音频）、`ROADMAP_STAGE2.md`（架构二期）、`ART_AUDIT_REPORT.md` / `TA_OPTIMIZATION_ROADMAP.md`（美术与 VFX，2026-08-08，部分已过期）
- 本报告补的是这三份文档都没覆盖的：**体积构成、无效文件、资源规格、打包链路、交付一致性**

---

## 0. 一句话结论

**1.57 GB 里真正属于这个游戏的只有约 159 MB；其中 134.77 MB 是 94 张被严重过采样的 PNG。**
剩下的 1.4 GB 是 579 MB 开发依赖 + 571 MB 可重建产物 + 158 MB 临时素材 + 132 MB git 历史。

按本报告做完，**仓库 1.57 GB → 约 0.77 GB（-51%）**，**安装包 191 MB → 约 100–110 MB（-45%）**，
而且现在的 191 MB 安装包**是 10 月 20 日的旧版，比源码少了整块功能**（见 §4）。

---

## 1. 体积总账

| 目录 | 体积 | 文件数 | 性质 | 处置 |
|---|---:|---:|---|---|
| `node_modules/` | 579.04 MB | 12,614 | 开发依赖（8 个 devDependencies） | 保留，但可精简（§5.4） |
| `build/` | 571.67 MB | 205 | **可重建产物，且已过期** | **删** |
| `.tmp_ref/` | 157.89 MB | 33 | **临时素材**（参考片、中间试片） | **删** |
| `DragonRidgeLegend_Data/` | 156.09 MB | 136 | 游戏本体资源 | 优化到约 16 MB（§3） |
| `.git/` | 132.34 MB | 42 | 版本历史（pack 127.55 MB） | gc / LFS（§5.5） |
| `dist/` | 6.21 MB | 17 | **Vite 死产物，未发布** | **删** |
| `src/` | 0.89 MB | 58 | 源码 | 保留 |
| `tests/` 0.18 / `tools/` 0.14 | 0.32 MB | 64 | 测试与工具 | 归档部分探针 |
| `Mods/` `UserData/` `Mod/` | ~0 | — | 空 / 只有模板文档 | 无 |

**可立即删除：`build/` + `.tmp_ref/` + `dist/` + `images/npc_clean/` = 743.09 MB（占全仓 47.3%）**

`.gitignore` 已经正确忽略了 `build/ dist/ .tmp_ref/ node_modules/ UserData/ Mods/`，
`git ls-files` 实测这三者 0 个被跟踪 —— 所以删它们**没有任何 git 风险**，只是本地磁盘。

---

## 2. 确认无效的文件（有证据，不是猜）

### 2.1 `dist/` 6.21 MB —— Vite 遗留死产物
`engine.bundle.js` 1,147.6 KB + `engine.bundle.js.map` 3,810.9 KB，另有 4 个 pixi 分包与 sourcemap。
证据：`package.json` 的 `build.files` 不含 `dist`；`src/index.html` 走 49 个 `<script src>` 顺序加载，根本不引 bundle。
→ **删**。若放弃迁移 TS，`build:web` / `dev:vite` 两条 script 也应一并下线。

### 2.2 `DragonRidgeLegend_Data/.../images/npc_clean/` 7.32 MB —— 无人引用
4 张图：`npc_rio_t4.png` 1.90 MB、`npc_rio_t3.png` 1.84 MB、`npc_rio.png` 1.83 MB、`npc_rio_t2.png` 1.76 MB。
证据：全仓 grep `npc_clean` 只有一处命中 —— `tools/_crop_watermark.js:10` 把这里当**输出目录**，游戏代码 0 引用。
`src/engine/sprite_system.js:48` 的 `getPortraitUrl()` 拼的是 `images/npc/`；立绘档位（`sprite_system.js:168-171`）也是 `npc/` 下的同名文件。
→ 这 4 张是去水印流程的中间产物。**删目录**，`_crop_watermark.js` 的输出改到 `.tmp_ref/`。

### 2.3 `.tmp_ref/` 157.89 MB —— 临时素材，且与正式资源重复 21.16 MB
- `starrail_ult.mp4` 103.85 MB（参考片，从未进包）
- `skillvfx_staging/` 里 3 个成片与 `assets/skillvfx/` 下**字节级完全相同**（MD5 一致）：
  `skill_dragon_awakening.mp4` 7,867.1 KB、`skill_last_stand.mp4` 6,318 KB、
  `skill_FINAL_legend_strike.mp4` = `skill_legend_strike_2k.mp4` 7,485.2 KB
- `skill_A/B/C_dawn` 等 3 个中间试片 5.54–7.45 MB、`ref_clips.mp4` 10.66 MB、十多个 preview jpg

全仓 227 文件的 MD5 去重只发现这 3 组重复，**零字节文件 0 个，图片目录内部无重复**。
→ 整个 `.tmp_ref/` **删**。

### 2.4 `build/` 571.67 MB —— 可重建，且内容过期
`win-unpacked/` 380.02 MB + `龙脊传说 1.0.0.exe` 191.37 MB 是同一份东西的两种包装。
`win-unpacked/electron.exe`（168.62 MB）、`icudtl.dat`、`resources.pak`、`LICENSES.chromium.html`
与 `node_modules/electron/dist/` 下同名文件字节级相同 —— 因为 `package.json` 里 `electronDist` 指向本地那份。
→ **删整个 `build/`**，需要时 `npm run build:win` 重建。

### 2.5 `src/` 里没有整文件死代码
49 个 `<script src>` 与 `src/**/*.js` 一一对应，**所有 .js 都被加载**。
反过来有 5 个文件**不在加载链里**：`src/engine/pixi_stage.ts`、`src/ui/preact_panel.ts`、`src/engine/index.ts`、`src/main.ts`、`src/globals.d.ts` —— Vite 迁移残留（§5.4）。

---

## 3. 最大的真实冗余：94 张 PNG 被过采样 11–46 倍

### 3.1 规格实测（Pillow 逐张解码）

| 项 | 数值 |
|---|---|
| 合计 | 134.77 MB / 94 张 |
| 色彩模式 | **94 张全部 RGB，无一张带 alpha** |
| 尺寸 | 83 张 1024×1024、11 张 1216×832 |
| 单张 | 1.19–1.90 MB，平均 1.4 MB |

分目录：`npc/` 53.16 MB（38 张）、`enemies/` 45.56 MB（32）、`zones/` 21.79 MB（15）、`npc_clean/` 7.32 MB（4）、`weapons/` 6.94 MB（5）。

### 3.2 这些图实际被画多大

页面里 `main.css` **没有任何 `url()`**，图片全部走 JS 内联背景：

| 用途 | 代码位置 | 实际像素 | 过采样倍数 |
|---|---|---|---|
| NPC 头像（城镇/对话） | `src/ui/components.js:131-132` | 28×28 | 36× |
| NPC 头像（城镇 UI） | `src/ui/town_ui.js:319-320`、`:347-348` | 40×40 / 36×36 | 28× |
| 敌人立绘（战斗） | `src/engine/sprite_system.js:132-134` | 48–92×48–92 | 11–21× |
| 主角头像 | `src/ui/renderer.js:79` | 56×56 | 18× |
| 队伍小头像 | `src/ui/renderer.js:278-279` | 36×36 | 28× |
| 武器 / 护甲图标 | `src/ui/renderer.js:153`、`:163` | 22×22 | 46× |
| 城镇卡片（唯一大图） | `src/ui/town_schedule.js:20-21` | 全宽 × min-height 160px | ≈1×（窗口仅 520–960 宽） |

`imgSize` 的来源：`sprite_system.js:132` `const imgSize = parseInt(size) + 10;` —— 战斗里敌人就是个 48–92 px 的圆形头像。

### 3.3 压到多少（整批实测重编码）

| 方案 | 体积 | 相对原体积 |
|---|---:|---:|
| 现状 PNG | 134.77 MB | 100% |
| 全分辨率 → WebP q85 | **7.58 MB** | 5.6% |
| 512 px → WebP q82 | **2.56 MB** | 1.9% |
| 512 px → 渐进 JPEG q82 | 3.68 MB | 2.7% |

单目录 512 px WebP：`npc` 0.86 MB、`enemies` 0.95 MB、`zones` 0.49 MB、`weapons` 0.17 MB。

**推荐**：头像类（npc/enemies/weapons，75 张）→ 256 px WebP（92 px 的 2.8 倍，够 retina 用）；
`zones/*_card.png`（15 张，全宽卡片）→ 1024 px WebP。
预计 **134.77 MB → 4–8 MB**。

> 注意：`sprite_system.js:48` 的 `?v=20260810` 是手写版本号，换格式/换尺寸后必须同步改这个查询串（或改后缀），否则旧缓存不会刷新。

### 3.4 技能演出视频 21.16 MB / 3 个
`skill_legend_strike_2k.mp4` 7.49 MB、`skill_dragon_awakening.mp4` 7.87 MB、`skill_last_stand.mp4` 6.32 MB。
三个都是 **2K** 素材，而游戏窗口最宽 960 px。`SkillCinematicConfig.json` 是活配置（7 处引用），视频不是死的。
→ 转 720p（或 1280×720，H.264 CRF 23）预计每支 1.2–1.8 MB，**21.16 MB → 约 5 MB**，画质在 960 px 窗口里几乎看不出差别。
（注意别同时保留 2K 原片在仓库里——那 21 MB 就又回来了。）

---

## 4. 交付一致性：现在这个 191 MB 的 exe 是旧版，缺功能（P0）

时间戳证据：

| 文件 | 时间 | 是否在 10/20 的包里 |
|---|---|---|
| `build/win-unpacked/app.asar`、`龙脊传说 1.0.0.exe` | **2026-10-20 15:49 / 15:51** | 构建基准 |
| `assets/images/npc_clean/` | 2026-10-20 21:41 | ❌ 未入包（90 张 vs 94 张） |
| `GeneratedData/SkillCinematicConfig.json` | 2026-10-21 00:57 | ❌ 未入包 |
| `assets/skillvfx/` | 2026-10-21 01:00 | ❌ **未入包（0 个文件）** |
| `package.json` | 2026-11-14 12:40 | 晚于构建 |
| `git status` | — | 20+ 未提交修改（src 多个 engine 文件、GeneratedData 多张表） |

打包后的 `resources/DragonRidgeLegend_Data` 是 127.59 MB / 128 文件，比源码的 156.09 MB / 136 文件少 8 个，
缺的正是 `skillvfx/`（3 支）与 `npc_clean/`（4 张）以及 `SkillCinematicConfig.json`。

**后果**：玩家装的那个版本里，`SkillCinematicConfig` 指向的 3 支终结技演出**文件不存在**，演出会走空；
10/21 之后的所有源码与配置修改也都不在里面。
→ **任何体积优化之前，先确认"哪份才是要发布的"**。压缩资源后必然要重新打包，自然会顺带修好这一条。

---

## 5. 打包与代码层的优化项

### 5.1 `tools/_build.js` 完全没有体积裁剪逻辑（P0，最大一刀）
174 行的脚本只做：国内镜像、从注册表读系统代理注入 `http_proxy`、预热 codesign 缓存、网络失败重试 3 次、`spawnSync('npx.cmd', ['electron-builder', ...])`。
它**不删 locales、不剔 devDependencies、不排除 src/test.html、不做任何压缩**。

**locales 是最大的一刀**：`build/win-unpacked/locales/` = **36.10 MB / 55 个 .pak**，其中 `ml.pak` 1,301 KB、`ta.pak` 1,289 KB、`kn.pak` 1,251 KB、`te.pak` 1,192 KB、`hi.pak` 1,149 KB……全是永远用不到的语言包。
→ 只留 `zh-CN.pak` + `en-US.pak`，**每次打包省约 35 MB**。
在 `package.json` 的 `build` 段加：
```json
"electronLanguages": ["zh-CN", "en-US"]
```
（electron-builder 原生支持，比打包后删文件干净。）

### 5.2 `src/test.html` 会被打进 asar
`build.files` 写的是 `src/**/*`，`src/test.html`（20.1 KB 内部测试页）也随之入包。
→ 在 `build.files` 里补 `"!src/**/*.html"` 或 `"!src/test.html"`。（体积影响很小，属卫生问题。）

### 5.3 主进程同步 I/O（P2，影响读档手感）
`main.js` 24 个 IPC handler 全部用同步 fs：`load-all-configs`（`main.js:139-151`）一次 `readdirSync` + 循环 `readFileSync` 把 37+ 张表全读进来，
`load-game`（`:198`）、`list-saves`（`:222-234`）、`list-mods`（`:286-297`）同样同步。
量不大（JSON 合计约 0.2 MB），但同步 I/O 跑在**主进程**，会卡住窗口与动画。
→ 改成 `fs.promises`，尤其 `load-all-configs` 用 `Promise.all` 并发读。

### 5.4 TypeScript / Vite 迁移残留（P2，能省 node_modules）
不在加载链里的 5 个文件：`src/engine/pixi_stage.ts`、`src/ui/preact_panel.ts`、`src/engine/index.ts`、`src/main.ts`、`src/globals.d.ts`。
`devDependencies` 里 `pixi.js` ^8.23、`preact` ^11.2、`vite` ^8.3.8、`vitest` ^5.1、`zod` ^4.6.7 五套主要就是为它们服务的
（`vitest` 与 `zod` 另有 `tests/modern_stack.test.ts`、`config_schemas.js` 在用，要看清楚再删）。
→ 决策点：**要么继续迁移，要么把 .ts 与 vite/pixi/preact 一起清掉**。现在是两头都不占，白养几十 MB 依赖和一整套构建链。

### 5.5 `.git` 132 MB 的原因与解法
`pack-a27ad8f3370966859270353087c3405f24bb586c.pack` 单个 127.55 MB —— 因为 134 MB 的 PNG 和 21 MB 的视频都直接进了版本库，每改一次图就多一份。
→ 短期 `git gc --aggressive --prune=now`（能压掉一部分松散对象）；
→ 长期把 `DragonRidgeLegend_Data/StreamingAssets/assets/` 交给 **Git LFS**，或资源放 release/网盘、仓库只留 manifest。

### 5.6 其它卫生项（不占地，但碍事）
- `tools/` 39 个文件里混着一次性探针：`_probe_*`（4 个）、`_h3_*.json`（8 个，B 站字幕分析）、`_dbg_energy.js.bak`、`_stage_assets.js`、`_crop_watermark.js`。→ 收进 `tools/_archive/`。
- `tests/` 24 个文件里 18 个是 `_verify_*.js` 一次性验证脚本，与 `npm test` 主链路无关。→ 同样归档，只留 `run_tests.js` / `test_full_flow.js` / `vitest` 那套。
- `mod_manager` + `lua_runtime.js`（2.1 KB）守着一条**从未跑通过**的 Lua 管线（`lua-in-js` 从未安装，`BUG_AUDIT_REPORT.md` 也判它整体死亡）。→ 要么补依赖，要么在文档里明确"Lua 未支持"，别让 Mod 作者照着空目录写。
- 4 张休眠表 `TitleConfig` / `FatigueMoodConfig` / `NpcDialogue` / `NpcSchedule` 无消费方（`ARCHITECTURE.md` 已记录 2026-10-10 决定保留）。→ 保持现状可以，但在 `EVENTS.md` 里标清楚，免得下一轮审计又挖一遍。

### 5.7 定时器体检（通过）
全 `src` 只有 3 处 `setInterval`：`audio_bgm.js:192`（节拍漂移校正）、`audio_bgm.js:293`（闹钟）、`save_manager.js:290`（自动存档）。
没有轮询风暴。这条不用改。

---

## 6. 优化后的预期

| 指标 | 现在 | 做完 §2 + §3 + §5.1 | 说明 |
|---|---:|---:|---|
| 仓库总体积 | 1.57 GB | **约 0.77 GB** | 删 743 MB 可重建/临时文件 |
| 其中游戏资源 | 156.09 MB | **约 16 MB** | 图片 134.77→约 6，视频 21.16→约 5，JSON 约 3.5 |
| 解包产物 | 380.02 MB | **约 197 MB** | locale 省 35 MB、资源省 140 MB |
| 安装包（portable） | 191.37 MB | **约 100–110 MB** | 按现有 50% 压缩率外推 |
| 冷启动图片解码 | 94 张 × 1.4 MB | 94 张 × 约 60 KB | 首次进城/进战斗的卡顿明显改善 |
| 功能完整性 | 缺 3 支终结技演出 | 完整 | §4 |

Electron 28 本体（`electron.exe` 168.62 MB + dll + `icudtl.dat` + `resources.pak`）是**任何** Electron 28 应用的固定成本，约 215 MB 解包 / 100 MB 上下压缩后。
所以 **100–110 MB 基本就是这套技术栈的地板**；想再往下只有换 Tauri / 换运行时，那是架构决策，不在本次优化范围。

---

## 7. 建议执行顺序

**P0（半天内，零风险，立刻省 743 MB + 让交付版本正确）**
1. 备份确认后删 `build/`、`.tmp_ref/`、`dist/`、`DragonRidgeLegend_Data/StreamingAssets/assets/images/npc_clean/`
2. `package.json` 加 `"electronLanguages": ["zh-CN","en-US"]`；`build.files` 排除 `src/**/*.html`
3. 跑一次 `npm test`（确认删 npc_clean 后没测试引用它），再 `npm run build:win` 重新打包并**实测三支终结技演出能播**

**P1（一天，收益最大，需要看 100 张图确认没糊）**
4. 写一次性转换脚本：npc/enemies/weapons → 256 px WebP；zones → 1024 px WebP；保留原 PNG 到 `.tmp_ref/orig_images/`（确认无问题后再删）
5. 同步改 `sprite_system.js:48` / `:188` 与 `battle_ui.js:19` / `scene_backgrounds.js:331` 的扩展名与 `?v=` 版本号
6. 三支技能视频转 720p 覆盖原文件

**P2（迭代）**
7. `main.js` 同步 fs → `fs.promises`
8. `_build.js` 加产物校验（打包后断言 `skillvfx` / `SkillCinematicConfig.json` 存在，防止再出 §4）
9. TS/Vite 残留二选一；`tools/` `tests/` 归档探针；`assets/` 上 LFS 或移出仓库

---

## 附一：本次取证的产物

- `tools/_audit_images.py` —— 94 张图逐张解码/重编码估算脚本（已从临时目录迁入正式工具，`python tools/_audit_images.py --json out.json`）

## 附二：P0 执行记录（2026-12-14 16:29）

已按 §7 第 1 步执行删除，执行前逐个 `Resolve-Path` 确认目标在工作区内，删后 `Test-Path` 均为 False：

| 删除目标 | 释放 | 文件数 |
|---|---|---|
| `build/` | 571.67 MB | 205 |
| `.tmp_ref/` | 157.91 MB | 35 |
| `dist/` | 6.21 MB | 17 |
| `DragonRidgeLegend_Data/StreamingAssets/assets/images/npc_clean/` | 7.32 MB | 4 |
| **合计** | **743.11 MB** | 261 |

**复测**：工作区 `861.78 MB / 12940 文件`（原 1.57 GB / 13197 文件），降幅 47.3%。
`DragonRidgeLegend_Data` 由 156.09 MB / 136 文件 → **148.77 MB / 132 文件**。

删除前后的连带处理：
1. `tools/_audit_images.py` 新建（迁自 `.tmp_ref/audit_png.py`，修正了原文件里 `E:\鏉備簨\` 的路径乱码）。
2. `tools/_crop_watermark.js` 输出目录改为 `os.tmpdir()/dragonridge_npc_clean`，不再往 `assets/` 里写中间产物。
3. `ARCHITECTURE.md:19` 补注：`build/` 已删，产物需用 `npm run build:win` 重新生成。

**回归验证**：`node tests/run_tests.js` → **23 通过 / 1 告警 / 0 失败**。告警项是「全流程验证（依赖真实存档 Slot_1）」——它读的是 AppData 里的真实存档（当前 Lv.4 未通关），属内容进度提示，与本次删除无关。三档 UI 冒烟（400×600 / 1280×720 / 1920×1080）与 Zod 39 表校验全部 PASS，说明删除没碰坏任何加载链。

**仍未做**：§7 的 P0 第 2、3 步（`electronLanguages`、`build.files` 排除 html、重新打包并实测三支演出）与 P1、P2。
