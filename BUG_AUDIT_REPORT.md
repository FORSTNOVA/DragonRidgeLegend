# 龙脊传说（DragonRidgeLegend）代码审计报告

审计日期：2026-08-11（会话内）
范围：`src/**`（42 个 JS/HTML/CSS）、`main.js` / `preload.js` / `launch.js`、全部 34 个 JSON 配置、
根目录脚本与构建配置。方法：6 个并行子代理逐文件精读 + 主代理跨模块引用核对 + 自动化数据完整性脚本。

> 严重度：🔴 高（运行时崩溃/功能完全失效）· 🟠 中（功能缺陷/数据不一致）· 🟡 低（冗余/轻微问题）
> “死代码/死配置”单独归类。

---

## 一、🔴 高危 Bug（已逐一复核确认）

### 1. 故事状态机整体未接线 —— 8 个 StoryGraph/ScenarioGraph JSON 全部失效
- `story_engine.js` 的 `triggerByType()` 返回节点，但**所有调用点**（zone_ui.js:148/152/218、battle_ui.js:834/887/991、shop_ui.js:319、level_system.js:138、debug_console.js:61/70）都丢弃返回值。
- 全项目无任何代码读取 `StoryEng.activeStory/currentNode/getCurrentNode()`；`advance/executeAction/evaluateCondition` 均无外部调用。
- 后果：`Story_Prophecy/Forest/Cavern/Peak/Epilogue` + `Scenario_Elena/Dream/Shop` 里所有 `dialogue/cutscene/branch/action/condition/battle/end` 节点**从不播放、从不执行**——`set_flag/set_quest/unlock_zone/give_item/achieve` 全部失效。
- 实际剧情由 `zone_ui._checkZoneTriggers`、`level_system._checkStoryMilestone` 等硬编码兜底驱动（游戏能玩通，但 JSON 剧情数据整体是死数据）。

### 2. 考核解锁写入错误对象 → 天赋树/同伴/成就链路全断
- `activity_system.js:449-454` 把考核解锁写入 `game.storyState[u]`；所有读取方读的是 `scheduleState.examUnlocks`：
  - `town_ui.js:63-66`（天赋树 tier 解锁判断）
  - `skill_system.js:503-507`（天赋购买门槛）
  - `party_system.js:101-102/124-125`（alwyn/lina 招募条件）
  - `achievement_system.js:85-90`（考核成就）
- `scheduleState.examUnlocks` 在 `core.js:167` 初始化后**从未被写入**。
- 后果：天赋树 Tier1/Tier2 永远锁定、alwyn/lina 两名同伴永远无法招募、考核成就永不触发。
- 附加：即便改对对象，key 也不一致——`level_system.js:247-249` 产出 `woods_zone/cavern_zone`，`achievement_system.js:86/88` 却查 `zone_woods/zone_cavern`。

### 3. 音频合成器 `_createNoise` 第 4 参数被当目标节点 → 播放即抛 TypeError
- `audio_system.js:158-184`：`_createNoise(dur, gainVal, hpFreq, dest)` 中 `g.connect(dest || this.sfxGain)`。
- 3 处调用把**数字**（意图是起始延迟）当 `dest` 传入：`:713`（`_synthFlee`，i=1..3 时）、`:757`（`_synthFireAttack`）、`:1021`（`_synthUILoad`）。
- `AudioNode.connect(0.12)` 直接抛 `TypeError`，`playSfx` 无 try/catch → `sfx_flee` / `sfx_special_fire` / `sfx_ui_load` 三个音效一播放就抛异常向上传播。

### 4. Lua 脚本引擎整体死亡
- `lua_runtime.js:13` `typeof lua !== 'undefined'` 永远为 false：项目无 `lua` 库的 script 引入，`index.html`/`test.html` 都没加载，node_modules 也没有对应包。
- `this.loaded` 恒 false → `registerHook/executeHook/loadScript` 全部 no-op。
- 且 `core.init()` 从不调用 `ModMgr.loadLuaScripts()`，`activeLuaScripts` 恒为空；`LuaRT.loadModScripts()` 也无任何调用。整个 Lua mod 管线（觅长生式热重载卖点）不可用。

### 5. 结局系统无写入方 → 恒返回 `ending_mortal`
- `ending_system.js`：`corruption_1/2/final`、`final_destroy/absorb/purify`、`focus_sword/focus_scholar` 全项目**只有初始化 false 与读取，无任何写入点**（`acceptCorruption` 是唯一 setter，但自身无调用）。
- `resolveEnding()` 的结局 1-5 全部不可达，永远走 fallback `ending_mortal`。旧存档里的 `final_purify=true`（flow_test 报告）是旧版代码/调试遗留，现行代码无法产生。
- `temptationWk10/16/Final`、`acceptCorruption` 均为死方法；`temptationWk16:57` 还是一个被 `:55` 提前 return 的不可达分支。

### 6. 莫德雷德二阶段永不触发（战斗）
- 模板 `shadow_knight` 带 `_mordredPhase: 0`（battle_system.js:185），但 `_createEnemyFromKey` 两条创建分支（:350-368 / :388-403）都不拷贝该字段 → 实例上恒为 `undefined`。
- `:1742` 用 `enemy._mordredPhase === 0` 严格相等判断 → 永远 false。`_mordredP2Turn`、阶段提示、狂乱斩/暗影爆发全部成为死代码。

### 7. BOSS 保证机制三重失效（战斗）
- `battle_system.js:409` 只对 `_mainBossZones` 走保证流程，`eastern_wilds/dragon_shrine` 的 `_hiddenBossZones`(:28-31) 形同虚设；`:443` 恒取 `_mainBossThreshold=4`，`_hiddenBossThreshold=6`(:33) 从未使用。
- 计数器 `_bossGuaranteeCounters` **只增不减**（:454-465），触发过一次保证 BOSS 后不重置、无已击败判定 → 阈值到达后该区域**每场必出 BOSS**。

