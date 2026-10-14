# 龙脊传说（Dragon Ridge Legend）—— 游戏音频系统（竣工版）

> **Document**: ADD v2.0 — As-Built（匹配引擎 v2.0+ 实际实现）
> **Platform**: Windows (Electron)
> **Audio Engine**: Pure Web Audio API — 零外部文件、全合成
> **Last Updated**: 2026-08-08

---

## 1. 架构概览

```
┌─────────────────────────────────────────────────┐
│                  AudioSystem                    │
│  (src/engine/audio_system.js — 单文件 ~1100行)   │
├─────────────────────────────────────────────────┤
│  Master Bus (masterGain: 0.8)                   │
│  ├─ SFX Bus   (sfxGain: 0.7)  → 50+ 合成音效    │
│  ├─ Music Bus (musicGain: 0.35) → 16种程序化BGM │
│  ├─ Ambience Bus (ambienceGain: 0.25) → 10+环境 │
│  └─ Reverb Send → 8种低通模拟混响               │
├─────────────────────────────────────────────────┤
│  自适应参数: CombatIntensity / StoryTension      │
│             PlayerMood / BossPhase / PlayerHealth │
│             → 驱动 LPF/Reverb/Gain 实时变化       │
└─────────────────────────────────────────────────┘
```

### 设计决策

| 决策 | 原因 |
|------|------|
| **100% Web Audio 合成** | 零外部依赖，无需 .mp3/.wav 文件，发行包体积 0 增加 |
| **BGM 程序化生成** | 振荡器 + 和弦琶音 + A/B 乐句交替，16 种风格实时合成 |
| **所有 SFX 合成** | 50+ 战斗/UI/环境/剧情音效，全部由三角波/锯齿波/噪声组合生成 |
| **单文件架构** | `audio_system.js` 自包含，其余文件只注入 1-2 行调用 |

---

## 2. 修改文件清单（共 19 个源文件）

### 核心引擎（6 个）

| 文件 | 改动概要 |
|------|---------|
| `src/engine/audio_system.js` | 完整音频引擎：50+ SFX、16 种 BGM、10+ 环境音、自适应参数、混响、Voice 管理、Tab 暂停 |
| `src/engine/battle_system.js` | startEncounter/userPotion/playerDefend/flee/enemyTurn/_enemySpecial/handleDeath/endBattle 注入 SFX + BGM |
| `src/engine/core.js` | init/newGame/loadGame/travelTo 初始化音频 + BGM/环境自动切换 |
| `src/engine/mood_system.js` | onBattleResult → AudioSys.setParam('playerMood', mood/100) |
| `src/engine/story_engine.js` | 关键 flag（牺牲/龙契/揭露）→ AudioSys.setParam('storyTension', 0.8) |
| `src/engine/achievement_system.js` | _showToast → 成就解锁音频 sfx_ui_achievement |
| `src/engine/vfx_system.js` | screenShake(intensity≥3) → sfx_special_earth 低频震动 |

### UI 层（7 个）

| 文件 | 改动概要 |
|------|---------|
| `src/ui/battle_ui.js` | render() 每帧推送 playerHealth+bossPhase；handleVictory/handleDeath/escape/_handleBossVictory 5 个出口恢复 BGM；_restoreBGM() 辅助 |
| `src/ui/town_ui.js` | show() 恢复城镇BGM+环境音+reset combatIntensity；_doRecruit/_doDismiss SFX |
| `src/ui/zone_ui.js` | enter/enterHidden 仅在遇敌时设置环境音（BGM 由 BattleSys 内部控制） |
| `src/ui/title_ui.js` | show/startNewGame/_loadSlot/returnToMenu BGM 管理；3 通道音量设置面板 |
| `src/ui/renderer.js` | setStory→对话翻页音效；setScene→混响联动（8 种场景类型映射） |
| `src/ui/save_ui.js` | saveSlot→sfx_ui_save；loadSlot→sfx_ui_load |
| `src/ui/shop_ui.js` | buyWeapon/buyArmor/buyPotion 失败时→error SFX；rest 时环境音静音→恢复 |
| `src/ui/goddess_ui.js` | bless→sfx_heal + 恢复城镇 BGM |

### 入口层（2 个）

| 文件 | 改动概要 |
|------|---------|
| `src/app.js` | GameAudio API 扩展（switchTownBGM/switchZoneBGM/switchAmbience/playBGM/setParam…）；bootstrap 恢复已保存音量 |
| `src/index.html` | 设置面板：SFX(0-100%) + 音乐(0-100%) + 环境(0-100%) 独立滑块，oninput 实时生效 |

---

## 3. SFX 音效索引（实际实现）

