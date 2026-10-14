# 龙脊传说（DragonRidgeLegend）— 第五轮独立审计报告

审计日期：2026-08-21
方法：5 个并行子代理逐模块精读（core/main/save/time · battle/skill/party · story/zone/town · audio/vfx/scene/UI · 数据层）+ 主代理逐行复核关键结论 + Node 桩环境仿真 + 复跑项目自带验证脚本。
验证资产：`_fix_verify.js`（50/50 PASS）、`verify_level_design_fixes.js`（5/5）、`_data_audit.js`（high=0 med=13 low=5）、`_story_nodes_audit.js`（无死链）。
说明：本轮未能复跑 Electron 测试套件（`--test`）——本机沙箱环境连空白 Electron 窗口都会以 0xC0000005 崩溃（已用最小化 Electron 应用排除游戏因素，属环境限制，非游戏缺陷）。此前会话记录为 88/88 PASS。

> 严重度：🔴 高（核心玩法失效/软锁级）· 🟠 中（功能缺陷/内容丢失/可刷数值）· 🟡 低（外观/死代码/休眠数据）
> 每条结论均经主代理亲自读源码/跑脚本确认。带 ★ 的是此前四轮报告从未覆盖的新发现。

---

## 一、🔴 高危问题（本轮新确认，全部新发现）

### ★ 1. 主动技能系统整体不可用（UI 层完全断路）
- `battle_ui.js:202-216` 战斗面板只渲染 攻击/防御/药水/逃跑 + 同伴技能 + 一个硬编码的「绝地反击」按钮。**power_strike / whirlwind / battle_cry / armor_break / dragon_awakening / vital_strike / pre_battle_rally / legend_strike 全项目没有任何按钮入口**。
- `components.js:43` `buildSkillTags`（唯一会渲染技能按钮的方法）**全项目零调用**；且其内部 `getActiveSkills(hero.level)` 把数字当 hero 传（`components.js:48`）→ 即使被调用也恒返回 `[]`。
- 对照 `.backup_2026-08-08/battle_ui.js.bak`：备份版同样只有硬编码 last_stand 按钮 → 此问题自 2026-08-08 起一直存在，前四轮审计（含 50 断言验证）均未覆盖 UI 技能入口。

### ★ 2. SkillConfig 遮蔽内置技能定义 → 旋风斩失去 AoE、战斗怒吼完全无效
- `SkillConfig.json` 的 4 个条目只有 key/nameKey/descKey/unlockLevel/cooldown/effectKey，**没有 category/targetTag/upgradeKey/replaces**。
- `skill_system.js:150-155` `getSkillDef` 配置优先：命中配置条目就直接返回，内置完整定义（含 `targetTag`）被遮蔽。
- 后果 A：`execute`（`:638`）`targetTag = effectiveDef.targetTag || 'melee'` → **旋风斩（应 AoE）退化为单体攻击**。
- 后果 B：**战斗怒吼（targetTag 应为 'self'）退化为 'melee' 单体路径**，而单目标 switch（`:708-729`）没有 `buff_with_heal` 分支 → 技能空转：无加攻、无治疗、只扣冷却。
- 后果 C：4 个内置升级版（`*_ii`，category 'upgrade'）不在配置表里，只能走内置定义，而 `getEffectiveSkillDef`（`:168`）升级分支查 `hero.passives`（恒假）→ 升级替换依赖 checkLevelUp 的 `replaces` 拼接，状态机对配置版与内置版混用，极易错位。
- 现有测试为何没发现：`test_full_flow.js`/`_fix_verify.js` 只断言 execute 返回对象（单体成功也算成功），从不校验 targetTag/AoE/自增益语义。

### ★ 3. 绝地反击按钮在 Lv13 升级后永久消失
- `battle_ui.js:194` 用基础 key 查 `getSkillState('skill_last_stand', hero)`；`level_system.js:69-78` 在 Lv13 学到 `skill_last_stand_ii` 时会把基础 key 从 `hero.skills` 移除。
- `getSkillState`（`skill_system.js:1092`）`learned = hero.skills.includes('skill_last_stand')` → 升级后恒 false → 按钮不再渲染。**唯一有 UI 入口的主动技能在 Lv13 后也消失**，此后玩家全游戏只有普攻/防御/药水/同伴技能可用。

