# 龙脊传说 · 模组与音轨

以下路径以 `DragonRidge.exe` 所在目录为起点。在 Godot 编辑器中运行时，起点为仓库的 `godot/` 目录。把文件放好后重启游戏，打开「设置 → 模组与音轨」核对生效的包、覆盖顺序和音轨。

## 试用随包示例

1. 退出游戏，在程序旁新建 `Mods` 文件夹。
2. 把随包的 `ExampleMod` 整个复制进去。源码版的示例在 `Docs/ExampleMod`。
3. 启动游戏。标题下方会出现「模组进度」和 16 位标识。进入低语森林，遇到暗影野猪时可看到 36 点生命。基础金币掉落为 22 至 28。
4. 退出后把 `ExampleMod` 移出 `Mods` 即可停用。重新载入同一组生效数据可继续相应的旅程。

```text
DragonRidge.exe
Mods/
  ExampleMod/
    mod.manifest.json
    config/
      EnemyTemplateConfig.json
```

### 清单和数据

每个直接子目录对应一个包。清单 `mod.manifest.json` 需要非空字符串 `version`、整数 `priority` 和数组 `files`。路径相对该包。纯图像包填写空数组。

```json
{
  "name": "林中试炼",
  "version": "1.0",
  "priority": 10,
  "files": ["config/EnemyTemplateConfig.json"]
}
```

表文件按原版行 ID 组织。下例只改野猪的两个属性，其余数值取内置行的值。

```json
{
  "forest_boar": {
    "hp": 36,
    "gold": [22, 28]
  }
}
```

- 优先级小的先加载。同一优先级按包目录名的序号顺序（Ordinal）加载。不同包改同一行时，最后一包的改动独占该行，前一包对该行其他字段的修改也会撤销。界面会列出覆盖关系。
- 目前映射 25 张表、530 行。源码 `godot/Data/Bindings.json` 中，`Tables.表名.行ID.Source` 是原始结构，`Fields` 列出可编辑的属性、类型和范围。只写需要改的字段。嵌套对象仍按原结构书写，数组需要保持原长度与顺序。
- 例如在 `ActivityConfig.json` 中写入 `{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44"}}}` 并把文件列入清单，可把铁匠铺打工改为花 1 点行动赚 44 金。名称、数值和对话的可编辑范围以当前映射为准。
- 仅支持映射过的现有记录。新增敌种、改变剧情图或数组结构、修改固定字段、同包重复定义一行、执行 Lua 和 JavaScript 均不受支持。字体为简中子集，使用生僻字可在源码工程重新生成字库。
- 铁匠铺按 `ShopConfig.json` 中 `shop_blacksmith` 的 `weaponPool` 和 `armorPool` 排列货架。用竖线分隔表内 ID，例如 `"armorPool":"armor_3|armor_1"`。ID 必须存在且不重复。英雄之刃是剧情必需品，武器池须保留 `weapon_4` 且其攻击加成须高于其余武器。日程休息用 `ActivityConfig.act_rest_inn.costGold`，过夜疗伤用 `InnConfig`。
- 图像在包内使用 `assets/Art/原文件名.png`，无需加入 `files`。文件名大小写与像素尺寸须与 `Bindings.json` 中的 `Art` 对应。例子是 `assets/Art/Dawn.png`，1672 × 941 像素。图集替换须保留分格。单张 PNG 上限 32 MiB。

| 用途 | 表名（文件后缀均为 .json） |
| --- | --- |
| 战斗、遭遇和技能 | EnemyTemplateConfig、EnemyPoolConfig、SkillConfig、SkillEffects |
| 主角与成长 | HeroConfig、LevelCurve、TitleConfig、GameParams |
| 地点与活动 | ZoneConfig、TownConfig、ActivityConfig、FatigueMoodConfig、InnConfig |
| 装备与补给 | WeaponConfig、ArmorConfig、ConsumableConfig、ShopConfig |
| 技能演出 | SkillCinematicConfig 的 `flashDuration`、`shake` 和 `freeze`，不允许更改视频路径 |
| 周历 | CalendarEvents 的 `trigger.year`、`month`、`week`、`totalWeeks`、`season`，沿用每条原有条件 |
| 叙事 | TownNarrative、LevelNarrative |
| 人物、中文与奖励 | NpcConfig、LocalText_zh-CN、AchievementConfig、AchievementReward |

