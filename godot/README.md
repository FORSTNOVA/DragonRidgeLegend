# 龙脊传说 · 龙之契约

Godot 4.8 .NET / C# 的 Windows x64 试玩版 0.13.0「星灯篇」。故事从阿什福德村的黎明守夜开始，经过低语森林、暗影洞窟和四座城镇，一直延伸到龙脊峰的最终抉择。

**English** · Press **F2** on the title screen or in the pause menu. [Quick start](Docs/QuickStart.en.md)

[原版对照](Docs/Parity.md) · [试玩说明](Docs/试玩说明.txt) · [模组与音轨](Docs/Extensions.md) · [章节入口](Docs/screenshots/44-Chapters.png) · [洞窟战斗](Docs/screenshots/08-Battle.png) · [洞窟剧情](Docs/screenshots/46-CaveElena.png) · [素材来源](Docs/Attribution.txt)

![魔龙飞升到后排，火蜥蜴拦截近战](Docs/screenshots/17b-Flight.png)

## 星灯篇 · 0.13.0

[星灯观测台](Docs/Lantern.md)把首领阶段、能量和开局奖励显示在独立的 Electron 窗口里。用鼠标或方向键换灯色，按窗口内的 **EN / ZH** 切换语言。[中文窗口](Docs/screenshots/Lantern.png) · [English window](Docs/screenshots/Lantern.en.png) · [接入示例](Docs/LanternMod/js/lantern.js)

1. 解压完整包，退出游戏，将 `CinderMod` 与 `LanternMod` 复制到 `Mods/`。核对 `Lens.node` 和 `lantern.html` 的来源及完整 SHA-256，逐个按 **Y** 批准本次使用。[页面授权](Docs/screenshots/PageConsent.png) · [English consent](Docs/screenshots/PageConsent.en.png)
2. 只启用这两个包时，开局为 **38 金币**。选风箱，首战从 **22 能量** 开始。每个首领阶段由原生插件异步计算奖励。关掉观测台也能继续战斗，下一次首领更新会重开窗口。
3. 有状态的 `nodeModules` 可以调用构造器并跨事件保留进程内对象。`electronPages` 提供真实 Chromium 页面与八个原版 `gameAPI` 接口。`.node` 和 HTML 页面需要 Windows x64 Electron。普通游戏不启动它。**原生代码具有当前用户权限，只加载可信插件和页面。**

## 星砧篇 · 0.12.0

**试玩星砧插件。** 完整解压 `DragonRidge-Win64-Electron.zip`，将 [AnvilPlugin](Docs/AnvilPlugin/mod.manifest.json) 文件夹复制到程序旁的 `Mods`。只批准来源可信的模块。核对[授权页](Docs/screenshots/AnvilConsent.png)上的完整文件名和 SHA-256，按 **Y** 只授权本次运行，按 **Esc** 退出。`-- --safe-mode` 可停用所有外部模组与音轨。

- [Anvil.node 的源码](Docs/AnvilPlugin/native/Anvil.cpp)使用 Node-API。每局初始增加 **7 金币**，每个首领阶段增加阶段数乘 3 的能量。与下方的 `CinderMod` 同时启用，选风箱后首战有 **23 能量**。两个示例都可单独使用。
- `nativePlugins` 直接载入导出事件函数的 Windows x64 `.node`。已有工具库可用 `nodeModules` 声明，由同包 JavaScript 通过 `require` 精确调用。详见[安装、接口与示例](Docs/Anvil.md)、[英文授权界面](Docs/screenshots/AnvilConsent.en.png)和[异常诊断](Docs/screenshots/AnvilError.png)。
- 标准包继续独立运行。启用 `.node` 或 `electronPages` 时才需要兼容的 Electron。所有原生扩展拥有当前用户权限，单独的宿主进程用于隔离崩溃和超时，不提供权限沙箱。
- 原版剧情保留命令 `set_dialogue` 现在会消费一个参数，保持当前页面并执行后续动作。

## 烬誓篇 · 0.11.0

铸坊还剩最后一炉炭。你会唤醒窑龙、替守卫解咒，还是重启齿轮？把 [CinderMod](Docs/CinderMod/mod.manifest.json) 整个复制到 `DragonRidge.exe` 旁的 `Mods` 下，新建「旅途」。**余烬铸坊** 有三条战斗路线和四个结局。一次启用一个主线包，移出并重启可恢复内置旅程。