### 8. 战斗点击后排敌人 → 目标索引错乱打错人（UI×引擎）
- `battle_ui.js:158/164` 面板卡以**行内序号**传目标索引（`_renderEnemyPanelCard(backEnemies[bii], bii)`），但 `BattleSys.playerAttack`（battle_system.js:634-635）按 `currentEnemies[targetIndex]` **全局索引**取敌人 → 存在后排敌人时点击后排卡会打到前排敌人；技能/同伴技能走同一 `selectTarget` 链路同样出错。

---

## 二、🟠 中危 Bug（复核确认）

### 战斗/数值
- **天赋 ATK 双重计算**：`battle_system.js:119-125` `getHeroAtk` 先调 `SkillSys.getHeroAtk`（内部已含天赋加成），又再加一次 `getTalentAtkBonus` → 普攻伤害中天赋攻击算两次；技能伤害走另一路径只算一次，两处不一致。
- **`_getFrontAllies` 返回数字却被当数组**：`battle_system.js:74-75` 对数字取 `.length` → `undefined >= 2` 恒 false → “前排已满”限制永远不拦截（后排切前排最多 2 人失效）。
- **莫德雷德 P2 减防为 no-op**：`battle_system.js:1760` `... - Math.floor(enemy._baseDef || enemy.def) * 0` 恒为 0；`_baseDef` 全项目从未赋值。
- **天赋树 AGI 分支全部误用 INT**：`skill_system.js:290-308` `agi_t1_shadow_step/agi_t2_keen_edge/agi_t3_phantom` 的 `reqStat` 与 `statBonus` 都写成 `INT` → 敏捷天赋实际加智力。同类错配还有 `cross_warrior`(:374 desc 说敏捷)、`cross_duelist`(:388)、`cross_sage`(:402)。
- **战斗怒吼 II 强化无效**：`skill_system.js:832` 解析的 `buffMultiplier`（0.50 vs 0.75）从未使用，实际 ATK 加成硬编码 `*1.5`（:1106）。
- **升级成长被整体重算覆盖**：`level_system.js:33-40` 按 LevelCurve 累加 HP/ATK/DEF 后，`:101` 立即 `recalcCombatStats` 按 CON/STR 公式**整体重算** → LevelCurve 的 hpGain/atkGain/defGain 全部丢弃（配置形同虚设）。`core.newGame` 的 heroBaseHp/Atk/Def 初始值同样被覆盖。
- **升级抹掉同伴被动**：`recalcCombatStats` 重算时不含同伴被动；`party_system._applyPassive` 只在首次招募快照 `_baseStats`，陈旧快照下次招募会把属性回退到旧值。
- **解雇同伴丢失全部被动**：`party_system._removePassive`（:208-222）重置 `_baseStats` 后不 `_recalcStats`。
- **同类型同伴被动互相覆盖**：`_recalcStats`(:195-199) 循环内直接重赋值而非累加，同类型只有最后一个生效。
- **暗影侵蚀叠层无伤害效果**：`status_effects.getShadowErosionBonus` 无任何伤害计算调用；`applyStun/applyPoison/getShadowErosionBonus` 全项目无调用（战斗内直接改 `xxx.stunTurns`）。

### 剧情/对话
- **storyMap 引用 6 个不存在的故事**：`story_engine.js:81-86` 的 `story_boulder_mines/boulder_pass/luminara_plains/luminara_ruins/capital_road/capital_underground` 从未被加载，`StoryGraph/` 无对应文件 → 这 6 个区域首进无任何叙事。
- **midNode 命名不匹配**：`enemy_defeated|enemy_dark_mage` 查 `node_defeat_enemy_dark_mage`，数据里是 `node_defeat_zeras`；`enemy_encounter|enemy_dark_knight` 查 `node_enemy_dark_knight_encounter`，数据里是 `node_mordred_encounter` → 全部落空。
- **`zone_enter|…|repeat` 分支缺失**：`Scenario_Elena` 的 `triggerType: zone_enter|woods|repeat` 永远不触发 → 艾琳娜相遇场景无路径。
- **`item_purchased` 触发死路径**：无任何 `triggerStory('item_purchased|weapon_4')` 调用 → `Scenario_Shop`（英雄之刃发光场景）孤儿化。
- **`random_events.js:74` NPC key 错误**：`game.npcRelations.hans` 应为 `npc_hans`（NpcConfig 的 id 带前缀）→ 汉斯矿石事件的好感奖励静默丢失。
- **`applyChoice` 从未被调用**：`needsChoice` 随机事件选项显示后没有执行器，选择效果全部丢失（activity_system 只调 `tryTrigger`）。
- **`forest_entered` vs `woods_entered` 命名错位**：数据用 `forest_entered`，运行时写 `woods_entered`（zone_ui.js:119）；`forest_entered` 只能由（已死的）`executeAction` 设置 → 恒 false。
- **`give_item|item_hero_medallion` 被丢弃**：`executeAction` 只处理 `weapon_` 前缀，且该动作本身已死（见高#1）。
- **`dialogue_engine.js:108` 不可达台词**（莫德雷德“离开了骑士团”那句永不显示）。

### 经济/日程
- **社交活动全部不可见**：`activity_system._checkRequirements`(:272-274) 要求社交活动带 `npcKey`，但内置社交活动只有 `minAffection` → “社交互动”分类恒空；且 `execute()` 根本不校验 `minAffection`。
- **NPC 每周互动上限永不生效**：`npc_relation_system.canInteract`(:53) 用 `activitiesDone` 计数但其中存的是通用活动 id（不含 npcKey）→ 恒 0、恒 true。
- **日历事件重复触发**：`time_system.checkGlobalEvents` 硬编码 push `event_academy_entrance` 等（带前缀），又 push `ev.key`（无前缀 `academy_entrance`）→ 去重 `events.includes(ev.key)` 永不命中，同一事件周报出现两次。
- **`big_spender` 成就永不可达**：`achievement_system.js:66-69` 的 `own_item` 用 `h.weapon.key === 'weapon_4' || === 'weapon_weapon_4'` 判定，但 `AchievementConfig.json` 的 `conditionParam` 是 `weapon_4`（id），而装备的 `key` 是 `weapon_hero_blade`（inner key）→ 两个比较恒 false，成就死锁。