### ★ 4. 三大主线章节首入剧情（Story_Forest / Cavern / Peak）永远不会播放
- `zone_ui.js:96-127`：首次进入区域时**先** `flags[zoneKey + '_entered'] = true`，**再**调 `triggerStory('zone_enter|…|first')`。
- `story_engine.js:86-90` 的判断是 `subParam === 'first' && !this.hasFlag(param + '_entered')` → flag 已置位 → 恒 false → 直连分支跳过；随后 `_findScenarioByTrigger('zone_enter|x|first')` 也匹配不到任何场景（Elena 是 `…|repeat`）→ 返回 null。
- **已用 Node 桩环境仿真证实**：flag 置位后触发返回 NULL；未置位才返回节点。
- 后果：`node_forest_entry / node_cavern_entry / node_peak_entry` 及各自后续链（升级叙事、任务授予等）全部成为死数据；只有序章（game_start）与终章（flag_set|game_completed）能播放。前四轮报告宣称"故事状态机已整体接线"——接线存在，但 5 章里 3 章的首入触发点被这个时序 bug 卡死。

---

## 二、🟠 中危问题（本轮新确认）

### 战斗/技能
- **★ BOSS 战胜利不结算升级**：`battle_ui.js:864-873` 遇到 boss 提前 return 进 `_handleBossVictory`，`checkLevelUp` 只在普通胜利路径（`:879`）调用 → BOSS 战的大额经验要等下一次普通胜利/活动/周结束才结算；**最终 BOSS 的经验则永远不结算**（战后直接进结局面板）。战斗中无法及时获得属性/新技能，且升级剧情节点（level_up|x）被推迟到下一场战斗。
- **★ 莫德雷德 P2 转阶段路由错乱**：`battle_system.js:771` 莫德雷德转阶段返回 `phaseTransition=2`，但 `battle_ui.js:642-646` `_handleBossPhaseTransition` 无条件调用奈萨里奥专用 `_executeNetharionPhaseTransition`（无奈萨里奥时返回 null 直接 return）→ 该回合跳过敌方回合、不刷新伤害、不做死亡判定。若此击恰好击杀莫德雷德，玩家需要再点一次攻击才触发胜利。
- **★ 莫德雷德二连战 + 属性错位**：`capital_road` 编队（battle_system.js:556-557）含 `shadow_knight` 普通遭遇；遇敌时 `enemy_encounter|shadow_knight` 节点入队，胜利回城后播放"莫德雷德宣言"→ **battle 节点再次调用 `startScriptedBattle('enemy_dark_knight')` 强制二连战**（第二次为未缩放基础属性，反而更弱），战后 `give_item|weapon_hero_blade` 重复授予已有武器。
- **★ 奈萨里奥残留在队故事节点**：最终战遇敌时 `node_dragon_encounter` 入队，但战后流程被结局面板接管，该节点残留队列；通关后任意再胜一场战斗会 flush 出"魔龙宣言"→ **再次强制与奈萨里奥打一场脚本战**，并再次弹出最终抉择。
- **★ 技能/同伴行动绕过硬控**：`useSkill` / `useCompanionAction` 均不调 `checkDisabled()` → 眩晕/恐惧状态下仍可放技能、同伴仍可行动。
- **★ 同伴行动不结算回合**：`_executeCompanionAction` 不调 `startTurn()` → 玩家 DoT/技能冷却/觉醒回合数在同伴行动回合不推进。
- **★ 莉娜"火球术（AoE）"实际只打单体**：`useCompanionAction` 对 `targetTag='aoe'` 走 `_executeCompanionAction(key,-1)` → 只作用于 currentEnemy。
- **★ 敌方特殊技/莫德雷德 P2 无视龙裔护盾**：`_enemySpecial`（:1205）与 `_mordredP2Turn`（:1833）不扣 `_combatShield`，与普攻路径（:948）不一致。
- **★ 敌方回合 DoT 击杀最后一名敌人不判胜**：`enemyTurn` 恒返回 `type:'multi'`，`battle_ui.js:796` 检查的 `'enemy_dead_from_status'` 永不出现 → 敌人流血致死时战斗不结束。
- **★ legend_strike 的 oncePerBattle 实为"每会话一次"**：`resetBattleState` 不清 `_used_*` 标记。
- **★ 前排坦克莫德雷德被永久集火**：`_targetLowestConFront` 对无 `stats.CON` 的同伴按 CON=0 排序 → 永远最先挨打。