### 更改剧情段落

- `LevelNarrative` 可替换第 3 到第 19 级的 `text` 和 `_completed.text`。第 2 级沿用开场对话，以 `LocalText_zh-CN` 的各条文本为准。
- `TownNarrative` 的四个城镇沿用原表的数组长度与排列，逐条修改 `text`，未动的项可写 `{}`。归乡段落 `_global_completed` 是字符串，`{townName}` 为阿什福德村。
- `LocalText_zh-CN` 支持已映射剧情台词和艾琳娜的两项回复。汉斯的四级台词同时出现在剧情和交友页，使用短文本限制。
- `Kind: passage` 的长文本最多 4096 字符。换行或 `<br>` 可另起一页，排版标签会被移除，过长的句子按标点分成不超过 88 字的页。保留说话者、剧情条件和下一段台词。

生效数据变更后，自动档、手动档和成就画廊一起切换到带标识的文件名。标识来自合并后数据的 SHA-256 前 16 个十六进制字符。只换图像或音轨，以及原值不变的表，继续使用原档。无需重命名存档。

## 配置自己的音轨

游戏内置点击、挥剑、命中和结算四种音效。可以为音乐、环境声和 76 种短音效指定本地文件。只配置你有权使用的音频。游戏不会联网下载。无需音乐包时，保持程序旁没有 `Soundtrack` 目录即可。

在程序旁新建 `Soundtrack`，把音频复制进去并编写 `Soundtrack/manifest.json`。示例中的路径均相对该目录，请换成你的实际文件名，只保留已有文件的行。

```json
{
  "bgm_town_ashford": "music/village.ogg",
  "ashford_village": "air/day.wav",
  "ashford_village_rain": "air/rain.mp3",
  "bgm_battle_normal": "music/encounter.ogg",
  "sfx_defend": "action/defend.wav",
  "sfx_ui_achievement": "menu/achievement.ogg"
}
```

- 支持 Ogg Vorbis、MP3、WAV。单文件上限 64 MiB。清单必须至少有一项。没有指定的场景保持安静。已指定但缺失或无法解码的文件会使启动失败。
- 背景音乐和环境声分别循环。更换场景用 0.8 秒淡入淡出。进入商店时可以保留村庄旋律，只把环境声切到街市。剩余行动点不超过 2 时使用夜晚分区，有雨声的地点在雨周优先用雨声。
- 在设置中按通道调节音效、音乐、环境声，每次改变 5%。静音保留三条音量设置。F11 切换全屏，还可在设置中循环选择当前显示器容得下的窗口尺寸。

| 场景 | 音乐键 | 环境声键 |
| --- | --- | --- |
| 标题 | bgm_title | — |
| 阿什福德村 | bgm_town_ashford | ashford_village、ashford_village_night、ashford_village_rain |
| 磐石镇 | bgm_town_boulder | boulder_town、boulder_town_night |
| 辉石城 | bgm_town_luminara | luminara_city、luminara_city_night |
| 王都 | bgm_town_capital | capital、capital_night |
| 铁匠铺、公会、王宫 | 所在城镇音乐 | city |
| 森林、东部荒野 | bgm_zone_forest | forest、forest_night、forest_rain |
| 暗影洞窟 | bgm_zone_cavern | cavern |
| 矿山、山麓 | bgm_zone_mines | mines |
| 平原、王都大道 | bgm_zone_plains | plains、plains_night、plains_rain |
| 遗迹、神殿 | bgm_zone_ruins | ruins |
| 王都地下 | bgm_zone_underground | underground |
| 龙脊峰 | bgm_zone_peak | peak |
| 女神殿、梦境、剧情 | bgm_story_revelation | goddess_sanctum、ruins（梦境） |
| 普通战、首领战、终战 | bgm_battle_normal、bgm_battle_boss、bgm_battle_final | — |
| 牺牲与终局 | bgm_story_sacrifice | — |