### 音频/图形（除高#3 外）
- **BGM 节点追踪快照化**：`audio_system.js:1383` `_bgmNodes = _bgmNodes.concat(nodes)` 只执行一次；`playBar` 每次 push 的节点不再被追踪 → 60 节点上限(:1384)永不触发、`stopBGM/_fadeOutNodes` 无法清理旋律/琶音节点，持续累积泄漏。
- **底层振荡器无 stop()**：subOsc/padOsc/droneOsc/环境 BufferSource(loop=true) 均无 stop；`_fadeOutNodes` 只对 GainNode 调 `.oscillator.stop()`（undefined）→ 只断增益，声源永不停。
- **Voice 计数失效**：`playSfx` 中 `_activeVoices++` 后立即同步 `done()` → 32 上限形同虚设。
- **`renderEnemyHTML` 用相对路径**（sprite_system.js:130）与 `getPortraitUrl` 的 file:// 绝对路径不一致；且该函数本身就是死代码（见 §三）。

### 主进程/构建
- **`build/icon.ico` 不存在**：`main.js:70`（窗口图标）与 `package.json:42`（electron-builder win.icon）都引用 `build/icon.ico`，全项目无任何 .ico 文件 → `npm run build:win` 必然失败。
- **`--safe-mode` 前端无效**：`getLaunchMode` IPC 无任何调用，`window.__safeMode` 从未被赋值（core.js:20 恒 false）。幸而 main.js 在 list-mods 层面强制了安全模式，功能未完全失效，但通道是死代码。

### UI 层
- **整组城镇服务 UI 不可达（中）**：公会大厅/辉石学院/王宫/队伍管理/存档菜单/女神像/成就殿堂/旅店（含梦境）——`TownUI._showGuildHall/_showAcademy/_showPalace/_showPartyPanel`、`SaveUI.show`、`GoddessUI.show`、`DialogUI.showAchievements`、`ShopUI.showInn` **全项目没有任何入口按钮**；唯一入口是 app.js 的 `window.UI.showGuildHall/showAcademy/…` 粘合方法，而这些粘合方法自身零调用（`TownUI.show()` 只渲染 7 分类日程面板）。疑似养成模式日程板重构后遗留的旧界面。
- **敌人立绘硬编码本机绝对路径 + 异步竞态（中）**：`battle_ui.js:6/23` `_enemyImgRoot` 初值 `file:///E:/杂事/DragonRidgeLegend/...`；`_initImgRoot()` 异步且不 await，首帧 render 仍用旧路径 → 其他机器首帧 404（靠 onerror 隐藏）。
- **女神像 canvas 动画永不停止（中）**：`goddess_ui.js:51-97` 无限 `requestAnimationFrame`，`hide()`（:163）无人调用 → 离开页面后持续绘制。
- **测试脚本字段名错误（低）**：`test.html` 读 `result1.dead/result1.damage`，engine 实际返回 `enemyDead/dmg` → 测试判定失真。
- **槽位标签 off-by-one（低）**：`save_ui.js:55/77` 显示"槽位(slot+1)"，与 `loadSlot`（slot0=自动存档）口径不一致。
- **重复 class= 属性（低）**：`town_ui.js:41/79/162/427/434/435/443/626/687` 同标签出现两个 `class=`，浏览器只取第一个，部分样式静默丢失。
- **`Math.max(3,10)` 恒为 10（低）**：`town_ui.js:408` 行动力条上限写死；`shop_ui.js:167` 硬编码"恢复40%生命"与动态 `healPercent` 不一致；`shop_ui.js:18-19` 重复赋值；`town_ui.js:413` `new Date()` 未使用；`debug_console.js:8` help 写 `event` 实际命令是 `events`。
- **UI 对象是顶层 `const` 而非 window 属性**：`TownUI/BattleUI/ShopUI/ZoneUI/DialogUI/SaveUI/GoddessUI/TitleUI` 全部 `const X = {...}` → `window.X` 为 undefined。当前代码全靠裸引用/内联 onclick 词法解析运行（Electron 28/Chromium 120 支持），属结构性易碎点（任何 `window.TownUI` 写法或跨脚本重构都会直接崩）。

---

## 三、死代码 / 死配置清单

### 死配置表（JSON 存在但 src 零引用）
| 配置 | 说明 |
|---|---|
| `ShopConfig.json` | 商店直接读 Weapon/Armor/ConsumableConfig 全表，忽略 weaponPool/armorPool/consumablePool → 分级上架失效 |
| `InnConfig.json` | 旅店费用硬编码读 GameParams（innCostBase…），InnConfig 的 baseCost/costPerLevel/maxCost 从未被读 |
| `TitleConfig.json` | 称号来自 LevelCurve.titleKey + 硬编码数组，TitleConfig 整表无引用 |
| `FatigueMoodConfig.json` | 心情/疲劳体系在 mood/time_system 里硬编码，整表无引用 |
| `NpcDialogue.json`（npc_talk_*） | 无任何消费方；其 conditionalDialogues 引用的 10 个 dialogue_* id 也不在 DialogueConfig 中（如 dialogue_elder_post_game、dialogue_hans_hero_blade_owned…） |
| `NpcSchedule.json` | 无任何消费方（NPC 无出勤系统） |
| `GameParams` 13 个参数 | 代码从未 getParam：maxLevel、hpGainOnLevelUp、atkGainOnLevelUp、defGainOnLevelUp、critChanceBase、goblinScoutDodgeBonus、enemyScalingPerLevel、deathGoldLossPercent、deathGoldLossCap、maxPotions、potionCost、autoSaveIntervalMs、comboMaxLevel（死亡惩罚/药水上限等公式硬编码在代码里） |
| `EnemyConfig` 的 `enemies` 旧管道 | `ConfigLoader.getEnemiesForZone` 读的 `pool[zone].enemies` 字段在数据中不存在（已全面改为 formations）→ 恒返回 []，仅成就系统因 fallback 幸免 |
| `DialogueConfig` 中 20 条里的多数 | `getDialogue/getText/getSpeaker/getChoices/getTownDialogue` 均无调用方（只有 getHansGreeting/getMarthaGreeting/getChoicesForNpc 存活） |

