# 龙脊传说 — 关卡设计审视报告

> 审视范围：core.js / zone_ui.js / battle_system.js / battle_ui.js / achievement_system.js / level_system.js / scene_backgrounds.js
> 审视日期：2026-08-08
> 视角：关卡流程、阅读性、遭遇设计、难度曲线、关卡叙事、系统耦合

---

## 一、关卡结构总览

| 城镇 | 解锁条件 | 区域 | 等级门槛 | 区域倍率 | 隐藏区域 | 隐藏解锁 |
|------|---------|------|---------|---------|---------|---------|
| 阿什福德村 | — | 低语森林 | Lv1 | 1.0 | 东部荒野 | Lv4 + forest_cleared |
| | | 暗影洞窟 | Lv3 | 1.3 | | |
| 磐石镇 | Lv5 | 北矿山道 | Lv5 | 1.4 | — | — |
| | | 山麓古道 | Lv7 | 1.5 | | |
| 辉石城 | Lv10 | 辉石平原 | Lv10 | 1.6 | 古代龙神殿 | Lv13 + dragon_contract |
| | | 古代遗迹 | Lv12 | 1.7 | | |
| 王都艾尔德兰 | Lv15 | 王都大道 | Lv15 | 1.75 | — | — |
| | | 王都地下 | Lv17 | 1.8 | | |
| | | 龙脊峰 | Lv18 | 1.8 | | |

主线剧情节点：Lv2–Lv19，每个等级都有故事文本（`getLevelStory`）。

---

## 二、P0 级问题（必须修复 — 阻塞主线/隐藏功能）

### P0-1：`forest_cleared` 隐藏区域解锁条件失效

**位置**：`core.js:86, 257, 387` / `battle_ui.js:385` / `achievement_system.js:72`

**问题**：
- `forest_cleared` 初始值是 `[]`（空数组）
- `isHiddenZoneUnlocked` 用 `if (zone.requireFlag && !this.storyState[zone.requireFlag])` 判定
- JS 中 `![]` === `false`，因此**只要等级够 Lv4，eastern_wilds 永远解锁**
- 玩家在 Lv4 即可进入设计意图中需要"先击败低语森林所有敌人"才能进入的隐藏区域

**影响**：隐藏区域的"挑战—奖励"节奏被破坏，玩家可能在 woods 只杀一两只怪就跳进 eastern_wilds，遭遇 Lv4-8 的敌人导致死亡循环。

**修复**：见第四节。

---

### P0-2：`obtained_hero_blade` 链路完全死锁

**位置**：全代码库仅读取，无任何赋值

**问题链**：
```
obtained_hero_blade (永不赋值)
   → zone_ui.js:276 cavern + Lv8 触发 blade_awakened (永不触发)
      → zone_ui.js:295 luminara_ruins + Lv11 触发 dragon_contract (永不触发)
         → zone_ui.js:232 dragon_shrine + Lv14 触发 goddess_tear_obtained (永不触发)
         → core.js:283 dragon_shrine 隐藏区域入口 (永远锁死)
         → party_system.js:72 同伴招募条件 (永不满足)
         → shop_ui.js:262 龙之梦剧情 (永不触发)
```

**影响**：
1. 古代龙神殿隐藏区域**永远无法进入**
2. 女神之泪（净化奈萨里奥的关键道具）**永远无法获得**
3. 银翼龙契同伴**永远无法招募**
4. 龙之梦支线剧情**永远无法触发**
5. 但 `netharion` 击杀后仍能进入"结局"，因为 `netharion_purified` 是直接在 BOSS 胜利时设置的——故事文本中"用女神之泪净化"的剧情与实际游戏机制脱钩

**修复**：见第四节。

---

### P0-3：主线 BOSS 出现概率过低

**位置**：`battle_system.js:241, 272, 279, 281, 288, 296`

**问题**：
| BOSS | 区域 | weight | 总池 weight | 实际概率 | 触发等级 |
|------|------|--------|------------|---------|---------|
| 暗影幼龙 | 北矿山道 | 0.05 | 2.45 | ≈2.0% | Lv7+ |
| 虚空之声 | 王都地下 | 0.03 | 3.4 | ≈0.9% | Lv18+ |
| 虚空之声 | 龙脊峰 | 0.08 | 2.6 | ≈3.1% | Lv18+ |
| 奈萨里奥 | 龙脊峰 | 0.02 | 2.6 | ≈0.8% | Lv18+ |
| 荒野守护者 | 东部荒野 | 0.04 | 2.44 | ≈1.6% | Lv6+ |
| 古代守护龙像 | 古代龙神殿 | 0.05 | 2.85 | ≈1.8% | Lv15+ |
| 塞尔瓦托之影 | 古代龙神殿 | 0.03 | 2.85 | ≈1.1% | Lv15+ |

