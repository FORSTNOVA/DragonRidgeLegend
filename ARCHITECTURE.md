# 龙脊传说 — 架构说明

> 本文档描述当前代码库的真实结构。修改代码前请先读本文，避免重复逆向。
> 最后核对：2026-10-14（架构改造日：Git 初始化 + 数据化迁移 + 巨型文件拆分）

---

## 一、技术栈

| 项 | 说明 |
|---|---|
| 运行时 | Electron 28，纯原生 JS（ES5 风格 + `var`/`class`），无 React/Vue、无 TypeScript、无打包器 |
| 渲染 | DOM + CSS，`src/ui/renderer.js` 为主渲染调度器 |
| 打包 | electron-builder，`asar: true`，win x64，portable + nsis 双目标。**走 `npm run build:win`**（`tools/_build.js` 包装器，自动处理代理/缓存/镜像/重试） |
| 启动 | `npm start` → `launch.js` |
| 代码量 | `src/` 45 个文件，约 11000 行；测试 19 套件在 `tests/`，一次性工具在 `tools/` |
| 版本控制 | Git（2026-10-14 初始化，此前靠 `.backup_*` 手工备份，已入历史归档） |

**构建产物**：`build\龙脊传说 1.0.0.exe`（portable，约 191 MB，自解压单文件）/ `build\win-unpacked\龙脊传说.exe`（目录版）。
> 2026-12-14：`build/` 已删除（旧版产物 571.67 MB，构建时间早于 `assets/skillvfx/` 与 `SkillCinematicConfig.json`，包内缺三支终结技演出）。产物不再入库、也不再长期留盘，需要时跑 `npm run build:win` 重新生成。

**`launch.js` 的存在原因**：VS Code 扩展宿主会注入 `ELECTRON_RUN_AS_NODE=1`，
导致 `npm start` 直接以 Node 模式跑 Electron 而不启动窗口。`launch.js` 先 `delete`
该环境变量再 spawn Electron。这是 workaround，不是业务代码。

**构建期三个必踩的坑**（详见第九节坑位表）：

1. **代理**：electron-builder 的 Go 下载器只认 `http_proxy` 环境变量，**不读 Windows
   系统代理** → 直连 GitHub 超时。`tools/_build.js` 自动从注册表探测并注入。
2. **符号链接**：`winCodeSign-2.6.0.7z` 内含 darwin 的 `.dylib` 符号链接，Windows
   未开开发者模式时无权创建 → 解压失败。`tools/_warm_win_codesign.js` 预热缓存
   （用文件副本替代符号链接，macOS 的 dylib 对 Windows 打包无用）。
3. **图标**：`build/icon.ico` 必须含 256x256 档，否则报 "must be at least 256x256"。

另：`package.json` 的 `electronDist` 指向 `node_modules/electron/dist`，
跳过 Electron 发行包下载（离线可构建）。

---

## 二、三层结构

### 主进程 `main.js`（374 行）

只负责两件事：**窗口生命周期** + **24 个 IPC handler**。不含任何游戏逻辑。

| IPC 分组 | handler |
|---|---|
| 启动信息 | `get-launch-mode` / `get-app-path` / `get-root-dir` / `get-userdata-path` |
| 配置 | `load-config` / `load-all-configs` |
| 存档 | `save-game` / `load-game` / `list-saves` / `delete-save` |
| 全局数据 | `save-global` / `load-global` |
| Mod | `list-mods` / `get-mod-config` / `get-mod-asset-path` / `get-mod-lua` |
| 应用控制 | `quit` / `set-window-size` |
| 测试 | `test-report` |

**路径解析**（打包 vs 开发双态）：

```
数据   getDataPath()   打包 → process.resourcesPath/DragonRidgeLegend_Data
                       开发 → __dirname/DragonRidgeLegend_Data
存档   getSavesPath()  app.getPath('userData')/Saves        ← 不用项目目录
Mod    getModsPath()   打包 → process.resourcesPath/../Mods
                       开发 → __dirname/Mods
```

`--test` 模式把存档与全局数据重定向到 `app.getPath('temp')`。
**原因**：`main.js:33` 注释记录了一起真实事故——测试曾直接读写用户真实存档并删除 `Slot_1`。

**窗口尺寸档位**（`main.js:321`）：small 520×720 / medium 640×800 / large 820×900 / full 960×1040。

