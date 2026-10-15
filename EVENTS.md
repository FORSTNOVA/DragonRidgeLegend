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

### 3.1 战斗域（工作项 2.2）

| 事件 | payload | 发布方 | 规划订阅方 | 状态 |
|---|---|---|---|---|
| `battle:ended` | `{ victory, zoneId, rounds }` | battle_system.endBattle | save（自动存盘）、audio（收尾音效）、level（结算） | ⬜ |
| `battle:victory` | `{ zoneId, enemyIds }` | battle_system | achievement、UI 弹层 | ⬜ |
| `battle:defeat` | `{ zoneId }` | battle_system | UI、story_engine（败北剧情钩子） | ⬜ |
| `hero:died` | `{ cause }` | battle_system / status_effects | status_effects（免死结算）、story_engine | ⬜ |

### 3.2 城镇 / 剧情域（工作项 2.3）

| 事件 | payload | 发布方 | 规划订阅方 | 状态 |
|---|---|---|---|---|
| `town:entered` | `{ townId }` | town_ui / core | audio（切场景乐）、mood | ⬜ |
| `town:quest-done` | `{ questId, townId }` | core | npc_relation、achievement、UI 刷新 | ⬜ |
| `story:node-advanced` | `{ nodeId }` | story_engine | save（剧情节点存盘）、debug | ⬜ |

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
