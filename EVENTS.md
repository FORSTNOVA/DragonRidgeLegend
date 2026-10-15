# 龙脊传说 — 事件目录（Event Catalog）

> 制定日期：2026-10-15（阶段 2.1）
> 状态：目录先行。已定义约定与规划事件；具体事件在 2.2 / 2.3 迁移批中落地后逐行勾选。
> 背景：阶段 2 将模块间"通知型"通信从 `window.Xxx` 直调（全项目 355 处）迁移到 EventBus（`src/engine/event_bus.js`）。本目录是迁移期防"漏订阅静默故障"的单一事实来源。

## 1. 命名约定

| 规则 | 说明 | 示例 |
|---|---|---|
| 格式 | `域:动作`，全小写，蛇形动作词 | `battle:ended` |
| 域 | 发射方所在模块的短名 | `battle` / `town` / `story` / `hero` / `save` |
| 动作 | 已完成的过去事实（通知型），**不要**用命令式 | `ended` ✅，不要 `end` ❌ |
| payload | 单个对象；字段用 camelCase；无数据时用 `{}` 或省略 | `{ victory: true, zone: 'woods' }` |

## 2. 迁移判定规则

一处 `window.A.xxx()` 调用满足以下**全部**条件才迁成事件，否则保留直调：

1. **不需要返回值**（fire-and-forget）；需要返回值的是查询型调用，保留直调。
2. **发射方不关心谁接收**——接收方数量 0..N 都可能，且接收方集合未来会变。
3. **不是热路径内层循环**：每帧/每次 tick 发射的事件要单独评审（考虑防抖或计数合并）。

反向红线：**任何事件不得有"恰好一个订阅者且发射方依赖其副作用"**的隐式契约——那是伪装的直调，读代码的人会掉坑。此类场景保留直调。

## 3. 已规划事件（2.2 / 2.3 迁移批）

### 3.1 战斗域（工作项 2.2 —— ✅ 已于 2026-10-15 落地）

| 事件 | payload | 发布方 | 订阅方 | 状态 |
|---|---|---|---|---|
| `battle:victory` | `{ zoneId, enemyKeys[], enemyCount }` | battle_ui.handleVictory（普通+全部 BOSS 路径公共段，战利品结算后） | AchieveSys（totalKills + checkAll） | ✅ |
| `battle:ended` | `{ victory, fled?, zoneId, boss? }` | battle_ui 各结束路径：flee / 普通胜利 / 通用 BOSS 胜利 / 战败 | AchieveSys（comboStreak 清零） | ✅ |
| `battle:defeat` | `{ zoneId }` | battle_ui.handleDeath | （2.3 败北剧情钩子接入） | ✅ 发射，暂无订阅（markOptional） |
| `hero:died` | `{ cause, zoneId }` | battle_system.handleDeath（真实死亡分支，引擎层） | （2.3 剧情钩子接入） | ✅ 发射，暂无订阅（markOptional） |

**实现备注（与目录初稿的差异，均已按实测修正）：**

- 无 `rounds` 字段：BattleSys 当前没有回合计数器，payload 不含 rounds；如需计数另立工作项。
- `enemyIds` 正名为 `enemyKeys`：敌人标识字段实为 `key`。
- **奈萨里奥（最终 BOSS）路径不发射 `battle:ended`**：最终抉择（chooseFinalEnding）之后才存档结算，提前发射会让"自动存盘"类订阅存到未含结局 flag 的档。`battle:victory` 已在公共段发射，击杀计数不受影响。
- `battle:ended` 不由 `BattleSys.endBattle()` 发射：endBattle 也被 dialog_ui / town_ui / newGamePlus 当作纯清理调用，语义不是"结算完成"。事件由**知道胜负语义的 UI 层结束路径**发射。
- **存档（saveGame）与音频未随迁**：存档要求在所有状态变更之后执行，事件订阅的注册顺序无法保证这一点，待 2.4 引入优先级/显式 ordering 方案后再评估；音频各路径音效差异大（sfx_victory / sfx_boss_victory / sfx_defeat…），留在路径内更直观。

### 3.2 城镇 / 剧情域（工作项 2.3 —— 部分落地，2026-10-15）

| 事件 | payload | 发布方 | 订阅方 | 状态 |
|---|---|---|---|---|
| `town:entered` | `{ townId }` | core.travelTo（唯一发射点，所有旅行路径必经） | audio（whoosh + BGM + 环境音，原三处直调） | ✅ |
| `quest:updated` | `{ questId }` | core.updateQuest | audio（任务提示音，原直调） | ✅ |
| `town:quest-done` | — | — | — | ❌ 取消：代码中不存在"任务完成"概念，updateQuest 语义是"任务更新/设置"，正名为 `quest:updated` |
| `story:node-advanced` | — | — | — | ⏸ 暂缓：当前无真实跨模块消费者。剧情节点存盘 checkpoint 属新功能（行为变更），超出"只搬不改"范围；待有真实消费者时再登记落地 |

**实现备注：**

- 游戏初始化 / newGame+ / 女神像 / 战斗后恢复 的 BGM 直调不走 `travelTo`，保持原样（语义各异，不强行统一）。
- 2.2 遗留的 `battle:defeat` / `hero:died` 剧情钩子订阅：经排查，战败剧情文本目前由 battle_ui 就地处理，不存在可迁的直调；保持 markOptional，待真实消费者出现再接入。

### 3.3 可选 Mod 钩子

未来 Mod 系统消费的事件在此声明为 `Events.markOptional(...)`，零订阅不告警。

## 4. 运维约定

- **无监听器告警默认开启**（`Events.setWarnNoListener`）。迁移期任何 `emit` 无订阅都会 console.warn 一次/事件名——这是抓漏订阅的主手段。全部收口、告警清零一段时间后可在生产入口关闭。
- **调试台**（按 `~`）：`events` 看订阅与无监听器统计；`events debug` 打印事件流；`events warn` 切换告警；`events reset` 清统计。
- **新事件落地流程**：先在本目录登记（事件名/payload/发布方/订阅方）→ 实现 → 跑全套件 → 勾选状态列。未登记的事件视为不存在，review 时打回。
- **测试**：`tests/_verify_event_bus.js` 覆盖总线行为（注册/注销/once/异常隔离/无监听器告警/统计），改 event_bus.js 后必跑。

## 5. 变更记录

| 日期 | 变更 |
|---|---|
| 2026-10-15 | 初版：约定 + 2.2/2.3 规划事件 + 运维约定 |
| 2026-10-15 | 2.2 落地：战斗域 4 事件实测修正（发布方改 UI 层、enemyKeys、无 rounds、奈萨里奥不发 battle:ended）；save/audio 明确缓迁 |
| 2026-10-15 | 2.3 落地：town:entered + quest:updated（原 town:quest-done）接入，订阅方在 audio_system.js；取消 quest-done（无此概念）、暂缓 story:node-advanced（无真实消费者） |