### 预加载 `preload.js`（98 行）

`contextBridge` 暴露唯一入口 `window.gameAPI`，20+ invoke 接口。
安全配置：`contextIsolation: true` + `nodeIntegration: false` + `sandbox: false`。
渲染层**只能**通过 `gameAPI` 触碰文件系统。

### 渲染层 `src/`（约 10500 行）

**无 import/无依赖注入**。所有模块通过 `<script>` 标签按序加载，各自经 `window.DRL.register('<Name>', 单例)` 挂载（阶段 2.5 引入的全局注册表，兼容期保留旧 `window.<Name>` 访问路径）。
`index.html` 的顺序即依赖顺序：

```
Engine (31)   module_registry → event_bus → config_loader → config_validator → save_manager → mod_manager
              → lua_runtime → status_effects → ending_system → random_events → level_system
              → skill_system → achievement_system → shop_system → party_system → time_system
              → mood_system → activity_system → npc_relation_system → story_engine
              → dialogue_engine → audio_system → audio_bgm → audio_sfx_bank → audio_ambience → sprite_system
              → scene_backgrounds → vfx_system → battle_system → battle_boss_ai → core
UI (15)       components → renderer → town_ui → town_schedule → battle_ui → battle_render
              → battle_settlement → shop_ui → zone_ui → dialog_ui → story_ui → save_ui
              → goddess_ui → title_ui → title_background
Bootstrap     app.js(GameAudio/UI 也走 DRL.register)  →  debug_console.js
```

⚠️ **`core.js` 必须最后加载**：它在 `init()` 里要抓住前面所有模块的单例。

⚠️ **`audio_bgm.js` / `battle_boss_ai.js` 必须在各自宿主之后**：
二者是 2026-10-14 从 audio_system.js / battle_system.js 拆出的方法块，
经 `Object.assign(window.AudioSys.constructor.prototype, {...})` 挂回原型——
**调用点走原型查找，零行为变化**；但加载必须在宿主单例已创建之后。

---

## 三、状态管理

`GameCore`（`src/engine/core.js`）是唯一状态中心，持有：

```
hero            主角属性/装备/战斗状态/站位
storyState      剧情 flag（约 90 个布尔/计数标记）
scheduleState   日程：年月周/季节/行动力/耐心/心情/疲劳/黑暗值/职业/课程
npcRelations    NPC 好感度字典
battleLog       战斗与事件日志（上限 60 条，unshift + pop）
party           队伍（同伴）
currentTown     当前城镇 key
```

**风格**：可变共享对象 + 直接方法调用，**无** Redux 式单向数据流。
`core.js:21` 的 `init()` 串行装配 20 个子系统，顺序敏感。

`app.js` 的 `window.UI` 是命令调度层，HTML 里所有 `onclick` 最终打到这里。

---

## 四、数据驱动层

37 个 JSON 表位于 `DragonRidgeLegend_Data/StreamingAssets/`，分组：

| 目录 | 内容 |
|---|---|
| `GeneratedData/` | 19 张主表：Zone/Enemy/**EnemyTemplate**/EnemyPool/Skill/SkillEffects/Weapon/Armor/Consumable/Shop/Inn/Hero/LevelCurve/Title/GameParams/Activity/CalendarEvents/FatigueMood |
| `GeneratedData_Loc/` | `LocalText_zh-CN.json`(388 条) / `LocalText_en.json` |
| `GeneratedData_Npc/` | NpcConfig / NpcDialogue / NpcSchedule |
| `GeneratedData_Story/` | StoryGraph(5) / ScenarioGraph(3) / DialogueConfig / QuestConfig / **TownNarrative** / **LevelNarrative** |
| `GeneratedData_Achievement/` | AchievementConfig / AchievementReward |
| `assets/` | 90 张 PNG（32 敌人 + 38 NPC + 5 武器 + 15 区域，1.3–1.7MB 大立绘）；`fonts/` 空；音频**无文件**（程序化合成） |

**2026-10-14 数据化迁移（三处双源真相已消灭）**：

| 新表 | 内容 | 原位置 |
|---|---|---|
| `EnemyTemplateConfig` | 42 个运行时敌人模板（属性/AI/剧情描述） | `battle_system.js` `_getEnemyTemplates()` 硬编码块 |
| `TownNarrative` | 4 城镇 × 优先级分支叙事 + 通关通用条（`{townName}` 占位符） | `core.js` `getTownStoryText()` |
| `LevelNarrative` | Lv2-19 升级叙事 + 通关默认条 | `core.js` `getLevelStory()` |