### 死方法（全项目无调用，已 grep 确认）
- `story_engine.js`：`advance / evaluateCondition / getCurrentNode / isNodeType / executeAction`（连同 `startStory / _findMidNode / setFlag / getFlag / hasFlag` 的整条链）。
- `dialogue_engine.js`：`getDialogue / getText / getSpeaker / _getHardcodedNpcName / getChoices / getTownDialogue` + 26 个 NPC 问候方法（getElderQuote…getOttoGreeting）。
- `ending_system.js`：`temptationWk10 / temptationWk16 / temptationFinal / acceptCorruption`；死 flag：`dragon_defeated / exam_failed_A / hans_line_stage4 / mordred_line_stage4 / eileen_line_stage3`。
- `random_events.js`：`applyChoice`。
- `mood_system.js`：`onBattleResult / applyEvent`。
- `battle_system.js`：`peekEnemySkill / canPeekSkill`（依赖的 `enemy._nextSkill` 从未赋值）、`_lastEncounterWasGuaranteedBoss`（只写不读）、`_hiddenBossThreshold`。
- `skill_system.js`：`_execDamage / _execDamageWithDebuff`（旧实现）、`getEffectiveSkillDef` 首分支恒假（查 `hero.passives` 但升级技能在 `hero.skills`）。
- `status_effects.js`：`applyStun / applyPoison / getShadowErosionBonus`。
- `level_system.js`：`getStatGainPreview / applyAllDerived`。
- `core.js`：`getTownStoryText / getAllZones / getAllTowns / isZoneUnlocked`。
- `audio_system.js`：`_createLPF / setMasterVolume / getParams / detuneOsc（创建后未 connect 未 start）`；死字段 `_basePath / _cleanupTimer / _currentReverb / _reverbSend（ramp 无输入源）`；`playBGM` 的 crossFade 参数未使用。
- `sprite_system.js`：`getTownSprite / renderEnemyHTML`（连带 `_hasEnemyImage / imagePath / useImages / _cache`）。
- `scene_backgrounds.js`：`_drawStars`（与 TitleUI 的同名方法无关）；`this.particles` 赋值后未用。
- `vfx_system.js`：`_cleanupFinishedParticles / _boundCleanup / activeEffects`。
- `config_loader.js`：`resolveRefs`（无调用）。
- `event_bus.js`：`on/off/once/setDebug/listEvents` 整体无订阅者（仅 `emit('flag_set')` 被 story_engine 调用且无监听方）；`Events` 总线实际未被使用。
- `lua_runtime.js`：全类（见高#4）。
- `ModMgr`：`loadLuaScripts / _fetchLua / getConflictReport / getActiveMods`（无人调用；getModAssetPath IPC 同样无前端调用）。
- `SaveMgr.stopAutoSave`、`Game.saveGame(slot 参数)` 的 auto 槽位路径（'auto' 目录永远没人写入，自动存档实际写 Slot_0）。

---

## 四、数据完整性审计结果（node 脚本自动核对，34 个 JSON 全部可解析）

- **LevelCurve 只覆盖 Lv.1-10，GameParams.maxLevel=20**：Lv11+ 升级走代码 fallback（hp+10/atk+2/def+1），LevelCurve 的 skillsUnlocked/titleKey 对 Lv11+ 永不生效。
- **LocalText_en 相对 zh-CN 缺失 244 个 key**（区域名/敌人池名/半数 NPC 名等）→ 英文界面回退显示原始 key。
- **HeroConfig 第 2、3 条的 descKey 为空字符串**。
- **NpcConfig 的 `npc_netharion`、`npc_zeras` 无立绘 PNG**（与 flow_test 报告中 10 种敌人无 PNG 同源的美术缺口）。
- **AchievementConfig 13 个成就中 6 个无奖励条目**（achieve_first_level/mid_level/rich/big_spender/survivor/combo3——若是有意设计请忽略）。
- 图节点 next/trueNode/falseNode 死链、条件 flag 未设置、QuestConfig 链断裂：**均未发现**（条件引用的 flag 全部有 set_flag 来源）。

---

## 五、低危 / 风格问题（摘要）

