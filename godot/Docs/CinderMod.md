# 余烬铸坊 · JavaScript、原生插件与特殊首领

[English quick tour](#english-quick-tour) · [清单](CinderMod/mod.manifest.json) · [剧情](CinderMod/config/Story_Prophecy.json) · [JavaScript](CinderMod/js/forge.js) · [首领](CinderMod/config/BossConfig.json) · [原生示例](ForgePlugin/native/Forge.c)

## 先玩一局

1. 完整解压 Windows 包，退出游戏。把程序旁的 `CinderMod` 文件夹复制到 `Mods`，确认清单在 `Mods/CinderMod/mod.manifest.json`。源码版从 `godot/Docs` 复制到 `godot/Mods`。一次只启用一个声明 `mainStory` 的包。
2. 启动游戏，新建「旅途」。读完师父的留言后分配最后一炉炭。**F2** 在标题或暂停菜单切换中英文。**B** 查看首领情报，**Esc** 返回。
3. 选风箱，窑龙会先喷吐龙息。半血飞升后用「强力一击」同时攻击两排。选旧剑，守卫会记起你，撑过狂化直到反噬。选齿轮，观察炉心护盾、短暂停机和最后的倒计时。获胜分别通向「第一缕烟」「换班」「新锤」，战败也有「明日再来」。
4. 退出并移出 `CinderMod` 后，重新启动即可回到内置主线。脚本或首领配置变化、启停原生插件 都可能改变存档文件名。保留相同的模组目录、版本和内容，才能接续对应进度。不要手动混用不同配置的存档。

示例里的 JavaScript 可独立运行。`ForgePlugin` 是另一个可选包，给新局增加 5 金币、写入 `forge_oath`，每次进入首领阶段再加 1 能量。只启用可信来源的模组。**DLL 能以当前用户身份操作文件和访问网络**，独立进程用于隔离崩溃和超时，无法限制恶意代码的系统权限。需要排查问题时，从程序目录执行 `.\DragonRidge.exe -- --safe-mode` 可明确停用所有外部模组和音轨。

## 脚本入口

原版清单保留了 `luaScripts`。Godot 另定义 `jsScripts` 和 `nativePlugins`，使用下面的事件协议。Windows x64 的 `.node` 可以直接订阅事件，也可以由 `nodeModules` 向脚本提供具名库。详见[星砧指南](Anvil.md)。异步原生回调、有状态对象和 `electronPages` 本地窗口见[星灯指南](Lantern.md)。

把下面两个文件放在单独的包 `Mods/FirstSpark/` 下，即可给内置旅程增加开局奖励，并记录战斗胜场。

**mod.manifest.json**

```json
{
  "name": "FirstSpark",
  "version": "1.0",
  "priority": 10,
  "jsScripts": ["spark.js"]
}
```

**js/spark.js**

```js
drl.var("wins", 0);
drl.define("light", "set_flag|spark_lit");

function onGameStart(ctx) {
    drl.run("light");
    drl.gold(3);
}

module.exports.onBattleEnd = ctx => {
    if (ctx.outcome !== "Victory") return;
    drl.set("wins", ctx.vars.wins + 1);
    if (ctx.vars.wins % 3 === 0) drl.gold(1);
};
```

- 包按 `priority` 升序、目录名顺序执行。每包依次读取 `luaScripts`、`jsScripts`、`nativePlugins` 数组，分别相对于 `lua/`、`js/`、`native/`。同一数组遵循列出顺序，可用子目录。所有启用包合计最多 32 个脚本、DLL 与原生扩展（含导入库），禁止重复路径、越界路径和链接。
- 可用同名全局函数、`drl.on("onGameStart", fn)`、`exports.onGameStart = fn` 或 `module.exports = { onGameStart(ctx) { ... } }`。直接传函数时首参为对象。`JSRT.registerHook("onGameStart", "welcome")` 和 `registerHook` 的字符串形式查找全局函数 `welcome(json, ctx)`。每个文件内相同事件的相同函数只绑定一次。使用本地回调时首选 `drl.on`。
- 文件在加载时执行一次声明，收到所订阅的事件时会在全新环境重新执行声明，再运行回调。不要把进度存在全局变量里。`drl.var` 和 `drl.set` 负责按文件隔离的整数变量，`drl.define` 和 `drl.run` 用于声明、执行剧情动作。`Math.random()` 在事件中使用可复现的脚本随机流，与战斗抽取分开保存。
- 上下文是快照，`ctx.json` 为原始输入。十个事件、状态字段与指令范围见 [Lua 接口表](TideMod.md#事件与上下文)。`ctx.preview` 表示战术预演，预演在进度副本上结算。请让战斗计算保持一致，切勿在预演中记录外部奖励。普通读档保留招式预告、变量和随机流。
- 同一事件先逐文件收集并检查命令，再统一执行。后一个文件能读到前一个文件选中的 `intent`，其他文件的金币和状态变化在事件结束后生效。在回调内 `drl.set` 立即同步该文件的 `ctx.vars`。语法错误、非法命令和超限会中断操作，错误页注明来源和事件，运行时异常还会在可定位时显示行号和列号。失败的操作不会写入自动档。
- `.js` 须为 1 至 65,536 字节的 UTF-8 源码。Jint 严格模式禁用文件、网络、.NET 互操作、动态编译、动态导入、生成器和系统时间。独立脚本同步执行，限 500 毫秒。同包声明 `nodeModules` 或 `electronPages` 后可以使用异步函数与 Promise，限 6.5 秒。DOM 运行在另行授权的页面里。其他约束包括 80,000 条语句、8 MiB 分配、48 层递归、65,536 项数组上限和 40 毫秒正则时限。这些限制不能替代来源审核。

## Windows DLL 插件

**先核对来源再授权。** 游戏不会扫描目录自动执行 DLL。将已编译的示例包复制到 `Mods/ForgePlugin`，清单的 `nativePlugins` 为 `["Forge.dll"]`，实际文件为 `Mods/ForgePlugin/native/Forge.dll`。在 PowerShell 里执行 `Get-FileHash .\Mods\ForgePlugin\native\Forge.dll -Algorithm SHA256`，与作者经可信渠道提供的指纹及授权页的完整指纹核对。哈希只能识别文件内容。

- 每次启动逐个确认相对路径和 SHA-256。**Y** 仅批准本次启动的这个文件，**Esc** 退出，回车不会批准。文件改变后需重启并重新确认。安全模式跳过所有外部包。
- 导出包须保留程序旁的 `DragonRidge.PluginHost.exe`。源码模式从 `godot/.local/native` 读取该程序。需要 Windows x64、Visual Studio C++ x64 构建工具及 Windows SDK。先在源码的 `godot/` 下运行 `.\Tools\BuildPlugins.ps1`，再将 `Docs/ForgePlugin` 复制到 `Mods/ForgePlugin`，把 `.local/native/Forge.dll` 复制到其中的 `native/`。仅运行 JS 示例无需编译 DLL。
- 每次加载或事件都在新的宿主进程里调用一次。单个 DLL 为 1 字节至 32 MiB。依赖库搜索限于 Windows 系统目录，示例静态链接 C 运行库。仅支持下方 C ABI 的 x64 DLL。Electron `.node` 使用[另一套接口](Anvil.md)。托管程序集和其他游戏的二进制插件需要自行适配。
- 在 [drl_plugin.h](ForgePlugin/native/drl_plugin.h) 中定义了导出声明。参数由宿主持有，仅在调用期间有效。`event`、`context` 是以 NUL 结尾的 UTF-8 字符串。`context` 是最多 128 KiB 的 JSON 对象。向 `out` 写 UTF-8 JSON，`capacity` 为 65,536 字节，返回实际字节数，不含结尾 NUL。负数表示失败。没有操作时写 `[]` 并返回 2。不要向标准输出或标准错误打印日志。
- 宿主调用限时 3 秒。依赖缺失、导出名或输出长度不符、无效 JSON、非零退出码、标准错误输出和超时都会返回明确的错误。每次调用前重新校验 DLL，运行期间保持只读文件句柄。插件不应自行写存档或依赖进程全局状态。
- C++ 导出使用 `extern "C"`。以下签名对应头文件宏 `DRL_PLUGIN_V1`，完整实现见 [Forge.c](ForgePlugin/native/Forge.c)。

```c
__declspec(dllexport) int __cdecl drl_invoke_v1(
    const char *event, const char *context, char *out, int capacity);
```

| 调用 | 响应示例 |
| --- | --- |
| `load`，上下文为 `{}` | `[["hook","onGameStart"],["define","oath","set_flag\|forge_oath"],["var","visits",0]]` |
| `onGameStart` | `[["run","oath"],["gold",5],["set","visits",1]]` |
| 已注册的战斗事件 | `[["heal",3],["energy",1]]` |
| `onBossTurn`，窑龙第一阶段 | `[["intent","breath"]]` |

每次返回最多 128 个操作。`load` 至少注册一个事件，只能返回 `hook`、`define` 和 `var`。事件只可返回 `run`、`set`、`gold`、`heal`、`energy` 和 `intent`，参数与脚本一致。标识符使用 1 至 96 个英文字母、数字、连字符或下划线，剧情动作最长 4,096 个字符。一个文件只能调用自己声明的动作和变量。

## 特殊首领

在 `config/BossConfig.json` 中以单独出场的首领模板 ID 为键。可从 [示例](CinderMod/config/BossConfig.json) 复制一种 `mechanic`，也可以自行定义 `moves` 与 `phases`。同一首领只选一种方式。借用战斗机制会保留自己的名称和击杀记录。

```json
{
  "kiln_drake": { "mechanic": "netharion", "guardKey": "coal_sprite" },
  "oath_sentry": { "mechanic": "mordred", "trustFlag": "sentry_remembers" }
}
```

- **魔龙**　至少 4 HP，`guardKey` 指向非首领敌人，省略时用 `fire_lizard`。两种难度都采用同场飞升。开局有一半机会出现一名护卫。降到 50% 后再召两名并移至后排。飞行期间轮流补至两名、一名，改招不改变补召节奏。到 26% 落地，遣散幸存的护卫，自损 5% 最大生命，提升 30% 攻击。换阶段清除自身负面状态，溢出伤害连续结算，可能直接致死。未击杀的护卫没有战利品。内置旅途的魔龙仍分波迎战，打退两只火蜥蜴后结算余伤。
- **骑士**　至少 2 HP，`trustFlag` 省略时使用 `trusted_mordred`。降到 51% 后狂化，每回合提升攻击、削减防御。有信任标记时有 40% 概率迟疑。第五回合反噬，不会再攻击。眩晕无法取消反噬。
- `onBossPhase` 的 `phaseTurn` 为 0。`onBossTurn` 从 1 开始。连续跨阶段会依次触发进入事件，只给仍存活的首领预告下一招。`ctx.mechanic` 标识机制。`ctx.templateKey` 指向原始敌人模板。`ctx.phase` 为阶段序号。

| `mechanic` | `drl.intent` 可选的招式 |
| --- | --- |
| `netharion` | 第一阶段 `claws`、`breath`，第二阶段 `fallingFire`、`barrage`，第三阶段 `roar`、`exhaust`、`chaos` |
| `mordred` | 第一阶段只可读，狂化后可选 `hesitate`、`frenzy`。反噬时的 `collapse` 只可读 |
| `pattern` | 当前阶段 `order` 列出的招式。自毁回合的 `collapse` 只可读 |

### 自定义阶段规则

[行动表](TideMod.md#bossconfigjson) 的每个阶段可添加 `rules` 对象。省略布尔值表示关闭，省略数字表示 0。

| 字段 | 范围及结算 |
| --- | --- |
| `carryDamage` | 布尔值。由接收伤害的阶段决定是否让上阶段余伤继续扣除护盾和生命。首阶段不能开启。 |
| `cleanse` | 布尔值。进入时清除流血、破甲和持续伤害等敌方负面状态。 |
| `entryCostPercent` | 0–99。进入时按最大生命百分比直接扣血，必须仍高于下一阈值或 0。 |
| `attackStepPercent` | 0–100。第二回合起每回合为 `attackPercent` 增加相应百分点，最高 300。 |
| `armorStep` | −5000 至 5000。第二回合起每回合调整 `armor`，累计修正限制在同一区间。 |
| `collapseTurn` | 1–99，仅限末阶段。指定回合首领自毁并停止攻击。0 关闭。 |

## English quick tour

1. Close the game. Copy the entire [CinderMod](CinderMod/mod.manifest.json) folder into `Mods` beside `DragonRidge.exe`. Enable only one pack with `mainStory`. Press **F2** at the title and start a new Journey. Press **B** during combat for the boss guide.
2. Choose the bellows for a flying drake. Use Power Strike to hit both ranks. Pick the sword to free the sentry. Survive four frenzy turns and the curse ends on turn five. Pick the gears for a machine with shields, a pause and a countdown. Each victory has its own ending. Losing unlocks a fourth. Remove the pack and restart to return to the regular campaign.
3. [forge.js](CinderMod/js/forge.js) uses synchronous JavaScript. List scripts under `jsScripts` relative to `js/`. The standalone FirstSpark example above awards three gold at the start and one per three wins. Register a global handler or use `drl.on`, `exports` or `module.exports`. Named functions registered by string receive JSON and then the context. Direct callbacks receive the context. The [event table](TideMod.md#事件与上下文) covers all ten events. Each invocation starts fresh. Save integer state through `drl.set`. A tactical forecast runs on a copy with `ctx.preview` set to true. Keep gameplay deterministic.
4. For special bosses use [BossConfig](CinderMod/config/BossConfig.json) to choose `netharion`, `mordred` or authored moves and phases. `onBossPhase` fires on entry. `onBossTurn` can switch moves within that phase. Overflow can cross multiple thresholds in one hit. `collapse` is a fixed final decision. The sample demonstrates all three types.
5. **Only install trusted code.** Standalone scripts have no DOM, unrestricted Node loader or CLR bindings. [Star Lantern](Lantern.md#english-guide) adds async callbacks, native object handles and optional Chromium pages. Approved [Electron addons](Anvil.md#english-guide) can expose package-local methods. Native DLLs have the current user’s full permissions, including access to files and the network. The helper process isolates crashes and timeouts. It provides no security sandbox. `ForgePlugin` is optional. The Windows release includes an inactive example. Review the [source](ForgePlugin/native/Forge.c) and [ABI](ForgePlugin/native/drl_plugin.h) before copying the entire pack to `Mods/ForgePlugin`. Verify the full SHA-256 fingerprint from a trusted source every launch. **Y** approves this file for this launch. **Esc** exits. Start `DragonRidge.exe -- --safe-mode` to disable all external packs and soundtracks.
6. A Windows DLL plugin exports `drl_invoke_v1`. The `load` call returns declarations. Each subscribed event returns a JSON array of commands, up to 128 entries and 64 KiB per response. The UTF-8 context is capped at 128 KiB. Each call runs in a separate Windows x64 helper with a three-second deadline. Link dependencies statically or use Windows system libraries. Keep standard output and error free of messages. Use script variables and story flags for persistence. A new DLL fingerprint or edited script selects a different save set.
