# 龙脊传说 · 模组与音轨

以下路径以 `DragonRidge.exe` 所在目录为起点。在 Godot 编辑器中运行时，起点为仓库的 `godot/` 目录。把文件放好后重启游戏，打开「设置 → 模组与音轨」核对生效的包、覆盖顺序和音轨。

[English quick start](QuickStart.en.md) · [星灯窗口与异步原生插件](Lantern.md) · [Electron 原生扩展](Anvil.md) · [JavaScript、原生插件与特殊首领](CinderMod.md) · [Lua、自定义主线与首领](TideMod.md) · [剧情图与战技参考](StorySkills.md) · [最小可玩模组](StorySkills.md#最小可玩包)

## 从原版继续

导入对应内置主线。启用 `mainStory` 后，请先移出自定义主线包并重启。仅添加战技、脚本、原生插件或首领机制的包可以继续使用原版导入。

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
- **接续位置** 未完成的开场从序章开始，一般进度回到原城镇，终战后可接续最终抉择或已达成的结局。沿用险境的分区倍率。原版未提供完整敌方战局和随机数状态，无法复现存档瞬间的交战、临时增益和冷却。原版技能、任务指引和生命上限会依当前数据重算，调整会在预览中列出。已安装模组的主动战技、强化与被动按原版 hero.skills 和 hero.passives 中的 ID 保留。缺包、重复 ID 或分类冲突会在预览时报错。
- **队伍** 明确保存的名单优先。原版有独立的运行中队伍，写出的 `party` 可能为空，此时结合最近的加入、离开日志和招募标记推定，预览会提示。原档未提供足够记录时可在营地调整。未知装备、模组引用或无效数值会中止导入。
- **扩展进度** 安装同一套表后可接续新城镇、居民关系、自定义课程、任务、剧情标记、成就及区域讨伐。原版的 `storyState._zoneClearedEnemies` 会按区域核对敌种。原版任务只存名称与说明。两者与剧情指令发放的模组任务唯一匹配时会恢复指引，原目标也会保存在任务册末页。同一种敌人出现在多处时，缺少位置的旧战绩仍计入图鉴，需要在相应地点重新讨伐才能算作该地全清。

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

### 潮钟之誓

把 [CinderMod](CinderMod/mod.manifest.json) 复制到 `Mods`，新建「旅途」可体验三种特殊首领和四个结局。可选的 [ForgePlugin](ForgePlugin/mod.manifest.json) 提供原生事件示例。详见[余烬铸坊指南](CinderMod.md)。一次只启用一套自定义主线。

将 [TideMod](TideMod/mod.manifest.json) 整包复制到 `Mods`，重启后新建「旅途」。第一项承诺会改变森林守钟人的招式和结局。战斗按 **B** 查看阶段表。这个主线包从开局到三个结局都由模组定义，使用独立存档。可分别启用 [Lua 事件](TideMod.md#lua-54)、[主线图](TideMod.md#自定义主线) 或 [首领行动表](TideMod.md#bossconfigjson)。

### 渡灯人

将 [BeaconMod](BeaconMod/mod.manifest.json) 复制到 `Mods` 下。在村里按 **J → M → 1**，剧情战斗按 **4 → X**。标题或暂停菜单按 **F2** 切换英文。两条路线的奖励、升级门槛、接续内置剧情的方法和字段表见 [剧情与战技指南](StorySkills.md)。

### 林间列阵

把随包的 `PatrolMod` 整个复制到 `Mods`，形成 `Mods/PatrolMod/mod.manifest.json`。建议单独启用这个示例，避免其他包覆盖同一行。它使用 26 张原版表。重启后新建「旅途」，从 3 级开始。

- 在村里按 **F**，翻页找到向导伊莉丝，按 **N** 看近况。按 **D → 3** 查看新增工作，左右翻页，**Tab** 切回常规活动。按 **J → Q** 读任务「林中追迹」，按回车沿线索查看下一项任务。
- 首次进低语森林，读完新插入的简报。两只暗影史莱姆在前，野猪和斥候在后。按 **1** 选择普攻目标，**Esc** 可取消。按 **4** 选提前学会的破甲战技，尝试攻击后排。每名敌人的生命和异常状态分别保存。
- 从村里打开远行地图，按 **→** 翻到第四条路线「灯火坡」，或按 **PgDn** 看第五座城镇「雾松驿站」。进入驿站后按 **D → 1 → 1** 预览「雾中巡灯」。取消不收费，确认出发花 3 行动、1 耐心和 4 金。可在初探古道的剧情中保存并接续。击败野猪后，布拉姆会和你一起换灯芯。读完这段对白，手记才会接到「灯火归途」。
- 打开「设置 → 模组与音轨」，按 **G** 看「冒险词典」。可按分类、键名、中英文内容查找词条，也可单看发生变化的条目。按 **PgUp / PgDn** 翻页。词典保留双语对照。切换语言时，未提供英文的模组文字保留原文。

### 原版目录与新增条目

将随包的 `OriginalMod` 整个复制到 `Mods` 后重启。示例「林边的脚印」同时使用十张原版表，包含配对的中英文词条，按原版约定省略版本和优先级。长老会提到灰狼，汉斯有新问候，任务名改为「林边的脚印」，低语森林会出现灰林幼狼。进武器铺翻到第二页可以购买白蜡木短枪、栎木护腕。单类货架可用左右键翻页。

- `files` 中的 `EnemyPoolConfig.json` 位于包内 `config/EnemyPoolConfig.json`，也支持 `GeneratedData_Story/QuestConfig.json` 这样的子路径和反斜杠。已有 Godot 包的 `config/...` 写法仍可用。没有 `config` 目录的平铺包以包根目录为起点。只使用清单确定的位置，缺文件会列出错误。图片放在同级 `assets` 目录。
- 扩展 `WeaponConfig`、`ArmorConfig` 时，指定唯一行 ID、装备 `key`、名称与描述键、价格、等阶和属性。把行 ID 放入商店池并在中文表提供词条。高于英雄之刃的武器也可使用，剧情需要时可以重新购买英雄之刃。
- 扩展 `EnemyTemplateConfig` 时列全名称、生命、攻防、经验、金币区间、已支持的特技、首领标记和简介。可选闪避率。用 `spriteKey` 指定已有敌人图，或提供 `assets/images/enemies/行ID.png`。把新敌人加入 `EnemyPoolConfig` 的阵型。攻击类型可用 `melee`、`ranged` 或 `magic`。
- 中文和英文词条可以跨包引用，按最终生效的键解析。新增的 `LocalText_zh-CN` 词条要有数据行引用，`LocalText_en` 需要同键的中文原文。只提供中文时也可以在词典中查到。
- 仅安装信任的脚本和插件。`luaScripts` 与 `jsScripts` 分别从 `lua/` 和 `js/` 读取源码。普通脚本没有浏览器或开放式 Node 加载器。`nativePlugins` 从 `native/` 加载 Windows x64 DLL 或 Electron `.node`。`nodeModules` 按别名向同包 JS 提供已有的 `.node` 库。原生代码必须逐次授权，拥有当前用户权限。详见[星砧指南](Anvil.md)。声明 `electronPages` 后，可通过同包 JS 在独立窗口载入逐项授权的 HTML，读取 `assets/web/` 下的 PNG，详见[星灯指南](Lantern.md)。剧情文本中的网页标记不会执行。未映射字段的更改、未知 ID、越界路径和无效数值会报错。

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

- 优先级小的先加载。同一优先级按包目录名的序号顺序（Ordinal）加载。同一包内按 `files` 顺序处理。多个文件修改同一行时，最后一个文件独占该行，未提到的字段取内置原值。界面会列出覆盖关系。被覆盖的配置也须合法。
- 已核对原版全部 39 张表、916 行。其中 914 行有可改字段，另两行是注释。源码 `godot/Data/Bindings.json` 中，`Tables.表名.行ID.Source` 是原始结构，`Fields` 列出映射及约束。只写需要改的字段。嵌套对象按原结构书写。阵型、城镇、见闻与剧情图等结构的额外约束见下文。
- 例如在 `ActivityConfig.json` 中写入 `{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44"}}}` 并把文件列入清单，可把铁匠铺打工改为花 1 点行动赚 44 金。名称、数值和对话的可编辑范围以当前映射为准。
- 随包宋体和黑体包含 U+4E00 到 U+9FEF 的汉字及游戏用字。生僻字和其他文字可能需要在源码工程重建字体。表中的装饰图标不作为 Godot 的字体或图片资源。
- 铁匠铺按 `ShopConfig.json` 中 `shop_blacksmith` 的 `weaponPool` 和 `armorPool` 排列货架。用竖线分隔表内 ID，例如 `"armorPool":"armor_3|armor_1"`。ID 必须存在且不重复。英雄之刃是剧情必需品，武器池须保留 `weapon_4`。日程休息用 `ActivityConfig.act_rest_inn.costGold`，过夜疗伤用 `InnConfig`。
- 图像在包内使用 `assets/Art/原文件名.png`，无需加入 `files`。文件名大小写与像素尺寸须与 `Bindings.json` 中的 `Art` 对应。例子是 `assets/Art/Dawn.png`，1672 × 941 像素。图集替换须保留分格。单张 PNG 上限 32 MiB。

| 用途 | 表名（文件后缀均为 .json） |
| --- | --- |
| 战斗、遭遇和技能 | EnemyConfig、EnemyTemplateConfig、EnemyPoolConfig、SkillConfig、SkillEffects |
| 主角与成长 | HeroConfig、LevelCurve、TitleConfig、GameParams |
| 地点与活动 | ZoneConfig、TownConfig、ActivityConfig、FatigueMoodConfig、InnConfig |
| 装备与补给 | WeaponConfig、ArmorConfig、ConsumableConfig、ShopConfig |
| 技能演出 | SkillCinematicConfig 的 `flash`（rgba）、`flashDuration`、`shake`、`freeze`、`file` 与 `muted` |
| 周历 | CalendarEvents 的日期、季节、概率与剧情条件 |
| 叙事 | TownNarrative、LevelNarrative、DialogueConfig、QuestConfig |
| 事件图 | Scenario_Dream、Scenario_Elena、Scenario_Shop |
| 剧情图 | Story_Cavern、Story_Epilogue、Story_Forest、Story_Peak、Story_Prophecy |
| 人物、中文与奖励 | NpcConfig、NpcSchedule、NpcDialogue、LocalText_zh-CN、LocalText_en、AchievementConfig、AchievementReward |

### 地图、城镇和敌阵

- `TownConfig` 的 `order` 控制地图顺序，`unlockFlag` 控制剧情开放条件。新增城镇填写与行 ID 一致的 `key`、名称、说明、等级、顺序、背景、`npcs`、`services` 和 `zones`。地图每页 4 城，左右键翻看当前城镇的区域，每页 3 处。
- 给现有城镇增添地点时，保留 `zones` 或 `hiddenZones` 原有的每个位置，再把新对象放到末尾。每处填写 `key`、`name`、`desc`、`minLvl` 和背景。秘境可以带 `requireFlag` 和 `requireMsg`。城镇、区域标识不可重复。
- 对应的 `ZoneConfig` 行 ID 为 `zone_<区域键>`，等级要和城镇表一致。可用名称、简介和提示的本地化键，`unlockDialogueKey` 在初探时引出对白。`enemyPoolKey` 可以复用另一处的敌池。省略新增区域的这行时，使用城镇表中的名称与描述、同名敌池。原版战斗直接按区域找敌池，跨地区复用是本版的扩展。
- `EnemyPoolConfig` 中的每个阵型有独立的 `formationId`、正整数 `weight`、前排 `front` 和后排 `back` 数组。总人数 1 至 4，前排最多 2 名，同种敌人可重复。内置主线要求剧情必遇目标在原区域各保留一个单独前排的阵型。自定义主线可重新安排这些目标。火蜥蜴由终战召唤。山道伏击和魔龙飞升沿用专用机制。
- `LevelCurve.skillsUnlocked` 可以提前教授战技。`SkillConfig.targetTag` 可将单体技能设为近战、远程、魔法或贯穿。前排掩护下，远程和魔法打后排为七成，贯穿为八成，原版传说一击不减伤。已有战技可修改同型效果或指向组合效果。新增技能行、被动和升阶关系见 [战技与组合效果](StorySkills.md#战技与组合效果)。

### 居民、活动与周历

- `NpcConfig` 新增居民后可用 `TownConfig.npcs` 排列名单。人物资料包括年龄、身份、权重和头像。`NpcDialogue` 可设置按进度出现的近况及好感达到 20 和 50 时的两段回忆。原有居民仍可用原来的问候。商店和旅店的 `npcKey` 可换成新居民。
- `NpcSchedule.alwaysPresent` 接受 0 或 1。艾琳娜的 `schedule` 可按区域填写 `woods|random|0.3|cavern|always|peak|always`，同一区域只列一次。其他新增居民的 `schedule` 填空字符串。
- `ActivityConfig` 支持 `combat`、`study`、`work`、`social`、`shop`、`rest`、`special`。费用可含 `costAP`、`costPatience`、`costGold`，条件可含 `minLevel`、`minTotalWeeks`、`season`、`minStats`、`npcKey`、`minAffection`。日程优先显示该类别新增的活动，每页 4 项。
- `rewards` 可给金币、属性、经验、疲劳、心情或回满生命。社交好感需要居民、耐心花费与 `affection`，可再设 `affinity`。课程成绩 `courseScore` 对应 `act_study_` 开头的课程。探索活动用 `act_explore_<区域键>` 并至少花 1 行动，战利品由战斗结算。购物用 `uiAction` 打开 `showShop`、`showEquipment` 或 `buyPotion`，不同时发奖励。
- `CalendarEvents.trigger` 可指定年、月、月内周、总周数、季节及 0 到 1 的概率，`conditionFlag` 另设剧情条件。未到周末时翻看日历不会提前抽取奇遇。

### 剧情与任务

下列关于结构和原有指令的限制适用于局部改写内置主线的模组。声明 `mainStory` 可替换整张剧情图，使用 `wait`、`ending` 和自定义终章，详见[主线规则](TideMod.md#自定义主线)。

[独立剧情图](StorySkills.md#剧情图) 可以使用新表或在原表里增加行。采用 `nodes.node_end.nextStory` 可在原有段落结束后进入新故事。独立故事在胜利结算后处理遇敌剧情，战败和逃跑会取消。以下几条说明原有剧情行的局部修改。

- `DialogueConfig` 可增补对白、改说话人和引用的台词。`Story_*` 和 `Scenario_*` 共 8 张图，可在已映射的 21 条路径内调整入口、相邻节点与分支，插入对白或演出。保留主线的结构节点及动作。循环、跨越必要动作、无法抵达的新节点、未知说话人与悬空引用都会报错。梦境、相遇与商店事件可改原有触发时机与条件。购买事件既认货架行号 `weapon_2`，也认原版实际发出的武器键 `weapon_iron_sword`。
- 在 `midNodes` 中可加 `enemy_encounter|敌人键`、`enemy_defeated|敌人键` 和 `level_up|等级` 事件，按原版在遇敌时读取首名敌人，胜利后分别处理被击败的成员，再处理升级。触发器必须唯一。已有的 2 至 5 级事件直接修改对应节点。原有条件节点也可调整 `condition` 和 `falseNode`。
- 事件入口可用带 `triggerType` 的对白、演出或条件节点。条件以 `flag|标记`、`not_flag|标记`、`random|概率` 组合，`trueNode`、`falseNode` 分别指定条件成立与不成立的分支。新增事件的分支通过新节点连接到 `node_end`。示例见 `PatrolMod/config/Story_Forest.json` 中的 `node_post_clear`。每段最多 256 页。
- 新增 `action` 节点要接在可读页面后面。原有动作可在完整保留原指令的情况下向后追加。每个动作包含 1 至 32 对命令和参数，以 `|` 分隔，例如 `set_flag|patrol_briefed|set_quest|quest_patrol|unlock_zone|lamp_hill`。翻过关联页面时执行，跳过剧情也会执行。
- `set_flag` 只写新增标记。`clear_flag` 清除模组声明的标记。`unlock_zone` 设置 `zone_<区域键>_unlocked`，可在秘境的 `requireFlag` 中使用，等级仍须达标。`set_quest` 同步更新村庄和手记指引。`clear_quest` 仅在任务 ID 匹配时撤下该指引。`give_item` 可赠武器、防具、治疗药水或英雄徽章。`unlock_companion` 授予邀请资格。`learn_skill` 教授模组战技，`give_gold` 发金币，`heal` 恢复生命。`achieve` 接受成就行 ID 或键。`set_dialogue` 沿用原版保留语义，读取一个参数并保持当前页面，继续执行后面的动作。其他未定义指令会在加载时给出错误。
- `QuestConfig` 可添加任务、说明和 `nextQuest`。新任务要接入剧情指令、等级线索或其他任务的后续，不能成环。按 **J → Q** 查看任务，左右键浏览，回车查看关联线索。`LevelNarrative` 可替换第 2 至 19 级及 `_completed` 的文本与任务。提高等级上限后可以增补 20 至 99 级以内的段落。
- `TownNarrative` 可以修改原位置的文本和条件，也能以 1 至 100 条完整文本重写列表。归乡段落 `_global_completed` 中可使用 `{townName}`。长文本 `passage` 最多 4,096 字符，换行或 `<br>` 可另起一页。排版标签会被移除，长句按标点分成不超过 88 字的页。

### 成长、成就与保存

- `HeroConfig` 支持初始等级、姓名键与基础防御。开局等级不超过 20 或设定上限中的较小值。`GameParams.maxLevel` 可设为 1 至 99。已导入的超等级旅程按导入规则继续。可设置升级加成、随等级调整敌方属性、战败损失的比例与上限。未修改战败参数时仍按原旅程规则失去随身金币。
- `AchievementConfig` 可改或新增成就、设置隐藏状态。16 种条件涵盖击杀、等级、金币、战技、连击、残血、物品、首领、区域、考核、属性、好感、剧情与结局。`AchievementReward` 可发金币、药水、装备或称号。`TitleConfig` 中的称号可由等级表或成就奖励引用。
- `GameParams.autoSaveIntervalMs` 范围为 1,000 至 86,400,000 毫秒。剧情、城镇、战斗和战报中可定时保存。暂停菜单和预览不会推进计时。动作结算自动保存仍保留。
- 生效的进度数据变更后，自动档、手动档和成就画廊一起切换到带标识的文件名。标识取合并后数据 SHA-256 的前 16 个十六进制字符。更换脚本内容、原生二进制、导入别名、主线或首领机制会更换标识。只换图像、音轨、演出视频或英文词条不拆分存档。旧模组未修改的新增元数据不参与标识计算。

### 图像、战技声音和视频

- 单图以 `assets/images/` 为根目录。例如 `enemies/forest_boar.png`、`npc/npc_hans.png`、`npc/npc_rio_t2.png`、`weapons/hero_blade.png`、`zones/woods.png` 和 `zones/ashford_card.png`。单边最大 4,096 像素。新增地点可用 `backgroundKey` 引用内置场景，如 `boulder` 或 `plains`，也可以提供 `zones/<地点键>.png`，两种来源选一种。另可提供 `zones/<城镇键>_card.png` 作为地图卡片。
- `SkillEffects.sfxKey` 和 `ConsumableConfig.sfxKey` 可指定已有单次音效。`vfxKey` 支持 14 种战技与状态的短特效，例如 `vfx_burn`、`vfx_poison` 和 `vfx_heal`。完整列表在源码 `Core/SkillCue.cs`。
- 新增战技也可按技能 ID 配置视频。三段内置战技视频使用 `SkillCinematicConfig.file` 对应 `assets/skillvfx/` 下的文件名，`muted` 为布尔值。每个视频不超过 64 MiB 和 10 秒。可直接使用 Theora OGV，最大 2560 × 1440、60 帧每秒，音轨可用 Vorbis。只替换内置视频时也可以直接使用原有文件名。
- 自定义 MP4 首次导入需要安装含 libtheora、libvorbis 的 FFmpeg，在启动游戏前把 `DRAGONRIDGE_FFMPEG` 设为可执行文件的绝对路径。程序只读取用户指定的路径，不从模组选择工具。在 PowerShell 中可以这样启动，以下命令要求 ffmpeg.exe 已在 PATH 中。

```powershell
$env:DRAGONRIDGE_FFMPEG = (Get-Command ffmpeg.exe -ErrorAction Stop).Source
.\DragonRidge.exe
```

MP4 首次转换为 1280 × 720、每秒 24 帧的 OGV，按源文件内容缓存在游戏用户目录的 `movies` 中。缓存有效时不再调用 FFmpeg。内置视频和直接提供的 OGV 无需配置 FFmpeg。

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