三张表均为**表优先 + 代码兜底**：Mod 覆盖表即可改内容；表缺失时回退内置逻辑，
游戏仍可运行。新增/修改内容请改 JSON，不要改代码里的兜底块。
EnemyConfig（9 条旧格式 `enemy_*` key）保留给旧管道兼容，运行时敌人走 EnemyTemplateConfig。

**加载机制**：`loadAllConfigs` 递归扫描整个 StreamingAssets，按**文件名**建表名：

```
GeneratedData/EnemyConfig.json  →  configs['EnemyConfig']
```

⚠️ **同名文件会互相覆盖**（六个 `GeneratedData*` 目录扁平化后同 namespace）。
当前无重名，但新增表时须注意。

⚠️ **四张休眠表（2026-10-10 决策：保留，暂不接线）**：
`TitleConfig / FatigueMoodConfig / NpcDialogue / NpcSchedule` 目前无任何消费方
（数据审计实测非校验器引用均为 0）。保留原因：① 项目无版本控制，删除不可逆；
② `test.html:74,77` 断言其存在，删除须先改测试；③ 后续做称号/疲劳系统/NPC 日程时可直接接线。
接线或删除前先过问决策人。`HeroConfig` 的 `descKey: ""` 空串是"字段不适用"占位约定，
`_data_audit.js` 已跳过空串不再误报。

**本地化**：zh-CN 打底，locale=en 时 en 覆盖（`config_loader.js:36`）。
`get(key)` 未命中时返回 key 本身，故 UI 会显示原始 key。

**引用解析**：管道串 `id|weight|id|weight`，见 `resolveWithWeights()`。

**城镇结构**：`TownConfig.json` 承载 4 城镇 / 常规与隐藏区域 / NPC 列表 / 服务项 /
解锁等级与 flag。`getTownDef()` 优先读表，缺失时回退内置 fallback（见 core.js 注释）。

---

## 五、Mod 管线

```
Mods/<name>/mod.manifest.json     ← 扫描入口
  ├─ version, priority            ← 按 priority 升序应用
  ├─ files[]      → config/*.json 按 id 覆盖主表，冲突记入 conflictLog
  ├─ luaScripts[] → lua/*.lua 源码交给 LuaRT
  └─ assets/      → getModAssetPath 暴露绝对路径
```

⚠️ **Lua 支持是预留管线，尚未真正生效**：`lua_runtime.js` 依赖可选全局 `lua`
（lua-in-js），而该库**从未安装**（`package.json` 无此依赖），所以
`LuaRT.init()` 永远走 "engine not available" 分支，Mod 的 Lua 脚本**不会被执行**。
Mod 作者目前只能用 JSON 覆盖（config/files）和资源（assets）。

**Mod 信任模型**：Mod 可覆盖 `LocalText_*.json`，内容会进 UI 的 `innerHTML`
拼接——**只安装可信来源的 Mod**。所有 Mod 文件路径已过 `safeJoin` 越界校验。

`--safe-mode` 全链路短路（不扫描、不覆盖、不执行 Lua）。
`Mod/` 目录是**文档与模板**（`MOD_TEMPLATE/`、`示例Mod/`、`配置表头/`），随包发布。

---

## 六、音频：程序化合成

`audio_system.js`（1580 行）+ `audio_bgm.js`（374 行，2026-10-14 拆出）用 WebAudio
振荡器 + 噪声 **实时合成**全部音频：`assets/audio/` 目录为空。

- **BGM**：16 种风格，振荡器 + 和弦琶音 + A/B 乐句交替（生成器在 `audio_bgm.js`）
- **SFX**：50+ 个，全部三角波/锯齿波/噪声组合生成
- **环境音**：按 zone 映射，冬季/秋季自动切夜间变体，春季切雨天变体
- **自适应参数**：`setParam('storyTension', 0.8)` 让剧情张力影响 BGM（在 `audio_bgm.js`）

设计意图见 `AUDIO_SYSTEM.md`。**不是**音频文件播放，因此无资源体积与加载延迟。

---

## 七、剧情状态机（已接线）

⚠️ **注意：`BUG_AUDIT_REPORT.md` 中"StoryGraph 状态机未接线"一条已过期。**
该待办已完成，当前实现：

