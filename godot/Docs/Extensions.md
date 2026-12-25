# 龙脊传说 · 模组与音轨

以下路径以 `DragonRidge.exe` 所在目录为起点。在 Godot 编辑器中运行时，起点为仓库的 `godot/` 目录。把文件放好后重启游戏，打开「设置 → 模组与音轨」核对生效的包、覆盖顺序和音轨。

## 从原版继续

1. 在标题按 **L** 打开「存档柜」，切换到「正常旅程」，按 **I** 选择「导入原版」。安装数据模组后，预览中会显示本次写入的档案标识。原档用到自定义物品或敌人时，请先安装相应模组。
2. 桌面版选择 Electron 用户目录的 `Saves/Slot_0/save.json` 至 `Saves/Slot_4/save.json`，或 `Saves/AutoSave/save.json`。Windows 可检查 `%APPDATA%\dragon-ridge-legend\Saves` 与 `%APPDATA%\龙脊传说\Saves`。主档损坏时可手动选择 `save.json.bak`。槽位旁的 `metadata.json` 只有摘要，不能用于接续。
3. 预览城镇、生命、等级、周次、队伍、考核、成就与转换说明。用左右键翻页，再按 **1 至 4** 选手动槽，确认写入。覆盖前会保留原手动档的 `.bak`。取消不会写入。此时自动档仍保持原样。
4. 在存档柜中读取刚导入的手动档。确认后，当前自动档先移入备份，旅程开始使用导入的进度，成就也在这时合入当前档案组。原版文件始终只读。

### 网页版

在原游戏网页的开发者工具控制台执行随包的 `ExportWebSave.js` 文件内容，源码在 `godot/Tools/`。根据当前存储位置选择其中一条命令，数字是槽号，0 为自动档。

```js
await exportDragonRidgeSave("indexedDB", 2)
await exportDragonRidgeSave("localStorage", 2)
```

文件只在浏览器本地生成。工具只读所选存储中的槽位和全局成就，不联网，找不到槽位时会报错。不要将存档上传到公开仓库。在存档柜选择下载的 JSON，即可按上面第 3 步操作。

### 转换范围

- **保留** 等级、经验、六维属性、金币、药水、装备、祝福、天赋、周历、剩余行动点、考核、课程成绩、居民关系、周互动次数、队伍、区域与已知战绩、剧情抉择、结局、游玩分钟数和最近 60 条日志。原版超过剧情等级 20 后仍有成长，导入旅程按原版延长曲线，最高 9,999 级。
- **成就与击杀** 桌面版按上述目录结构读取同一用户目录下的 `Global/achievements.json`。单独拷出的档案没有全局文件时会在预览说明。原版累计击杀按档案组取已导入的最大值。导入后的新增击杀按旅程分别记录，重复读档不会叠加。
- **接续位置** 未完成的开场从序章开始，一般进度回到原城镇，终战后可接续最终抉择或已达成的结局。沿用险境的分区倍率。原版未提供完整敌方战局和随机数状态，无法复现存档瞬间的交战、临时增益和冷却。技能、任务指引和生命上限会依当前数据重算，调整会在预览中列出。
- **队伍** 明确保存的名单优先。原版有独立的运行中队伍，写出的 `party` 可能为空，此时结合最近的加入、离开日志和招募标记推定，预览会提示。原档未提供足够记录时可在营地调整。未知装备、模组引用或无效数值会中止导入。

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

### 原版目录与新增条目

将随包的 `OriginalMod` 整个复制到 `Mods` 后重启。示例「林边的脚印」同时使用九张原版表，按原版约定省略版本和优先级。长老会提到灰狼，汉斯有新问候，任务名改为「林边的脚印」，低语森林会出现灰林幼狼。进武器铺翻到第二页可以购买白蜡木短枪、栎木护腕。单类货架可用左右键翻页。