- **首领战**　按 **B** 查阶段与招式。窑龙飞升时可用强力一击打两排。骑士的迟疑取决于承诺。炉心会在倒计时结束后自毁。阶段余伤可连续结算，打得够重能直接结束战斗。
- **制作模组**　[JavaScript、DLL 与特殊首领指南](Docs/CinderMod.md) 包含独立脚本、十个事件和 Windows x64 C 接口。[ForgePlugin](Docs/ForgePlugin/native/Forge.c) 为可选示例，默认停用。原生插件拥有当前用户权限，启动时逐个核对路径与完整 SHA-256，按 **Y** 授权本次运行或 **Esc** 退出。使用 `-- --safe-mode` 可停用外部包。
- [剧情选择](Docs/screenshots/ForgeChoice.png) · [飞升战](Docs/screenshots/ForgeFlight.png) · [首领情报](Docs/screenshots/ForgeGuide.png) · [原生授权](Docs/screenshots/ForgeConsent.png) · [English guide](Docs/CinderMod.md#english-quick-tour)

## 潮汐篇 · 0.10.0

把随包的 [TideMod](Docs/TideMod/mod.manifest.json) 整个复制到 `DragonRidge.exe` 旁的 `Mods`，重启后新建「旅途」。**潮钟之誓** 有单独的开场、任务和三个结局。默认关闭，原主线和存档可在移出示例后继续。

- **开局许诺**　选择把铜钟送回海里。按 **J → Q → Enter** 看后续任务，前往低语森林。首回合会因承诺获得一次安全的进攻机会。
- **观察首领**　战斗按 **B** 查看下一招和三个阶段的应对提示。守钟人退到浪灵身后时，在第二阶段连续防御两回合，观察第二名随从加入。可中途保存后重开验证。
- **制作模组**　[主线、Lua 与首领指南](Docs/TideMod.md) 包含可单独运行的脚本、事件字段和整套示例。可单独给内置旅程添加 Lua 事件或首领行动表。启用前请核对模组来源。
- [剧情承诺](Docs/screenshots/TideOath.png) · [首领阶段](Docs/screenshots/TideGuide.png) · [援军到场](Docs/screenshots/TideGuards.png) · [English guide](Docs/TideMod.md#english-quick-tour)

## 织梦篇 · 0.9.0

- **切换英文**　在标题或暂停菜单按 **F2**。设置、任务、对白、战斗、战报、存档、控制台和结局均支持英文。语言偏好单独保存。作者只写了中文的模组文本保留原文。
- **玩一段自定义剧情**　将 [BeaconMod](Docs/BeaconMod/mod.manifest.json) 整个目录复制到 `Mods`，重启后新建「旅途」。在村里按 **J → M → 1** 进入「渡灯人」。可以点灯，也可以先去森林，再回来敲桨。战败、撤退与胜利会通往不同节点。
- **试验新战技**　战斗按 **4 → X**。点灯会让「引灯双斩」附加灼烧，敲桨改为吸血。学会「烟波」后，下一场战斗开场会获得护盾。选择和战斗都可以中途存档。
- **自己编写**　[六个 JSON 文件的可玩例子](Docs/StorySkills.md#最小可玩包) 从手记入口一直写到胜利奖励。还可从内置剧情接续新图，编排连击、条件、持续状态和战技短片。安装、导入与资源格式见 [扩展说明](Docs/Extensions.md)。

[英文标题](Docs/screenshots/EnglishTitle.png) · [定时过场](Docs/screenshots/Timed.png) · [剧情分支](Docs/screenshots/EnglishChoice.png) · [战技菜单](Docs/screenshots/EnglishArts.png) · [战斗](Docs/screenshots/EnglishDuel.png) · [英文城镇](Docs/screenshots/EnglishVillage.png)

![渡灯人，分支选择与条件](Docs/screenshots/EnglishChoice.png)

## 列阵篇 · 0.8.0

把随包的 [PatrolMod](Docs/PatrolMod/mod.manifest.json) 整个复制到程序旁的 `Mods` 目录，重启后新建「旅途」。这个示例「林间列阵」使用 26 张原版表，从 3 级开始，可直接试四敌战、后排选敌和新增的城镇路线。

![低语森林的双前排与双后排](Docs/screenshots/Patrol.png)

- 在低语森林按 **1**，指定两只史莱姆中的一只。按 **4** 选择提前习得的破甲一击，可越过前排攻击斥候。[分辨同种敌人](Docs/screenshots/Select.png) · [远程攻击与掩护](Docs/screenshots/Distance.png)
- 在村中按 **F** 翻页找向导伊莉丝，按 **D → 3** 试新增工作。远行地图按 **PgDn** 进入雾松驿站，按 **D → 1 → 1** 预览巡灯路线。[居民与近况](Docs/screenshots/Guide.png) · [工作条件与收益](Docs/screenshots/Tasks.png) · [第五座城镇](Docs/screenshots/Post.png) · [战后支线](Docs/screenshots/Lights.png)
- 按 **J → Q** 查看任务与后续线索。在「设置 → 模组与音轨」按 **G** 搜索原版或模组的词条。[任务手记](Docs/screenshots/Leads.png) · [冒险词典](Docs/screenshots/Lexicon.png)
- 支持调整剧情节点与事件条件、新增任务和成就、分区讨伐、独立场景图与自定义战技视频。示例默认关闭，按生效数据隔离存档。[示例与编写说明](Docs/Extensions.md#林间列阵) · [与原版的差异](Docs/Parity.md#保留的差异)

## 回响篇 · 0.7.0

标题按 **O** 或旅途中按 **Esc** 打开设置，进入「模组与音轨」后按 **T**，可以试听 157 个条目。**Tab** 切换分类，**← / →** 翻页，**1–8** 试听，**空格** 停止，**回车** 重听，**Esc** 回到原场景的声音。右侧显示实际输出峰值和声音来源。

![在声音试听中听低语森林的雨声](Docs/screenshots/Listening.png)

C# 在游戏内实时合成配乐、环境、战斗和对话提示。17 个配乐入口对应 16 套原版参数，另有 22 个环境声分区与 118 个单次声音及变体。险境按季节切换环境声，旅途按天气和行动点变化。可用自己的 WAV、MP3 或 Ogg Vorbis 文件覆盖指定键。[试听和替换音轨](Docs/Extensions.md#配置自己的音轨)

## 归档篇 · 0.6.0

在标题按 **L → I**，选择原版 `save.json` 或网页版导出文件。核对角色、进度和转换说明，选一个手动槽写入，再从存档柜读取。原版文件只读，导入本身不覆盖自动档。[路径、网页版导出与转换范围](Docs/Extensions.md#从原版继续)

![导入原版龙契进度前预览转换说明与槽位](Docs/screenshots/Import.png)

随包提供 [原版格式模组「林边的脚印」](Docs/OriginalMod/mod.manifest.json)。将整个 `OriginalMod` 目录放进 `Mods`，可在铁匠铺翻页购买新增装备，在森林遇到灰林幼狼。[新增货架实测](Docs/screenshots/AddedStock.png)

## 四季篇 · 0.5.0

![日程和近期考核](Docs/screenshots/02-Agenda.png)

- 在城镇按 **D**，用左右键浏览接下来 48 周的日历，按 **1 至 7** 选活动。日历显示固定日期和满足条件的事件，随机奇遇在换周时结算。地图会提示区域难度。行动点降至 2 时入夜，季节和雨周影响室外风景。
- 按 **B** 浏览货架。**1 至 5** 切换全部、武器、防具、药水和已装备物品。按 **I** 去旅店，或在城镇按 **3**。日程休息花 30 金和 1 行动，回满生命、疲劳减 20、心情加 5。受伤时也可按 **2** 过夜疗伤，不消耗行动，房费按等级和折扣计算。
- 普攻暴击累加连击，普通命中清零，闪避保留连击。7、9、11、13 级获得的四项强化战技不消耗能量。绝地反击要求生命低于 40%，强化后低于 50%。要害打击在目标生命低于 30% 时增强。
- 中毒和灼烧会先于战斗指令生效。回合数下方预告伤害和可能中断的行动。致命时，喝药、撤退和攻击都会被打断。免死后可重新下令，中断的指令不消耗药水或能量。
- 绝地反击、传说一击、龙魂觉醒带有原版画面演出。一个技能在同一场战斗中首次施放时播放，读档后重新计次。点击画面或按空格、回车、Esc 可跳过。选项中的「减少动效」可关闭演出和瞬时特效。

[冬季村庄](Docs/screenshots/09f-Winter.png) · [商店](Docs/screenshots/05-Shop.png) · [旅店](Docs/screenshots/08-Lodge.png) · [行动前预警](Docs/screenshots/01-Poison.png) · [选择护卫](Docs/screenshots/11-Targets.png) · [技能演出](Docs/screenshots/Cinematic-LegendRear.png)

## 从险境决战试起

1. 在标题画面按 **C → 8**。里奥已经 20 级，与艾琳娜、银翼一同对阵暗影魔龙。这一入口与六段选章共用章节试玩档。已有进度时须确认，原档会备份。
2. 按 **T → 空格** 预演本回合防御，再按 **B** 查看魔龙战术。预演每场限一次，不消耗行动。按两次 **Esc** 回到战斗。
3. 按 **4 → 1** 使用强力一击。魔龙飞升时，前排会有三只火蜥蜴。按 **Q**，点击艾琳娜的「直击后排」。也可按 **1** 选择近战目标，再按目标编号或点选火蜥蜴。按 **Esc** 取消选敌不会消耗回合。旋风斩可同时攻击多名敌人。
4. 战后可选择归隐。要试另一条归隐路线，通关后继续探索，按 **G** 到女神殿重定誓愿，再回到最终抉择。按 **N** 开启新周目会重置人物和剧情，保留难度、成就、画廊和手动存档。

[进入决战](Docs/screenshots/Showdown.png) · [指挥后排](Docs/screenshots/ShowdownOrders.png) · [战报](Docs/screenshots/18-Intel.png) · [女神殿](Docs/screenshots/02-Chapel.png) · [成就奖赏](Docs/screenshots/25c-Prizes.png)

## 先试一场组队战

1. 标题画面按 **C → 7** 进入「同伴试玩 · 山道伏击」。主角 18 级，六位同伴都在场。这一档可以接着玩到结局。
2. 按 **Q** 选「主角换至后排」，再按 **Q** 让艾琳娜「直击后排」。留意山贼的血条和莫德雷德承受的伤害。
3. 第二回合让莫德雷德施放守誓斩。两名敌人合计结算 155 点经验。也可以重开同伴篇，试试莉娜的火球术能否一招击倒两人。
4. 回城后按 **P** 调整阵型，按 **F** 拜访居民，按 **A** 上课或点亮天赋。下次从标题按 **C → P** 接着玩。

[山道伏击](Docs/screenshots/09-Ambush.png) · [伙伴指令](Docs/screenshots/10-Orders.png) · [邀请艾琳娜](Docs/screenshots/04-Elena.png) · [汉斯的矿石](Docs/screenshots/06-Ore.png) · [天赋树](Docs/screenshots/20-Talents.png)

## 从源码运行

工程独立放在仓库的 `godot/` 目录，原版 Electron 入口、资源和存档保持独立。运行 Godot 版本无需安装 npm 依赖。仓库提供源码、素材和测试，Windows 可执行文件与 ZIP 由本地导出生成。

1. 准备 Godot 4.8 stable **.NET** Windows x64 版与 .NET 10 SDK。完整构建与原生插件测试需要 Visual Studio 的 C++ x64 构建工具和 Windows SDK。导出 Windows 版还需要同版本的 Godot .NET 导出模板。
2. 从仓库根目录打开 PowerShell 7，执行下面的命令。将示例路径换成实际包含编辑器 EXE 和 `GodotSharp` 的解压目录。`NuGet.Config` 使用这个目录内的 SDK 包。首次还原从 NuGet 获取 KeraLua 1.4.11 和 Jint 4.18.2，导出包自带运行库。只调试 C#、Lua 和 JavaScript 时可以用 `dotnet build DragonRidge.csproj` 编译后打开编辑器。

```powershell
Set-Location godot
$env:GODOT4_MONO_DIR = 'C:\Engines\Godot_v4.8-stable_mono_win64'
.\Tools\Build.ps1
.\打开编辑器.bat
```

3. 在编辑器中按 F5 运行，F8 停止。编辑器启动脚本指定英文界面，游戏默认简体中文，可按 F2 改为英文。画布 1440 × 810，初始窗口 1280 × 720，OpenGL Compatibility 等比缩放。

## 可选的 Electron 扩展构建

编译游戏主体无需 Electron。测试 `.node`、窗口或生成星砧和星灯示例时，在 `godot/` 使用 PowerShell 7.4 或更新版本。准备原工程对应的 [Electron 28.3.3 Windows x64](https://github.com/electron/electron/releases/tag/v28.3.3) 运行时，按自己的目录替换路径。下面第一条命令会下载 SHA-256 已固定的官方头文件和导入库，只需在新目录中执行一次。

```powershell
.\Tools\GetElectronHeaders.ps1 -Directory .local\electron-sdk
$electron = 'D:\Engines\electron-v28.3.3-win32-x64\electron.exe'
$distribution = 'D:\Downloads\electron-v28.3.3-win32-x64.zip'
.\Tools\Build.ps1 -CompareOriginal -StressExit -Export -Electron $electron -ElectronHeaders .local\electron-sdk -ElectronArchive $distribution
```

- 只运行扩展测试时可去掉 `-Export` 和 `-ElectronArchive`。脚本同时编译 Node-API 扩展、V8 ABI 119 测试模块和故意不匹配的模块。另可运行 `.\Tools\TestPacks.ps1 -Display -Electron $electron` 获取中英文窗口测试和截图。
- 提供 `-Electron` 和 `-ElectronHeaders` 的导出包含默认停用的星砧和星灯示例。`Docs/DragonRidge-Win64.zip` 不附 Electron。另传 `-ElectronArchive` 会核对原版压缩包的 SHA-256、运行时 EXE 及每个归档条目，生成完整的 `Docs/DragonRidge-Win64-Electron.zip`。两份压缩包都不会自动启用插件。
- 源码版按 F5 前，在启动编辑器的终端设置 `$env:DRL_ELECTRON=$electron`，或在 `.local/native/Electron/` 放置完整运行时。将 `Docs/AnvilPlugin` 复制到 `Mods/` 后，另将编译好的 `.local/native/Anvil.node` 放进 `Mods/AnvilPlugin/native/`。同理，可把 `LanternMod` 与 `Lens.node` 放进[星灯指南](Docs/Lantern.md)中的目录。发布版的扩展加载位置见[星砧指南](Docs/Anvil.md)。

可选的第三方库测试需要原项目 `npm ci` 安装的两份 Windows x64 二进制。下面的命令会在测试进程中直接批准并执行指定的原生代码，请先核对其来源。只复制到测试临时目录，两个发布包均不包含这些依赖。

```powershell
$css = Resolve-Path '..\node_modules\lightningcss-win32-x64-msvc\lightningcss.win32-x64-msvc.node'
$ts = Resolve-Path '..\node_modules\@rolldown\binding-win32-x64-msvc\rolldown-binding.win32-x64-msvc.node'
dotnet run --project Tests\Forest.Tests.csproj -- --original-addons $electron $css.Path $ts.Path
```

此项先验证 Lightning CSS 1.33.0 的字节传输，再将 Rolldown 1.2.19 的同步 TypeScript 转换加入同一开局事件。还会通过原生 `BindingMagicString` 读写属性、验证只读限制、链式追加和克隆，在同一会话读档后调用异步 `transform`。测试使用两份未改写的 `.node`。

## 接着玩

- 已玩过 0.1 至 0.8 版时选「继续旅程」。如果刚回村，先在低语森林练到 3 级，再点「远行地图 → 阿什福德村 → 暗影洞窟 → 出发」。
- 想直接看后续，按 **C** 选「章节试玩」。六处起点分别是暗影洞窟、北矿山道、辉石平原、古代龙神殿、王都大道和龙脊峰。选择地点后会从首次抵达时的剧情接手，随后可以自由探索或打完主线。
- 新旅程随机开局。常规选章用固定种子 700，龙脊峰用 707，同伴篇用 702，险境决战用 732。游戏用通常的行动、战斗、购买和养成指令走完之前的路程，艾琳娜的对话采用第一项。重开时只会覆盖对应的存档，需要先确认。
- 完整按键见[试玩说明](Docs/试玩说明.txt)。

## 攻略提示

| 阶段 | 如何推进 |
| --- | --- |
| 阿什福德村 | 森林中按 40%、35%、25% 遭遇暗影史莱姆、暗影野猪和地精斥候。3 级立誓后进入暗影洞窟追踪泽拉斯。回到低语森林的目的地按 **X** 进入深林巡猎。艾琳娜有林间和洞窟两种相遇方式。 |
| 磐石镇 | 5 级开放。到北矿山道寻找暗影幼龙，7 级可进山麓古道。斥候和山贼可能同时出现。8 级带英雄之刃重返暗影洞窟，唤醒剑上的龙纹。 |
| 辉石城 | 10 级开放。在平原历练，12 级进入古代遗迹，凭已唤醒的英雄之刃缔结龙契。 |
| 王都艾尔德兰 | 15 级开放。在王都大道与莫德雷德决斗，17 级可进入王都地下。 |
| 龙脊峰 | 18 级开放。先击败虚空之声，再挑战奈萨里奥。注意飞升时的召唤物和龙怒阶段的高伤害。 |
| 秘境 | 森林三种敌人均击败后，4 级可去东部荒野，6 级可寻找龙鳞碎片。缔约后 13 级可去古代龙神殿，14 级后重访可寻找女神之泪。在旅店入梦后，13 级可从磐石镇或女神殿进入梦境回廊。 |

城镇的「主线」栏会提示下一段路线。第一次浏览地点只会预览敌人，确认出发时才扣行动力。部分首领有遇敌次数保证，详情显示在目的地。战败会失去随身金币、装备和祝福，恢复生命。丢失的英雄之刃可在武器铺重新购买。行动力不足时结束本周，疲劳达到 60 时先去旅店或休整。

按 **J** 看旅途手记，查看 11 项主线里程碑、已见的剧情和秘境线索。按 **J → Q** 浏览任务和下一条线索，按 **J → K** 看最近 60 条行旅日志。按 **T** 查当地见闻，**T → G** 前往三城的公会，**T → P** 进入王宫。按 **B** 购买装备和药水。结局后可继续探索，也可回到最终抉择查看其他结局，重选不会重复结算战斗奖励。

| 操作 | 按键 |
| --- | --- |
| 推进对白、出发、结算 | 回车，阅读与结算也可用空格 |
| 跳过本段、菜单或返回、全屏 | S、Esc、F11 |
| 打工、训练、旅店、买药 | 城镇内按 1 至 4 |
| 日程表、商店、旅店 | 城镇按 D、B、3，商店内按 I 前往旅店 |
| 结束本周、再探上一区域 | W、R |
| 切换地图上的城镇 | 地图中按 1 至 4 |
| 挥剑、防御、喝药、战技、撤退 | 战斗中按 1 至 5，I 查看敌情 |
| 战报与预演 | 战斗或结算时按 T，智力 30 看前排、50 可预演、60 看后排 |
| 菜单中的存档柜、成就画廊 | Esc → L、Esc → V，回城后在画廊按 R 领奖 |
| 使用战技 | 2 级按 4 使用强力一击，3 级起按 4 打开列表，再按 1 至 9 选招 |

## 归途篇的玩法

- **旅途与险境**　新旅程默认「旅途」。选「险境」时按原版分区倍率放大敌人的生命、攻击、防御与经验，最高 1.8 倍。金币保持基础数值。旅途的终战保留双蜥蜴波次。险境中魔龙和最多三只护卫同场，护卫可分别受创、流血和破甲。注意侵蚀、灼烧、恐惧和力竭状态。
- **誓愿与暗蚀**　六处抉择涉及誓愿、警告、救援和三次诱惑。第 10 周接受诱惑且未净化会在第 16 周被迫再添暗纹。其余情况下意志达到 60 可自动抵抗。两道早期暗纹或最后一次接受暗影都会令净化、毁灭失效。按 **G** 去女神殿可献出女神之泪，清除当前暗纹与黑暗值，每周目一次。也可花 10 金祈祷，攻击提高 10%，每次胜利消耗一场祝福。
- **探索与回访**　旅店可见五段夜间故事。暗影洞窟、遗迹、王都地下和东部荒野可以发现龙语铭文，收集五片后揭开往事。女神殿里可以查看圣物和线索。交友页的「最近如何」可查看居民随剧情变化的对话。
- **成就与周目**　三种存档模式各自累计 13 项成就和六种结局，读旧档不会抹去已收录的画廊。解锁时顶部会出现提示，按 **Esc → V** 可在战斗结算页查看。七项奖赏包括三种可佩戴的称号和四份物资。物资每周目限领一次。再开一周目会跳过开场引导，重新培养角色。

[难度选择](Docs/screenshots/01-Rules.png) · [手动存档](Docs/screenshots/04-Cabinet.png) · [梦境回廊](Docs/screenshots/15-Void.png) · [冒险者公会](Docs/screenshots/Guild1.png)

## 同行篇的玩法

- **营地与战斗**　6 级并结识艾琳娜后，可以从营地邀请她。其他五位各有等级、剧情或考核条件。前排留 1 至 2 人。开战后主角最多免费换位两次，指挥同伴用技能消耗一回合。同伴的普通远程技能直击后排保留 70% 伤害，艾尔文的冲锋保留 80%，主角的传说一击可对后排造成全额伤害。旋风斩和火球术可同时打到两名敌人。战斗中按 **Q** 指挥，按 **4 → P** 查看已解锁的被动。
- **居民与回忆**　四城共有 34 位居民。每周可向每人选一个话题，另可互动两次，全队共用 3 点耐心。好感达到 20、50 时分别解锁两段回忆。在磐石镇找艾琳娜邀约、倾诉或共同冒险，可以提升羁绊，配合考核招募盾卫和法师。
- **学院与天赋**　14 项课程培养六项属性。第 4、8、12、16、20 周依次考核 D、C、B、A、S 级，按基础属性判定，每通过一级增加 10% 训练收益。第 15 周起最多使用三次启发特训，每周一次。19 项天赋中包含六项交叉天赋和传说英雄。第 10 周起可重置一次，返还一半花费。
- **周报与商店**　结束本周后查看考核结果、节日和奇遇。23 个周事件中有三个需要选择。按 **Y** 回看本周的结果，手记可回看已解锁的事件文本。重看不会再领奖。魅力、市集和汉斯的议价可以叠加，议价只对下一次购买武器或防具有效。

## 存档

游戏使用 `%APPDATA%\DragonRidgeLegend.Godot`。剧情队列、周报选项、阵型、敌方意图、技能冷却和随机数进度随文件保存。

| 文件 | 用途 |
| --- | --- |
| `journey.json` | 正常旅程 |
| `chapter-demo.json` | 六处章节起点与险境决战共用 |
| `companions-demo.json` | 山道伏击及后续旅程 |
| `*.slot1.json` 至 `*.slot4.json` | 每种模式各四份手动记录 |
| `*.collection.json` | 各模式的成就、累计击杀与结局画廊 |
| `options.cfg` | 音量、静音、减少动效、窗口尺寸和全屏 |

标题画面按 **L** 进入存档柜，按 **V** 浏览成就与结局。两处都可按 **Tab** 切换存档模式。游戏中先按 **Esc** 再选 **L** 或 **V**。手动存档覆盖、读取或删除要确认，替换的文件会保留为 `.bak`。自动保存会在游戏动作结算时写入，也会按游戏参数定时保存，暂停时停止计时。读取手动档后，后续进度写入对应的自动档。

Godot 0.1 至 0.3 存档在内存中升至 v4。第一次原址写回前会逐字节备份到带 `.v1-`、`.v2-` 或 `.v3-` 编号的文件。载入本身不会改写原进度。旧档只按已有胜场估算累计击杀下限，过去没有记录的击杀或连续暴击无法还原。0.1 未记录各敌种战绩，部分秘境需要重新达成条件。旧档可回学院补考，已缔结的龙契会保留。损坏或未知版本的存档会报错，写入失败可重试。

数据模组有独立的文件名标识，纯图像和音轨包沿用当前数据的档案。导入原版文件时只读源档。原版没有完整的战斗快照，一般进度在当前城镇续玩，未完成的序章与最终选择各自接续。Godot 0.4 至 0.9 的普通存档可直接继续。模组存档须有对应的数据。

## 迁移范围

内置剧情库有 198 段、433 页，含 101 段主线与探索、6 段邀请、68 段居民回忆和 23 个周事件。运行时还为 4 座城镇分别生成通关见闻，合计 202 段、449 页。另有 8 页序章、2 页森林对白和 3 页二级成长对白。互斥的抉择和相遇方式需走不同路线才能看到。

- 4 座城镇、12 个区域、42 种敌人、20 级成长、9 项主动战技及 4 项强化、6 项等级被动、4 档武器和 4 档防具。低语森林的三种初遇保留原分布，新增两种巡猎敌人和梦境回廊的虚空幼体。山道伏击和终战均按整场结算一次奖励。
- 原版最终抉择可选净化、毁灭、吞噬，另有三种归隐文本。移植新增三种誓愿和第四个「归隐」入口，接通剑圣归隐、贤者之书和平凡之路。通关后允许重定誓愿。原版定义的暗蚀判定影响净化与毁灭。旅途和险境都可以收齐六个结局。
- 原版的好感回忆使用通用提示，本版为 34 位居民各补写两段对白，还为雷纳德补写了一条问候。其余 114 条问候、同伴邀请和周事件文本可用原版数据核对。为了避免重复领取交谈奖励，每人每周只能选择一个话题。错过考核可以免费补考。
- 本版让原版的雨周、暗影和火山标记实际影响训练及战斗。雨周体能课程收益降低 30%。暗影周的敌人攻击提升幅度在原版未给出数值，本版定为 20%，经验和金币加 50%。火山周只影响龙脊峰，敌人攻击加 50%，经验和金币翻倍。
- 模组可读取 39 张表、916 条原始记录，其中 914 行至少有一个可编辑字段，另两行为注释。武器、防具、敌人、敌阵、城镇、路线、居民、活动、任务、周历、称号和成就等可加新行。可在既有路径内调整对白、用新图接续主线，并新增主动、强化、终结与被动战技。可用 `mainStory` 替换流程、用 `BossConfig` 设计首领，由 Lua、JavaScript 和获准的 Windows x64 DLL、Electron `.node` 响应十类事件。JS 可调用已声明的异步扩展、原生对象和本地窗口。可复用魔龙或骑士机制，也可编写自己的行动表。未知引用、未映射的字段更改和无效资源会报错。范围见 [Extensions.md](Docs/Extensions.md)。更改数值可能让固定试玩路线无法走通，此时界面会提示并保留原档。
- 原版不同脚本的时序有出入。洞窟剧情提前写到登峰的句子移到实际登峰时，幼龙的等级叙事安排为战后回忆，山顶的最后守护随虚空之声战后触发。归乡时艾伦的文字以遗信呈现。关键剧情目标沿用遇敌保证并覆盖泽拉斯和莫德雷德，山顶先解决虚空之声。
- 插画和图集为新制素材，三段战技演出取自原项目的视频画面。详见 [Art.md](Docs/Art.md)。内置声音由合成器实时产生。早期试玩版的四段短音效随包收在 `ShortSounds` 目录，可按需启用。字体为 Noto Serif SC 与 Noto Sans SC 的静态子集。许可和署名见 [Attribution.txt](Docs/Attribution.txt)。

## 调试和存档隔离

解压后在游戏目录打开 PowerShell，执行 `.\DragonRidge.exe -- --devtools`。开发模式的存档与设置在用户目录下的 `devtools` 子目录。城镇或战斗时按 Esc 下方的反引号键打开控制台，回车执行，Esc 关闭。输入 `help` 查看可用指令。

- `stats`、`flags`、`events` 查看角色数值、剧情记录与最近行动。
- `gold +100`、`level 5`、`heal`、`fatigue 10`、`mood 90` 用于调试。等级只能在城镇提高，升级仍触发对应成长剧情。
- `battle woods` 走正常地区条件，`event blade` 只预览台词，`endgame` 经确认后进入开发目录下的险境决战试玩。

## 开发与验证

下面的命令在同一个 PowerShell 窗口、`godot/` 目录中运行。导出完成后可启动 `运行游戏.bat`，也可将 `Docs/DragonRidge-Win64.zip` 完整解压后启动 `DragonRidge.exe`。

```powershell
.\Tools\Build.ps1 -Export
```

- 可选 `-CompareOriginal` 需安装 Node.js。它会先核对原版存档、浏览器导出、原版格式示例、54 组特殊首领序列和 `Tests/Story.cjs`，再执行通用检查。原版脚本和 C# 共用 762 组观察值，覆盖周历、价格、技能伤害、连击、能量、回合开始和异常状态。细目见 [Parity.md](Docs/Parity.md)。
- `Build.ps1` 编译 C#、运行规则测试、导入资源，向 Godot 视口发送鼠标与键盘事件验证主线、选章、同伴、归途、日程与商店、状态中断和开发控制台，再验证外部包加载与停用。加 `-Export` 导出 Windows 包并逐个核对 ZIP 内的文件哈希。自动测试使用独立的临时目录。
- `./Tools/TestBrowser.ps1 -Electron '..\node_modules\electron\dist\electron.exe'` 使用隔离的 Chromium 存储验证 IndexedDB 和 localStorage，下载文件由 Godot 通过游戏里的文件选择器导入。可追加 `-GamePath` 测试解压后的程序。
- 规则层回归包含 6 份 v1、6 份 v2、8 份 v3 存档，3,000 场森林战、100 轮旅途主线、12 轮险境主线及 12 支完整队伍的终战。另有成就、结局、物资、旧档归档、异常数据、模组覆盖和存档隔离检查。
- `UI/PlayCampaign.cs` 实际走完三个主线结局，检查六个选章入口、险境决战与逐页对白布局。`UI/PartyWalk.cs` 验证招募、交友、周事件、换位和双敌战。`UI/LegacyWalk.cs` 从险境开局走完巡猎、梦境、飞升、净化、六个结局和新周目。重复练级使用相同的游戏指令快进。
- `.\Tools\Build.ps1 -StressExit` 额外用加速时钟交替运行三轮同伴篇和三轮归途篇，并以独立配置检查标题配乐播放中 `--quit-after` 强制退出时的音频资源释放。可以和 `-Export` 同时使用。
- `.\Tools\TestPacks.ps1 -Display -Ffmpeg ffmpeg.exe` 可在图形环境检查窗口、全屏、WAV、MP3、Ogg Vorbis、音量、淡入淡出、新城镇背景和模组视频。测试使用合成器、已有短音效和虚拟音频驱动，同时验证缺失文件必须报错、安全模式不加载外部包。指定 `-GamePath '解压目录\DragonRidge.exe'` 可改用导出的程序和随包示例模组。
- `node Tools/Synth.cjs --check` 核对声音参数和 60 个分区季节组合。运行 `node Tools/Synth.cjs` 从同一原版快照重建 `Data/Synth.json` 和 `Tests/Fixtures/AudioRoutes.json`。
- `.\Tools\TestAudio.ps1 -Electron '..\node_modules\electron\dist\electron.exe'` 通过本机 Electron 的 Web Audio 离线渲染，与 C# 合成器逐条对照两个采样率的 314 组信号。
- `& "$env:GODOT4_MONO_DIR\Godot_v4.8-stable_mono_win64_console.exe" --audio-driver WASAPI -- --forest-test --synth-test` 在 Windows 实际音频驱动下检测欠载、连续性、重听、静音、恢复和分通道音量。测试只在游戏内静音，采样位置在主总线输出静音前。
- `dotnet run --project Tests/Forest.Tests.csproj -c Release -- --mod-fields` 单独运行模组字段检查。每项用临时模组加载，核对 914 行中 2,015 个字段修改后的数据位置。`-CompareOriginal` 包含此检查。
- `node Tests/Story.cjs` 只读核对原版的 8 张剧情与事件图、43 个文本节点、等级叙事、17 条城镇见闻、六种终局、同伴、问候、技能、周事件、日常活动和音轨键。核对时去除原版 HTML 和装饰符，补写对白只校验覆盖范围。
- `UI/ParityWalk.cs` 检查日程、商店、旅店、季节变化、手动选敌和开发控制台，另用两条森林路线覆盖中毒战败和意志免死后的存读档。用 `.\Tools\Clips.ps1 -Ffmpeg ffmpeg.exe` 从原版的 MP4 重新生成三段无音轨的 Theora 演出，只有首次转换模组的自定义 MP4 需要在运行时指定 FFmpeg。
- `Core` 为独立规则层。`Chronicle.cs` 管理叙事队列，`Legacy.cs` 管理誓愿、圣物与周目，`Dragon.cs` 和 `Flight.cs` 负责终战。`Main.tscn` 与 `UI` 是 Godot 层。
- 快照基于原版提交 `79907236f44f0f2c309e9e80a44cf35a7af241a3`。执行 `node Tools/Snapshot.cjs` 会重建 `Data/Chapter.json` 和 `Data/Bindings.json`，原版文件只读。客户端运行时无需原版目录。
- 字体包含 U+4E00 到 U+9FEF 范围及游戏所需字符。要重新生成字体，先在 Windows 系统字体目录安装 Noto Serif SC 和 Noto Sans SC 的可变字体（`NotoSerifSC-VF.ttf`、`NotoSansSC-VF.ttf`）。安装 Python 包 `fonttools` 后运行 `python -X utf8 Tools\Fonts.py`，再重新导入资源与导出。

- `dotnet run --project Tests/Forest.Tests.csproj -- --scripts` 单独测试 Lua、JavaScript、主线接管、首领配置和两份指南里的独立脚本。界面回归分别让 Lua 和 JavaScript 抛错一次，核对 `DRL_SCRIPT_FAIL` 中的事件和来源，并验证旧存档未被改写。
- 在 `godot/` 中执行 `.\Tools\BuildPlugins.ps1 -TestFixtures`，再用 `dotnet run --project Tests/Forest.Tests.csproj -- --plugins .local/native` 验证真实 DLL、逐次授权、文件变化、超时、崩溃、错误应答和混合脚本。`--special`、`--dragon`、`--tactics` 可分别验证特殊首领、原版龙战及战术预演。
- `dotnet run --project Tests/Forest.Tests.csproj -- --extensions` 可单独验证故事图、战技和英文词条，包括本文链接的最小示例。完整构建另跑八条英文窗口逻辑回放，检查内置界面的漏译和排版。用 `Tools/TestPacks.ps1 -Display` 验证真实窗口中的替换图、暂停、选项、短片和读档。

## 实机预览

导出后可用 Godot Movie Maker 录制日程、商店、四季和选敌流程。将 `ffmpeg.exe` 加入 PATH 或为编码脚本传入 `-Ffmpeg` 指定可执行文件。归途演示含隐藏结局和新周目画面。编码后会对 MP4 做完整解码验证。

```powershell
.\Tools\Preview.ps1 -Parity -Resolution 1280x720
.\Tools\EncodePreview.ps1 -Parity -Resolution 1280x720
```

输出文件为 `Docs/DragonRidge-Parity.mp4`，原始 AVI 在 `.local/`，截图在 `Docs/Preview/`。两条命令中的 `-Parity` 都改为 `-Legacy` 可录制归途篇，改为 `-Party` 可录制同伴篇，都去掉可录制主线。预览脚本另支持 `-Intro` 录开局和 `-ScreensOnly` 只截图。主线截图包含结局画面。
