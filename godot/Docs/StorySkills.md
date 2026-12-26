# 用 JSON 写一段剧情和一招战技

[自定义主线、首领与 Lua](TideMod.md) · [渡灯人完整示例](BeaconMod/mod.manifest.json) · [安装、优先级与存档](Extensions.md) · [English quick start](QuickStart.en.md)

## 先玩一遍渡灯人

1. 把 `BeaconMod` 整个复制到程序旁的 `Mods`。确认能看到 `Mods/BeaconMod/mod.manifest.json`，重启后新建「旅途」。编辑器使用 `godot/Mods`。
2. 跳过序章，回到村里，按 **J → M → 1**。按 **1** 点灯会学到附带灼烧的「引灯双斩」。要试吸血路线，按 **3** 先离开，去过低语森林并回村后再进故事，按 **2** 敲桨。
3. 在战斗中按 **4 → X**。**1** 先破甲再连击，**2** 净化、治疗并获得护盾，**3** 攻击全体。短片按空格跳过，同一场战斗读档不会重复播放。冷却、护盾和每战次数也会保留。
4. 击败迷途河灵，按战报里的返回按钮进入尾声。点灯路线赠药，敲桨路线赠金。两条路线都会传授开场护盾「烟波」。完成故事且达到 5 级后，「引灯双斩」升级为「引灯三叠」。失败或逃跑有各自的退场剧情。
5. 标题或暂停菜单按 **F2** 切换语言。切换不会推进分支，也不改变存档标识。要比较两条路线，可以在第一次选择前存一个手动档。

原版八张剧情表仍可局部修改。独立剧情图、手记入口、条件选项、战后续章和 `sequence` 由 Godot 版执行。原版 ModManager 可以读取示例数据，原版 StoryEngine 只自动注册内置章目，原版 SkillSystem 也没有组合步骤执行器。

## 最小可玩包

在 `Mods/Wind` 下放以下六个 UTF-8 文件。重启后在村里按 **J → M** 选择「风的试炼」。接受后立即开战，**4 → X** 可施放「碎风」。退出前选择「改日」可以重开。示例使用内置敌人和背景。

### mod.manifest.json

```json
{
  "name": "Wind",
  "version": "1.0",
  "files": ["Story_Wind.json", "SkillConfig.json", "SkillEffects.json", "LocalText_zh-CN.json", "LocalText_en.json"]
}
```

### config/Story_Wind.json

```json
{
  "wind_trial": {
    "nameKey": "wind_name",
    "triggerType": "manual",
    "triggerCondition": "not_flag|wind_won",
    "repeat": true,
    "art": "Whisper",
    "startNode": "ask",
    "nodes": {
      "ask": {
        "type": "branch", "speaker": "npc_hans", "textKey": "wind_offer",
        "choices": [
          { "textKey": "wind_yes", "next": "teach" },
          { "textKey": "wind_no", "next": "exit" }
        ]
      },
      "teach": { "type": "action", "action": "learn_skill|wind_cut", "next": "duel" },
      "duel": { "type": "battle", "enemyKey": "shadow_slime", "next": "won", "defeatNode": "exit", "escapeNode": "exit" },
      "won": { "type": "action", "action": "set_flag|wind_won|give_gold|5", "next": "exit" },
      "exit": { "type": "end" }
    }
  }
}
```

### config/SkillConfig.json

```json
{
  "wind_cut": {
    "nameKey": "wind_skill", "descKey": "wind_desc",
    "category": "active", "learnBy": "story", "unlockLevel": 1,
    "cooldown": 1, "energyCost": 0, "targetTag": "pierce", "effectKey": "wind_effect"
  }
}
```

### config/SkillEffects.json

```json
{
  "wind_effect": {
    "type": "sequence", "vfxKey": "vfx_heavy_strike", "sfxKey": "sfx_skill",
    "steps": [
      { "op": "shatter", "percent": 0.5, "duration": 2 },
      { "op": "hit", "multiplier": 1.25, "hits": 2 },
      { "op": "hit", "multiplier": 1, "when": "target_hp_below|0.3" }
    ]
  }
}
```

### config/LocalText_zh-CN.json

```json
{
  "wind_name": { "zh-CN": "风的试炼" },
  "wind_offer": { "zh-CN": "听见树叶的响动了吗？顺着风挥剑。" },
  "wind_yes": { "zh-CN": "拔剑" },
  "wind_no": { "zh-CN": "改日" },
  "wind_skill": { "zh-CN": "碎风" },
  "wind_desc": { "zh-CN": "防御减半后连击两次。目标生命低于三成时再击一次。" }
}
```

### config/LocalText_en.json

```json
{
  "wind_name": { "en": "Trial of the Wind" },
  "wind_offer": { "en": "Hear the leaves rustle? Swing with the wind." },
  "wind_yes": { "en": "Draw my sword" },
  "wind_no": { "en": "Another day" },
  "wind_skill": { "en": "Wind Splitter" },
  "wind_desc": { "en": "Halve defense, then hit twice. Strike again if the target falls below 30% HP." }
}
```

## 剧情图

