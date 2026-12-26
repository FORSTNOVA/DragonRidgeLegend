# 星灯观测台 · 异步原生插件与 Electron 窗口

[English guide](#english-guide) · [窗口示例](LanternMod/web/lantern.html) · [事件脚本](LanternMod/js/lantern.js) · [Node-API 源码](LanternMod/native/Lens.cpp) · [原版对照](Parity.md)

## 先试一局

1. 解压完整的 `DragonRidge-Win64-Electron.zip`。退出游戏，将同级的 `LanternMod` 和 `CinderMod` 两个文件夹复制到 `Mods` 下。要复现下文数值，只启用这两个包。
2. 启动 `DragonRidge.exe`，分别核对 `LanternMod/native/Lens.node` 与 `LanternMod/web/lantern.html` 的来源和 SHA-256。按 **Y** 授权当前文件，仅本次运行有效。按 **Esc** 拒绝并退出。可用 `DragonRidge.exe -- --safe-mode` 停用全部外部模组与音轨。
3. 选择新旅途。原生线程计算的 **8 金币** 让初始金币从 30 变为 38。独立窗口显示开局奖励。按第一项选择风箱，首战从 **22 能量** 开始。三个阶段分别增加 2、4、6 能量。读档和重开窗口都不会重复发放开局奖励。
4. 点击琥珀、冰蓝或青玉试灯，也可用方向键切换。灯色只影响外观。右上角的 **EN / ZH** 单独切换窗口语言。窗口首次靠右显示，拖动后保持位置。关闭它不会退出游戏，下一次首领阶段或行动更新时会重新打开。

[查看窗口授权页](screenshots/PageConsent.png) · [星灯窗口](screenshots/Lantern.png) · [English window](screenshots/Lantern.en.png)

从源码运行时，按[构建说明](../README.md#可选的-electron-扩展构建)准备 Electron 和头文件。把 `Docs/LanternMod` 复制到 `Mods/LanternMod`，将编译产物 `.local/native/Lens.node` 放到它的 `native/` 下。也可只装星灯，随内置剧情遇到首领时再观察阶段奖励。

## 两种原生入口

**直接导出游戏事件**时，`nativePlugins` 的字符串写法继续接受同步返回的命令数组，现在也接受返回该数组的 Promise。Node-API 没有通用的回调参数描述，因此用 `callbacks` 明确列出采用最后一个函数参数的导出名。

```json
{
  "nativePlugins": [
    { "file": "Lens.node", "callbacks": ["onGameStart"] }
  ]
}
```

这个清单单独使用。示例的 `onGameStart(ctx, done)` 在原生任务完成后调用 `done(null, [["gold", ctx.level * 2]])`，`onItemBuy(ctx)` 返回 Promise。出错时传入 `done(error)`。一次调用只能完成一次。可选的 `load` 注册变量和动作，回调形式为 `load(done)`。声明不存在的回调、同时使用回调和 Promise 或返回无效指令都会报错。直接订阅每次调用使用独立进程。

**从同包 JavaScript 导入库**时使用[星灯清单](LanternMod/mod.manifest.json)。同一个文件只选一种入口。Windows x64 扩展放在 `native/`，脚本放在 `js/`，页面放在 `web/`。

```json
{
  "jsScripts": ["lantern.js"],
  "nodeModules": { "optics": { "file": "Lens.node", "session": true } },
  "electronPages": ["lantern.html"]
}
```

- `const optics = require("optics")` 取得清单内的扩展。`optics.charge(4, (err, coins) => { ... })` 采用 Node 风格回调，首参为错误，成功时为 `null`，其后可以有多个结果。允许回调继续调用扩展，也允许异步回调。
- `await optics.charge(4)`、`optics.charge(4).then(...)`、`.catch(...)` 保留原生 Promise 的成功与拒绝语义。`await optics.$async.charge(4)` 把一次方法调用安排到微任务，适合同步与异步函数混用。同步值、`Uint8Array` 和 `Buffer` 仍按[星砧协议](Anvil.md)传递。
- `"optics": "Lens.node"` 每次调用启动新进程。`"session": true` 在本次游戏运行中保留该扩展进程。脚本可先发起多个异步操作，再用另一方法触发完成。回调可以在同库、另一个库或页面的等待期间继续运行。原生操作必须能够在事件内完成，不能等玩家下一回合才回复。需要异步结果的处理函数应返回或 `await` 相应 Promise。
- 游戏按事件顺序等待，慢插件会延迟当前操作。回调、原生请求和处理函数都完成，且全部命令通过校验后才结算脚本奖励。未处理的拒绝、回调抛错、崩溃和超时会中止事件并显示诊断。已写入的自动存档保持原样。外部进程和页面已经执行的副作用无法撤回。

## 跨进程对象

```js
const optics = require("optics");
function onGameStart(ctx) {
    if (ctx.preview) return;
    const lens = new optics.Lens();
    lens.light = 8;
    optics.$keep("prism", lens);
    drl.gold(optics.readLens(lens));
}
function onItemBuy(ctx) {
    if (ctx.preview || !optics.$has("prism")) return;
    const lens = optics.$get("prism");
    drl.gold(lens.read());
    optics.$release(lens);
}
```

- 对象保留在它所属的扩展进程。构造器、实例方法、原生属性读写、将对象传回同一扩展和同一事件内的引用相等性均可用。读取或赋值在原对象上调用 getter 或 setter，只有 getter 的属性只读。不能把对象交给别的库、别的包或另一进程，也不能伪造 `$drlHandle`、`$drlBytes`。
- 每次事件重建 JS 环境。`$keep` 为对象起名，`$has` 查询，`$get` 在另一次事件取回，`$release` 解除引用和该对象的全部名字，释放窗口时会销毁窗口。名字长度为 1 至 64，首位英文字母，之后还可用数字、下划线和连字符。重复起名、读取已释放对象会报错。
- 句柄有效期是当前宿主会话，不随存档保存。读入其他槽位时，仍在运行的对象可能带着上一局的值。要持久化数据，用 `drl.var` 和 `drl.set` 保存整数，恢复时根据 `ctx.vars` 重建或同步对象。[星灯脚本](LanternMod/js/lantern.js)有实际用法。`ctx.preview` 为真时不可访问有状态的库和窗口。
- 文件内容、库名、回调声明以及会话模式都会参与脚本存档标识。未修改的已有包仍用原槽位。`session` 中的对象无法在进程退出后恢复，宿主崩溃时须重新启动游戏并确认文件。

## 窗口与 DOM

```js
const ui = require("electron");
async function onGameStart(ctx) {
    if (ctx.preview) return;
    const w = new ui.BrowserWindow({ width: 460, height: 560, show: false });
    await w.loadFile("lantern.html");
    const title = w.document.querySelector("h1");
    title.textContent = "星灯";
    w.document.getElementById("jade").click();
    const state = await w.webContents.executeJavaScript("window.lantern.read()");
    if (state.choice !== 2) throw new Error("Jade selection failed");
    ui.$keep("lamp", w);
    w.show();
}
```

`electronPages` 和同包 `jsScripts` 共同启用 `require("electron")`。仅列出二者之一的脚本不能任意访问窗口。一个包共用一个窗口宿主，各窗口有独立的 Chromium 文档。

| 入口 | 支持的操作 |
|---|---|
| `BrowserWindow` | 构造选项 `width`、`height`、`minWidth`、`minHeight`、`show`、`title`、`resizable`、`useContentSize`。尺寸范围为 160 至 1920。静态方法 `getAllWindows()`、`getFocusedWindow()`、`fromId(id)` 只查本宿主。 |
| 窗口 | `id`、`loadFile`、`getTitle`、`setTitle`、`getSize`、`setSize`、`getContentSize`、`setContentSize`、`getBounds`、`getPosition`、`setPosition`、`center`、`show`、`hide`、`focus`、`isFocused`、`isVisible`、`close`、`destroy`、`isDestroyed`。加载成功后才显示，显示时保留游戏焦点。 |
| `w.document` | `title`、`readyState`、`body`、`head`、`documentElement`、`createElement`、`querySelector`、`querySelectorAll`、`getElementById`。没有匹配项时单个选择器返回 `null`，多个选择器返回数组。 |
| 元素 | 常用文本、值、状态、HTML、属性、`classList`、`click`、`focus`、`blur`、`appendChild`、`removeChild`、`remove`、`getBoundingClientRect` 和子树查询。选择后改名或移动仍然指向原节点。重新加载文档后旧引用失效。 |
| `w.webContents` | `isDestroyed()` 和 `executeJavaScript(source)`。返回值通过 Promise 传回。复杂的事件监听、表单、Canvas、布局查询和定时器可以直接写在 HTML 的内联脚本里。传回游戏时请提取 JSON 数据，避免传递页面对象或 DOM 节点。 |

Chromium 页面有自己的 `window` 和 `document`。游戏脚本运行在 Jint，使用上表的窗口引用。游戏按事件读取页面结果。浏览器事件不会绕过当前游戏事件直接改档。要避免脚本注入，插入动态文本优先用 `textContent`。传给 `executeJavaScript` 的动态数据请用 `JSON.stringify` 编码。

### 两个窗口与一个原生回调

用下面的脚本替换示例的 `lantern.js`，保留同一个清单和页面。两个隐藏窗口同时加载。第一个窗口先订阅一次点击，第二个窗口数出三种灯色。原生回调将结果 6 写入第一个窗口，再触发点击。游戏收到页面返回的数字后加 6 金币，并销毁两个窗口。这个例子会自动完成，适合测试。需要等待玩家实际操作时，把监听器留在页面内，在后续游戏事件中读取状态。

```js
const ui = require("electron"), optics = require("optics");
async function onGameStart(ctx) {
    if (ctx.preview) return;
    const panel = new ui.BrowserWindow({show:false});
    const mirror = new ui.BrowserWindow({show:false});
    await Promise.all([panel.loadFile("lantern.html"), mirror.loadFile("lantern.html")]);
    const pressed = panel.webContents.executeJavaScript(`
        new Promise(resolve => {
            const lamp = document.getElementById("jade");
            lamp.addEventListener("click", e => resolve(e.currentTarget.value), {once:true});
        })
    `);
    const colors = await mirror.webContents.executeJavaScript(
        "document.querySelectorAll('.choice-btn').length");
    optics.charge(colors, (err, n) => {
        if (err) throw err;
        const button = panel.document.getElementById("jade");
        button.value = String(n);
        button.click();
    });
    drl.gold(Number(await pressed));
    ui.$release(panel);
    ui.$release(mirror);
}
```

### 原版页面接口

页面内的 `window.gameAPI` 提供八个异步方法。调用超出允许范围时会拒绝请求。

| 方法 | 数据范围 |
|---|---|
| `getLaunchMode()` | `safeMode`、`debugMode` 和 `isPackaged`。安全模式不启动外部页面。 |
| `loadAllConfigs()` | 原版 39 张初始表，键保留开头的斜杠，如 `/GeneratedData/HeroConfig.json`。 |
| `loadConfig(path)` | 按相对路径读取一张初始表，如 `GeneratedData/HeroConfig.json`。 |
| `listMods()` | 当前包的 `name` 和 `manifest`，只列本包。 |
| `getModConfig(name, path)` | 本包 JSON 覆盖表。请使用 `manifest.files` 中的路径，保留清单已有的 `config/` 前缀。 |
| `getModLua(name, path)` | 本包清单列出的 Lua 源文本，路径相对于 `lua/`。 |
| `getModAssetPath(name, path)` | 本包已校验的 PNG。以 `assets/` 为起点，如 `web/pin.png`。返回可直接赋给图片 `src` 的数据 URL。 |
| `setWindowSize(size)` | 将发出请求的窗口设为 `small` 520×720、`medium` 640×800、`large` 820×900 或 `full` 960×1040，再居中。桌面缩放可能引起整数舍入。 |

### 运行边界

- Windows x64。原版运行时是 Electron 28.3.3，模块 ABI 119，Node-API 9。请只使用可信的本地包。**原生代码拥有当前用户权限，能操作文件与网络**。独立进程用于隔离崩溃与超时。页面隔离措施不适用于原生代码。
- 每个本地页面须单独授权。仅支持清单里的 UTF-8 HTML，每页 1 至 65,536 字节。使用内联 CSS、脚本和数据图片。窗口禁用 Node 集成，启用沙箱与上下文隔离，拒绝外部导航、联网取资源、弹窗、下载和权限请求。旧版 Electron 存在维护风险，切勿用它浏览不可信内容。参见 [Electron 安全指南](https://www.electronjs.org/docs/latest/tutorial/security) 和 [隔离环境的脚本接口](https://www.electronjs.org/docs/latest/api/web-contents#contentsexecutejavascriptinisolatedworldworldid-scripts-usergesture)。
- 这里没有开放通用主进程 `app`、任意 npm 加载、`ipcRenderer`、自定义 preload、磁盘路径、原版读写存档和退出游戏等权限。也不会把 Godot 主界面变成网页。网页可用原生 DOM 监听事件。游戏脚本的原生回调为单次完成，不支持无限次订阅或跨事件调用旧回调。
- 脚本、插件、导入库和页面合计最多 32 个文件。单个原生文件最大 32 MiB。每个有状态宿主最多 64 个对象和 64 个名字。每个窗口宿主最多同时开 4 个窗口。每个文档每次脚本执行最多选取 256 个元素。
- 单脚本每次执行最多 32 次桥接请求，会话内的异步原生调用、加载页面和执行页面脚本，发起和取结果各算一次。输入 128 KiB、输出 64 KiB，按 UTF-8 JSON 计算。宿主握手限 6 秒，单次通信限 3 秒。带桥接的 JS 每次执行限 6.5 秒，纯 JS 限 500 毫秒。每个事件最多 128 条脚本指令。模组作者应把长时间的界面交互留在页面中。

## English guide

Extract the entire Windows x64 Electron archive. With the game closed, copy `CinderMod` and `LanternMod` beside each other under `Mods/`. Review `Lens.node` and `web/lantern.html` separately. Verify their source and full SHA-256 before pressing **Y** for each file on each launch. **Esc** exits. Run `DragonRidge.exe -- --safe-mode` to disable external packs and soundtracks. Native code has your file and network permissions.

Start a Journey with those two packs. Expect **38 gold**. Choose the bellows and start combat with **22 energy**. Each boss phase grants twice the phase number. Press **EN** on the companion window, then click a color or use the arrow keys. The color is cosmetic. The next boss update reopens a window that you closed. [Consent](screenshots/PageConsent.en.png) · [Window](screenshots/Lantern.en.png)

**Native modules.** The first manifest above opts a direct hook into `done(error, commands)`. Other hooks can return a command array or a Promise. In the [library example](LanternMod/js/lantern.js), `optics.charge(4, done)` accepts an error-first callback, and `optics.charge(4)` returns a Promise. Wrap synchronous methods with `optics.$async` when needed. The game waits for completion at the event boundary. Use single-shot callbacks. A callback cannot wait for another turn. A failed event preserves the last saved game. External side effects cannot be undone.

**Object identity.** A string library entry uses a new process for each call. With `session: true`, use `new optics.Lens()`, access native properties, call methods and pass objects back to the same module. Use `$keep`, `$has`, `$get` and `$release` to share an object across event invocations. Keep numbers in `ctx.vars` via `drl.set` and restore objects after relaunch. Skip stateful calls during `ctx.preview`. A session holds up to 64 objects and 64 labels.

**Browser integration.** Declare `electronPages` and `jsScripts` together. `require("electron")` provides local `BrowserWindow` instances with `loadFile`, `webContents.executeJavaScript`, basic window controls and a `document` interface. Put actual event listeners, canvas code and timers inside the HTML. The renderer exposes the eight read and sizing methods listed above. Only data from this mod and the 39 original configuration tables are available. PNG assets are data URLs. There is no general IPC, user filesystem, save editing or Node access in the page. Use trusted offline content only.

The [two-window example](#两个窗口与一个原生回调) uses a second window and a native callback to resolve a pending click in the first. Calls can finish out of order within an event. One package may open four windows. HTML is UTF-8, up to 64 KiB per file. Each script invocation has a budget of 32 bridge requests, including each request to collect a native or browser result. A request takes up to 128 KiB in and 64 KiB out. Each exchange has a three-second deadline. Keep slow interactions in Chromium. A bridged game script has 6.5 seconds to finish.
