# 龙脊传说 · 原版功能对照

本轮核对的是 [Electron 版 7990723](https://github.com/huang1huang/DragonRidgeLegend/tree/79907236f44f0f2c309e9e80a44cf35a7af241a3) 与 Godot 0.13.0。下表按玩家实际能操作的入口列出对应关系。路径以仓库根目录为准，Godot 文件位于 `godot/` 下。

## 星灯篇的变化

| 用法 | 原版行为 | Godot 0.13.0 |
|---|---|---|
| 原版页面读取 | `preload.js` 把配置、模组信息和窗口尺寸请求转给 `main.js` | 同包页面提供[八个接口](Lantern.md#原版页面接口)。对照原版 39 张表、916 条记录和四档居中尺寸。`listMods` 只列本包，PNG 返回数据 URL。 |
| [异步事件与原生对象](Lantern.md#两种原生入口) | 游戏加载器不订阅原生回调，也没有对象句柄协议 | 支持一次性错误优先回调和 Promise。开启 `session` 可先登记多个原生操作、再发出信号，并跨事件调用构造出的对象。 |
| [窗口与 DOM](Lantern.md#窗口与-dom) | 原版主菜单、剧情和战斗在 Electron 游戏窗口内绘制，没有声明模组窗口的字段 | 游戏本体仍使用 Godot。`electronPages` 单独授权本地页面。通过 `BrowserWindow` 管理窗口、读取 DOM、操作控件和等待页面结果。 |
| [原生事件插件](Anvil.md#导出游戏事件) | `main.js` 公开清单、配置、资源与 Lua 源码读取。`mod_manager.js` 不定义 `.node` 模组事件 | `nativePlugins` 允许 Windows x64 `.node` 和 `.dll` 按声明顺序响应十类游戏事件。分别确认每个文件后才加载，重新启动再次询问。 |
| [已有 Node 工具库](Anvil.md#让已有库供-javascript-使用) | 原版构建工具含预编译依赖，游戏没有向模组开放任意 `require` | `nodeModules` 绑定别名，同包脚本按名调用已有扩展。已用原项目安装的 Lightning CSS 与 Rolldown 两份二进制，在同一次事件中验证字节传输、CSS 压缩和 TypeScript 转换。 |
| 事件中的 `set_dialogue` | `story_engine.js` 消耗后一个参数，保持当前节点 | 与原版一致，之后的标记和任务指令仍执行。要实际展示台词请用对白节点。 |

`Mod/README.md` 中已列出的 JSON、资源和 Lua 能力与新增宿主分开测试。普通运行不会启动 Electron。真实 Electron 插件调用和版本要求见[星砧指南](Anvil.md)。原版清单中的 Lua 源码只被收集。Godot 的 Lua 运行时、原生事件和独立浏览器窗口属于新增能力。

## 烬誓篇的变化

| 玩家或作者入口 | 原版实现 | 0.11.0 现状 |
| --- | --- | --- |
| [余烬铸坊](CinderMod.md) | `mod_manager.js` 收集 `luaScripts`。游戏本身用 JavaScript 编写，原版模组清单没有 JS 事件脚本或通用 DLL 接口 | Godot 新增 `jsScripts` 与 `nativePlugins`，和 Lua 一起接入十个事件。JavaScript 可修改首领预告、剧情标记和变量。 |
| [原生示例](ForgePlugin/native/Forge.c) | Electron 和 Node 运行环境属于原版应用 | Windows x64 扩展导出 `drl_invoke_v1`。每次启动核对路径和 SHA-256 并单独授权，每次调用用独立进程。插件拥有当前用户权限。 |
| 首领战 **B** | `battle_boss_ai.js` 定义魔龙、火蜥蜴和莫德雷德专属分支 | 任意单独出场的首领可复用三阶段魔龙或两阶段骑士机制，自选护卫和信任标记。跨阈值余伤、落地自损、狂化迟疑和第五回合反噬受实测基准约束。自定义阶段可配置清除负面状态、余伤、攻防变化与自毁。 |
| 情报中的预测与读档 | 现有回合和剧情状态 | 预测事件带 `preview`，用进度副本演算。读档不重新进行选招或发奖。模组进度标识包含脚本内容和 DLL 指纹。 |

## 潮汐篇的变化

| 玩家或作者入口 | 原版实现 | 0.10.0 现状 |
| --- | --- | --- |
| `mod.manifest.json` 中的 `luaScripts` | `main.js`、`mod_manager.js` 和 `lua_runtime.js` 收集源码，原仓库的 [Mod 说明](https://github.com/huang1huang/DragonRidgeLegend/blob/79907236f44f0f2c309e9e80a44cf35a7af241a3/Mod/README.md) 标明缺少运行依赖 | 使用 Lua 5.4 执行六个预留事件，另支持新局、回合、首领阶段和选招。脚本变量和随机序列可存档。 |
| 启用 [潮钟之誓](TideMod.md)，新建旅途 | `story_engine.js` 固定载入五张故事和三张事件表，`story_ui.js` 负责播放 | `mainStory` 接管完整入口和事件图，可沿用原版 ID。原始八张表可一起载入。新增等待、任务链、战斗分流和一至六个自定义结局。 |
| 标题 **C**、手记 **J → Q**、结局画廊 | `core.js`、`ending_system.js`、`save_manager.js` | 主线包按自己的章节目标、线索、结局和新周目运行。局部改写的模组仍用内置主线。 |
| 首领战 **B** | `battle_system.js`、`battle_boss_ai.js` 和 `status_effects.js` 的专用流程 | `BossConfig` 可给单独出场的首领配置一至六个阶段、行动顺序、选敌、护盾、侵蚀、恐惧、力竭、随从及增援。Lua 可根据承诺、战局和阶段选择招式。预告和剩余援军随战斗保存。 |

[装包、脚本接口与首领参数](TideMod.md) · [双语示例](TideMod/mod.manifest.json)

## 织梦篇的变化

| 入口 | 原版依据 | 可验证的行为 |
| --- | --- | --- |
| 标题或暂停菜单按 F2 | ConfigLoader 的中英文表 | 切换整套内置界面与剧情。词典同时显示两种语言。用户文件名、模组只提供一种语言的正文保留原文。 |
| 村里按 J → M | StoryEngine、StoryUI | 新增独立剧情图、选项与条件、剧情战、失败与逃跑出口、续章。可通过内置八图的结束节点接入新故事。 |
| 战斗按 4 → X | SkillConfig、SkillEffects、SkillCinematicConfig | 新增可学习、升级、冷却与限次的战技。支持单体、全体、各排目标和护卫。可指定短片及声光演出。 |
| 标题按 L → I | SaveManager、hero.skills、hero.passives | 还原已安装模组中的技能和被动。战斗内状态仍须使用 Godot 存档恢复。 |

[渡灯人、最小示例与字段说明](StorySkills.md) · [English quick start](QuickStart.en.md)

## 列阵篇的入口

| 入口 | 原版依据 | 现在可以做什么 |
| --- | --- | --- |
| 城镇按 D | `src/ui/town_schedule.js`、`src/engine/time_system.js`、CalendarEvents | 从七类活动中选择行动，左右翻看从本周起的 48 周。考核、节日按当前周和剧情条件显示。翻页不提前抽取周事件。 |
| 按 B 进商店 | `shop_ui.js`、`shop_system.js`、ShopConfig | 筛选货架、比较装备、查看已穿戴物品，连续购买药水。下一单议价、魅力与市集折扣进入实际报价。 |
| 城镇按 3，或商店按 I | ActivityConfig 的 act_rest_inn、InnConfig | 日程休息花 1 行动和 30 金，回满生命、疲劳减 20、心情加 5。过夜疗伤只在受伤时可选，按等级和折扣计费，不扣行动。两条路径都可能入梦。 |
| 远行与探索 | `zone_ui.js`、`scene_backgrounds.js` | 目的地显示难度。城镇与野外按季节、雨周和剩余行动变换光线，户外可见雨雪。 |
| 战斗普攻与技能 | `battle_system.js`、`skill_system.js` | 暴击累加连击，普通命中清零，闪避保留连击并少量回能。强化版的强力一击、旋风斩、战斗怒吼和绝地反击不耗能。绝地反击要求生命严格低于门槛，要害打击的斩杀加成同样有严格门槛。 |
| 战斗状态与战报 | `status_effects.js`、`battle_ui.js`、`battle_settlement.js` | 先结算毒伤和灼烧。致命时指令中断，免死后可继续操作，不扣药水或指令能量。回合数下方预告伤害。每次战败均触发女神复活，手记只收录一次。 |
| 险境决战从标题按 C → 8 | `battle_boss_ai.js`、`battle_system.js` | 魔龙飞升后，近战和单体同伴技能可点选各只火蜥蜴。每只单独结算生命、破甲、流血和反击。取消选敌不推进回合。旋风斩仍为群攻，传说一击可贯穿至后排。 |
| 战技、神殿 | SkillCinematicConfig、`vfx_system.js`、`goddess_ui.js` | 龙魂觉醒、绝地反击和传说一击有原版画面演出。普通战技、防御、喝药、祈福与负面状态各有短特效。可跳过演出或启用减少动效。 |
| 设置 → 模组与音轨 | `mod_manager.js`、`config_loader.js` | 39 张表、916 行中有 914 行可修改至少一个字段，两行为注释。对同一行按包优先级和清单顺序整行覆盖。按 G 搜索原版与模组中英文词条。 |
| 远行地图、城镇交友 | TownConfig、ZoneConfig、NpcConfig、NpcSchedule、NpcDialogue | 可增添城镇、路线、秘境、居民、交谈条件、回忆与独立背景。地图、居民和城镇见闻可翻页。共享敌种的战绩按地区区分。 |
| D 选活动、J → Q 看任务 | ActivityConfig、QuestConfig、LevelNarrative、TownNarrative | 可新增日程项目，按实际门槛、费用、奖励与成绩结算。地图和日程共用探索费用，预览不会扣费。手记可查任务目标与后续线索。 |
| 森林、山道与战技 | EnemyPoolConfig、EnemyTemplateConfig、SkillConfig、LevelCurve、SkillEffects | 模组可编入一到四名敌人、至多两个前排，同种敌人可单独选取、结算和读档。支持远程、贯穿、改技能效果、提前习得、音效与短特效。 |
| 成就、奖赏、周历 | AchievementConfig、AchievementReward、TitleConfig、CalendarEvents | 可增设隐藏成就、条件、称号、实物奖励与节日。画廊、奖励页与原版档案导入均识别新增项目。 |
| 剧情、对白、战技影片 | `story_engine.js`、`dialogue_engine.js`、SkillCinematicConfig | 在既有剧情路径中插入、重排对白和演出。可在遇敌、胜利和升级时按条件播放独立支线，更新标记、任务、赠礼及成就。战技可播放外部 OGV，或首次通过指定的 FFmpeg 转换 MP4。 |
| 模组与音轨 → 声音试听 | `audio_system.js`、`audio_ambience.js`、`audio_bgm.js`、`audio_sfx_bank.js` | C# 实时合成 17 个配乐入口、22 种环境和 118 种单次提示及变化。支持键盘与鼠标试听、重听、停止和外部音轨覆盖。 |
| 标题按 L → I | `save_manager.js`、`core.js`、`main.js` | 桌面档、独立备份、IndexedDB 与 localStorage 导出。预览确认后写入手动槽，原版文件只读，正式读档时合入成就。 |
| 开发存档 | `debug_console.js` | 加启动参数 `-- --devtools`，在城镇或战斗按 Esc 下方的反引号键。用 `help` 看指令，`event blade` 预览剧情，`battle woods` 检查出发条件，`endgame` 在开发目录内开决战试玩。 |

## 先前已接通的流程

| 范围 | 覆盖内容 | 主要核对文件 |
| --- | --- | --- |
| 开局到终局 | 4 座城镇、12 个区域、11 项任务里程碑、巡猎、秘境、龙契、梦境、道具线索与六个结局 | `Core/Chronicle.cs`、`Core/Legacy.cs`、`Tests/Story.cjs` |
| 角色与学院 | 20 级、六项属性、14 项课程、五次考核、启发特训、19 项天赋、六项被动 | `Core/Academy.cs`、`Core/Talents.cs`、`Tests/Company.cs` |
| 城镇生活 | 34 位居民的问候、话题与好感回忆，公会、王宫、23 个周事件、周报与抉择 | `Core/Residents.cs`、`Core/TownLife.cs`、`Core/Weekly.cs` |
| 战斗 | 42 种敌人、六名同伴、前后排、双敌伏击、首领阶段、能量、战技、战报和意图预演 | `Core/Battle.cs`、`Core/SquadCombat.cs`、`Core/Dragon.cs`、`Core/Flight.cs` |
| 进度 | 自动档、四个手动槽、13 项成就、七份奖赏、画廊与新周目。正常、选章、同伴试玩分开保存 | `Core/Collection.cs`、`UI/Archive.cs`、`UI/LegacyWalk.cs` |

## 保留的差异

- **难度与平衡**　险境使用原版分区倍率及同场飞升战。旅途使用基础数值、分波战和 13 级起的剑阵防御。连击加成上限沿用 GameParams 中的 10，连续暴击成就仍记录实际次数。保留关键目标遇敌保证、训练补考和商店补买英雄之刃，避免剧情卡住。
- **剧情与规则**　已错位的叙事按实际事件重排，补写衔接、居民回忆与雷纳德问候。归隐有明确的誓愿和入口。交谈每人每周一次。雨周、暗影周及火山周会改变训练或战斗收益。所有路线使用可随存档复现的随机数，逐场掉落和原版不一定相同。
- **声音与画面**　沿用原工程的声音参数，运行时由 C# 生成，浏览器与 Godot 混音后的波形不保证逐采样相同。「险境」和导入档使用原版的四季音轨分区。「旅途」按雨周、行动点切换。角色声音为短促的音色提示。原版预留的四种战技音色可在试听页播放。早期四段短音效在可选包中。三段技能视频只含画面。Godot 使用单独的界面、立绘和场景绘制。
- **档案与扩展**　Godot 0.1 至 0.12 的进度可继续使用。原版没有完整战局和随机数状态，通常在城镇续玩。队伍栏为空时结合加入与离队日志、标记推定。分区倍率、任务和成就处理见 [导入说明](Extensions.md#从原版继续)。可改字段、可添加的条目与资源目录见 [模组说明](Extensions.md)。新增内容请先安装匹配的模组。只有总击杀数的旧档无法还原同种敌人分别在哪些区域被击败。
- **模组与存档**　内置主线和自定义主线各有自己的存档。自定义主线没有原版战局与剧情游标的对应关系，停用该主线后才能导入 Electron 存档。对原本只有数据的包新增脚本会改用独立存档标识。未更改的 0.10 Lua 包沿用已有标识。Godot 允许 `ZoneConfig.enemyPoolKey` 复用其他区域的敌池，原版在战斗时直接按地区找敌池。
- **脚本与首领边界**　[Lua](TideMod.md) 和 [JavaScript](CinderMod.md) 提供游戏事件与指令。JS 仅可按清单导入已授权的 `.node` 和[本包窗口](Lantern.md)。句柄不入档。原生回调限当前事件，页面监听器可在窗口内持续运行。网页没有通用主进程、任意 npm 导入、磁盘路径、存档写入或通用 IPC 接口。原生插件仅面向 Windows x64。战技使用[九类原有效果或组合步骤](StorySkills.md)。每个机制或行动表控制一名单独出场的首领，同一时间只使用一种随从，场上最多三名。行动表默认在阈值截断伤害，使用 `rules.carryDamage` 可开启余伤。
- **骑士二阶段**　原版 `_createEnemyFromKey` 不填 `_baseDef`。狂化每回合按当前防御的整数部分扣 20%，保留小数，破甲另按状态公式取整。原版二阶段再次普攻时，`_checkMordredPhaseTransition` 的提前返回会让 `playerAttack` 取不到 `actualDmg`，实测生命值变成 `NaN`。Godot 保留本次普攻伤害，测试按原版创建敌人并对照防御值、破甲与首领行动。
- **开发工具**　控制台只接受游戏指令。不会执行 JavaScript 的 eval，也没有浏览器事件总线的监听器调试开关。`events` 查看最近的行旅日志。开发存档和设置位于游戏用户目录下的 `devtools`。

## 如何复核

在源码目录 `godot/` 里按 README 配置 Godot .NET、.NET SDK、Visual Studio C++ x64 工具、Windows SDK 和 Node.js，运行下面的构建命令。

```powershell
.\Tools\Build.ps1 -CompareOriginal -StressExit -Export
```

- `Tests/Electron.cjs` 直接运行原版 GameCore 和 SaveManager，使用内存中的 IPC 写入端记录开局、森林、龙契、通关和 22 级档。`Tests/Transfers.cs` 验证续玩到结局和重复导入计数。`Tools/TestBrowser.ps1` 可用本机 Electron 运行真实两种存储到 Godot 的往返测试。
- `Tests/OriginalMods.cjs` 用原版 ModManager 读取八个示例清单，核对《余烬铸坊》开场、三个敌人、战技和双语词条，以及《潮钟之誓》的脚本收集、原有剧情 ID 和双语词条。它显式向原版 StoryEngine 注册《渡灯人》的两张新表，核对节点、技能查询、双语与剧情敌人数值。另用同一份 `Story_Drift.json` 对照原版 StoryUI 和 Godot 的空分支、直接对白和隐式结尾。组合战技、手记入口和新增触发器由 Godot 运行。`Tools/TestPacks.ps1` 在游戏中验证计时过场暂停、分支读档、语言切换、剧情背景、短片与奖励。
- `dotnet run --project Tests/Forest.Tests.csproj -- --scripts` 直接运行指南中的 Lua 和 JavaScript 示例，还从原版八张完整图构建主线。两种难度均从开局用正常指令打到终章，五张故事和三张事件表都触发。固定种子下旅途 63 战、险境 38 战。另有独立的峰顶专项测试指定敌池并提高角色等级与力量，验证遭遇去重、首领覆盖、徽章和回看。另测脚本资源限制、错误路径、三种结局、六阶段、随从与阵型。`UI/TideWalk.cs` 通过按钮和按键测试中英文主线，故意在第二轮触发一次脚本错误，检查具体诊断及自动存档内容。
- `Tests/OriginalBoss.cjs` 直接从原版首领对象运行 24 组魔龙和 30 组骑士输入，固定随机抽取，比较状态转移、护卫、余伤、护盾、自损和反噬。`Tests/SpecialBossCases.cs` 同时覆盖三条新路线、四个结局、改招与补召、预演、眩晕和自毁。`UI/CinderWalk.cs` 从真实按钮进入两种语言的三个首领战，检查阶段情报、战斗读档、授权和脚本错误后的自动档。
- `Tests/LanternCases.cs` 检查 Node-API 线程任务、V8 回调与 Promise 同时等待后续原生信号、原生属性、对象回传和释放、跨库隔离、异常与超时、逐文件授权、窗口定位与重载、元素身份、Canvas 及指南中的五段示例。另测异步调用乱序完成、回调嵌套报错、旧事件通知隔离和两个窗口与原生库的联动。`--original-page` 用原版 `module_registry.js`、`config_loader.js`、`mod_manager.js` 和 `components.js` 在 Chromium 内实测配置、Lua 源码、覆盖表、血条和点击事件。`Tests/OriginalMods.cjs` 核对四档尺寸传参和居中。`Tools/TestPacks.ps1` 检查星灯和余烬铸坊的双语联动。
- `Tests/AddonCases.cs` 通过实际 Electron 28.3.3 验证 Node-API、V8 ABI 119、错误 ABI、受限导入、跨包隔离、二进制传输、混合 Lua/JS/DLL、崩溃、超时、换包与续档。使用 `-Electron` 和 `-ElectronHeaders` 的完整[构建命令](../README.md#可选的-electron-扩展构建)会运行这些测试。`Tools/TestPacks.ps1` 另验证中英文单独及双插件授权、选招、读档、结局与错误后自动档不变。
- 可选互操作测试使用 `dotnet run --project Tests/Forest.Tests.csproj -- --lightningcss $electron $binary`。只传入自己已核实的 Electron 路径和 `lightningcss.win32-x64-msvc.node` 文件绝对路径。这条开发命令会在隔离目录中复制和授权指明的库，将 `.star {color: rgb(255,0,0)}` 压缩为 `.star{color:red}` 并按返回字节数校验游戏奖励。使用 `--original-addons` 另测 Rolldown 的 `transformSync`、异步 `transform` 和 `BindingMagicString` 原生属性、只读约束、链式调用、克隆与跨事件取回。[复测命令](../README.md#可选的-electron-扩展构建)需要指定两份实际安装的扩展。第三方库不随游戏发布。
- `Tests/RuntimeCases.cs` 与 `Tests/PluginFixture.c` 通过编译出的 Windows DLL 验证加载、缺失导出、授权变化、超时、进程异常退出、应答越界与多语言订阅，测试故障库不进入发布包。
- `Tests/GraphCases.cs` 直接从指南提取六个文件，检查进入故事到通关的全过程。`HookCases` 检查原版续章、遭遇去重、等级和事件。`ArtCases` 与 `NativeArtCases` 检查原版 19 个技能换 ID、九类效果、四敌、护卫、组合步骤和读档。`EnglishCases` 与英文回放分别检查译文、动态日志和文字尺寸。
- `Tests/BindingCases.cs` 为 914 行中 2,015 个映射字段逐个构造有效修改。用真实模组加载器编译后，比对各自对应的目标。段落缩短时核对第一页。变更技能引用时会附带对应的效果定义，调整战利品下限时保持上下限有效。
- `Tests/NamespaceCases.cs` 固定了旧版整行修改时的存档标识。另用 0.10、0.11、0.12、0.13 的加载器对照 914 行的 2,015 个单字段修改，对应 2,045 处数据变化，标识均一致。未穷举多字段组合。
- 0.13 独立回读了 0.4 至 0.12 的 6,325 份快照、16 组配置下的 64 份 0.10 模组快照，以及 6 份 0.12 实机和回归存档，重新保存后的内容逐字节一致。组合包含 JS、DLL、星砧和两份原生工具库。另对照了旧模组快照的后续操作和存档。
- `node Tools/Synth.cjs --check` 核对四份声音脚本的输出以及原版 `app.js` 里 15 个区域与城镇的四季路由。`Tests/SynthCases.cs` 检查声部释放、随机环境声、单次和循环调度、400 次切换及异常数据。`UI/AudioWalk.cs` 在实际 Godot 混音后采样并检查电平、静音、断音、欠载与返回原场景。
- 可选的 `Tools/TestAudio.ps1` 让本机 Electron 在 `OfflineAudioContext` 中运行原工程。两边共用固定随机输入，比较 44.1 kHz、48 kHz 下的 314 组单声道信号。音效比较前 2 秒，环境 16 秒，配乐 20 秒。验收条件为每组波形相关性至少 0.99、均方根电平差小于 0.1 dB。没有将录音写入仓库。

1. `Tests/Story.cjs` 核对 8 张原版剧情图和 43 个对白或演出节点，以及敌池、问候、升级、技能、事件和模组目标。另检查 128 页可变长剧情的映射范围、说话人和重叠。
2. `Tests/Original.cjs` 调用原版 JavaScript 的实际方法，逐条检查 `Tests/Fixtures/original.json`。共 762 组观察值，包括 96 周日历、20 级成长、40 组价格、17 个好感分界、182 组心情与疲劳、50 组考核、54 次技能伤害、60 次普攻、13 组能量与防御、36 次回合开始、152 次敌方特技和 42 组状态持续时间。只在人工核对原版变化后才用 `node Tests/Original.cjs --write` 重建基准。
3. `Tests/OriginalCases.cs` 用相同输入运行 C#，另有完整旅程、战斗中存读档、旧档与损坏文件检查。固定种子只服务试玩和测试，不影响正常开局。
4. Godot 测试向游戏视口发送鼠标和按键事件，走完主线、选章、同伴、终局、日程、选敌、中毒、开发工具和外部包场景。重复练级、远期周历和部分剧情检查会用规则层指令加快进度。显示与声音另由 `Tools/TestPacks.ps1 -Display -Ffmpeg ffmpeg.exe` 检查。自动测试默认使用虚拟音频驱动。另可在本机指定 WASAPI 测试主总线静音之前的信号，不评估外放听感。