- `files` 中的 `EnemyPoolConfig.json` 位于包内 `config/EnemyPoolConfig.json`，也支持 `GeneratedData_Story/QuestConfig.json` 这样的子路径和反斜杠。已有 Godot 包的 `config/...` 写法仍可用。没有 `config` 目录的平铺包以包根目录为起点。只使用清单确定的位置，缺文件会列出错误。图片放在同级 `assets` 目录。
- 扩展 `WeaponConfig`、`ArmorConfig` 时，指定唯一行 ID、装备 `key`、名称与描述键、价格、等阶和属性。把行 ID 放入商店池并在中文表提供词条。高于英雄之刃的武器也可使用，剧情需要时可以重新购买英雄之刃。
- 扩展 `EnemyTemplateConfig` 时列全名称、生命、攻防、经验、金币区间、已支持的特技、首领标记和简介。可选闪避率。用 `spriteKey` 指定已有敌人图，或提供 `assets/images/enemies/行ID.png`。必须把新敌人加入 `EnemyPoolConfig`。完整阵型支持一个前排和至多一个后排，按正整数相对权重抽取。剧情保底目标须单独保留在原区域，火蜥蜴由终战召唤。
- `LocalText_zh-CN` 允许新增被引用的词条。原版对话表、NPC 问候、任务名、剧情图的已映射文本键可以跨包引用。文件排列顺序不影响解析。`LocalText_en` 目前映射标题页的英文游戏名。`NpcSchedule` 可改艾琳娜在森林的相遇概率，沿用 `woods|random|0.3|cavern|always|peak|always` 结构。
- 原版独立 PNG 路径包括 `assets/images/enemies/forest_boar.png`、`npc/npc_hans.png`、`npc/npc_rio_t2.png`、`weapons/hero_blade.png`、`zones/woods.png` 和 `zones/ashford_card.png`。后五个示例同样从 `assets/images/` 起算。单边最大 4,096 像素。整张 Godot 图集仍放在 `assets/Art/`，按原分格与尺寸替换。
- 原版未启用 Lua 运行库。清单中的 `luaScripts` 只检查 `lua/` 下的文件并在「模组与音轨」列出，不执行 Lua、JavaScript 或网页标记。未映射字段的更改、任意剧情跳转、未知 ID、越界路径和无效数值会报错。不能由此扩展游戏逻辑。

### 清单和数据

每个直接子目录对应一个包。清单 `mod.manifest.json` 可填写非空字符串 `version`、整数 `priority` 和数组 `files`。未声明优先级时按原版的 0 排序。纯图像包可以省略 `files`。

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
- 已核对原版全部 39 张表、916 行。其中 621 行有可改字段，其余可在整表导出时按原值携带。源码 `godot/Data/Bindings.json` 中，`Tables.表名.行ID.Source` 是原始结构，`Fields` 列出可编辑的属性、类型和范围。只写需要改的字段。嵌套对象按原结构书写。除完整敌阵外，数组保持原长度与顺序。
- 例如在 `ActivityConfig.json` 中写入 `{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44"}}}` 并把文件列入清单，可把铁匠铺打工改为花 1 点行动赚 44 金。名称、数值和对话的可编辑范围以当前映射为准。
- 同包重复定义一行会报错。字体为简中子集，使用生僻字可在源码工程重新生成字库。
- 铁匠铺按 `ShopConfig.json` 中 `shop_blacksmith` 的 `weaponPool` 和 `armorPool` 排列货架。用竖线分隔表内 ID，例如 `"armorPool":"armor_3|armor_1"`。ID 必须存在且不重复。英雄之刃是剧情必需品，武器池须保留 `weapon_4`。日程休息用 `ActivityConfig.act_rest_inn.costGold`，过夜疗伤用 `InnConfig`。
- 图像在包内使用 `assets/Art/原文件名.png`，无需加入 `files`。文件名大小写与像素尺寸须与 `Bindings.json` 中的 `Art` 对应。例子是 `assets/Art/Dawn.png`，1672 × 941 像素。图集替换须保留分格。单张 PNG 上限 32 MiB。

| 用途 | 表名（文件后缀均为 .json） |
| --- | --- |
| 战斗、遭遇和技能 | EnemyConfig、EnemyTemplateConfig、EnemyPoolConfig、SkillConfig、SkillEffects |
| 主角与成长 | HeroConfig、LevelCurve、TitleConfig、GameParams |
| 地点与活动 | ZoneConfig、TownConfig、ActivityConfig、FatigueMoodConfig、InnConfig |
| 装备与补给 | WeaponConfig、ArmorConfig、ConsumableConfig、ShopConfig |
| 技能演出 | SkillCinematicConfig 的 `flash`（rgba）、`flashDuration`、`shake` 和 `freeze`，不允许更改视频路径 |
| 周历 | CalendarEvents 的 `trigger.year`、`month`、`week`、`totalWeeks`、`season`，沿用每条原有条件 |
| 叙事 | TownNarrative、LevelNarrative、DialogueConfig、QuestConfig |
| 事件图文本 | Scenario_Dream、Scenario_Elena、Scenario_Shop |
| 剧情图文本 | Story_Cavern、Story_Epilogue、Story_Forest、Story_Peak、Story_Prophecy |
| 人物、中文与奖励 | NpcConfig、NpcSchedule、NpcDialogue、LocalText_zh-CN、LocalText_en、AchievementConfig、AchievementReward |