### 战斗核心
| 事件名 | 触发位置 | 合成方式 |
|--------|---------|---------|
| `sfx_attack_hit` | playerAttack() 非暴击 | 锯齿波下降+噪声 |
| `sfx_attack_crit` | playerAttack() 暴击 | 加倍音量+低频重击+回声 |
| `sfx_attack_miss` | playerAttack() 闪避 | 高频风声+划过空气 |
| `sfx_block` | playerDefend() | 方波碰撞+金属泛音+低频 |
| `sfx_potion_use` | usePotion() | 升C大调琶音+柔和噪声 |
| `sfx_flee` | flee() 成功 | 急促脚步→4连击渐远 |
| `sfx_flee_fail` | flee() 失败/BOSS | 噪声+低频闷击 |
| `sfx_enemy_attack` | enemyTurn() 普通 | 锯齿波+噪声 |
| `sfx_enemy_crit` | enemyTurn() 暴击 | 加倍+低频重击 |
| `sfx_player_hurt` | 玩家受伤 | 低频+噪声闷击 |
| `sfx_player_death` | 玩家死亡 | 噪声下降+心跳衰减（3拍→停止） |
| `sfx_death` | 敌人死亡 | 噪声衰减+低频 |
| `sfx_boss_death` | BOSS 死亡 | 长噪声+碎片音+低频地震 |

### 战斗状态
| 事件名 | 触发位置 |
|--------|---------|
| `sfx_encounter` | startEncounter() → 遇敌 |
| `sfx_victory` | handleVictory() → G4-C5-E5-G5-C6 号角 |
| `sfx_defeat` | handleDeath() → 下降 sweep+低频 |
| `sfx_levelup` | 升级 → C4-D4-G4-C5-E5-G5-C6 音阶 |

### 特殊攻击
| 事件名 | 对应敌人类型 |
|--------|-------------|
| `sfx_special_fire` | charge, fireBreath, shadowFlame, profaneLight |
| `sfx_special_shadow` | darkBolt, shadowCurse, shadowStep, shadowAmbush… |
| `sfx_special_void` | voidBolt, voidSlash, voidAnnihilate, riftSlash, voidLash |
| `sfx_special_dragon` | dragonEcho, dragonCataclysm, dragonJudgment |
| `sfx_special_lightning` | darkStorm, ancientWrath |
| `sfx_special_poison` | poisonDart, venomBite |
| `sfx_special_ice` | windGust, crystalShard |
| `sfx_special_earth` | boulderThrow, earthShatter, formationStrike, packTactics |

### 技能
| 事件名 | 技能 |
|--------|------|
| `sfx_skill` | 通用技能 |
| `sfx_skill_power_strike` | 强力一击（斩击+低频） |
| `sfx_skill_whirlwind_slash` | 旋风斩（3连斩击） |
| `sfx_skill_battle_cry` | 战斗怒吼（噪声+锯齿波） |
| `sfx_skill_last_stand` | 绝地反击（英雄之刃共鸣） |
| `sfx_skill_dragon_qi` | 龙气斩（斩击+龙啸） |
| `sfx_skill_dragon_breath` | 龙息斩（斩击+火焰） |
| `sfx_skill_blade_guard` | 剑阵守护（防御+3音泛音） |
| `sfx_skill_dawn_blade` | 黎明剑光（英雄之刃+C6泛音） |

### UI
| 事件名 | 用途 |
|--------|------|
| `sfx_ui_hover` | 按钮悬停 |
| `sfx_ui_confirm` | 按钮确认（880→1100Hz） |
| `sfx_ui_cancel` | 按钮取消（500→400Hz 下降） |
| `sfx_ui_menu_open` | 菜单/公会/学院/王宫打开 |
| `sfx_ui_menu_close` | 菜单关闭 |
| `sfx_ui_item_get` | 获得物品（C5-E5-G5） |
| `sfx_ui_gold_get` | 获得金币（5 枚随机高频） |
| `sfx_ui_achievement` | 成就解锁（号角 C3-E4-G4-C5） |
| `sfx_ui_save` | 存档（噪声+羽毛笔书写） |
| `sfx_ui_load` | 读档（书页翻动噪声） |
| `sfx_ui_warning` | 警告（600→400Hz 下降） |
| `sfx_ui_tab` | 对话翻页/界面切换 |

### 剧情/过场
| 事件名 | 用途 |
|--------|------|
| `sfx_sword_draw` | 拔剑（噪声+高亮音头） |
| `sfx_magic_burst` | 魔法爆发 |
| `sfx_stone_door` | 石门开启（低频隆隆） |
| `sfx_rift_expand` | 裂隙扩张（低频+虚空） |
| `sfx_hero_blade` | 英雄之刃共鸣 |

---

