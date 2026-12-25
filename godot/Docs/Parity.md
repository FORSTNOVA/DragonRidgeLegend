# 龙脊传说 · 原版功能对照

本轮核对的是 [Electron 版 7990723](https://github.com/huang1huang/DragonRidgeLegend/tree/79907236f44f0f2c309e9e80a44cf35a7af241a3) 与 Godot 0.8.0。下表按玩家实际能操作的入口列出对应关系。路径以仓库根目录为准，Godot 文件位于 `godot/` 下。

## 这次补了什么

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
- **档案与扩展**　Godot 0.1 至 0.7 的进度可继续使用。原版没有完整战局和随机数状态，通常在城镇续玩。队伍栏为空时结合加入与离队日志、标记推定。分区倍率、任务和成就处理见 [导入说明](Extensions.md#从原版继续)。可改字段、可添加的条目与资源目录见 [模组说明](Extensions.md)。新增内容请先安装匹配的模组。只有总击杀数的旧档无法还原同种敌人分别在哪些区域被击败。
- **模组边界**　可编辑行数只统计每行至少一个有效入口。未实现通用脚本执行、自定义战技类型和任意剧情图。保留原有主线结构与专用首领机制，新增剧情动作限于已支持的五类。Lua 与原版一样只登记不执行。英文词条用于冒险词典和已有双语位置，尚未覆盖整套界面。Godot 允许 `ZoneConfig.enemyPoolKey` 复用其他区域的敌池，原版在战斗时直接按地区找敌池。
- **开发工具**　控制台只接受游戏指令。不会执行 JavaScript 的 eval，也没有浏览器事件总线的监听器调试开关。`events` 查看最近的行旅日志。开发存档和设置位于游戏用户目录下的 `devtools`。

## 如何复核

在源码目录 `godot/` 里按 README 配置 Godot .NET、.NET SDK 和 Node.js，运行下面的构建命令。

```powershell
.\Tools\Build.ps1 -CompareOriginal -StressExit -Export
```

- `Tests/Electron.cjs` 直接运行原版 GameCore 和 SaveManager，使用内存中的 IPC 写入端记录开局、森林、龙契、通关和 22 级档。`Tests/Transfers.cs` 验证续玩到结局和重复导入计数。`Tools/TestBrowser.ps1` 可用本机 Electron 运行真实两种存储到 Godot 的往返测试。
- `Tests/OriginalMods.cjs` 用原版 ModManager 和游戏系统分别读取九表、26 表两个示例，核对换装、阵型、战技、活动、剧情动作、任务、成就、居民、周历和新城镇。`Tools/TestPacks.ps1` 通过游戏窗口验证页面、消耗、选敌、战斗读档、图像和视频。另有损坏文件、未定义引用、非法跳转、同包覆盖与不同模组间存档隔离的规则层测试。
- `Tests/BindingCases.cs` 为 914 行中 2,015 个映射字段逐个构造有效修改。用真实模组加载器编译后，比对各自对应的目标。段落缩短时核对第一页。变更技能引用时会附带对应的效果定义，调整战利品下限时保持上下限有效。
- `Tests/NamespaceCases.cs` 固定了旧版整行修改时的存档标识，覆盖王都居民、称号、奖励和共用对白。发布前还用 0.7.0 的 621 行逐项改动 1,552 个字段，两版都能加载，存档标识逐项相同。这项对照不覆盖任意多字段组合。
- `node Tools/Synth.cjs --check` 核对四份声音脚本的输出以及原版 `app.js` 里 15 个区域与城镇的四季路由。`Tests/SynthCases.cs` 检查声部释放、随机环境声、单次和循环调度、400 次切换及异常数据。`UI/AudioWalk.cs` 在实际 Godot 混音后采样并检查电平、静音、断音、欠载与返回原场景。
- 可选的 `Tools/TestAudio.ps1` 让本机 Electron 在 `OfflineAudioContext` 中运行原工程。两边共用固定随机输入，比较 44.1 kHz、48 kHz 下的 314 组单声道信号。音效比较前 2 秒，环境 16 秒，配乐 20 秒。验收条件为每组波形相关性至少 0.99、均方根电平差小于 0.1 dB。没有将录音写入仓库。

1. `Tests/Story.cjs` 核对 8 张原版剧情图和 43 个对白或演出节点，以及敌池、问候、升级、技能、事件和模组目标。另检查 128 页可变长剧情的映射范围、说话人和重叠。
2. `Tests/Original.cjs` 调用原版 JavaScript 的实际方法，逐条检查 `Tests/Fixtures/original.json`。共 762 组观察值，包括 96 周日历、20 级成长、40 组价格、17 个好感分界、182 组心情与疲劳、50 组考核、54 次技能伤害、60 次普攻、13 组能量与防御、36 次回合开始、152 次敌方特技和 42 组状态持续时间。只在人工核对原版变化后才用 `node Tests/Original.cjs --write` 重建基准。
3. `Tests/OriginalCases.cs` 用相同输入运行 C#，另有完整旅程、战斗中存读档、旧档与损坏文件检查。固定种子只服务试玩和测试，不影响正常开局。
4. Godot 测试向游戏视口发送鼠标和按键事件，走完主线、选章、同伴、终局、日程、选敌、中毒、开发工具和外部包场景。重复练级、远期周历和部分剧情检查会用规则层指令加快进度。显示与声音另由 `Tools/TestPacks.ps1 -Display -Ffmpeg ffmpeg.exe` 检查。自动测试默认使用虚拟音频驱动。另可在本机指定 WASAPI 测试主总线静音之前的信号，不评估外放听感。
