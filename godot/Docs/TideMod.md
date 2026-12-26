# 潮钟之誓 · The Tidebell Oath

一口从井底打捞上来的铜钟，要求你在海水淹没村庄前许下承诺。这个双语示例展示了怎样用两张剧情图、一段 Lua 脚本和一张首领行动表，写一条从开场到结局的独立主线。

[English quick tour](#english-quick-tour) · [清单](TideMod/mod.manifest.json) · [主线](TideMod/config/Story_Prophecy.json) · [战斗与结局](TideMod/config/Story_Forest.json) · [Lua](TideMod/lua/bell.lua) · [首领](TideMod/config/BossConfig.json)

## 试玩与停用

1. 退出游戏。完整解压 Windows 包，将同目录的 `TideMod` 文件夹复制到 `DragonRidge.exe` 旁的 `Mods` 下。源码版从 `godot/Docs` 复制到 `godot/Mods`。检查路径是 `Mods/TideMod/mod.manifest.json`，没有多套一层。
2. 启动后按 **C** 看结局线索，按 **Esc** 返回。新建「旅途」，第一个选项是许下承诺。选完回村按 **J → Q → Enter** 查看后续任务。按 **F2** 可在标题或暂停菜单切换语言。
3. 前往低语森林。战斗按 **B** 查看阶段、护盾和下一招。前排出现浪灵时可以点选目标。尝试在第二阶段连续两回合防御，观察增援。存档退出再继续，预告的招式和援军仍然保留。
4. 选择承诺后击败守钟人，可选择送铜钟回海或留下守望。没有许诺只能留下。战败有独立的第三个结局。画廊、回看和新周目可用。重复回看不会再次发放奖励。
5. 退出后移出 `Mods/TideMod` 即可恢复原主线。不同主线、脚本与规则组合各自保存进度。需要临时停用全部外部包时，在程序目录执行 `.\DragonRidge.exe -- --safe-mode`。

只启用可信的模组。0.10 起会执行清单指定的 Lua 文本。无须安装系统 Lua。清单、脚本或数据加载失败时会显示错误。执行期间脚本报错，当前操作停止，错误页给出模组、事件和原因。可以滚动查看详情，选中错误文字后复制。请修正后重启或使用安全模式。游戏不会把失败的回合写入自动存档。

## 自定义主线

```json
{
  "mainStory": "story_prologue",
  "files": [
    "Story_Prophecy.json", "Story_Forest.json", "QuestConfig.json",
    "EnemyTemplateConfig.json", "BossConfig.json",
    "LocalText_zh-CN.json", "LocalText_en.json"
  ],
  "luaScripts": ["bell.lua"]
}
```

- `mainStory` 指向同包 `Story_*.json` 的行 ID。一次只能启用一个主线包。该行必须有 `startNode`、`nodes` 和无条件、只执行一次的 `triggerType: "game_start"`。主线所有者可用完整行接管内置故事和事件 ID。可使用新 ID。其余内容包仍可按优先级叠加。
- 不声明 `mainStory` 时，保留内置流程，使用[局部调整和独立剧情图](StorySkills.md#剧情图)。`luaScripts`、`BossConfig` 都可单独搭配内置流程。所有表放在 `config/`，清单中的脚本路径相对 `lua/`。
- 接管主线后，开场、森林相遇、等级剧情、固定首领事件、终章和结局由作者安排。地图、城镇、行动、商店、伙伴、周历和等级门槛仍然存在。可修改 `EnemyPoolConfig`，包括移除内置必遇目标。用 `set_quest` 指明当前目标，任务册沿 `nextQuest` 显示后续线索。用 `clear_quest` 撤销相符的目标。游戏不会按等级替换自定义指引。
- 标题 **C** 改为本主线的结局线索。自定义主线的存档柜只读取本组的 Godot 存档。原版存档没有自定义节点和战斗游标。如需导入原版档，请移出主线包，启用匹配的普通模组后重启，再按 **L → I**。
- 继续使用 [分支、战斗、条件、事件和动作](StorySkills.md#触发时机)。`set_flag` 在主线模式还可授予原版标记。已满足的游戏条件仍然生效。`unlock_companion|elena` 允许回营地直接邀请艾琳娜。`give_item|item_hero_medallion` 授予英雄徽章。原引擎中跳过的 `set_dialogue` 没有执行语义，使用 `dialogue` 节点编排文本。

| 节点 | 用法 |
| --- | --- |
| `wait` | 提供 `event` 和 `next`。交还操作权，等下一次指定事件后接续。只可同时等待一个主线目标，等待期间可以存读档。 |
| `battle` | 提供 `enemyKey` 和胜利去向 `next`，另可指定 `defeatNode` 和 `escapeNode`。野外胜利后触发的故事如果要求击败刚才的同一敌人，第一次直接走胜利分支。 |
| `end` | 结束当前图。用 `nextStory` 连接 `linked` 章节，或回到世界等待其他触发。原版序章指向首次进入森林的章节时，保留第一次进入森林才播放的时机。 |
| `ending` | 结束本次远征，取消待进入的遭遇并记入画廊。指定唯一的 `endingKey`、固定背景 `art` 和四个词条键 `titleKey`、`tagKey`、`hintKey`、`textKey`。参考[三个结局](TideMod/config/Story_Forest.json)。 |

`wait` 支持 `zone_enter|woods|first`、`town_enter|boulder`、`level_up|2`、`enemy_encounter|敌人键`、`enemy_defeated|敌人键`、`item_purchased|物品键` 和 `inn_rest`。区域可省略第三段或使用 `repeat`。遭遇与击杀在取胜结算时接续。要响应标记或成就，给故事或 `midNodes` 写 `triggerType`。

每条主线提供 1 至 6 个结局。原版的线性 `Story_Epilogue/story_epilogue` 使用 `flag_set|game_completed` 和 `node_end` 时可直接生成一个结局，画廊按顺序回放原台词。分支终章请显式使用 `ending`。载入时检查引用、可达性、无出口路径和自动循环。作者还需实玩条件、等级和资源，确保路线可达。

## Lua 5.4

原版 `ModManager` 会收集 `luaScripts`。该仓库的 Electron 包缺少 `lua-in-js`，只验证到文件收集。Godot 使用 [KeraLua 1.4.11](https://www.nuget.org/packages/KeraLua/1.4.11) 调用 [Lua 5.4](https://www.lua.org/manual/5.4/manual.html)。下面的脚本可以单独放在 `Mods/Token/lua/coin.lua`，清单写成 `{"luaScripts":["coin.lua"]}`。新开游戏发放三枚金币，每胜三场再发一枚。

```lua
drl.var("wins", 0)
function welcome(json, ctx)
    assert(ctx.event == "onGameStart")
    drl.gold(3)
end
LuaRT:registerHook("onGameStart", "welcome")

drl.on("onBattleEnd", function(ctx)
    if ctx.outcome == "Victory" then
        drl.set("wins", ctx.vars.wins + 1)
        if ctx.vars.wins % 3 == 0 then drl.gold(1) end
    end
end)
```

- `registerHook(event, "函数名")`、`LuaRT.registerHook` 和 `LuaRT:registerHook` 保留原接口的 JSON 字符串首参，第二参是上下文表。直接定义 `function onBattleStart(ctx)`、传函数给 `drl.on` 或返回事件到函数的表时，首参就是表。`ctx.json` 是同一份输入的 JSON。每个文件中，同一事件下的同一函数只调用一次。
- 每个文件启动时执行一次声明。事件发生时，订阅该事件的文件按模组优先级、目录名、文件清单顺序依次在新环境中执行声明，再调用事件处理函数。共享进度用剧情标记，脚本私有进度用 `drl.var`。请勿用全局变量跨事件保存数据。
- 事件收到的是当前进度的快照。直接修改表不会写回游戏。所有订阅者返回的指令先检查，再按顺序执行。单次事件合计发放的金币若会使余额超出 32 位有符号整数上限，整组脚本奖励停止发放。后一个文件能看到前一个文件选择的首领招式。其他效果在本事件结束后生效。`drl.set` 同步更新本文件的 `ctx.vars`。
- 读档不会重放开局、此前进入的节点或已预告的招式。脚本用独立且随存档保存的随机序列，事件函数内可调用 `math.random`。内容变更会分开进度，UTF-8 签名和换行差异除外。

### 事件与上下文

通用字段为 `event preview level hp maxHp gold potions wins kills week cycle classic region town quest flags party vars seed`。`flags` 按键列出成立的条件，`party` 以同伴 ID 为键，值为 `front` 或 `back`。战斗期间另有 `enemyKey templateKey enemyHp enemyMaxHp energy round shield poison burn erosion afraid stun heroFront partyHp phase guards`。旧版敌人 ID 保存在 `templateKey`，剧情战中的黑骑士和魔龙在 `enemyKey` 使用对应的战斗名。`preview` 标识战术预演，副本运行完毕后丢弃。特殊首领另有 `mechanic phaseTurn`，行动表首领还有 `barrier reinforcements`。

| 事件 | 时机与字段 |
| --- | --- |
| `onGameStart` | 新旅程和新周目，进入开场前。 |
| `onStoryNode` | 进入节点，执行该节点指令前。可读 `storyKey nodeKey nodeType`。内置对白按场景触发，分页不重复触发。 |
| `onItemBuy` | 成功购买药水、武器或防具后。可读 `itemKey price`。 |
| `onBattleStart` | 阵容就位后，每场一次。自定义首领随后进入首阶段。 |
| `onBossPhase` | 进入每阶段时执行一次，在部署随从、设置护盾和执行阶段动作之后。 |
| `onBossTurn` | 预告下一招前。`phaseTurn` 从 1 计数，`intent` 是计划招式 ID。 |
| `onTurnStart` | 预告完成，等待玩家行动。 |
| `onLevelUp` | 结算经验时每升一级触发一次。 |
| `onDeath` | 战败损失与复原完成后，战斗结束事件之前。 |
| `onBattleEnd` | 结算后、移除战局前。`outcome` 为 `Victory`、`Defeat` 或 `Escape`，`round` 是已结算回合数。 |

### 指令与限制

| 写法 | 作用 |
| --- | --- |
| `drl.var("tolls", 0)` / `drl.set("tolls", n)` | 在文件顶层声明，在事件内写入。整数 −10⁹ 至 10⁹。保存时按模组目录、脚本路径和变量名隔离。 |
| `drl.define("bell", "set_flag\|bell_echo")` / `drl.run("bell")` | 在顶层声明一组剧情动作，加载时校验引用，事件中调用。语法同剧情图的 `action`。 |
| `drl.gold(n)` / `drl.heal(n)` | 发放金币或恢复生命，整数 1 至 99999。 |
| `drl.energy(n)` | 调整当前能量，幅度不超过能量上限。仅可在开战、进入阶段、预告和回合开始时使用。 |
| `drl.intent("wave")` | 仅可在 `onBossTurn` 选择本阶段 `order` 中列出的招式。 |

全部启用包的 Lua、JavaScript 和原生插件合计最多 32 个文件。每个 Lua 脚本为 1 至 65536 字节的 UTF-8 文本。标识符限 1 至 96 个英文字母、数字、下划线或连字符。每次执行的 Lua 状态限 4 MiB，指令钩子每 100000 条虚拟机指令触发超限错误，每次最多输出 128 条声明或指令。序列化上下文最多 131072 个字符。

脚本可用 `assert error ipairs pairs next select tonumber tostring type _VERSION`，以及以下库函数。

- `math` 提供 `abs floor ceil min max sqrt fmod tointeger pi random`。
- `string` 提供 `byte char len sub find upper lower reverse`。查找使用字面量，含模式字符时传 `true` 作为第四参。
- `table` 提供 `insert remove concat`。`utf8` 提供 `char len codepoint codes offset`。
- 不公开文件、网络、操作系统、调试器、模块加载、动态代码加载或 .NET 对象。Lua 环境不执行字节码，其他类型的扩展见 [JavaScript 与原生插件](CinderMod.md)。这些限制不能替代对模组来源的审核。

## BossConfig.json

把 `BossConfig.json` 加入 `files`。每行用实际出场的敌人 ID 命名。新敌人可在 `EnemyTemplateConfig` 声明 `boss: true`，也能使用原版 `EnemyConfig` 的 `boss: "1"`。例如旧的 `enemy_dark_knight` 原表为 `"0"`，需要先在该行显式改为 `"1"`。使用单独出场的首领，随从在阶段表里安排。配置与原生首领同 ID 会接管它的行动和转阶段机制。未配置的敌人继续使用原有规则。

| 层级 | 字段与范围 |
| --- | --- |
| 首领 | `phases` 为 1 至 6 个阶段，`moves` 为 1 至 16 个招式的字典。设置随从或增援时同时提供非首领的 `guardKey`。 |
| 阶段 | 必填 `nameKey hintKey hpPercent order`。生命阈值从 100 开始，严格递减到至少 1，折算后生命值也要互异且大于零。`order` 是循环的 1 至 16 个招式 ID，可以重复。每招都要被使用。 |
| 阶段可选项 | `barrier` 0 至 50000，`attackPercent` 1 至 300，未写时为 100，`armor` −5000 至 5000，`guards` 0 至 3，`reinforcements` 0 至 6。可用 `action` 在进入阶段时执行剧情指令。 |
| 招式 | 必填 `nameKey hintKey target powerPercent`。威力 0 至 600，按阶段攻击再乘威力百分比。零威力可用于蓄势、恢复和召唤。 |
| 招式可选项 | `piercePercent drainPercent healPercent` 各 0 至 100。零威力不能穿甲或吸血。`barrier` 0 至 50000，`summon` 0 至 3。招式完成时执行一次 `action`。 |
| 异常与破绽 | `poison burn erosion` 各 0 至 3。中毒、灼烧、眩晕和侵蚀可作用于同伴。侵蚀叠加至三层。`stun fear exhaust` 各为 0 或 1。英雄可抵抗恐惧。力竭回合首领防御减半，英雄可乘机进攻，这一招不能造成攻击或异常。 |

`target` 可选 `hero`（英雄）、`melee`（优先前排低体质）、`ranged`（优先后排低生命）、`highestHp`（当前生命最高）、`falling`（原版陨火的分排随机选敌）、`front`、`back` 或 `all`（整排或全体）。整排目标为空时遵循原版龙息规则，目标为英雄。选敌预告会反映换位。

护盾先吸收伤害。到达下一阈值立即换阶段，超出的伤害默认不跨阶段，可通过[自定义阶段规则](CinderMod.md#自定义阶段规则)开启余伤，当前反击停止，按新阶段重新部署随从。回复和吸血不能超过当前阶段起始生命。召唤招式和阶段的增援额度要配套，场上同时至多三名随从，刚召来的随从从下一回合行动。查看预判、读档或回看剧情不会重复执行阶段动作。

完整数据见 [BossConfig.json](TideMod/config/BossConfig.json) 和 [敌人模板](TideMod/config/EnemyTemplateConfig.json)。招式与阶段的 `nameKey` 和 `hintKey` 要同时准备[中文](TideMod/config/LocalText_zh-CN.json)和[英文](TideMod/config/LocalText_en.json)词条才能双语显示。

## English quick tour

Copy the whole `TideMod` folder to `Mods/TideMod` beside the executable. Press **F2** at the title for English, **C** for ending clues and **Esc** to return. Start a new Journey. Make the promise, then use **J → Q → Enter** in town to see the next objective. Travel to the Whispering Woods. Press **B** during the fight to inspect the keeper’s phase, shield and next move. Guard twice in phase two to see reinforcements arrive. Winning after making the promise opens both decisions. Losing leads to a third ending.

To return to the built-in story, close the game, move the mod out of `Mods` and restart. Each ruleset has separate saves and a gallery. Original saves and built-in chapter trials require the standard campaign. Use `.\DragonRidge.exe -- --safe-mode` to disable all external packs for one launch.

### Authoring notes

- Declare one campaign in [the manifest](TideMod/mod.manifest.json). `mainStory` names an unconditional, non-repeating `game_start` row in your package. Complete rows can reuse original story IDs. See the [opening](TideMod/config/Story_Prophecy.json) for a world-event wait and the [forest](TideMod/config/Story_Forest.json) for the battle, choice and endings. An `end` can link to another story. An `ending` records one of up to six conclusions. Quest links are visible in the journal.
- List UTF-8 text files under `luaScripts` relative to `lua/`. See [bell.lua](TideMod/lua/bell.lua). Declare `drl.var` and `drl.define` at the top level, use `drl.set` and `drl.run` inside callbacks. The example above grants three gold on a new run, then one gold per three wins. Named handlers take a JSON string followed by the context table. Functions registered directly receive the table. The event and field tables above use the actual API names.
- Each event gets a fresh Lua state. Persist integers in `ctx.vars` through `drl.set` and share story flags through actions. The script random stream is saved separately. All packs together may load up to 32 Lua, JavaScript and native files. Lua is limited to 64 KiB per file, 4 MiB per Lua state, 100,000 VM instructions and 128 operations per call. Only the listed libraries are exposed. Use trusted sources. A script fault stops play before autosave. Scroll through the diagnostic or select the text to copy it.
- [BossConfig](TideMod/config/BossConfig.json) and Lua also work without a campaign override. Use a solo boss from `EnemyTemplateConfig` or `EnemyConfig`. Give it 1–6 phases with distinct descending HP thresholds starting at 100%, and 1–16 moves. The move order cycles. `onBossTurn` may select any move in the current phase’s order. A phase transition stops retaliation, resets the guard line and caps damage at the threshold by default. See [CinderMod](CinderMod.md#english-quick-tour) for overflow, special mechanics and other scripting languages. At most three guards can fight at a time. The preview is saved with the battle.
- To run only these tests from the source project after setting up Godot .NET, use `dotnet run --project Tests/Forest.Tests.csproj -- --scripts`. Run `.\Tools\TestPacks.ps1` after building the editor project for bilingual viewport tests, including an intentional script failure that checks the previous save byte for byte.
