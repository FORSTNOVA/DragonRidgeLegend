# 星砧 · Electron 原生扩展

[English guide](#english-guide) · [清单](AnvilPlugin/mod.manifest.json) · [示例源码](AnvilPlugin/native/Anvil.cpp) · [游戏指令](CinderMod.md)

## 先试一局

1. 完整解压 `DragonRidge-Win64-Electron.zip`。退出游戏，把旁边的 `AnvilPlugin` 整个复制到 `Mods`。确认可以看到 `Mods/AnvilPlugin/mod.manifest.json` 和 `Mods/AnvilPlugin/native/Anvil.node`。
2. 只安装可信文件。用 `Get-FileHash .\Mods\AnvilPlugin\native\Anvil.node -Algorithm SHA256` 与发布者通过可信渠道提供的完整指纹、授权页的路径和指纹核对。指纹只标识文件内容。**扩展与它加载的依赖可以用当前用户权限读写文件和访问网络。独立进程没有安全沙箱。**
3. 启动 `DragonRidge.exe`，每个文件单独按 **Y** 授权本次运行。按 **Esc** 拒绝并退出，回车不会批准。需要排查时用 `.\DragonRidge.exe -- --safe-mode` 停用全部外部模组和音轨。
4. 新建旅途，星砧赠送 7 金币，每次进入首领阶段增加阶段数乘 3 的能量。同时启用 [CinderMod](CinderMod.md) 后选风箱，第一回合应有 **23** 点能量。若再启用 `ForgePlugin` DLL，开局合计增加 12 金币，首战能量为 **24**。读档不会重发奖励。
5. 退出后移出模组文件夹即可停用。游戏按生效的模组、脚本、扩展路径、别名和二进制内容区分存档。请保留对应版本，恢复相同配置后再续玩。

## 安装与版本

普通版、内置剧情、Lua、独立 JavaScript 与 `.dll` 不需要 Electron。`.node` 与 `electronPages` 需要 Windows x64 的完整 Electron 发行目录。游戏只在已授权的扩展需要运行时启动子进程。便携版读取程序旁的 `Electron/electron.exe`，编辑器读取 `godot/.local/native/Electron/electron.exe`。也可以为启动游戏的 PowerShell 会话显式指定已有运行时。

```powershell
$env:DRL_ELECTRON = 'D:\Engines\electron-v28.3.3-win32-x64\electron.exe'
.\DragonRidge.exe
```

如果设置了 `DRL_ELECTRON`，只使用这个绝对路径。缺失或不匹配时会报错，不搜索 PATH，不下载其他运行时。清单不能指定运行时或启动命令。`.node` 按实际二进制直接加载，不经过 DLL 的 `drl_invoke_v1` 接口。

本项目使用原工程锁定的 Electron 28.3.3，模块 ABI 119，Node-API 9。其他版本需要与所选扩展的二进制接口匹配，并启用 [runAsNode](https://www.electronjs.org/docs/latest/tutorial/fuses#runasnode)。本地自有的扩展若报告 `NODE_MODULE_VERSION` 不一致，请按 [Electron 原生模块指南](https://www.electronjs.org/docs/latest/tutorial/using-native-node-modules) 为目标版本重新构建。原生库使用 Electron 的 Node 模式。[星灯窗口](Lantern.md)另用 Chromium 渲染经授权的 HTML 页面。模组没有通用主进程或任意 npm 入口。

## 导出游戏事件

以下两种接入方式任选其一。路径都相对本包的 `native/`，可含子目录、空格和中文。一个文件只能声明一次。同名不同包需各自授权，所有文件均批准后才开始加载。安全模式不读清单。

```json
{
  "name": "Star Anvil",
  "version": "1.0",
  "priority": 70,
  "nativePlugins": ["Anvil.node"]
}
```

扩展直接导出下表中的函数，接收一个上下文对象，返回游戏指令数组或解析到数组的 Promise。使用最后一个函数参数回传结果时，请在[回调清单](Lantern.md#两种原生入口)里声明。函数可以是 Node-API 的不可枚举属性。每个扩展至少导出一个游戏事件。可选的 `load()` 只返回变量和动作声明，例如 `[["var","hits",0],["define","win","set_flag|won"]]`。按导出的函数名注册事件，不重复声明 `hook`。

| 导出函数 | 常用输入 | 示例返回值 |
|---|---|---|
| `onGameStart` | `cycle`, `classic` | `[["gold",7]]` |
| `onStoryNode` | `storyKey`, `nodeKey`, `nodeType` | `[]` |
| `onBattleStart`, `onTurnStart` | `enemyKey`, `round`, `energy` | `[["energy",2]]` |
| `onBossPhase`, `onBossTurn` | `phase`, `phaseTurn`, `mechanic`，选招时还有 `intent` | `[["energy",3]]` |
| `onItemBuy` | `itemKey`, `price` | `[["gold",1]]` |
| `onBattleEnd` | `outcome` | `[["set","hits",1]]`，须先声明 `hits` |
| `onLevelUp`, `onDeath` | `level`, `hp` | `[]` |

`ctx.preview` 表示预测。预测在进度副本上执行，扩展请勿在预测中产生外部副作用。回合只接受该机制允许的招式。多个模块读取同一份事件状态，所有指令通过校验后统一生效。状态用 `ctx.vars`、`set`、剧情标记等保存。每个事件、导出检查或库函数调用都会启动新的宿主进程，不能依靠模块内的全局变量跨调用存活。

## 让已有库供 JavaScript 使用

已有的工具库可以保持原样。将二进制放到 `Mods/Smith/native/Anvil.node`，再添加下面两个文件。此示例把同一份二进制当作普通函数库，仅由脚本调用一次。请先移出直接订阅事件的 `AnvilPlugin`，以免两个包都发奖励。

**Mods/Smith/mod.manifest.json**

```json
{
  "jsScripts": ["smith.js"],
  "nodeModules": { "anvil": "Anvil.node" }
}
```

**Mods/Smith/js/smith.js**

```js
const anvil = require("anvil");

function onGameStart(ctx) {
    const commands = anvil.onGameStart(ctx);
    drl.gold(commands[0][1]);
}
```

- 别名以英文字母开头，可含字母、数字、下划线和连字符，最多 64 个字符。`require` 只对有导入声明的同包脚本开放，按别名精确匹配。没有目录查找、相对路径解析、系统模块加载或跨包访问。
- 可调用扩展直接导出的函数、对象自身的命名方法，读取 JSON 常量。传入 JSON 值或 `Uint8Array`，原生端收到后者时为 `Buffer`，返回的 `Buffer` 或 `Uint8Array` 在脚本中是 `Uint8Array`。保留字段 `$drlBytes`、`$drlHandle`。可使用[异步回调、Promise、构造器和对象句柄](Lantern.md)。普通 JSON 值不能有循环引用。
- Lua、JavaScript、DLL、直接订阅的扩展、导入库和页面共限 32 个文件。单个原生文件最大 32 MiB。每次调用前核对二进制指纹，调用期间保持只读锁。每次子进程通信限制为 3 秒、输入 128 KiB、输出 64 KiB，按 UTF-8 JSON 计算。每个事件最多返回 128 条指令，每个脚本每次执行至多发出 32 次桥接请求，包含取回异步结果的请求。引入库或页面的脚本每次执行限 6.5 秒。
- 标准输入输出用于宿主协议，禁止向标准输出或错误流写日志。错误 ABI、缺失模块、非法返回、超时及进程异常均会进入明确的错误界面。发生事件错误时，游戏保留上次成功的自动档。错误报告中的 `ABI` 是实际运行时的模块版本。

## English guide

Extract the full `DragonRidge-Win64-Electron.zip`. Copy the inactive `AnvilPlugin` folder to `Mods/AnvilPlugin` beside `DragonRidge.exe`. Start a new Journey to receive seven gold. With `CinderMod` enabled, choose the bellows for 23 energy in the opening round.

**Only approve trusted native code and its dependencies.** It runs with your user permissions, including file and network access. The separate process is not a security sandbox. Verify the relative path and full SHA-256 against a trusted source. Press **Y** for this file and launch, or **Esc** to quit. Use `DragonRidge.exe -- --safe-mode` to disable all external mods and soundtracks.

For the standard archive, set `DRL_ELECTRON` to an absolute path to your own Windows x64 `electron.exe` or install the complete runtime under `Electron/` next to the game. If the variable is set, that exact executable is required. The example targets Electron 28.3.3, ABI 119, Node-API 9 with runAsNode enabled. The base game does not start Electron.

Declare `nativePlugins` for named game handlers, or `nodeModules` for a JavaScript library. Both use files under the mod's `native/` directory. The examples above use the same unmodified binary in two separate setups. Each named event accepts a context object and returns an array of commands. Optional `load()` declares variables and actions. Package-local `require` only resolves declared aliases. Methods accept synchronous JSON data and `Uint8Array` values. Library calls return JSON or bytes. See [Star Lantern](Lantern.md#english-guide) for callbacks, promises, persistent objects and local Chromium windows.

Direct hooks and string library entries use a fresh process per call. Keep standard streams free for the protocol. The per-call limits are three seconds, 128 KiB input and 64 KiB output. A script with bridge access can issue 32 requests per event, including asynchronous result collection, within 6.5 seconds. Use `ctx.vars` to persist game data. Changing native bytes or library aliases selects a different save set.