### 剧情/事件/日程
- **★ `met_merlin`/`met_adrian`/三个 `*_town_unlocked` 永不写入**：写这些 flag 的逻辑只在 `TownUI._doTravel`（town_ui.js:252-289），而它仅由 `window.UI.travelTo` 触达，后者全项目只在战败界面以 `'ashford'` 调用；实际旅行走 `TownUI.doTravel`（:809）**没有这些逻辑**。后果：**艾德里安同伴永远无法招募**（条件 `met_adrian && lv>=15`）、`merlin_scroll` 随机事件死、梅林/艾德里安对话分支全部不可达。
- **★ 随机事件选项可无限重复点击**：`chooseRandomEvent` → 重渲染 `_renderWeekReport(_lastWeekResult)` → 从不变的 `result.randomEvent` 再次生成按钮；`applyChoice` 不标记已消费 → **属性/金币/心情可无限刷取**。
- **★ 随机事件效果多为死标记**：`eastern_wilds_clue / _shadowSurgeWeek / _rainyWeek / _marketDiscountWeek / _volcanoWeek / mordred_dream` 全项目只写不读（已 grep 确认）→ 事件文案承诺的"解锁线索/探索×1.5/训练-30%/商店-20%/火山双倍/莫德雷德之梦"零实际效果。
- **★ NPC 互动绕过 AP/耐心校验**：`showNPCInteractions` 的按钮无 canAfford 门槛，`ActivitySys.execute`（:302）无条件扣减 → 0 行动力仍可刷好感，AP/耐心可为负。
- **★ 敌人别名映射错位（泽拉斯剧情张冠李戴）**：`story_engine.js:80` 把 `shadow_whelp`（暗影幼龙，磐石矿道 BOSS）别名为 `enemy_dark_mage` → 击败暗影幼龙会**误播"击败泽拉斯/艾琳娜获救/洞窟清剿完成"**并置 `defeated_zeras`；而洞窟真正的暗影法师（模板 key `dark_mage`）**没有别名**，泽拉斯剧情永不触发。正确映射应为 `dark_mage → enemy_dark_mage`。
- **★ `achievement|forest_clear` 触发类型完全无处理**：`triggerByType` 无 `achievement` case，且无任何调用点 → 森林清剿叙事、洞窟提示、`unlock_zone|cavern` 链不可达。
- **★ 考核解锁 3 个 key 无消费方**：`peak_zone / companion_2 / s_ending`（level_system.js:261-262）写入后无任何代码读取 → 考核界面宣称"龙脊峰解锁/S级结局路线开放"均为空话（龙脊峰实际只由 Lv18 门槛控制）。
- **★ 旅店"双重梦境"**：`shop_ui.js:323` 先 setStory 硬编码梦境文本，随后 `inn_rest` 触发 Scenario_Dream（40%）又把剧情文本覆盖上去 → 玩家看到两段互相打架的梦。
- **★ 战败/逃跑后强制再战**：四处战斗结束点都会 flushQueue；若莫德雷德/魔龙遭遇节点在队，**战败或逃跑后会被强制拖进脚本战**。

### 存档/音频/场景
- **★ Electron 下自动存档对新档完全不生效**：`save_manager.js:78-80` gameAPI 分支提前 return，从不设置 `currentSlot`；`startAutoSave`（:267）`currentSlot >= 0` 恒 false → 60 秒自动存档直到玩家读档一次后才可能启动（且写的是读档槽位而非独立自动槽）。
- **★ Lua Mod 管线仍整体死亡**：`lua_runtime.js:13` `typeof lua !== 'undefined'` 恒 false——项目没有加载任何 Lua 引擎（无 script 引入、无 npm 依赖）。第 1 批"修复"只接了调用链，实际全部 no-op。
- **★ Canvas 场景渲染系统整体未接线 + 空转动画**：`SceneBg.init()` 全项目零调用 → `canvas/ctx` 恒 null，~700 行程序化场景（城镇/区域/BOSS 背景 + 氛围粒子）从不渲染，同时 `_animate()` 的 rAF 循环永久空转烧 CPU。
- **★ BGM 节点数组无界增长**：`_periodicCleanup` 只在 BGM 启动瞬间执行一次（当时仅 ~9 节点，`>60` 永不命中），`_cleanupTimer` 从未使用 → 循环 BGM 每分钟 push 数百个不再使用的 GainNode，长会话内存/连接数持续泄漏。
- **★ BGM 切换泄漏 drift 定时器**：`playBGM` 清理旧节点时不调 `n._cleanup()`，旧 drift `setInterval` 每 5 秒继续改写 `musicGain.gain`，多次切场景后多个定时器互相打架（音量漂移）。
- **★ VfxSys.emit 忽略 opts 覆盖**：只读 `opts.count/offsetX/offsetY`；调用方传入的 `colors/spreadAngle/distMin/distMax/durMin/durMax`（battle_ui.js:884/1077、achievement_system.js:47）全部被丢弃 → 自定义粒子配色/扩散/时长无效。