### 更改剧情段落

- `LevelNarrative` 可替换第 3 到第 19 级的 `text` 和 `_completed.text`。第 2 级沿用开场对话，以 `LocalText_zh-CN` 的各条文本为准。
- `TownNarrative` 的四个城镇沿用原表的数组长度与排列，逐条修改 `text`，未动的项可写 `{}`。归乡段落 `_global_completed` 是字符串，`{townName}` 为阿什福德村。
- `LocalText_zh-CN` 支持已映射剧情台词和艾琳娜的两项回复。汉斯的四级台词同时出现在剧情和交友页，使用短文本限制。
- `Kind: passage` 的长文本最多 4096 字符。换行或 `<br>` 可另起一页，排版标签会被移除，过长的句子按标点分成不超过 88 字的页。保留说话者、剧情条件和下一段台词。

生效数据变更后，自动档、手动档和成就画廊一起切换到带标识的文件名。标识来自合并后数据的 SHA-256 前 16 个十六进制字符。未改动的新增元数据不参与旧模组的存档标识计算。只换图像或音轨，以及原值不变的表，继续使用原档。无需重命名存档。

## 试听与实时合成

标题画面按 **O**，或旅程中按 **Esc**，进入「模组与音轨」后按 **T**。按 **Tab** 切换分类，**← / →** 翻页，**1 至 8** 试听本页条目，**空格** 停止，**回车** 重听，**Esc** 返回。试听会单独播放所选的声音，返回时重新启动原场景的音轨。不会写入旅程存档。右侧显示声音标识、来源、当前通道音量和主总线的实时峰值。试听遵守静音和通道音量。

| 分类 | 试听内容 |
| --- | --- |
| 配乐 | 17 个入口，共 16 套原版参数。地下和洞窟共用一套，矿山另有独立音色 |
| 环境 | 22 种分区。底音、风、雨和随机鸟鸣、滴水、虫声、蟋蟀、夜枭按原版分布 |
| 音效 | 76 种战斗、事件、状态、奖励和界面声音 |
| 战技与警报 | 8 种特定战技、2 种状态、心跳和警报 |
| 对话 | 根据原版 23 个名字或称谓选择 8 种提示音。没有人声录音 |
| 连击 | 13 档连续暴击和 9 档中断。可试听所有档位，实战连击至少 3 次才有中断声 |

游戏直接运行 C# 合成器。原版的振荡器、包络、音高变化、滤波、环境循环、随机间隔和延迟回声按采样时钟调度。故事配乐的主旋律走完 32 步，持续音保留到换景。连击提示按实际连续暴击数变化，战斗加成仍有自己的上限。普通音效每 300 毫秒最多接收 32 次请求。声音随机数独立于战斗和掉落。

## 配置自己的音轨

未安装外部包时即可使用全部内置声音。可以用自己的音频覆盖单个键。只配置你有权使用的音频。游戏不会联网下载。

Windows 包的 `ShortSounds` 包含早期 Godot 试玩版的四段录音和清单。要启用这组点击、挥剑、命中和胜利提示，复制该目录为程序旁的 `Soundtrack`。源码版的对应目录为 `Sound`。如果已经装有音轨包，只合并所需的清单行和文件，保留自己的其他设置。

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

- 支持 Ogg Vorbis、MP3、WAV。单文件上限 64 MiB。清单必须至少有一项。没有指定的键继续使用内置合成器。已指定但缺失或无法解码的文件会使启动失败。
- 背景音乐和环境声分别循环。更换场景用 0.8 秒淡入淡出。进入商店时可以保留村庄旋律，只把环境声切到街市。剩余行动点不超过 2 时使用夜晚分区，有雨声的地点在雨周优先用雨声。
- 外部配乐和环境声分别循环。更换场景用 0.8 秒淡入淡出。进入商店时保留城镇旋律，只把环境声切到街市。
- 「险境」和原版导入的旅程按原版季节切换环境，春季使用雨声，秋冬使用夜声，夏季用白天的声音。「旅途」在剩余行动点不超过 2 时用夜声，雨周优先用雨声。只有下表列有对应分区的地点才会切换。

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
| 北矿山道、山麓古道 | bgm_zone_mines | 北矿山道用 mines，山麓古道用 plains、plains_night、plains_rain |
| 平原、王都大道 | bgm_zone_plains | plains、plains_night、plains_rain |
| 遗迹、神殿 | bgm_zone_ruins | ruins |
| 王都地下 | bgm_zone_underground | underground |
| 龙脊峰 | bgm_zone_peak | peak |
| 女神殿、梦境、剧情 | bgm_story_revelation | goddess_sanctum、ruins（梦境） |
| 普通战、首领战、终战 | bgm_battle_normal、bgm_battle_boss、bgm_battle_final | — |
| 牺牲与终局 | bgm_story_sacrifice | — |