## 4. BGM 风格索引（16 种程序化风格）

| BGM Key | 场景 | 乐句 A（8音符） | B | 和弦 | 波形 |
|---------|------|-----------------|---|------|------|
| `bgm_title` | 标题画面 | heroic_mystery | - | Cmaj7→F→Cmaj7→G | triangle |
| `bgm_town_ashford` | 阿什福德村 | warm_village | 下行交替 | C→Em→C→G | triangle |
| `bgm_town_boulder` | 磐石镇 | lively_town | 上升交替 | C→Dm→C→Am | triangle |
| `bgm_town_luminara` | 辉石城 | majestic_city | 上升扩展 | F→G→F→Dm | triangle |
| `bgm_town_capital` | 王都 | grand_palace | 高八度交替 | Dm→Em→Dm→C | triangle |
| `bgm_zone_forest` | 低语森林/东部荒野 | mystery_forest | 下行回旋 | Dm→Em→Dm→Am | sine |
| `bgm_zone_cavern` | 暗影洞窟/王都地下 | dark_cave | 下行半音 | Em→F→Em→Dm | sine |
| `bgm_zone_mines` | 北矿山道/山麓古道 | industrial_tension | 上升 | Am→C→Am→G | square |
| `bgm_zone_plains` | 辉石平原/王都大道 | open_fields | 上升交替 | C→Dm→C→Am | triangle |
| `bgm_zone_ruins` | 古代遗迹/龙神殿 | ancient_ruins | 下行回旋 | Dm→Em→Dm→Am | sine |
| `bgm_zone_peak` | 龙脊峰 | epic_final | 上升+高八度 | F→G→F→Dm | triangle |
| `bgm_battle_normal` | 普通战斗 | battle_driven | 上升 | C→Dm→C→Am | sawtooth |
| `bgm_battle_boss` | BOSS 战斗 | boss_intense | 上升半音 | Em→F→Em→Dm | sawtooth |
| `bgm_battle_final` | 最终战·奈萨里奥 | final_battle | 高八度 | F→G→F→Dm | sawtooth |
| `bgm_story_sacrifice` | 牺牲/告别/战败 | piano_sad | 下行半音 | C→Dm→C→Am | triangle |
| `bgm_story_revelation` | 揭露真相 | tension_reveal | 下行+半音 | Am→C→Am→G | sine |

每首程序化 BGM 由以下层次组成：
- **主旋律**：A/B 乐句交替，人性化音高抖动 ±0.8%
- **泛音**：主旋律的 2 倍频叠加
- **和弦琶音**：每拍分解和弦（3 音琶音，16 分音符时值）
- **行走 Bass**：每和弦根音跟随旋律变化
- **Sub-Bass**：持续低音 + 100Hz LPF
- **Pad**：柔和正弦波和弦底色

---

## 5. 自适应音频参数

| 参数 | 范围 | 来源 | 音频效果 |
|------|------|------|---------|
| `combatIntensity` | 0–1 | BattleSys (遇敌/BOSS/结束) | 0→非战斗，0.7→普通战斗BGM，1.0→BOSS战BGM |
| `storyTension` | 0–1 | StoryEng (关键flag) | >0.5→混响发送 0.35，3秒自动复位 |
| `playerMood` | 0–1 | MoodSys (心情/100) | <0.3→音乐低通滤波 2000Hz 压暗 |
| `bossPhase` | 0–1 | BattleUI (1-HP%) | >0→音乐音量 boost 1+phase×0.3 |
| `playerHealth` | 0–1 | BattleUI (HP/MaxHP) | <0.3→低通滤波 600Hz+ 动态截止 + 音量微升 1.1x |

---

## 6. 音量设置与持久化

### 默认值
| 通道 | 默认值 | 存储 Key |
|------|--------|---------|
| SFX | 0.70 | `settings.sfxVolume` |
| Music | 0.35 | `settings.musicVolume` |
| Ambience | 0.25 | `settings.ambienceVolume` |

### 数据流
```
用户拖动滑块 → oninput → AudioSys.set{Sfx,Music,Ambience}Volume(v)
                                      ↓
                              _saveSettings() → SaveMgr.saveGlobal('settings', ...)
                                      ↓
            下次启动 → bootstrap → SaveMgr.loadGlobal('settings') → AudioSys.setXxxVolume()
            下次打开设置 → showSettings → 从 AudioSys.{sfx,music,ambience}Volume 初始化滑块值
```

---

## 7. 环境音与混响联动

### 场景→混响映射（renderer.js setScene）