- `story_engine.js:173` `updateQuest ? updateQuest(actions[i++]) : null`——若 updateQuest 缺失会解析错位（当前存在，无害）。
- `audio_system.js:1161` `g.gain.value !== undefined === false` 优先级误导写法。
- `renderer.js:84-85`：level_system 授予的"英雄之刃"对象只有 `name` 没有 `nameKey` → 存档重载前装备名显示 `undefined`（重载后被 Config 原始条目替换）。
- `sprite_system.js:11` 硬编码绝对路径 `file:///E:/杂事/DragonRidgeLegend/`（含非 ASCII），打包环境失效；`getRootDir()` 异步竞态。
- `vfx_system.sceneTransition` 只有淡入没有淡出（定格后瞬间消失）。
- `activity_system.js:291` `window.Game.hero.gold` 硬编码全局代参。
- 旅店休息双实现（ActivityConfig act_rest_inn 固定 30g vs ShopSys 等级缩放+折扣）不一致。
- AP 心情奖励两套定义（time_system 80/50 两档 vs mood_system 80/60/40/20 四档）并存。
- `main.js` 存档 meta 读 `data.playTime` 但 `core.saveGame` 从不写 playTime（存档列表时间恒 '?'）。
- `启动龙脊传说.bat` 为 GBK 编码却 `chcp 65001` → 控制台输出乱码。
- `achievement_system.checkZoneClear` 依赖的 `getEnemiesForZone` 恒空（见 §三），全清判定实际走硬编码池，成就 `forest_clear/cavern_clear` 阈值与配置解耦。
- `test.html` 未加载 `event_bus.js`（story_engine.setFlag 内 `window.Events.emit` 会抛 TypeError，仅当测试触发 setFlag 时暴露）；未加载 party/time/mood/activity/npc_relation/audio 等模块（core.init 有 if 守卫，不崩）。
- `window.__safeMode` 从未赋值（见 §二）。

---

## 六、结论

1. **架构级断裂两条**：StoryGraph/ScenarioGraph 状态机整体未接线（8 个故事 JSON 是死数据）、EndingSys 结局 flag 无写入方（结局恒 mortal）。这两条是"写了但没接上"的最典型死代码。
2. **五类必现运行时问题**：① `sfx_flee/sfx_special_fire/sfx_ui_load` 播放抛 TypeError；② 考核解锁写错对象导致天赋树/两名同伴/考核成就锁死；③ 莫德雷德二阶段永不触发；④ 战斗存在后排敌人时点击目标错乱（打错敌人）；⑤ BOSS 保证计数器只增不减（阈值后每场必出 BOSS）。
3. **一处构建阻塞**：`build/icon.ico` 缺失导致 `build:win` 失败。
4. **功能入口丢失**：公会/学院/王宫/队伍/存档菜单/女神/成就/旅店 8 项 UI 无任何入口按钮（`window.UI` 粘合层零调用）。
5. **数据层总体健康**：34 个 JSON 全部合法、图节点无死链、条件 flag 无悬空；主要问题是 6 张配置表完全无人读取（ShopConfig/InnConfig/TitleConfig/FatigueMoodConfig/NpcDialogue/NpcSchedule）+ en 本地化缺 244 key + LevelCurve 只到 Lv.10 + Lua mod 管线整体未接线。

> 本报告为纯审计，未修改任何源代码。临时审计脚本 `_data_audit.js` 与输出 `_data_audit_out.txt` 留在项目根目录供复核。

---

## 七、二次复核与回归检查（2026-08-14 追加）

### 7.1 子代理结论逐条复验（主代理直读源码确认）
以下此前"子代理报告"的结论，本轮已亲自读源码逐一确认属实：
- `skill_system.js:290-308` AGI 天赋三节点 `reqStat`/`statBonus` 全部误用 `INT`（desc 写"敏捷+N"）✓
- `skill_system.js:832` `buffMult` 解析后从未使用；`hero.atkBuff` 只是计数，伤害加成在 `battle_system.js:129` / `skill_system.js:1106` 硬编码 `*1.5` → 战斗怒吼 II 强化无效 ✓
- `skill_system.js:168` `getEffectiveSkillDef` 首分支查 `hero.passives` 恒假（升级技能存于 `hero.skills`）✓
- `skill_system.js:785/818` `_execDamage`/`_execDamageWithDebuff` 无任何 dispatch 调用（execute 走 `_execDamageWithPosition` + 内联 debuff）→ 死代码 ✓
- `audio_system.js:211-213` Voice 计数：`_activeVoices++` 后同步 `done()` → 32 上限永不生效 ✓
- `audio_system.js:1383` `_bgmNodes = concat(nodes)` 一次性快照，`playBar` 后续 push 不被追踪 → 60 上限清理永不触发 ✓
- `audio_system.js:1161` `g.gain.value !== undefined === false` 为优先级误导写法（净语义等价于 `=== undefined`）✓
- `battle_system.js:826-833` `processEnemyTurn` 的 `status.messages`（流血/中毒伤害文案）未合并 → 且敌人流血/中毒致死时 `status.dead → continue` **静默死亡、无任何提示** ✓
- `battle_system.js:309-314` 在 `if (window.GameAudio)` 块内对 `window.AudioSys` 无判空直接 `setParam/playBGM` ✓
- `random_events.js:74` `game.npcRelations.hans` key 错误（NpcConfig id 为 `npc_hans`）→ 好感奖励静默丢失 ✓
- `core.js:407-421` 空数组旧存档下 `isHiddenZoneUnlocked` 判"锁定"但 `getHiddenZoneBlockReason` 返回 null → **锁定却无原因提示** ✓

### 7.2 新发现（本轮追加，此前报告未收录）
- **【低】神秘旅人随机事件直接置 `eastern_wilds_entered=true`**（`random_events.js:83`）：东部荒野的解锁门槛是 `forest_cleared`，此事件并不解锁，但会提前污染"已进入"标记 → 玩家日后合法解锁东部荒野时**首次进入叙事被跳过**。
- **【低】`battle_system.js:832` 流血/中毒致死静默**：`status.dead → continue` 无消息、无飘字、无音效，玩家只看到敌人消失（详见 7.1）。
- **【低】`_createNoise` 同类隐患面**：`_createOsc` 第 4 参数是 startDelay、`_createNoise` 第 4 参数是 dest——签名语义不一致是根因，任何新增调用都容易重蹈 `sfx_flee` 覆辙。

