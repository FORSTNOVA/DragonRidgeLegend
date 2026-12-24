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
- 目前映射 20 张表、455 行。源码 `godot/Data/Bindings.json` 中，`Tables.表名.行ID.Source` 是原始结构，`Fields` 列出可编辑的属性、类型和范围。只写需要改的字段。嵌套对象仍按原结构书写，数组需要保持原长度与顺序。
- 例如在 `ActivityConfig.json` 中写入 `{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44"}}}` 并把文件列入清单，可把铁匠铺打工改为花 1 点行动赚 44 金。名称、数值和对话的可编辑范围以当前映射为准。
- 仅支持映射过的现有记录。新增敌种、改变剧情图或数组结构、修改固定字段、同包重复定义一行、执行 Lua 和 JavaScript 均不受支持。字体为简中子集，使用生僻字可在源码工程重新生成字库。
- 图像在包内使用 `assets/Art/原文件名.png`，无需加入 `files`。文件名大小写与像素尺寸须与 `Bindings.json` 中的 `Art` 对应。例子是 `assets/Art/Dawn.png`，1672 × 941 像素。图集替换须保留分格。单张 PNG 上限 32 MiB。

| 用途 | 表名（文件后缀均为 .json） |
| --- | --- |
| 战斗、遭遇和技能 | EnemyTemplateConfig、EnemyPoolConfig、SkillConfig、SkillEffects |
| 主角与成长 | HeroConfig、LevelCurve、TitleConfig、GameParams |
| 地点与活动 | ZoneConfig、TownConfig、ActivityConfig、FatigueMoodConfig、InnConfig |
| 装备与补给 | WeaponConfig、ArmorConfig、ConsumableConfig |
| 人物、中文与奖励 | NpcConfig、LocalText_zh-CN、AchievementConfig、AchievementReward |

生效数据变更后，自动档、手动档和成就画廊一起切换到带标识的文件名。标识来自合并后数据的 SHA-256 前 16 个十六进制字符。只换图像或音轨，以及原值不变的表，继续使用原档。无需重命名存档。

## 配置自己的音轨

游戏内置点击、挥剑、命中和结算四种音效。音乐与环境声可分别配置本地文件。只配置你有权使用的音频。游戏不会联网下载。无需音乐包时，保持程序旁没有 `Soundtrack` 目录即可。

在程序旁新建 `Soundtrack`，把音频复制进去并编写 `Soundtrack/manifest.json`。示例中的路径均相对该目录，请换成你的实际文件名，只保留已有文件的行。

```json
{
  "bgm_town_ashford": "music/village.ogg",
  "ashford_village": "air/day.wav",
  "ashford_village_rain": "air/rain.mp3",
  "bgm_battle_normal": "music/encounter.ogg"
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

## 出现错误时

JSON 使用 UTF-8，每个文件上限 8 MiB，禁止重复键。路径只允许指向对应目录内的真实文件，禁止绝对路径、空路径段、`..`、目录联接和符号链接。出错后根据提示检查文件，完整日志在 `%APPDATA%\DragonRidgeLegend.Godot\logs\godot.log`。

要明确停用全部外部包，在程序目录的 PowerShell 中执行以下命令。

```powershell
.\DragonRidge.exe -- --safe-mode
```

安全模式使用内置数据及其对应档案。设置文件和存档仍会按原有规则校验。退出后正常启动即恢复外部包读取。