```
Game.triggerStory(type)          core.js:475
  → StoryEng.triggerByType()      story_engine.js:70   9 种触发类型
  → StoryUI.play(node)            story_ui.js:16       播放器
      ├─ dialogue/cutscene → 对话框 + 点击推进
      ├─ branch        → 选择按钮
      ├─ condition     → evaluateCondition 分流
      ├─ action        → executeAction（set_flag/achieve/give_item/unlock_zone）
      ├─ battle        → 交给战斗系统，resumeAfterBattle 续播
      └─ end
```

73 个节点（cutscene 8 / dialogue 31 / action 15 / condition 8 / end 8 / battle 2 / branch 1）。
16 个触发点覆盖 game_start / zone_enter / enemy_defeated / enemy_encounter /
level_up / item_purchased / inn_rest / achievement / flag_set。

战斗节点特殊处理：`_lastDefeatedKeys` 避免莫德雷德/奈萨里奥二连战重复开打。

---

## 八、已知耦合热点

实测 `window.<单例>` 跨文件调用频次：

```
window.Game       378 次 ← 25 个文件    ← 事实上的 God Object
window.AudioSys   261 次 ← 21 个文件
window.Config     158 次 ← 21 个文件
window.SkillSys   107 次
window.Renderer   106 次 ← 12 个文件
window.BattleSys  101 次
```

**这是刻意选择，不是缺陷**。在 11k 行规模下，全局单例直调是高效且能跑的做法。
代价是**修改 `core.js` 状态结构有多文件回归面**。文件拆分后（2026-10-14）：
`battle_system.js` 1434 行 + `battle_boss_ai.js` 542 行、
`audio_system.js` 1580 行 + `audio_bgm.js` 374 行——单文件职责更单一，
但 `battle_ui.js`（1279 行）与 `town_ui.js`（855 行）仍是 UI 层高风险文件。

### 回合制改造（阶段 3.1，2026-10-20）

**改造前的实测病灶**：普通遭遇战只有 2–4 回合结束，而技能冷却是 3–6 回合
→ 玩家 80% 的游戏时间里**一个技能都放不出来**，11 个主动技能 + 站位 + buff/debuff
+ 连击 + 天赋树全部沦为装饰；敌人攻击力相对英雄 HP 过低 → 纯点攻击即可通关。

**引入三要素**（参照星铁 / 第七史诗）：

| 机制 | 实现 | 位置 |
|---|---|---|
| **能量系统** | 初始 20 / 上限 100；普攻 +25（被闪避 +10）、受击按伤害比例 +50%（单次上限 30）、主动技能 −10、**终结技 −100** | `battle_system.js` `gainEnergy/spendEnergy` |
| **敌人意图预告** | 玩家回合开始时计算下回合意图（攻击/重击/特殊技/蓄力/BOSS），显示在敌人卡片上，含预估伤害 | `battle_system.js` `computeIntent/refreshEnemyIntents` |
| **回合计数** | 玩家行动 = 1 回合，状态栏显示「回合 N」 | `battle_system.js` `turnCount` |

**终结技**：`skill_legend_strike`（原 Lv20）改为 `category: 'ultimate'`、解锁降至 Lv12、
消耗 100 能量，UI 有金色边框 + 就绪脉冲。

**修复的真 bug**：`useSkill` 原先对 `self`/`aoe` 标签技能**绕过 `canUse`**
→ 战斗怒吼 / 旋风斩可无视冷却无限连放。现所有技能统一走检查，失败给出可见提示。

**数值配比**（`tools/_rebalance_enemies.js`）：敌人 HP ×2.6 / ATK ×1.6 / DEF ×1.3；
技能冷却 12 项下调（3→1、4→2、5→2、6→3、7→3、8→4）。

**效果**：普通遭遇战从 2–4 回合变为 6–8 回合，技能使用次数从 **0 次 → 4 次**。
护栏：`tests/_verify_turn_based.js`（28 项）。

### 渐进解耦：事件总线已接线（2026-10-09）

`EventBus` 从"预留未用"转为**部分生效的注入点**，但**不是强制通道**：