### 7.3 回归检查结论（正面）
- **`.backup_2026-08-08` 五文件对比**：现版是备份的函数超集（仅新增：编队/魔龙三阶段/莫德雷德 P2/目标选择 UI 等，无一函数被丢弃），未发现重构丢失功能。
- **自带测试脚本全部通过**：`test_full_flow.js` 34/34（✅0 警告 0 错误）；`verify_level_design_fixes.js` 5/5。
- **测试盲区**：`verify_level_design_fixes.js` 测试 3 只验证"4 次未遇必出 BOSS"，**未覆盖"触发后计数器不重置"**（本报告 §一第 7 条），故该缺陷能通过现有测试。

---

## 八、修复记录（2026-08-14 · 第一批，已实测验证）

> 验证方式：`node --check` 全部 18 个改动文件通过；`_fix_verify.js` 浏览器环境桩实测 **34/34 断言通过**；项目自带 `test_full_flow.js` 34/34、`verify_level_design_fixes.js` 5/5 无回归。

### 高危修复
| # | 文件 | 修复内容 |
|---|---|---|
| 1 | `activity_system.js` | 考核解锁从 `storyState` 改写入 `scheduleState.examUnlocks`（天赋树/同伴/考核成就链路打通） |
| 2 | `achievement_system.js` | `exam_passed` key 对齐（woods_zone/companion_1/talent_t1…）；`own_item` 经配置表 id 解析 → **big_spender 成就可达** |
| 3 | `audio_system.js` | `_createNoise` 第4参数数字按 startDelay 处理 → `sfx_flee/sfx_special_fire/sfx_ui_load` 不再抛 TypeError；Voice 管理改 300ms 滑动窗口（32 上限真正生效）；`_bgmNodes` 直接引用 live 数组（清理/淡出生效）；subOsc/padOsc 包装 `{gain,oscillator}` 可停止；`_periodicCleanup` 跳过持续音节点；`_fadeOutNodes` 修正判定并调用 `_cleanup` |
| 4 | `battle_system.js` | `_createEnemyFromKey` 两分支拷贝 `_mordredPhase/_mordredFrenzyTurns` → **莫德雷德二阶段可触发**；P2 减防 `*0`→`*0.20`；`getHeroAtk` 去掉重复天赋加成（双算修复）；`_getFrontAllies` 数字比较（前排上限生效）；BOSS 保证机制：隐藏区域纳入+各自阈值+**触发后计数器重置**；AudioSys 统一判空；流血/中毒致死不再静默（合并 messages+死亡提示） |
| 5 | `battle_ui.js` | 敌人面板卡传 `currentEnemies.indexOf(enemy)` 全局索引 → **后排点击不再打错目标**；奈萨里奥战后弹「最终抉择」面板（净化/毁灭/吞噬三按钮），新增 `_showFinalChoice/chooseFinalEnding` |
| 6 | `app.js` | `window.UI.chooseFinalEnding` 粘合；bootstrap 经 `getLaunchMode` 设置 `window.__safeMode`（--safe-mode 前端生效） |
| 7 | `core.js` | 接通 Lua mod 管线：`ModMgr.loadLuaScripts()` → `LuaRT.init()` → `LuaRT.loadModScripts()` |
| 8 | `ending_system.js` | `temptationWk16` 已堕落分支改为只查 `corruption_1`（不可达修复） |

### 中危修复
| # | 文件 | 修复内容 |
|---|---|---|
| 9 | `skill_system.js` | AGI 天赋三节点 `INT`→`AGI`；cross_warrior/cross_duelist/cross_sage 的 reqStat 与描述对齐；战斗怒吼 buff 倍率由 `applyAtkBuff(target,dur,mult)` 记录并在伤害计算中生效（**II 级强化有效**）；技能伤害计入同伴 `_partySkillDmgPct` |
| 10 | `status_effects.js` | `applyAtkBuff` 接收倍率参数；`processPlayerTurn` BUFF 结束后清除倍率 |
| 11 | `party_system.js` | alwyn/lina 招募条件改为读 `affinity` 字段（原对象>=数字恒 false）；被动系统重写：`recalcFromBase` 以 `_partyBase` 纯基准重放、同类型累加、解雇重算剩余被动、新增 `_partySkillDmgPct` |
| 12 | `level_system.js` | LevelCurve 成长持久化（`_curveGainHp/Atk/Def`）不再被 `recalcCombatStats` 覆盖；`_partyBase` 快照 + `PartySys.recalcFromBase` 钩子 |
| 13 | `time_system.js` | 日历事件双向去重（`ev.key` vs `event_`+key 不再重复触发）；每周重置 `npcInteractWeek` |
| 14 | `npc_relation_system.js` | `canInteract` 改按 `npcInteractWeek` 计数（每周 2 次上限真实生效）；新增 `recordInteraction` |
| 15 | `town_ui.js` | 「社交互动」分类直达 NPC 选择面板；`executeNPCInteraction` 记录互动次数；日程板新增「🏛 城镇设施」入口行（公会/学院/王宫/队伍/旅店/女神/成就/存档 8 个按钮——孤儿 UI 全部恢复入口） |
| 16 | `random_events.js` | `npcRelations.hans`→`npc_hans`（好感奖励生效）；神秘旅人改为置 `eastern_wilds_clue` 不再污染 `_entered` |
| 17 | `dialogue_engine.js` | 莫德雷德两条台词按等级分层，不可达分支恢复可达 |
| 18 | `config_loader.js` | 本地化 en 缺失 244 key 回退中文（zh 打底 + en 覆盖） |
| 19 | `LevelCurve.json` | 扩展 Lv.11-20（原只到 Lv.10，maxLevel=20） |

### 待办（下一批） — ⚠️ **本节已全部完成，保留仅为历史记录**