**影响**：
- 主线最终 BOSS 奈萨里奥出现概率 **0.8%** — 玩家平均需在龙脊峰战斗 ~125 次才能遭遇一次
- 关键剧情 BOSS 虚空之声（Lv17 故事节点"虚空之声的真身正在等待着你"）在王都地下出现概率 **0.9%**
- 玩家可能完全错过主线 BOSS 战，反复刷小怪导致疲劳弃游

**修复**：见第四节。

---

## 三、P1 级问题（应修复 — 影响体验）

### P1-1：woods → cavern 难度跳跃过陡

| 区域 | 入门敌人 HP | 入门敌人 ATK | 区域倍率 | 实际 HP | 实际 ATK |
|------|------------|-------------|---------|---------|---------|
| 低语森林 | 18 (史莱姆) | 4 | 1.0 | 18 | 4 |
| 暗影洞窟 | 40 (地精战士) | 11 | 1.3 | 52 | 14 |

Lv3 玩家从 woods 进入 cavern 时：
- 敌人 HP 从 18→52 提升 **189%**
- 敌人 ATK 从 4→14 提升 **250%**
- 同期玩家 maxHp ≈ 50 + (Lv-1)×8 = 66，2-3 次攻击即可致死

**修复**：见第四节。

### P1-2：woods 区域敌人覆盖不足

低语森林敌人池只有 3 个敌人（暗影史莱姆/暗影野猪/地精斥候），全部 Lv1-4 范围。玩家在 Lv2-3 阶段只能反复刷同样的 3 种敌人，缺乏新鲜感和难度梯度。

### P1-3：故事节点与游戏事件脱钩

`getLevelStory` 在 Lv4 描述"艾伦长老将一把残破但隐隐发光的古剑放在你手中。英雄之刃——初代勇者塞尔瓦托的佩剑"，但代码中没有任何机制实际授予玩家英雄之刃。玩家读到这段文字后，武器栏依然是空的。

### P1-4：隐藏区域入口叙事薄弱

`eastern_wilds` 入口叙事提到"有人比你先一步到过这里"，但进入后无任何后续剧情承接，缺乏"埋线索—揭谜底"的叙事闭环。

---

## 四、P2 级问题（建议优化）

### P2-1：`_checkZoneTriggers` 触发器分散且条件不透明

`zone_ui.js:247-311` 中的触发器条件如 `hero.level >= 6 && Math.random() < 0.3`（发现龙鳞碎片）混合了"等级门槛 + 概率"两种条件，玩家无法主动控制触发。建议拆分为"首次进入必触发 + 后续概率刷新"。

### P2-2：城镇解锁条件硬性等级门槛与剧情脱钩

`canTravelTo` 用 `hero.level >= 5` 解锁磐石镇，但故事节点 Lv5 提到"磐石镇的商队已经抵达村口"——这是剧情解锁信号，却被替换为冷冰冰的等级门槛。建议改为"剧情触发 + 等级兜底"。

### P2-3：场景背景与区域映射不一致

`scene_backgrounds.js` 的 `setScene` 中有 `plains`、`city`、`battle`、`boss` 等 case，但 `zone_ui.js` 调用 `switchAmbience(zoneKey)` 时 zoneKey 是 `woods`/`cavern`/`boulder_mines` 等。某些区域（如 `boulder_mines`、`boulder_pass`、`capital_road`、`capital_underground`）在 SceneBg 中没有对应绘制函数，会 fallback 到默认 town 场景，破坏沉浸感。

### P2-4：`_checkZoneTriggers` 中的 `ancient_text_read` 上限逻辑混乱

```js
if (zoneKey === 'cavern' && flags.ancient_text_read < 2 && hero.level >= 5 && Math.random() < 0.4)
if (zoneKey === 'luminara_ruins' && flags.ancient_text_read < 4 && hero.level >= 10 && Math.random() < 0.5)
if (zoneKey === 'capital_underground' && flags.ancient_text_read < 5 && hero.level >= 16 && Math.random() < 0.5)
```

3 个区域分别要求 <2、<4、<5，总计 5 份古代文献。但 cavern 上限是 2、luminara_ruins 上限是 4 ——玩家在 cavern 拿到 2 份后无法再多拿，但还需要在 luminara_ruins 拿 2 份（从 2→4）才进入 capital_underground 的 4→5 阶段。逻辑可用但极不直观，玩家无任何提示。

### P2-5：最终 BOSS 战的"净化 vs 击杀"叙事与机制脱钩