```
GameCore.notifyHeroChange(['hp','gold'])   同 tick 内合并，setTimeout(0) 批量广播
  ├→ hp_changed / gold_changed / xp_changed / level_changed   各带一份状态快照
  └→ hero_changed

GameCore.setFlag(key, value)                剧情 flag 唯一写入口（StoryEng.setFlag 已收敛到此）
  └→ flag_set { key, value, old }          仅在值真正变化时发射

Renderer.bindEvents()                       app.js bootstrap 中启动
  └→ 订阅上述事件 → _refreshStatsIfChanged()
       └→ _statsSignature() 比对上次签名，无变化直接 return（防高频无谓重绘）
```

**重要约定**：
- **新代码**写 `hero.hp/gold/xp` 或 `storyState` 请走 `Game.setHp()` / `Game.setGold()` /
  `Game.setFlag()` / `Game.notifyHeroChange()`，自动获得 UI 同步。
- **旧代码**保持直接赋值不动——`hp` 24 处、`gold` 19 处全量收口风险过高，
  强行改造会引入难排查的战斗回归。
- 状态栏刷新由事件兜底，旧调用点的显式 `Renderer.renderStats()` 保留，
  重复调用被签名去重吸收。

---

## 九、常见坑位

| 坑 | 位置 | 说明 |
|---|---|---|
| `TownUI` 是顶层 `const` | app.js:146 | **不是** window 属性。`window.TownUI` 恒 undefined，必须用裸引用 |
| 存档写入/恢复 | `ipc_utils.js` | save.json 原子写（tmp→rename）+ 自动备份 `.bak`；读档损坏自动回退备份，双双损坏移 `.corrupt` 保留现场。**不要**绕过 `atomicWriteJson` 直接 `writeFileSync` 存档 |
| IPC 路径必须过 safeJoin | `ipc_utils.js` | 凡拼接渲染层/Mod 输入到文件路径，一律 `safeJoin` + `assertSimpleDirName`，禁止裸 `path.join` |
| `ipc_utils.js` 打包白名单 | `package.json` | 主进程 require 它，**必须**在 `build.files` 里，漏掉则打包版启动即崩 |
| 测试模式存档重定向 | main.js:35 | `--test` 走 temp 目录，勿删 |
| `core.js` 加载顺序 | index.html:248 | 必须最后，早于它会抓不到单例 |
| 本地化 key 后缀 | `config_loader.js:48` | 部分条目用 `_text` 后缀，数据引用无后缀名。`get()` 已做**双向** fallback（加后缀 / 去后缀），14 处历史缺失已救回 |
| 城镇表缓存 | `core.js:350` | `_townTableCache` 首次建立后不失效；Mod 覆盖 TownConfig 时须在 `init()` 显式置 `undefined`（已做） |
| `canTravelTo` 未知 key | `core.js:482` | `getTownDef` 对未知 key 回退 ashford，故须先校验 `def.key === townKey` |
| 配置表扁平化 | config_loader.js:20 | 同名文件跨目录会覆盖 |
| build/icon.ico | `tools/_make_icon.js` | 打包必需，且**必须含 256x256 档**（electron-builder 报 "icon must be at least 256x256"）。用 `npm run build:ico` 重新生成（当前档位 256/48/32/16） |
| ⚠️ 打包必须走 `npm run build:win`（tools/_build.js） | `tools/_build.js` | 直接 `npx electron-builder` 会失败，三个叠加原因：① Go 下载器**只认 `http_proxy` 环境变量，不读 Windows 系统代理** → 直连 GitHub 超时；② `winCodeSign-2.6.0.7z` 内含 darwin **符号链接**，Windows 未开开发者模式时无权创建 → 解压失败；③ `electronDist` 需指向 `node_modules/electron/dist` 跳过 Electron 下载。包装脚本自动处理全部三项（代理注入 + 缓存预热 + 镜像回退 + 重试） |
| winCodeSign 缓存目录名不带 hash | `tools/_warm_win_codesign.js` | electron-builder v24 的缓存目录名为 `<name>-<version>`（`binDownload.js`: `dirName = \`${name}-${version}\``）。带 hash 是旧版格式，**不被识别** → 每次重新解压 → 每次符号链接失败 |
| 战斗状态清理收口 | `battle_system.js` `endBattle()` | 13 个战斗状态字段（中毒/眩晕/流血/恐惧/灼烧/侵蚀/攻防buff…）由 `endBattle()` 统一清理。**不要**在结束路径散调 `StatusFX.clearAll`（曾致逃跑/最终Boss路径带毒回城并存档） |
| 调试台生产禁用 | `debug_console.js` | 打包版 `` ` `` 键默认无效；开发环境与 `--devtools` 可用。`window.__isPackaged` 由 `get-launch-mode` 下发 |
| ⚠️ 跨文件挂载禁用 `Object.assign` 拷 class 原型 | `audio_sfx_bank.js` / `audio_ambience.js` | **class 方法 `enumerable=false`，`Object.assign(proto, Class.prototype)` 是静默 no-op**。必须 `Object.getOwnPropertyNames(...)` 显式复制。2026-10-16 曾因此丢失 82 个音频方法 → 游戏无法开始（点"开始游戏"空白页）。护栏：`tests/_verify_audio_split.js`（静态分发完整性 + 桩化动态调用） |
| DRL 兼容期告警与冒烟白名单 | `module_registry.js` / `tests/_ui_smoke.js` | 开发环境每种全局名首次访问打印一次 `[DRL]` 弃用提示（有意设计）。冒烟把该前缀加入白名单，不算回归；阶段 3 全量迁移 `DRL.*` 后应连同提示一起移除 |
| ⚠️ `#game` 显示必须用 `display:'flex'` | `title_ui.js` / `main.css` | `#game` 是纵向 flexbox（顶栏/中部/操作栏/日志），**内联 `display:'block'` 会覆盖 CSS 的 flex**，纵向 flex 完全失效、子项从不收缩、窄高视口下操作栏被顶出视口。另：flex 容器的 `height` 必须**确定**（`auto + max-height` 时收缩不生效）。两处曾同时踩中（1280x720 溢出 11px），视觉改动前先读 main.css #game 注释 |
| Electron 冒烟防挂死 | `tests/_ui_smoke.js` | 未处理 Promise 拒绝 → 立即失败退出（码 3）；90s 看门狗强制失败（码 2）。历史故障：页面异常导致 `executeJavaScript` 拒绝无人处理 → 脚本挂死 → 全套件永不完成且孤儿进程占住 spawnSync 管道 |
| 静态检查 | `npm run lint` / `jsconfig.json` | ESLint 只管真错误（no-undef/重复声明等），checkJs 在编辑器生效。改完代码跑一下 lint |
| 技能按钮必须带 `skill-btn` class | `battle_ui.js` | 终结技样式选择器是 `.skill-btn.is-ultimate`，两者必须**同时**存在。写 class 组合时不可互相覆盖 |
| `BattleUI` 是顶层 const | `battle_ui.js` | 与 `TownUI` 同，**不是** window 属性。外部/探针须用裸引用 `BattleUI.render()`，`window.BattleUI` 恒 undefined |
| 技能演出动画（视频） | `vfx_system.js` `playSkillCinematic()` | 终结技等大招播放 H3 生成的视频覆盖层。配置在 `SkillCinematicConfig.json`（未配置则静默跳过）；**非阻塞**（与战斗逻辑并行，不等播完）；一次战斗内同技能只播一次（`resetCinematics()` 在 `endBattle()` 里重置）；资源在 `assets/skillvfx/`（只放终版，试片等中间产物不进包） |
| ⚠️ 异步路径解析的返回值必须恒为 Promise | `vfx_system.js` `_getCinematicAssetRoot()` | 首次返回 Promise、就绪后返回字符串 → 调用处 `.then()` 抛 "then is not a function"，**第二个及之后的视频大招完全无法播放**（只有第一个碰巧能播，单技能测试发现不了）。现统一 `Promise.resolve(...)` 包装 + 函数本身恒返回 Promise |
| ⚠️ `hitSkill` 的 case key 必须带 `skill_` 前缀 | `vfx_system.js` | 传入的 key 来自 `hero.skills`（形如 `skill_power_strike`，见 skill_system.js 的 `defs.key`）。2026-10-21 发现原 case 全写成无前缀短名 → **全部不匹配，所有技能都落 default**（旋风光刃/战吼光环/火焰爆发等专属特效从未触发）。护栏：`tests/_verify_skill_vfx.js` |
| `set_dialogue` action 不可用 | `story_engine.js` | 该 action 的执行器是 `i++; // Skip`（no-op）——剧情里写了 `set_dialogue|xxx` 的台词**永远不会显示**。要显示对话必须建成独立 `dialogue` 节点。护栏：`tests/_verify_story_chains.js` |

