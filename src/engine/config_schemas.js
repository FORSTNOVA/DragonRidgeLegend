// config_schemas.js — 配置表统一契约与校验器（Step 2：Zod / Schema 双支持）
//
// 设计目标：
// 1. 统一定义 39 张 JSON 配置表的数据契约（必填字段、数值范围、枚举值、跨表外键）。
// 2. 在 Node 测试 / CI / Vite 构建时直接通过 Zod (v4) 强校验所有配置表；
//    在浏览器 / Electron 无打包裸 <script> 环境下，同样提供零依赖的同构契约校验，
//    让 ConfigValidator.validate() 在开发启动与自动化测试中都能拦截脏数据。
// 3. 兼容 UMD / CommonJS / ES Module / DRL.register('ConfigSchemas', ...)。

(function (root) {
  'use strict';

  // 尝试在 Node / 打包环境中加载 zod（若在纯浏览器 <script> 且未打包则走内置轻量 schema 执行器）
  var z = null;
  try {
    if (typeof require === 'function') {
      z = require('zod');
    }
  } catch (e) {}

  // ── 通用辅助判定 ──────────────────────────────────────
  function isNumericStrOrNum(v) {
    if (typeof v === 'number') return !isNaN(v);
    if (typeof v === 'string' && v.trim() !== '') return !isNaN(Number(v));
    return false;
  }

  function isNonEmptyStr(v) {
    return typeof v === 'string' && v.trim().length > 0;
  }

  function isStr(v) {
    return typeof v === 'string';
  }

  function isObj(v) {
    return v !== null && typeof v === 'object' && !Array.isArray(v);
  }

  // ── Zod Schema 定义（当 Zod 可用时构建完整 Zod 契约） ──────────────
  function buildZodSchemas(zod) {
    if (!zod) return null;
    var numLike = zod.union([zod.number(), zod.string().regex(/^-?\d+(\.\d+)?$/)]);
    var optStr = zod.string().optional();

    var GameParamEntry = zod.object({
      key: zod.string().min(1),
      value: numLike,
      descKey: optStr
    });

    var HeroConfigEntry = zod.object({
      key: zod.string().min(1),
      value: zod.union([zod.string(), zod.number()]),
      descKey: optStr
    });

    var EnemyConfigEntry = zod.object({
      nameKey: zod.string().min(1),
      baseHp: numLike,
      baseAtk: numLike,
      baseDef: numLike,
      xpReward: numLike,
      goldMin: numLike,
      goldMax: numLike,
      special: zod.string(),
      boss: zod.union([zod.literal('0'), zod.literal('1'), zod.boolean()]),
      storyKey: optStr,
      dodgeBonus: numLike.optional(),
      attackType: optStr
    });

    var EnemyTemplateEntry = zod.object({
      name: zod.string().min(1),
      hp: zod.number().positive(),
      atk: zod.number().nonnegative(),
      def: zod.number().nonnegative(),
      xp: zod.number().nonnegative(),
      gold: zod.tuple([zod.number().nonnegative(), zod.number().nonnegative()]),
      special: zod.string().min(1),
      boss: zod.boolean(),
      story: zod.string().min(1),
      dodge: zod.number().min(0).max(1).optional(),
      attackType: optStr,
      _mordredPhase: zod.number().optional(),
      _mordredFrenzyTurns: zod.number().optional()
    });

    var FormationEntry = zod.object({
      formationId: zod.string().min(1),
      weight: zod.number().positive(),
      front: zod.array(zod.string()),
      back: zod.array(zod.string())
    }).refine(function (f) {
      return (f.front.length + f.back.length) > 0;
    }, { message: 'Formation must have at least one enemy in front or back' });

    var EnemyPoolEntry = zod.object({
      poolKey: zod.string().min(1),
      nameKey: zod.string().min(1),
      formations: zod.array(FormationEntry).min(1)
    });

    var WeaponEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      atkBonus: numLike,
      cost: numLike,
      tier: numLike
    });

    var ArmorEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      atkBonus: numLike.optional(),
      defBonus: numLike,
      cost: numLike,
      tier: numLike
    });

    var ConsumableEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      type: zod.string().min(1),
      healPercent: numLike.optional(),
      cost: numLike,
      maxCarry: numLike,
      sfxKey: optStr
    });

    var SkillEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      unlockLevel: numLike,
      cooldown: numLike.optional(),
      category: zod.enum(['active', 'passive', 'upgrade', 'ultimate']).optional(),
      targetTag: zod.enum(['melee', 'aoe', 'self', 'pierce', 'ranged']).optional(),
      effectKey: optStr,
      upgradeKey: optStr,
      upgradeLevel: numLike.optional(),
      replaces: optStr,
      oncePerBattle: zod.boolean().optional(),
      energyCost: numLike.optional(),
      effect: optStr,
      value: numLike.optional()
    });

    var SkillEffectEntry = zod.object({
      effectKey: zod.string().min(1),
      type: zod.string().min(1)
    }).passthrough();

    var LevelCurveEntry = zod.object({
      level: numLike,
      titleKey: zod.string(),
      xpRequired: numLike,
      hpGain: numLike,
      atkGain: numLike,
      defGain: numLike,
      skillsUnlocked: zod.string()
    });

    var ZoneEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      minLevel: numLike,
      unlockDialogueKey: optStr,
      tipKey: optStr,
      enemyPoolKey: zod.string().min(1)
    });

    var TownZoneItem = zod.object({
      name: zod.string().min(1),
      key: zod.string().min(1),
      minLvl: zod.number().int().positive(),
      desc: zod.string().min(1),
      icon: zod.string().min(1),
      requireFlag: optStr,
      requireMsg: optStr
    });

    var TownEntry = zod.object({
      key: zod.string().min(1),
      name: zod.string().min(1),
      icon: zod.string().min(1),
      desc: zod.string().min(1),
      minLevel: zod.number().int().positive(),
      unlockFlag: zod.string(),
      order: zod.number().int().positive(),
      zones: zod.array(TownZoneItem),
      hiddenZones: zod.array(TownZoneItem),
      npcs: zod.array(zod.string()),
      services: zod.array(zod.string()).min(1)
    });

    var ShopEntry = zod.object({
      shopKey: zod.string().min(1),
      nameKey: zod.string().min(1),
      npcKey: zod.string().min(1),
      greetingKey: optStr,
      weaponPool: zod.string(),
      armorPool: zod.string(),
      consumablePool: zod.string()
    });

    var InnEntry = zod.object({
      innKey: zod.string().min(1),
      nameKey: zod.string().min(1),
      npcKey: zod.string().min(1),
      baseCost: numLike,
      costPerLevel: numLike,
      maxCost: numLike,
      restoreType: zod.string().min(1),
      greetingKeyLow: optStr,
      greetingKeyNormal: optStr
    });

    var ActivityEntry = zod.object({
      key: zod.string().min(1),
      name: optStr,
      nameKey: optStr,
      category: zod.string().min(1),
      costAP: numLike,
      costPatience: numLike.optional(),
      costGold: numLike.optional(),
      requirements: zod.record(zod.string(), zod.any()).optional(),
      rewards: zod.record(zod.string(), zod.any()).optional(),
      description: optStr,
      descKey: optStr
    });

    var QuestEntry = zod.object({
      questKey: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      nextQuest: zod.string()
    });

    var AchievementEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      descKey: zod.string().min(1),
      conditionType: zod.string().min(1),
      conditionParam: zod.string(),
      hidden: zod.union([zod.literal('0'), zod.literal('1'), zod.boolean()])
    });

    var AchievementRewardEntry = zod.object({
      achieveKey: zod.string().min(1),
      rewardType: zod.enum(['gold', 'title', 'potion', 'item']),
      rewardAmount: numLike.optional(),
      rewardKey: optStr
    });

    var NpcEntry = zod.object({
      key: zod.string().min(1),
      nameKey: zod.string().min(1),
      titleKey: zod.string(),
      age: zod.string(),
      role: zod.string().min(1),
      location: zod.string().min(1),
      weight: numLike,
      portraitKey: zod.string()
    });

    var DialogueEntry = zod.object({
      dialogueKey: zod.string().min(1),
      speakerKey: zod.string().min(1),
      textKey: zod.string().min(1),
      responses: zod.string().optional()
    });

    var SkillCinematicEntry = zod.object({
      file: zod.string().min(1),
      flash: optStr,
      flashDuration: zod.number().optional(),
      shake: zod.number().optional(),
      freeze: zod.number().optional(),
      muted: zod.boolean().optional()
    });

    var StoryNodeEntry = zod.object({
      type: zod.enum(['dialogue', 'cutscene', 'action', 'condition', 'branch', 'battle', 'end']),
      speaker: optStr,
      textKey: optStr,
      text: optStr,
      next: optStr,
      action: optStr,
      condition: optStr,
      trueNode: optStr,
      falseNode: optStr,
      triggerType: optStr,
      enemyKey: optStr,
      nextStory: optStr,
      choices: zod.array(zod.object({
        textKey: optStr,
        text: optStr,
        next: zod.string().min(1),
        condition: optStr
      })).optional()
    });

    var StoryGraphEntry = zod.object({
      storyKey: optStr,
      scenarioKey: optStr,
      nameKey: zod.string().min(1),
      chapter: optStr,
      startNode: zod.string().min(1),
      triggerType: zod.string().min(1),
      triggerCondition: optStr,
      nodes: zod.record(zod.string(), StoryNodeEntry),
      midNodes: zod.record(zod.string(), StoryNodeEntry).optional()
    });

    return {
      GameParams: zod.record(zod.string(), GameParamEntry),
      HeroConfig: zod.record(zod.string(), HeroConfigEntry),
      EnemyConfig: zod.record(zod.string(), EnemyConfigEntry),
      EnemyTemplateConfig: zod.record(zod.string(), EnemyTemplateEntry),
      EnemyPoolConfig: zod.record(zod.string(), EnemyPoolEntry),
      WeaponConfig: zod.record(zod.string(), WeaponEntry),
      ArmorConfig: zod.record(zod.string(), ArmorEntry),
      ConsumableConfig: zod.record(zod.string(), ConsumableEntry),
      SkillConfig: zod.record(zod.string(), SkillEntry),
      SkillEffects: zod.record(zod.string(), SkillEffectEntry),
      LevelCurve: zod.record(zod.string(), LevelCurveEntry),
      ZoneConfig: zod.record(zod.string(), ZoneEntry),
      ShopConfig: zod.record(zod.string(), ShopEntry),
      InnConfig: zod.record(zod.string(), InnEntry),
      ActivityConfig: zod.record(zod.string(), ActivityEntry),
      QuestConfig: zod.record(zod.string(), QuestEntry),
      AchievementConfig: zod.record(zod.string(), AchievementEntry),
      AchievementReward: zod.record(zod.string(), AchievementRewardEntry),
      NpcConfig: zod.record(zod.string(), NpcEntry),
      DialogueConfig: zod.record(zod.string(), DialogueEntry),
      TownEntry: TownEntry,
      SkillCinematicEntry: SkillCinematicEntry,
      StoryGraph: zod.record(zod.string(), StoryGraphEntry)
    };
  }

  var zodSchemas = buildZodSchemas(z);

  // ── 过滤元数据注释键（如 _comment） ──────────────────────
  function stripMetaKeys(tableObj) {
    if (!isObj(tableObj)) return {};
    var out = {};
    for (var k in tableObj) {
      if (k.charAt(0) === '_') continue;
      out[k] = tableObj[k];
    }
    return out;
  }

  // ── 统一校验入口：支持 Zod + 跨表引用契约校验 ──────────────
  function validateAllTables(configs) {
    var issues = [];
    if (!configs || !isObj(configs)) {
      return [{ level: 'fatal', table: 'ALL', msg: 'Configs object is missing or invalid' }];
    }

    var requiredTables = [
      'GameParams', 'HeroConfig', 'EnemyConfig', 'EnemyTemplateConfig', 'EnemyPoolConfig',
      'WeaponConfig', 'ArmorConfig', 'ConsumableConfig', 'SkillConfig', 'SkillEffects',
      'LevelCurve', 'ZoneConfig', 'TownConfig', 'ShopConfig', 'InnConfig',
      'QuestConfig', 'ActivityConfig', 'AchievementConfig', 'AchievementReward',
      'NpcConfig', 'DialogueConfig', 'TownNarrative', 'LevelNarrative'
    ];

    for (var i = 0; i < requiredTables.length; i++) {
      var tName = requiredTables[i];
      if (!configs[tName]) {
        issues.push({ level: 'error', table: tName, msg: 'Missing table: ' + tName });
      }
    }

    // 1. 若 Zod 可用，执行严格 Schema 校验
    if (zodSchemas) {
      var directTables = [
        'GameParams', 'HeroConfig', 'EnemyConfig', 'EnemyTemplateConfig', 'EnemyPoolConfig',
        'WeaponConfig', 'ArmorConfig', 'ConsumableConfig', 'SkillConfig', 'SkillEffects',
        'LevelCurve', 'ZoneConfig', 'ShopConfig', 'InnConfig', 'ActivityConfig',
        'QuestConfig', 'AchievementConfig', 'AchievementReward', 'NpcConfig', 'DialogueConfig'
      ];
      for (var di = 0; di < directTables.length; di++) {
        var dt = directTables[di];
        var data = configs[dt];
        if (!data) continue;
        var res = zodSchemas[dt].safeParse(stripMetaKeys(data));
        if (!res.success) {
          var zIssues = res.error.issues || res.error.errors || [];
          for (var zi = 0; zi < zIssues.length; zi++) {
            var iss = zIssues[zi];
            issues.push({
              level: 'error',
              table: dt,
              msg: dt + '.' + (iss.path || []).join('.') + ': ' + iss.message
            });
          }
        }
      }

      // TownConfig（含 _comment）
      if (configs.TownConfig) {
        var townClean = stripMetaKeys(configs.TownConfig);
        for (var tk in townClean) {
          var tr = zodSchemas.TownEntry.safeParse(townClean[tk]);
          if (!tr.success) {
            var tIssues = tr.error.issues || tr.error.errors || [];
            for (var tii = 0; tii < tIssues.length; tii++) {
              issues.push({
                level: 'error',
                table: 'TownConfig',
                msg: 'TownConfig.' + tk + '.' + (tIssues[tii].path || []).join('.') + ': ' + tIssues[tii].message
              });
            }
          }
        }
      }

      // SkillCinematicConfig（含 _comment）
      if (configs.SkillCinematicConfig) {
        var cinClean = stripMetaKeys(configs.SkillCinematicConfig);
        for (var ck in cinClean) {
          var cr = zodSchemas.SkillCinematicEntry.safeParse(cinClean[ck]);
          if (!cr.success) {
            issues.push({ level: 'error', table: 'SkillCinematicConfig', msg: 'SkillCinematicConfig.' + ck + ' invalid' });
          }
        }
      }

      // StoryGraph / ScenarioGraph
      for (var cfgName in configs) {
        if (/^(Story_|Scenario_)/.test(cfgName)) {
          var sr = zodSchemas.StoryGraph.safeParse(configs[cfgName]);
          if (!sr.success) {
            var sIssues = sr.error.issues || sr.error.errors || [];
            for (var si = 0; si < sIssues.length; si++) {
              issues.push({
                level: 'error',
                table: cfgName,
                msg: cfgName + '.' + (sIssues[si].path || []).join('.') + ': ' + sIssues[si].message
              });
            }
          }
        }
      }
    } else {
      // 2. 浏览器无打包环境下的同构轻量契约校验
      validateLightweight(configs, issues);
    }

    // 3. 跨表外键与业务不变量校验（无论是否有 Zod 均执行）
    validateCrossReferences(configs, issues);

    return issues;
  }

  function validateLightweight(configs, issues) {
    // EnemyTemplateConfig
    var tmpl = configs.EnemyTemplateConfig || {};
    for (var ek in tmpl) {
      var e = tmpl[ek];
      if (!isNonEmptyStr(e.name) || typeof e.hp !== 'number' || e.hp <= 0 || !Array.isArray(e.gold) || e.gold.length !== 2) {
        issues.push({ level: 'error', table: 'EnemyTemplateConfig', msg: 'EnemyTemplateConfig.' + ek + ' invalid schema' });
      }
    }
    // WeaponConfig & ArmorConfig
    ['WeaponConfig', 'ArmorConfig'].forEach(function (tn) {
      var tbl = configs[tn] || {};
      for (var id in tbl) {
        var item = tbl[id];
        if (!isNumericStrOrNum(item.cost)) {
          issues.push({ level: 'warn', table: tn, msg: tn + ' ' + id + ' cost not numeric: ' + item.cost });
        }
        if (item.atkBonus !== undefined && !isNumericStrOrNum(item.atkBonus)) {
          issues.push({ level: 'warn', table: tn, msg: tn + ' ' + id + ' atkBonus not numeric' });
        }
      }
    });
    // SkillConfig
    var skTbl = configs.SkillConfig || {};
    for (var sk in skTbl) {
      var s = skTbl[sk];
      if (!isNonEmptyStr(s.key) || !isNonEmptyStr(s.nameKey) || !isNumericStrOrNum(s.unlockLevel)) {
        issues.push({ level: 'error', table: 'SkillConfig', msg: 'SkillConfig.' + sk + ' missing required fields' });
      }
    }
  }

  function validateCrossReferences(configs, issues) {
    var validStats = ['STR', 'AGI', 'CON', 'INT', 'CHA', 'WIL'];

    // 1. ActivityConfig 属性名合法性
    var actTable = configs.ActivityConfig;
    if (actTable) {
      for (var actId in actTable) {
        var act = actTable[actId];
        var stats = (act && act.rewards && act.rewards.stats) || {};
        for (var stat in stats) {
          if (validStats.indexOf(stat) < 0) {
            issues.push({ level: 'warn', table: 'ActivityConfig', msg: 'Activity ' + actId + ' has unknown stat: ' + stat });
          }
        }
      }
    }

    // 2. EnemyPoolConfig 敌人引用合法性（必须在 EnemyTemplateConfig 或 EnemyConfig 中存在）
    var epTable = configs.EnemyPoolConfig;
    var eTable = configs.EnemyConfig || {};
    var etTable = configs.EnemyTemplateConfig || {};
    var hasTemplates = Object.keys(etTable).length > 0;
    if (epTable) {
      for (var zone in epTable) {
        var pool = epTable[zone] || {};
        if (pool.formations && pool.formations.length > 0) {
          pool.formations.forEach(function (fm, fi) {
            var keys = (fm.front || []).concat(fm.back || []);
            if (keys.length === 0) {
              issues.push({ level: 'warn', table: 'EnemyPoolConfig', msg: 'EnemyPool "' + zone + '" formation[' + fi + '] is empty' });
            }
            if (hasTemplates) {
              keys.forEach(function (k) {
                if (!etTable[k] && !eTable[k]) {
                  issues.push({ level: 'error', table: 'EnemyPoolConfig', msg: 'EnemyPool "' + zone + '" formation[' + fi + '] refs unknown enemy: ' + k });
                }
              });
            }
          });
        }
      }
    }

    // 3. ZoneConfig.enemyPoolKey -> EnemyPoolConfig
    var zTable = configs.ZoneConfig;
    if (zTable && epTable) {
      for (var zid in zTable) {
        var zc = zTable[zid];
        if (zc && zc.enemyPoolKey && !epTable[zc.enemyPoolKey]) {
          issues.push({ level: 'error', table: 'ZoneConfig', msg: 'ZoneConfig "' + zid + '" refs unknown enemyPoolKey: ' + zc.enemyPoolKey });
        }
      }
    }

    // 4. SkillConfig.effectKey -> SkillEffects（当 SkillEffects 已加载时）
    var skTable = configs.SkillConfig;
    var fxTable = configs.SkillEffects;
    if (skTable && fxTable && Object.keys(fxTable).length > 0) {
      for (var sid in skTable) {
        var sk = skTable[sid];
        if (sk && sk.effectKey && !fxTable[sk.effectKey]) {
          issues.push({ level: 'error', table: 'SkillConfig', msg: 'SkillConfig "' + sid + '" refs unknown effectKey: ' + sk.effectKey });
        }
      }
    }

    // 5. QuestConfig.nextQuest -> QuestConfig
    var qTable = configs.QuestConfig;
    if (qTable) {
      for (var qid in qTable) {
        var q = qTable[qid];
        if (q && q.nextQuest && !qTable[q.nextQuest]) {
          issues.push({ level: 'error', table: 'QuestConfig', msg: 'QuestConfig "' + qid + '" refs unknown nextQuest: ' + q.nextQuest });
        }
      }
    }

    // 6. ShopConfig -> WeaponConfig / ArmorConfig / ConsumableConfig
    var shTable = configs.ShopConfig;
    if (shTable) {
      for (var shId in shTable) {
        var sh = shTable[shId];
        var checkPool = function (pipeStr, targetTbl, label) {
          if (!pipeStr || !targetTbl) return;
          String(pipeStr).split('|').forEach(function (itemKey) {
            if (itemKey && !targetTbl[itemKey]) {
              issues.push({ level: 'error', table: 'ShopConfig', msg: 'ShopConfig "' + shId + '" ' + label + ' refs unknown item: ' + itemKey });
            }
          });
        };
        checkPool(sh.weaponPool, configs.WeaponConfig, 'weaponPool');
        checkPool(sh.armorPool, configs.ArmorConfig, 'armorPool');
        checkPool(sh.consumablePool, configs.ConsumableConfig, 'consumablePool');
      }
    }
  }

  var ConfigSchemasAPI = {
    hasZod: !!zodSchemas,
    schemas: zodSchemas,
    stripMetaKeys: stripMetaKeys,
    validateAllTables: validateAllTables
  };

  if (root && root.DRL && typeof root.DRL.register === 'function') {
    root.DRL.register('ConfigSchemas', ConfigSchemasAPI);
  } else if (root) {
    root.ConfigSchemas = ConfigSchemasAPI;
  }

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = ConfigSchemasAPI;
  }
})(typeof window !== 'undefined' ? window : (typeof globalThis !== 'undefined' ? globalThis : this));