故事文本强调"不是杀死——是净化"，但战斗系统完全是 HP 归零判定。建议在奈萨里奥 HP < 30% 时触发"净化事件"过场，而非直接死亡。

---

## 五、修复方案（本轮已实施）

### 修复 1：forest_cleared 解锁逻辑（P0-1）

**文件**：`src/engine/core.js`

将 `forest_cleared` 从数组改为布尔标志，并在击败低语森林所有非 BOSS 敌人后置为 true。

### 修复 2：obtained_hero_blade 链路打通（P0-2）

**文件**：`src/engine/level_system.js` / `src/ui/battle_ui.js`

在玩家升到 Lv4 时通过故事事件授予英雄之刃（武器），同步设置 `obtained_hero_blade = true`。这样后续 cavern→blade_awakened→luminara_ruins→dragon_contract→dragon_shrine 链路全部打通。

### 修复 3：主线 BOSS 保证出现机制（P0-3）

**文件**：`src/engine/battle_system.js` / `src/ui/battle_ui.js`

新增"BOSS 击杀保证"机制：
- 主线 BOSS（暗影幼龙/虚空之声/奈萨里奥）在玩家达到触发等级后，进入对应区域 N 次未遭遇则下次必遭遇
- 隐藏区域 BOSS（荒野守护者/古代守护龙像/塞尔瓦托之影）保持原概率，但 N 次未遭遇后必遭遇
- 击败后该 BOSS 不再出现

### 修复 4：区域倍率与敌人覆盖（P1-1、P1-2）

**文件**：`src/engine/battle_system.js`

- 暗影洞窟倍率 1.3 → 1.2
- 低语森林新增"暗影游侠"敌人（Lv3-4 过渡）
- 低语森林增加"暗影狼"作为 Lv4-5 进阶敌人

### 修复 5：故事节点与游戏事件耦合（P1-3）

**文件**：`src/engine/level_system.js`

在 `checkLevelUp` 中根据新等级触发对应事件：
- Lv4：授予英雄之刃武器
- Lv5：解锁磐石镇旅行
- Lv10：解锁辉石城旅行
- Lv15：解锁王都旅行

---

## 六、未实施的改进建议（供后续迭代）

| 优先级 | 建议 | 实施位置 |
|--------|------|---------|
| P2 | 场景背景为 boulder_mines / boulder_pass / capital_road / capital_underground 添加独立绘制函数 | scene_backgrounds.js |
| P2 | ancient_text_read 进度 UI 显示（"古代文献 3/5"）| town_ui.js 或 zone_ui.js |
| P2 | 奈萨里奥 HP < 30% 时触发"净化过场" | battle_ui.js |
| P2 | 城镇解锁改为"剧情触发 + 等级兜底" | core.js canTravelTo |
| P2 | 隐藏区域入口叙事与后续剧情承接 | zone_ui.js _checkHiddenTriggers |
| P3 | 速度跑路径审计（speedrun-friendly 捷径） | 全局 |
| P3 | 多周目继承机制（新游戏+）平衡 | dialog_ui.js |

---

## 七、关卡流程图（修复后）

```
[阿什福德村 Lv1]
    ↓
[低语森林 Lv1-5]  ← 新增暗影游侠/暗影狼填补 Lv4-5 空白
    ↓ 击败全部非BOSS敌人
[东部荒野 Lv4+] ✨ 隐藏区域解锁（forest_cleared = true）
    ↓
[暗影洞窟 Lv3-8]  ← 倍率 1.3 → 1.2
    ↓ Lv4 升级
[获得英雄之刃] ✨ 故事事件 + 武器授予（obtained_hero_blade = true）
    ↓ Lv5
[磐石镇解锁]
    ↓
[北矿山道 Lv5-9]  ← 暗影幼龙保证出现（最多 5 次进入后必触发）
    ↓ Lv8 + cavern
[英雄之刃觉醒] ✨ blade_awakened = true
    ↓ Lv10
[辉石城解锁]
    ↓
[辉石平原 Lv10-15]
    ↓
[古代遗迹 Lv12-17]  ← Lv11 触发龙之契约
    ↓
[古代龙神殿 Lv13+] ✨ 隐藏区域解锁（dragon_contract = true）
    ↓ Lv14
[女神之泪] ✨ goddess_tear_obtained = true
    ↓ Lv15
[王都艾尔德兰解锁]
    ↓
[王都大道 Lv15-19]
    ↓
[王都地下 Lv17-20]  ← 虚空之声保证出现
    ↓ Lv18
[龙脊峰]  ← 奈萨里奥保证出现
    ↓
[结局：净化奈萨里奥]
```

---

报告完。