| Scene Class | 触发场景 | 混响类型 | LPF 截止频率 |
|-------------|---------|---------|-------------|
| `town` | 城镇显示 | outdoor | 15000 Hz |
| `shop` | 商店/购买 | indoor | 5000 Hz |
| `inn` | 旅馆休息 | indoor | 5000 Hz |
| `boss` | BOSS 战 | cave | 1500 Hz |
| `battle` | 普通战斗 | hall | 3000 Hz |
| `cavern` | 洞穴/地下 | cave | 1500 Hz |
| `ruins` | 遗迹 | ruins | 1200 Hz |
| `peak` | 龙脊峰 | peak | 800 Hz |
| `academy/guild/palace/goddess` | 城镇服务 | hall | 3000 Hz |

### 环境音区域（audio_system.js playAmbience）

| Zone Key | Drone 基频 | 噪声 HPF | 特色调度 |
|----------|-----------|----------|---------|
| `ashford_village` | 120 Hz | 2000 Hz | 鸟鸣 |
| `boulder_town` | 110 Hz | 1800 Hz | 人声嘈杂+金属 |
| `luminara_city` | 105 Hz | 1600 Hz | 人声+钟声+水晶 |
| `capital` | 100 Hz | 1400 Hz | 人声+钟声 |
| `forest` | 80 Hz | 3000 Hz | 鸟鸣+微风+树叶沙沙 |
| `cavern` | 40 Hz | 500 Hz | 水滴 |
| `mines` | 50 Hz | 800 Hz | 金属+风 |
| `plains` | 90 Hz | 2500 Hz | 虫鸣+风 |
| `ruins` | 30 Hz | 400 Hz | 回声 |
| `underground` | 35 Hz | 300 Hz | 水滴+低频隆隆 |
| `peak` | 25 Hz | 200 Hz | 强风+低频隆隆 |

---

## 8. BGM 流转状态机（实际实现）

```
                    ┌──────────┐
       启动 ──────→│ 标题画面  │  bgm_title
                    └────┬─────┘
                   新游戏/继续
                         │
              ┌──────────▼──────────┐
              │   城镇 (TownUI.show)  │  bgm_town_{townKey}
              │   环境: {town}_town   │
              └───┬──────────┬───────┘
                  │ 进入区域  │ 旅行
                  ▼           ▼
           ┌──────────┐  ┌──────────┐
           │ 遇敌判断  │  │ 新城镇   │  bgm_town_{newTown}
           └────┬─────┘  └──────────┘
                │
         敌人存在？──否──→ 无操作（ZoneUI 只设环境音）
                │是
                ▼
         ┌──────────────┐
         │ startEncounter│
         │ BOSS?→bgm_boss│
         │ 普通→bgm_normal│
         └──────┬───────┘
                │战斗结束
          ┌─────┴─────┐
          ▼           ▼
    胜利/逃跑      战败
    _restoreBGM   bgm_story_sacrifice
    回到城镇       →女神像复活
    BGM            →TownUI.show 恢复
```

---

## 9. 性能特征

| 指标 | 数值 |
|------|------|
| 代码体积（audio_system.js） | ~1150 行 |
| 额外内存占用 | 0（无外部文件加载） |
| 最大并发 Voice | 32（SFX 池） |
| BGM 节点上限 | 60（自动 GC） |
| AudioContext 管理 | Tab 隐藏→suspend()，恢复→resume() |
| 浏览器兼容 | Chrome/Edge（需用户手势激活 AudioContext） |

---

## 10. 调试与扩展

### 控制台命令
```javascript
// 查看当前音频状态
AudioSys._params           // {combatIntensity, storyTension, playerMood, ...}
AudioSys._currentBgmKey    // 当前 BGM key
AudioSys._currentAmbienceKey // 当前环境音
AudioSys._activeVoices     // 当前活跃 Voice 数
AudioSys._bgmNodes.length  // BGM 节点数

// 手动测试
AudioSys.playSfx('sfx_attack_crit')
AudioSys.playBGM('bgm_battle_boss')
AudioSys.setParam('playerHealth', 0.1)  // 模拟低血量
AudioSys.setReverb('cave')
AudioSys.playComboSFX(5)   // combo 5 测试
```

### 扩展点
- **添加新 SFX**：在 `playSfx()` switch 中添加 `else if` 分支 + `_synthXxx()` 合成方法
- **添加新 BGM 风格**：在 `_startBgmGenerative` 的 `styleMap` 中添加 `phraseA/phraseB/chords` 定义
- **外部音频文件**：已有 `loadAudioFile()` 预留接口，加载失败自动回退合成
- **FMOD/Wwise 迁移**：GameAudio 接口层已抽象，替换 `audio_system.js` 即可

---

> **竣工状态**: 19 个源文件集成，25 个任务完成，5 个 Bug 修复。
> 全部音频内容为 Web Audio API 合成，零外部依赖，可直接发行。