- 在 `Story_*.json`、`Scenario_*.json`、`StoryGraph.json` 或 `ScenarioGraph.json` 中用新行 ID 定义故事。行 ID 在剧情表之间唯一。可选的 `storyKey` 或 `scenarioKey` 要与行 ID 一致。
- 入口需要 `nameKey`、`triggerType`、`startNode` 和 `nodes`。`startNode` 指向本图的 `nodes`。额外事件可放在 `midNodes`，入口节点带自己的 `triggerType`、可选的 `triggerCondition` 和 `repeat`。两个区的节点共用一个名字空间。
- 图和对白、过场、选择、战斗节点都可指定 `art`。节点优先，未指定时沿用图的设置。可用已注册的背景名、`Encounter`（当前区域）或 `story/river`（对应 `assets/images/story/river.png`）。图片最大 4096 × 4096、32 MiB。战报沿用战斗背景。
- 每个入口默认只启动一次。`repeat: true` 允许再次触发。配合完成标记限制重复领奖。标记与成就只在首次检测到达成时发出通知。

| 节点类型 | 字段和效果 |
| --- | --- |
| `dialogue` | `textKey` 或 `text` 提供对白。`speaker` 可用 DialogueConfig 行指定说话人，引用该表的 `textKey` 也会带出相应的说话人。无角色的对白归入旁白。支持 `narrator`、`npc_rio`、`hero`、内置人物和已登记居民。 |
| `cutscene` | `textKey` 或 `text`，可选 `speaker`。省略 `duration` 或写 `0`、`"0"` 时手动推进。正数按每页毫秒计，至多 600000。菜单中停止计时，恢复或读档时从当前页开始计。 |
| `branch` | 有选择时 `choices` 包含 1 至 6 个选项，每项有 `textKey`、`next` 和可选 `condition`。至少一项无条件。题干可用 `textKey`，未指定则显示故事名。跳过会停在选择处。也支持原版直接转向的分支，省略 `choices` 或写成 `[]` 并给出 `next`。 |
| `condition` | 根据 `condition` 转到 `trueNode` 或 `falseNode`。 |
| `action` | 执行 `action`，随后进入 `next`。 |
| `battle` | 指定 `enemyKey`。胜利进入 `next`，失败和逃跑可用 `defeatNode`、`escapeNode`。缺省时结束这条支线并按战果返回。进入前等待开战的原有敌阵会保留。 |
| `end` | 结束本图。用 `nextStory` 指向另一条新故事的行 ID，接续时仍检查目标的条件和次数。 |

对白和过场由 `next` 指向下一节点。最后一页可以省略 `next`，阅读完直接结束。内联 `text` 保留作者语言，支持 `<br>` 分页，不能和 `textKey` 同时填写。双语故事请使用 `textKey` 和配对的词条表。

### 触发时机

| 写法 | 时机 |
| --- | --- |
| `manual`、`linked` | 手记中的故事，或由上一个故事的 `nextStory` 进入的续章 |
| `game_start`、`scene_end\|Opening`、`scene_end\|Forest` | 开场结束、指定内置段落结束。普通段落可用场景 ID，例如 `scene_end\|level_3`。 |
| `zone_enter\|woods`、`zone_enter\|woods\|first`、`zone_enter\|woods\|repeat` | 每次、首次或重返区域 |
| `town_enter\|ashford`、`inn_rest`、`item_purchased\|weapon_4` | 进入城镇、旅店休息、购买指定装备或药水。药水用 `consumable_potion`。 |
| `level_up\|3`、`flag_set\|wind_won`、`achievement\|first_kill` | 升到指定等级、达成标记或成就 |
| `enemy_encounter\|enemy_dark_knight`、`enemy_defeated\|shadow_knight` | 取胜后处理野外遭遇和击杀。战败或逃跑不会触发。接续剧情里的首场战斗若对应刚击败的敌人，会直接转到胜利节点。 |

原版八张图可以从 `nodes.node_end.nextStory` 接到新图。例如在上述示例的清单增加 `Story_Prophecy.json`，文件内容写成 `{"story_prologue":{"nodes":{"node_end":{"nextStory":"wind_trial"}}}}`，即可在序章后进入试炼。要从手记隐藏此入口，把试炼的 `triggerType` 改为 `linked`。此例沿用内置主线。要改写开场和结局或提供首领阶段表，见[潮钟之誓](TideMod.md)。

条件用 `|` 串联，逐项满足才通过。可用 `flag|键`、`not_flag|键`、`level_at_least|3`、`level_below|10`。自动触发和条件节点还支持 `random|0.25`。手动入口、选项和战技解锁不抽取随机数。

动作按命令和参数成对串联，每次至多 32 对。支持 `set_flag`、`clear_flag`、`unlock_zone`、`unlock_companion`、`set_quest`、`clear_quest`、`achieve`、`give_item`、`learn_skill`、`give_gold`、`heal`。`clear_flag` 仅限模组声明的标记。`set_quest` 同步更新手记和村庄的目标。`clear_quest|任务ID` 只撤下匹配的剧情任务，随后显示等级指引。赠品可用武器、防具、英雄徽章和药水 ID，装备直接穿戴。金币与治疗量为 1 至 99999 的整数。

