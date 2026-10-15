# 跨模块直调审计报告（阶段 2.4）

> 日期：2026-10-15
> 工具：`tools/_audit_direct_calls.js`（可重复运行；`--json` 输出逐条明细）
> 背景：阶段 2 事件迁移判定规则见 EVENTS.md §2。

## 1. 总量

| 指标 | 数量 |
|---|---|
| 扫描文件 | 44 个 |
| `window.<Module>.<method>()` 调用点 | 943 处 |
| QUERY（返回值被使用，保留直调） | 146 |
| GUARDED（出现在 if 条件，保留直调） | 146 |
| REVIEW（启发式无法判定，人工抽查） | 318 |
| NOTIFY（裸语句，迁移候选） | 333 |

> 注：943 是全域口径（所有 window 全局模块）；阶段 2 计划时引用的 355 是 16 个核心模块的窄口径。
> 分类器是启发式（见工具头注释），REVIEW 桶需人工逐条确认，本报告第 3 节已对 NOTIFY 桶完成逐域定性。

## 2. NOTIFY 候选分布（按被调模块）

| 模块 | NOTIFY 候选 | 主要方法构成 | 定性（见第 3 节） |
|---|---|---|---|
| Game | 129 | addLog×83、saveGame×31、triggerStory×13 | 阶段 3 架构项 |
| Renderer | 96 | renderStats×44、setPanel×22、setStory×18 | 阶段 3 架构项 |
| AudioSys | 33 | playSfx×16、playBGM×5、setParam×4 | 不迁（理由 §3.3） |
| GameAudio | 20 | 各 BGM/音效 facade | 不迁（同上） |
| VfxSys | 18 | 打击/闪屏特效 | 不迁（§3.3） |
| Components | 16 | 浮动文字/指示器 | 不迁（§3.3） |
| StatusFX | 6 | applyBleed/applyAtkBuff/clearAll | 不迁（违反判定规则） |
| Events | 5 | on/markOptional | 已迁完成，非候选 |
| SkillSys | 3 | resetBattleState/resetAllCooldowns | 不迁（违反判定规则） |
| UI | 3 | showZones/showShop/showEquipment | 不迁（UI 内导航） |
| StoryUI | 2 | flushQueue/resumeAfterBattle | 不迁（路径专属时序） |
| SaveMgr | 1 | saveGlobal('settings') | 不迁（单调用点无收敛价值） |
| AchieveSys | 1 | checkZoneClear | 不迁（与区域追踪状态缠绕，2.2 已定论） |

## 3. 逐域定性

### 3.1 阶段 3 架构项（Game 129 + Renderer 96）

这三百多处"通知型"直调有一个共同模式：**调用方在状态变更后立即要求视图/日志/存盘刷新，且对刷新时机有隐性依赖**。

- `Renderer.renderStats()` ×44：典型如战斗里扣血 → `renderStats()`。若改为事件，需要"状态脏标记 + 帧末合并渲染"机制，否则 44 个调用点变成 44 次事件、渲染次数反而不可控。这是**渲染架构**问题，不是事件迁移问题。
- `Game.addLog()` ×83：日志要求严格时序（与触发它的游戏事件同刻）。迁事件需要"日志流"语义（有序、同步派发），EventBus 当前够用，但 83 个调用点的收敛价值低——日志本来就是门面方法。
- `Game.saveGame(0)` ×31：自动存盘要求排在所有状态变更之后（2.2 已因此缓迁）。正解是**存盘调度器**（dirty 标记 + 防抖合并），一次解决排序与频率问题，作为阶段 3 独立工作项。

**结论：不进入事件迁移；登记为阶段 3 三个工作项**（渲染合并 / 日志流门面保持 / 存盘调度器）。

### 3.2 违反判定规则，明确保留

- `StatusFX.apply*` ×6、`SkillSys.resetBattleState` ×3、`StatusFX.clearAll`（endBattle 内）：调用方在调用后继续战斗数值计算，**依赖副作用立即生效**——命中 EVENTS.md §2 反向红线，迁事件会引入时序 bug。
- `StoryUI.flushQueue/resumeAfterBattle`：只在"通用 BOSS 胜利"路径成对出现，其它结束路径时序不同（战败 clearQueue、奈萨里奥 clearQueue），无统一事件语义可挂。
- `UI.show*` ×3：town_ui 内的视图导航，参数各异，调用方就是视图层本身。

### 3.3 通知型但迁移无收敛价值

- `AudioSys.playSfx` ×16、`VfxSys.*` ×18、`Components.*` ×16：这些是**复合交互的伴随动作**（一次攻击 = 伤害 + 日志 + 音效 + 特效 + 渲染，五件一起做）。单独把音效/特效拆成事件，发布方仍要发五个事件，直调网变成事件网，耦合没少、间接层多了一层。
  真正有价值的音频迁移已经在 2.2/2.3 完成（战斗结算、城镇进入、任务更新——这些是"跨场景策略"，不是"单场景伴随动作"）。
- `SaveMgr.saveGlobal('settings')`：单调用点，无重复可收敛。

## 4. 结论

1. **事件迁移已达饱和。** 符合判定规则、且有收敛价值的通知型直调已全部迁完（2.1–2.3 共 6 事件、3 消费模块解耦）。
2. 剩余 NOTIFY 候选要么违反 EVENTS.md §2 反向红线（保持直调），要么属于阶段 3 的渲染/存盘架构范畴。
3. REVIEW 桶（318 处）经抽查以多行表达式调用和回调内调用为主，语义上多为查询型；如需 100% 确认，按 `node tools/_audit_direct_calls.js --json` 明细逐条过。
4. 阶段 3 建议新增三个工作项：**存盘调度器**（解 saveGame×31）、**渲染合并**（解 renderStats×44 与 setPanel/setStory）、**日志门面评估**（addLog×83，大概率保持现状）。

## 5. 变更记录

| 日期 | 变更 |
|---|---|
| 2026-10-15 | 初版：943 处调用点分类完成，NOTIFY 333 处逐域定性，事件迁移收口 |