### 单次音效

音效不循环。可为多个键指定同一文件，即使用它作循环环境声也不会改变短音效的播放方式。清单中指定 `sfx_ui_confirm`、`sfx_slash`、`sfx_hit` 或 `sfx_victory` 会替换对应的内置音效。其余键需配置才有声音。播放成就提示时，音乐会在 50 毫秒内降至一半，约 1.7 秒后恢复，环境声不受影响。

| 触发位置 | 可用键 |
| --- | --- |
| 界面 | sfx_menu、sfx_ui_hover、sfx_ui_cancel、sfx_ui_confirm、sfx_ui_load、sfx_ui_save、sfx_ui_menu_close、sfx_ui_menu_open、sfx_ui_tab、sfx_ui_warning、sfx_error、sfx_title_start |
| 旅途 | sfx_rare_drop、sfx_campfire、sfx_blessing_fade、sfx_zone_discovery、sfx_secret_found、sfx_travel_whoosh、sfx_hero_blade、sfx_stone_door、sfx_rift_expand、sfx_quest_complete、sfx_ui_achievement、sfx_ui_gold_get、sfx_ui_item_get、sfx_equip_get、sfx_party_join、sfx_skill_learn、sfx_levelup |
| 交战 | sfx_encounter、sfx_battle_intro、sfx_sword_draw、sfx_attack_hit、sfx_attack_crit、sfx_attack_miss、sfx_first_blood、sfx_crit、sfx_combo、sfx_combo_break、sfx_slash、sfx_hit、sfx_skill、sfx_magic_burst、sfx_block、sfx_defend、sfx_flee、sfx_flee_fail、sfx_heal、sfx_potion_use、sfx_shield_break |
| 敌方 | sfx_enemy_attack、sfx_enemy_crit、sfx_dragon_roar、sfx_player_hurt、sfx_special_earth、sfx_special_dragon、sfx_special_fire、sfx_special_heal、sfx_special_ice、sfx_special_lightning、sfx_special_poison、sfx_special_shadow、sfx_special_void |
| 状态 | sfx_status_stun、sfx_status_poison、sfx_status_bleed、sfx_tick_poison、sfx_tick_burn、sfx_tick_bleed |
| 结算 | sfx_victory、sfx_boss_victory、sfx_defeat、sfx_death、sfx_boss_death、sfx_player_death、sfx_enemy_death |

另有两个可选的单次警示键。战斗生命低于 30% 时按生命比例重复播放 `heartbeat`，低于 15% 时再重复播放 `critical_alarm`。各提供一声短提示即可，间隔随生命比例变化。恢复生命、离开战斗或静音会停止相应提示。无音频包时，生命条仍会变色并给出文字提醒。

配乐与环境声使用各自的 Godot 音频总线。低生命或低心情时配乐减弱高频，首领生命下降时配乐渐强。室内、洞窟、遗迹和峰顶会改变环境声滤波，黑暗值过半时再衰减高频。音量和音轨清单不会被改写。

键名以原版 `audio_system.js` 的固定名称和 `status_effects.js` 实际使用的三项为准。战斗中的特殊攻击按 38 个能力标识映射，血肉缝合使用 `sfx_special_heal`。部分引擎预留键也有了触发点，例如古代龙神殿首次进入时的石门、王都地下的裂隙和获得英雄之刃时的提示。没有移入 Web Audio 合成器，也不读取任意 `sfx_skill_*` 后缀。

## 出现错误时

JSON 使用 UTF-8，每个文件上限 8 MiB，禁止重复键。路径只允许指向对应目录内的真实文件，禁止绝对路径、空路径段、`..`、目录联接和符号链接。出错后根据提示检查文件，完整日志在 `%APPDATA%\DragonRidgeLegend.Godot\logs\godot.log`。

要明确停用全部外部包，在程序目录的 PowerShell 中执行以下命令。

```powershell
.\DragonRidge.exe -- --safe-mode
```

安全模式使用内置数据及其对应档案。设置文件和存档仍会按原有规则校验。退出后正常启动即恢复外部包读取。