### 单次音效

音效不循环。可为多个键指定同一文件。即使用作循环环境声，也不会改变它作为短音效时的播放方式。播放成就提示时，音乐会在 50 毫秒内降至一半，约 1.7 秒后恢复，环境声不受影响。

| 触发位置 | 可用键 |
| --- | --- |
| 界面 | sfx_menu、sfx_ui_hover、sfx_ui_cancel、sfx_ui_confirm、sfx_ui_load、sfx_ui_save、sfx_ui_menu_close、sfx_ui_menu_open、sfx_ui_tab、sfx_ui_warning、sfx_error、sfx_title_start |
| 旅途 | sfx_rare_drop、sfx_campfire、sfx_blessing_fade、sfx_zone_discovery、sfx_secret_found、sfx_travel_whoosh、sfx_hero_blade、sfx_stone_door、sfx_rift_expand、sfx_quest_complete、sfx_ui_achievement、sfx_ui_gold_get、sfx_ui_item_get、sfx_equip_get、sfx_party_join、sfx_skill_learn、sfx_levelup |
| 交战 | sfx_encounter、sfx_battle_intro、sfx_sword_draw、sfx_attack_hit、sfx_attack_crit、sfx_attack_miss、sfx_first_blood、sfx_crit、sfx_combo、sfx_combo_break、sfx_slash、sfx_hit、sfx_skill、sfx_magic_burst、sfx_block、sfx_defend、sfx_flee、sfx_flee_fail、sfx_heal、sfx_potion_use、sfx_shield_break |
| 敌方 | sfx_enemy_attack、sfx_enemy_crit、sfx_dragon_roar、sfx_player_hurt、sfx_special_earth、sfx_special_dragon、sfx_special_fire、sfx_special_heal、sfx_special_ice、sfx_special_lightning、sfx_special_poison、sfx_special_shadow、sfx_special_void |
| 状态 | sfx_status_stun、sfx_status_poison、sfx_status_bleed、sfx_status_burn、sfx_status_buff、sfx_tick_poison、sfx_tick_burn、sfx_tick_bleed |
| 结算 | sfx_victory、sfx_boss_victory、sfx_defeat、sfx_death、sfx_boss_death、sfx_player_death、sfx_enemy_death |
| 特定战技 | sfx_skill_power_strike、sfx_skill_whirlwind_slash、sfx_skill_battle_cry、sfx_skill_last_stand |
| 原版预留战技 | sfx_skill_dragon_qi、sfx_skill_dragon_breath、sfx_skill_blade_guard、sfx_skill_dawn_blade |
| 对话 | voice_elder、voice_male、voice_female、voice_young、voice_girl、voice_monster、voice_dragon、voice_divine |

战斗生命低于 30% 时重复播放双拍心跳 `heartbeat`，间隔随生命比例变化。低于 15% 时再按原版的 1 至 1.5 秒间隔触发 `critical_alarm`。每个键只需提供一声。恢复生命、离开战斗或静音后相应提示停止。自定义 `sfx_combo` 或 `sfx_combo_break` 时，分别接管递进或中断的全部档位。试听页里的 `combo_1` 等是档位标识，不能直接写进清单。

配乐与环境声使用各自的 Godot 音频总线。低生命或低心情时配乐减弱高频，首领生命下降时配乐渐强。室内、洞窟、遗迹和峰顶会改变环境声滤波，黑暗值过半时再衰减高频。音量和音轨清单不会被改写。

特定战技依次对应强力一击、旋风斩、战斗怒吼、绝地反击。原版另有四种仅在音效库中定义的招式，保留其试听与音轨替换入口，不改变可学习技能。键名区分大小写，只接受上方列出的清单键。敌方特殊攻击按 38 个能力标识映射，血肉缝合使用 `sfx_special_heal`。

## 出现错误时

JSON 使用 UTF-8，每个文件上限 8 MiB，禁止重复键。路径只允许指向对应目录内的真实文件，禁止绝对路径、空路径段、`..`、目录联接和符号链接。出错后根据提示检查文件，完整日志在 `%APPDATA%\DragonRidgeLegend.Godot\logs\godot.log`。

要明确停用全部外部包，在程序目录的 PowerShell 中执行以下命令。

```powershell
.\DragonRidge.exe -- --safe-mode
```

安全模式使用内置数据及其对应档案。设置文件和存档仍会按原有规则校验。退出后正常启动即恢复外部包读取。