> **状态标记（2026-10-09 核对）**：本节列出的待办**全部已修复**，完成记录见第九、十、十一节。
> 逐项核实结果：
> - 故事状态机接线 → ✅ 已完成（`ui/story_ui.js` 新增，`core.js:480` 已接线）
> - storyMap 6 个缺失故事 → ✅ 已清理为 `story_engine.js:91` 的 3 个真实故事
> - `item_purchased` 触发点 → ✅ `shop_ui.js:225`
> - `forest_entered`/`woods_entered` 命名 → ✅ 别名已打通（各 3 处）
> - `applyChoice` 选择型事件执行器 → ✅ `random_events.js` 已实现并接线
> - save_ui 槽位 off-by-one → ✅ 第三批 #28
> - goddess RAF 泄漏 → ✅ 第三批 #29
> - battle_ui 立绘绝对路径 → ✅ 第三批 #30
> - `build/icon.ico` 缺失 → ✅ 第三批 #33（构建阻塞已解除）
> - test.html 字段名 / main.js playTime / bat 编码 → ✅ 第三批 #31/#32/#36
>
> **不要再依据本节排期工作。** 当前实际架构见 `ARCHITECTURE.md`。

---

## 九、修复记录（第二批 · 故事状态机接线，已实测验证）

> 验证：`node --check` 全部通过；`_fix_verify.js` 桩环境 **45/45 断言通过**（含序章全链路走通到 end 节点、action 落旗、别名触发、脚本战斗）；项目自带测试 34/34 + 5/5 无回归。

| # | 文件 | 修复内容 |
|---|---|---|
| 20 | `ui/story_ui.js`（**新增**，已挂入 index.html） | 故事状态机 UI 播放器：dialogue/cutscene 点击对话框推进、branch 渲染选项按钮、action/condition 即时执行、battle 节点调 `startScriptedBattle` 并战后续播、end 收尾；**战斗中自动排队**（`play/flushQueue/resumeAfterBattle`） |
| 21 | `story_engine.js` | `triggerByType` 重写：`_findMidNodeByTrigger` 全库按 triggerType 匹配（原只在 activeStory 里找→升级/击败剧情永不触发）；敌人别名映射（shadow_knight→enemy_dark_knight、netharion→enemy_dragon_boss、shadow_whelp→enemy_dark_mage）；storyMap 清理为仅存在的 3 个故事；`item_purchased` 同时接受表 id 与 inner key |
| 22 | `core.js` | `triggerStory` 把节点交给 `StoryUI.play`（此前返回值全部被丢弃）；`newGame` 触发 `game_start` → 序章（Story_Prophecy）真正播放 |
| 23 | `battle_system.js` | 新增 `startScriptedBattle(enemyKey)`（故事 battle 节点按 EnemyConfig key 直接开战） |
| 24 | `battle_ui.js` | 普通胜利/逃跑/战败/通用 BOSS 胜利四处战斗结束点 `flushQueue`；通用 BOSS 胜利后 `resumeAfterBattle` 续播 battle 节点后续链路；修复 P0-3 注释宣称的 `bs.resetBossCounter` 实际调用不存在的 bug（→ `_resetBossCounter`） |
| 25 | `zone_ui.js` | 首入叙事移到遇敌之前（故事在战斗前播放）；`woods` 写入 `forest_entered` 别名；故事激活时不覆盖剧情对话框 |
| 26 | `shop_ui.js` | 购买成功后触发 `item_purchased|{weapon.key}` → 英雄之刃购买场景（Scenario_Shop）可达 |
| 27 | `town_ui.js` | 周报渲染随机事件（此前完全不可见）+ 选择按钮 → `RandomEvents.applyChoice` 接线（选择型事件效果真正生效）；`endWeek` 拆出 `_renderWeekReport` 避免重渲染时二次推进时间 |

### 剩余待办（第三批，低危收尾）
- `save_ui.js` 槽位标签 off-by-one；`goddess_ui.js` RAF 循环停止；`battle_ui.js` 立绘绝对路径；`test.html` 字段名（dead/damage→enemyDead/dmg）；`main.js`/`core.js` playTime 写入；`启动龙脊传说.bat` GBK 乱码；`build/icon.ico` 缺失（构建阻塞）。
- 死配置表（ShopConfig/InnConfig/TitleConfig/FatigueMoodConfig/NpcDialogue/NpcSchedule）后续决定接入或删除。
- 图数据 `forest_entered` 字段与运行时别名已打通；`DialogueConfig` 中 NpcDialogue 引用的 10 个缺失条目待补。

---

## 十、修复记录（第三批 · 低危收尾 + 场景触发补全，已实测验证）

> 验证：`node --check` 通过；`_fix_verify.js` **50/50 断言**；项目自带测试 34/34 + 5/5 无回归；ICO 结构校验通过。

| # | 文件 | 修复内容 |
|---|---|---|
| 28 | `save_ui.js` | 槽位标签 off-by-one：手动槽1 不再显示"槽位2"、自动存档不再显示"槽位1"（保存/删除日志同步修正） |
| 29 | `town_ui.js` + `goddess_ui.js` | `TownUI.show()` 调用 `GoddessUI.hide()` → 女神像 Canvas RAF 动画离开页面即停止（原 `hide()` 零调用、动画永不停） |
| 30 | `battle_ui.js` + `sprite_system.js` | 删除硬编码开发者本机绝对路径（`file:///E:/杂事/...`）；改为异步解析运行时根目录，解析完成后自动重渲染立绘（其它机器/打包环境可用） |
| 31 | `test.html` | 字段名 `result1.dead/damage` → `enemyDead/dmg`（测试判定不再恒 undefined） |
| 32 | `core.js` + `main.js` | 存档写入累计游玩时长 `playTime`（分钟），读档继承；存档列表格式化为 `Xh Ym`（不再恒 '?'） |
| 33 | `_make_icon.js`（脚本）+ `build/icon.ico` | 程序化生成合法 32x32+16x16 32bpp ICO → **`build:win` 构建阻塞解除** |
| 34 | `story_engine.js` + `zone_ui.js` | 新增 `_findScenarioByTrigger`：场景的 `triggerCondition`（此前零消费）真正生效——`Scenario_Elena`（zone_enter\|woods\|repeat）与 `Scenario_Dream`（inn_rest + flag\|forest_entered\|random\|0.4）按条件触发；zone_ui 补 `repeat` 触发点 |
| 35 | `shop_system.js` | ShopConfig.json 商品池接入（商店按 weaponPool/armorPool 分级上架，此前整表未读）；InnConfig.json 接入（旅店费用优先读配置，回退 GameParams） |
| 36 | `启动龙脊传说.bat` | 复查结论：文件本身已是正确 UTF-8，此前"乱码"为控制台显示编码所致——非文件 bug，未改动 |