---

## 三、🟡 低危 / 休眠数据（摘要，均经核对）

- `getEnemiesForZone` 读已废弃的 `.enemies` 字段 → 恒返回 []（靠 checkZoneClear fallback 幸免）。
- `list-saves` 中 `AutoSave` 与 `Slot_0` 都映射槽 0；`'auto'` 槽路径全项目无写入方（死路径）。
- `config_validator` 敌人引用检查循环体为空（死代码）。
- `toggleSfx()` 翻的是总开关 → 会连带静音 BGM/环境音。
- 环境音 loop BufferSource 永不 `stop()`；`_fadeOutNodes` 跳过 `{gain,oscillator}` 包装节点（淡出无效）；心情 LPF 在血量恢复后被孤立；呼吸 drift 每 5 秒覆盖 BOSS/血量音量增益。
- `main.css`/`vfx.css` 存在重复 `@keyframes`/类定义（同名后者覆盖前者）。
- 行动力条上限硬编码 10，实际可达 12 → 显示 `12/10`；商店药水显示原价但实收 CHA 折扣价；`shop_ui.js:21-22` 重复赋值。
- `give_item|item_hero_medallion`（终章动作）被静默丢弃（executeAction 只处理 `weapon_` 前缀；该道具也无任何消费方）。
- `NpcDialogue.json` 条件值类型不一致 + 10 个引用 id 不在 DialogueConfig（该表本身无消费方，休眠）。
- `LocalText_en` 相对 zh-CN 缺 **244** key（已靠中文回退兜底）。
- 美术缺口：10 种敌人无立绘 PNG；`npc_netharion`/`npc_zeras` 无 NPC 立绘；4 件武器/防具（木剑/精钢剑/皮甲/锁子甲）无图标。
- 6 个成就无奖励条目（可能是有意设计）。
- `TownConfig.json` 不存在（城镇硬编码在 core.js）。

---

## 四、正面结论（本轮复核确认已修复且无回归）

- 考核解锁写入 `scheduleState.examUnlocks`（天赋树/同伴/成就链路已通）✓
- 莫德雷德 P2 字段随实例初始化、`_mordredPhase` 判定可达 ✓（但转阶段路由仍有 §二 的问题）
- 天赋 AGI 三节点/交叉天赋 reqStat 已修正 ✓
- 战斗怒吼倍率经 `applyAtkBuff(atkBuffMult)` 真实生效（引擎层）✓
- 后排目标索引已改为全局索引 ✓
- BOSS 保证出现计数器触发后重置、隐藏区域各自阈值 ✓
- `_createNoise` 第 4 参数按 startDelay 处理，三个音效不再抛 TypeError ✓
- 随机事件周报可见、`applyChoice` 已接线（但可重复点击，见 §二）✓
- ShopConfig/InnConfig 接入、en 回退中文、LevelCurve 补齐 1-20、playTime 写入存档、窗口尺寸 IPC、save_ui 槽位 off-by-one、goddess RAF 停止、立绘绝对路径移除、build/icon.ico 生成 ✓
- 数据层：34 个 JSON 全部合法、8 个故事图 71 节点无死链、条件 flag 无悬空、QuestConfig/DialogueConfig/商店池引用全部有效 ✓
- `_fix_verify.js` 50/50、`verify_level_design_fixes.js` 5/5、`_data_audit.js` 0 高危 ✓

---

## 五、修复优先级建议