---

## 十、修改代码的规矩

1. **引擎模块改 `window.Xxx` 单例**，不要新增全局变量污染
2. **新增数据表**放进 `GeneratedData*/`，并确认文件名全局唯一
3. **本地化 key**优先复用现有条目；新增时同步 zh-CN 与 en
4. **改 `core.js` 状态结构**前先 `Select-String` 全项目该字段名，评估回归面
5. **UI 改动**同步验证窄窗口（520px）不破版
6. 改完跑 `npm test`（回归脚本集合，见下）

---

## 十一、测试

统一入口（脚本已归位于 `tests/`，2026-10-14；一次性工具在 `tools/`）：

```bash
npm test              # 全部 19 个套件（含 3 档 Electron 冒烟）
npm run test:quick    # 跳过 Electron UI 冒烟（15 个纯 Node 套件）
npm run test:verify   # 只跑优化专项（52 项）
npm run test:security # 只跑安全专项（45 项：路径穿越/原子存档/损坏恢复）
npm run test:level    # 只跑关卡设计 5 项
npm run lint          # ESLint 真错误检查（应为 0）
```

| 套件（tests/ 下） | 内容 | 依赖 |
|---|---|---|
| `_verify_optimization.js` | 52 项：本地化 fallback / 事件广播 / 城镇数据化 / fallback 路径一致性 | 纯 Node |
| `_verify_p0_security.js` | 45 项：safeJoin 穿越拦截 / 单级名校验 / 原子写+备份 / 损坏恢复+.corrupt | 纯 Node |
| `_verify_status_cleanup.js` | 11 项：endBattle 清场全覆盖 / 免死计数 / 五条结束路径不可绕过 / 无散落 clearAll | 纯 Node |
| `_verify_event_bus.js` | 事件总线行为（注册/注销/once/异常隔离/无监听器告警） | 纯 Node |
| `_verify_battle_events.js` | 战斗结算事件接线（battle:victory/ended/defeat/hero:died） | 纯 Node |
| `_verify_town_events.js` | 城镇/任务事件接线（town:entered / quest:updated） | 纯 Node |
| `_verify_module_registry.js` | DRL 注册表（双路径 / 写穿 / 打包静默 / 首次 warn 一次） | 纯 Node |
| `_verify_audio_split.js` | 音频拆分完整性：分发方法全存在 + 桩化 WebAudio 动态调用（防 Object.assign 静默 no-op 复发） | 纯 Node |
| `_verify_save_roundtrip.js` | 存档读写往返（内存 gameAPI，逐字段深比较；不依赖真实 Slot_1） | 纯 Node |
| `verify_level_design_fixes.js` | 5 项：隐藏区域解锁 / 英雄之刃链路 / BOSS 保证 / 难度曲线 | 纯 Node |
| `_data_audit.js` | 数据引用完整性（本地化 key 命中、配置引用、EnemyTemplateConfig/TownNarrative/LevelNarrative 字段完整性） | 纯 Node |
| `_story_nodes_audit.js` | 剧情节点类型分布与分支检查 | 纯 Node |
| `_peak_trigger_check.js` | Story_Peak 节点链与 triggerType | 纯 Node |
| `_html_binding_check.js` | HTML 内联处理器与 DOM id 绑定 | 纯 Node |
| `_fix_verify.js` | 50 断言修复回归桩（ENGINE 清单含 audio_bgm/battle_boss_ai） | 纯 Node |
| `test_full_flow.js` | 34 项全流程 | **读 AppData 真实存档 Slot_1** |
| `_ui_smoke.js` | 多分辨率 UI 冒烟（400x600 / 1280x720 / 1920x1080；含防挂死护栏） | Electron |

⚠️ **两个已知非缺陷现象**，看到不要误判为回归：

1. `test_full_flow.js` 报「主线链断裂 / 城镇解锁不完整」——它检查的是**当前存档的
   通关进度**（如 Lv.4 存档当然没通关），属内容状态提示。
2. `_html_binding_check.js` 报「未定义全局: TitleUI / UI」等——该脚本不解析 JS
   定义，只比对 HTML 内联属性字符串，属误报。
3. ~~`_fix_verify.js` 往 stderr 打印 `IndexedDB 异常`~~ —— 已消除：`save_manager`
   在 Electron（有 gameAPI）下短路 IndexedDB 初始化（2026-10-10）。