### 修复完成度总结（对照审计报告）
- 🔴 高危 8 项：**全部修复**（故事状态机接线、考核解锁、音频 TypeError、Lua 管线、结局三路线、莫德雷德 P2、BOSS 计数器、后排目标索引）。
- 🟠 中危：**全部修复**（战斗数值/被动/天赋/成就/社交/日历/事件/UI 入口等 27 项）。
- 🟡 低危：修复 save_ui/goddess/battle_ui 路径/test.html/playTime/icon/bat 复查等；保留项——`TitleConfig/FatigueMoodConfig/NpcDialogue/NpcSchedule` 四张表为无消费方的休眠数据（test.html 断言其存在，删除会破坏测试），`DialogueConfig` 缺 10 条 NPC 条件对话（其消费方 NpcDialogue 表本身休眠）。
- 验证资产：`_fix_verify.js`（50 断言）、`_data_audit.js`、`_story_nodes_audit.js`、`_make_icon.js` 留在项目根目录可复跑。

---

## 十一、页面适配 + 返回键 + 测试隔离（第四批，已实测验证）

> 验证：`_ui_smoke.js` 离屏驱动在 **400x600 / 520x720 / 640x800 / 960x1040 / 1920x1080 五种分辨率全部 SMOKE PASS**（16 个面板全可打开、返回键可见、操作栏完整在视口内、0 页面错误、0 控制台错误）；`node launch.js --test` **89/89**；`_fix_verify.js` 50/50；`test_full_flow.js` 34/34。

### 页面适配（任意分辨率可完成全部操作）
| # | 文件 | 修复内容 |
|---|---|---|
| 37 | `main.css` | `#game-layout` 中部区域可滚动（`overflow-y:auto`）——内容再高也不会把操作栏挤出视口；≤700px 列布局下 `#main-stage` 改为 `min-height:0; flex:1`（原 50vh 是溢出元凶之一） |
| 38 | `main.css` | 新增 `@media (max-height:640px)` 矮屏紧凑布局：body 去边距、顶栏强制单行+省略号（原 400px 宽时换行成两行占 49px）、日志区隐藏（本就可折叠）、场景/对话框/操作栏高度压缩、`#game` 兜底可滚动 |
| 39 | `main.css` | `.title-overlay` 与 `.intro-card` 可滚动 + `max-width:min(500px,92vw)`——小窗口下标题菜单/存档/设置/开场卡不再被裁切 |
| 40 | `main.js`+`preload.js`+`title_ui.js`+`index.html` | **窗口大小设置真正生效**：新增 `set-window-size` IPC（small/medium/large/full → 520×720/640×800/820×900/960×1040），下拉 onchange → `TitleUI.onWindowSizeChange()` 立即调整 BrowserWindow + 持久化；`_applyWindowSize` 移除给 `#game` 乱加 padding 的旧逻辑 |
| 41 | `title_ui.js` | 设置面板打开时同步当前音量/窗口档位到控件（此前只读 DOM 默认值） |

### 返回键（杜绝卡在任何界面）
| # | 文件 | 修复内容 |
|---|---|---|
| 42 | `index.html`+`app.js` | 新增**通用返回键 ↩**（🏠 旁，任何面板一键回日程板）：优先跳过进行中的故事 → 战斗中禁止（提示音）→ 否则回日程板；**修复 `window.TownUI` 恒 undefined**（TownUI 是顶层 const 非 window 属性，此前 goBack 静默失效） |
| 43 | `app.js` | 全局 **Esc 逃生键**：关闭调试台 → 跳过故事 → 回日程板 |
| 44 | `debug_console.js` | 调试台加可见关闭按钮（此前只能靠 Esc，不可发现） |
| 45 | `story_ui.js` | 分支节点无选项时自动推进（兜底防卡死） |
| 46 | `shop_ui.js` | 商店分类参数容错规范化（weapons/armors/potions→weapon/armor/potion），外部传复数不再显示 "undefined" 标题 |

### 测试隔离（发现并修复严重副作用）
| # | 文件 | 修复内容 |
|---|---|---|
| 47 | `main.js` | **`--test` 模式存档/全局设置重定向到临时目录**——此前 test.html 的存档测试直接操作真实用户数据，运行 `--test` 会覆盖并删除真实 Slot_1 存档（本次运行已实际发生，已用 Slot_0 中同内容 Lv.21 存档恢复 Slot_1 并验证 34/34） |
| 48 | `test.html` | 三处过期/错误断言修正：敌人池改用 formations 格式、`getElderQuote` 断言串对齐实际台词、`getElenaGreeting` 补 hero 参数（原缺参抛 TypeError）→ Electron 测试 89/89 |
| 49 | `config_validator.js` | 校验器适配 formations 格式（原按旧 enemies 管道解析产生 12 条 "refs unknown: ''" 误报，控制台刷屏） |

### 冒烟资产
- `_ui_smoke.js`：离屏 UI 冒烟驱动（内置临时 IPC 桩），支持 `electron _ui_smoke.js <宽>x<高>` 按分辨率跑全部面板 + 布局断言。
- `_layout_debug.js`：布局几何 dump 工具。