1. **🔴 立即**：战斗面板接入 `getActiveSkills(hero)` 渲染技能按钮（修复 §一-1）；SkillConfig 条目补 `targetTag/category/upgradeKey/replaces` 或让 `getSkillDef` 与内置定义合并（修复 §一-2）；last_stand 按钮改用 `getEffectiveSkillDef` 或查询升级后 key（修复 §一-3）；`zone_ui` 把 `triggerStory` 移到置 flag **之前**（修复 §一-4）。
2. **🟠 第一批**：BOSS 胜利补 `checkLevelUp`；`_handleBossPhaseTransition` 按敌人类型分流；莫德雷德/魔龙遭遇改为"仅脚本战"或从普通编队中移除，避免二连战；别名表改为 `dark_mage → enemy_dark_mage`；`achievement` 触发类型接入 + `checkZoneClear` 补触发调用；`doTravel` 补 met flag/旅行叙事；随机事件选择后标记已消费；NPC 互动补 AP/耐心校验；`save_manager` gameAPI 分支同步设置 `currentSlot`；`SceneBg.init()` 接线或整体删除空转循环。
3. **🟠 第二批**：硬控绕过/同伴行动回合结算/AoE 同伴技能/护盾一致性/DoT 判胜/legend_strike 每场重置/仇恨 CON 兜底；`eastern_wilds_clue` 等 6 个事件 flag 接入消费方或删除承诺文案；`peak_zone/s_ending/companion_2` 接入或改写文案；旅店梦境二选一；战败/逃跑时清空故事队列。
4. **🟡 收尾**：音频节点生命周期（drift 定时器/环境声源/清理定时器）、VfxSys.emit 透传 opts、CSS 重复定义、AP 条上限、药水显示价、en 本地化补 key、美术缺口、死代码清理。

---

## 六、修复记录（2026-08-21 · 第五轮，已实测验证）

> 验证：`node --check` 全部 17 个改动文件通过；新增 `_verify_round5_fixes.js` **26/26 断言通过**（技能遮蔽合并 / 战斗怒吼生效 / 旋风斩 AoE / 首入剧情时序 / 敌人别名 / achievement 触发 / 故事战斗节点跳过 / clearQueue / 自动存档槽位 / AP 校验 / 随机事件消费 / oncePerBattle 重置）；项目自带 `_fix_verify.js` 50/50、`verify_level_design_fixes.js` 5/5、`_data_audit.js` 0 高危、`_story_nodes_audit.js` 无死链，全部无回归。

### 🔴 高危（4/4 全部修复）
| # | 文件 | 修复内容 |
|---|---|---|
| 1 | `skill_system.js` | `getSkillDef` 配置与内置定义**合并**（内置补齐 targetTag/category/upgradeKey/replaces，配置覆盖显示/数值）→ 旋风斩恢复 AoE、战斗怒吼恢复 self 路径真实生效；`getEffectiveSkillDef` 升级分支由查 `hero.passives` 改为查 `hero.skills`（原恒假） |
| 2 | `battle_ui.js` | 战斗面板新增「⚡ 主动技能」按钮行（渲染 `getActiveSkills(hero)` 全部可用技能，含冷却/禁用态）——此前除绝地反击外所有主动技能无任何 UI 入口 |
| 3 | `battle_ui.js` | 绝地反击按钮改用升级感知的 key（hero.skills 含 II 则用 II）→ Lv13 升级后按钮不再消失 |
| 4 | `zone_ui.js` | 首入剧情**先触发后置标志**（原顺序使 `!hasFlag` 恒 false）→ Story_Forest/Cavern/Peak 三章首入剧情恢复播放 |