合并后上限 4096 个新节点。缺少资源、未知引用、无法抵达的节点、无出口的路径、无需输入即可无限循环的连线会在载入时报错。完整分支见 [渡灯人](BeaconMod/config/Story_Beacon.json) 和 [尾声](BeaconMod/config/Scenario_Wake.json)。

## 战技与组合效果

[战技表](BeaconMod/config/SkillConfig.json) · [效果表](BeaconMod/config/SkillEffects.json) · [演出表](BeaconMod/config/SkillCinematicConfig.json)

- 主动技 `active`、终结技 `ultimate` 和强化技 `upgrade` 填写 `nameKey`、`descKey`、`unlockLevel`、`cooldown`（0 至 99）、`targetTag`、`effectKey`。可设置 `energyCost`、`oncePerBattle`、`triggerCondition`。省略能耗时主动技使用全局战技消耗，强化技为 0，终结技为满能量且每战一次。
- 默认随等级习得。也可在 `LevelCurve.skillsUnlocked` 提前授予，或指定 `learnBy: "story"` 并在动作中写 `learn_skill|战技ID`。原技可写 `upgradeKey`、`upgradeLevel`。强化技写 `replaces` 指回原技，解锁等级应一致。两级共享冷却与每战次数。
- 被动技 `passive` 使用 `effect`、`value`。支持额外防御 `defendExtraDef`、闪避 `dodgeBonus`、击杀恢复 `healOnKill`、开场盾 `combatShield`、连击暴击 `comboCritBoost`、免死 `deathSave`。
- 目标有 `self`、`melee`、`ranged`、`magic`、`pierce`、`aoe`。单体攻击受前排保护影响，远程和魔法打后排为七成，贯穿为八成。群攻对各目标分别结算。自身技能不能包含对敌步骤。
- 可以引用原版效果，或使用 `damage`、`conditional_damage`、`damage_with_debuff`、`armor_break`、`legend_strike`、`vital_strike`、`buff_with_heal`、`dragon_awakening`、`rally`。用 `type: "sequence"` 编排新逻辑。原有主动战技也能将 `effectKey` 指向组合效果。
- 组合按顺序执行 1 至 16 步。每步可加 `chance`（0 至 1）和一条 `when`。状态、生命与能量按执行当时的数值判断。随机结果会随存档复现。`sequence` 仅接受下表列出的指令。要对战斗事件作出响应，请在清单中单独[注册 Lua 脚本](TideMod.md#lua-54)。

| `op` | 参数 |
| --- | --- |
| `hit` | `multiplier`（最高 20），可选 `hits`（1 至 8）、`ignoreDefPercent`、`critFlags`（0 或 1）、成对的 `randomBonusMin` 与 `randomBonusMax`。每套技能最多 24 次攻击。 |
| `shatter`、`bleed`、`poison`、`burn` | `percent` 和 `duration`。破甲立即生效。流血、中毒、灼烧按目标最大生命扣血，施放回合开始计次。 |
| `atk`、`def` | `percent` 和 `duration`，攻击或防御增幅最大 3。 |
| `heal`、`shield`、`drain` | `percent`。前两项按自身最大生命计算，吸血按此前实际造成的伤害计算，必须放在攻击后。 |
| `haste`、`rally` | 加速用 `amount` 与 `duration`，鼓舞用 `multiplier` 与 `stacks`。 |
| `energy`、`cleanse` | 回能用正整数 `amount`。净化不需参数，清除自身中毒与灼烧。 |

`when` 支持 `self_hp_below|0.3`、`self_hp_at_least|0.5`、`self_poisoned`、`energy_at_least|20`、`combo_at_least|2`、`round_at_least|3`、`flag|键` 和 `not_flag|键`。对敌步骤也可用 `target_front`、`target_back`、`target_boss`、`target_hp_below|0.3`、`target_hp_at_least|0.5` 或 `target_has|poison`。最后一项可以判断四种对敌状态。

战技的 `SkillCinematicConfig` 行 ID 与技能 ID 相同。`file` 为内置视频名或包内 `assets/skillvfx/` 文件名。可设置 `muted`、`shake`（0 至 12）、`freeze`（0 至 800 毫秒），以及配对的 `flash`（RGBA）与 `flashDuration`（0 至 1500 毫秒）。视频和音效格式见 [扩展说明](Extensions.md#图像战技声音和视频)。

## 双语与导入

界面和内置剧情可随时在标题或暂停菜单切换语言。`LocalText_en` 的键要与中文表对应。多页文字推荐两边都用 `<br>` 明确分页。没有英文的作者原文会保留，设置中的模组清单会列出缺少英文的词条数。词典可以同时查阅两种语言。

导入用过自定义技能的 Electron 进度前，先启用相同配置并移出替换主线的包。游戏核对 `hero.skills`、`hero.passives` 及 `storyState`，保留已学的模组战技和剧情标记。原版文件没有独立故事的 Godot 节点游标，无法从原版还原进行中的分支或战局。Godot 存档可直接在选择、战斗、战报或续章中恢复。