### 🟠 中危（本轮修复）
| # | 文件 | 修复内容 |
|---|---|---|
| 5 | `battle_ui.js` | BOSS 胜利补 `checkLevelUp`（抽公共 `_applyLevelUps`，普通/BOSS 共用）→ BOSS 经验即时结算，最终 BOSS 经验不再丢失 |
| 6 | `battle_ui.js` | `_handleBossPhaseTransition` 按敌人类型分流：无奈萨里奥时走通用转阶段（提示+特效+判胜+刷新），不再误调魔龙专用处理器 |
| 7 | `battle_ui.js` + `story_ui.js` | 莫德雷德/魔龙**二连战消除**：胜利时记录 `_lastDefeatedKeys`，故事 battle 节点发现对应敌人本场已败则直接续播；最终 BOSS 战后 `clearQueue()` |
| 8 | `battle_ui.js` | 逃跑/战败后 `clearQueue()`（原 flushQueue 会把玩家刚逃出/刚倒下就强制拖进脚本战） |
| 9 | `story_engine.js` | 敌人别名修正：`shadow_whelp→enemy_dark_mage`（错）改为 `dark_mage→enemy_dark_mage` → 泽拉斯剧情不再被暗影幼龙误触发、真泽拉斯可触发 |
| 10 | `story_engine.js` + `achievement_system.js` | `achievement` 触发类型接入 + 森林首次清剿时触发 → 森林清剿叙事/洞窟提示/`unlock_zone|cavern` 链恢复可达 |
| 11 | `town_ui.js` | `doTravel`（实际旅行路径）补解锁/相遇标记与旅行叙事（抽 `_applyTravelNarrative` 共用）→ `met_merlin`/`met_adrian` 正常置位，艾德里安可招募、梅林事件可达 |
| 12 | `random_events.js` | `applyChoice` 后标记 `needsChoice=false` → 随机事件选项不可再无限重复点击刷数值 |
| 13 | `town_ui.js` + `activity_system.js` | NPC 互动按钮按 AP/耐心禁用 + `execute()` 最后防线负担校验 → 0 AP 不再可刷好感，AP/耐心不再为负 |
| 14 | `save_manager.js` | gameAPI 保存分支设置 `currentSlot` → Electron 下新档的 60s 自动存档恢复生效 |
| 15 | `scene_backgrounds.js` | `setScene` 仅在 canvas 就绪时启动动画循环 + `_animate` 空 ctx 防护 → 消除未接线状态下的永久空转 rAF（CPU 泄漏） |
| 16 | `battle_ui.js` | `useSkill`/`useCompanionAction` 补硬控（眩晕/恐惧）检定；`_executeCompanionAction` 补 `startTurn()`（DoT/冷却/觉醒正常结算）；AoE 同伴技能（莉娜火球术）改为命中全部存活敌人 |
| 17 | `battle_ui.js` | `executeEnemyTurn` 改为通用"敌人全灭判胜"（原检查永不存在的 `enemy_dead_from_status`）→ 敌方 DoT/自毁致死最后一名敌人时战斗正确结束 |
| 18 | `battle_system.js` | `_enemySpecial` 与莫德雷德 P2 两招补龙裔护盾吸收（与普攻路径一致）；莫德雷德个人线"跳过回合"移到伤害结算前（原为空文案） |
| 19 | `skill_system.js` | `resetBattleState` 清除 `_used_*` 标记 → legend_strike 的 oncePerBattle 恢复"每场一次"（原为每会话一次） |
| 20 | `party_system.js` | 莫德雷德同伴补 `stats.CON` → 不再因仇恨系统按 0 体质排序而永远最先被集火 |
| 21 | `components.js` | `buildSkillTags` 传参修正（hero.level → hero），死代码调用也不至于再返回空数组 |
| 22 | `vfx_system.js` | `emit()` 透传 opts（colors/spreadAngle/distMin/Max/durMin/Max/size…）→ 调用方的自定义粒子配色/扩散/时长生效 |
| 23 | `town_ui.js` | 行动力条上限 10 → 12（心情奖励可达 12，原显示 12/10 溢出） |
| 24 | `shop_ui.js` | 药水显示价改为折扣后实际收费价（原显示原价，与 CHA 折扣实收不符）；旅店梦境先触发场景、未接管才显示硬编码文本（消除双重梦境互相覆盖） |

### 保留项（有意延后，需设计决策或运行时视觉验证）
- Lua mod 引擎引入（需新增依赖）；`SceneBg.init()` 接线（需真机视觉验证，空转循环已消除）；BGM 节点无界增长/drift 定时器泄漏（音频系统深层重构）；`eastern_wilds_clue` 等 6 个事件死 flag 的消费方设计；`peak_zone/s_ending/companion_2` 解锁键接入或文案改写；`give_item|item_hero_medallion` 道具系统；en 本地化 244 key 与美术缺口补齐；CSS 重复定义清理。

> 验证资产：`_verify_round5_fixes.js`（26 断言，可复跑）留在项目根目录。

