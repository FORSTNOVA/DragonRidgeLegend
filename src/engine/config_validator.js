// config_validator.js — 启动时配置完整性校验
// 检测缺失的配置表、必填字段、引用完整性

class ConfigValidator {
  validate() {
    var cfg = window.Config;
    var issues = [];
    if (!cfg) return [{ level: 'fatal', msg: 'Config not loaded' }];

    var required = [
      'GameParams', 'HeroConfig', 'EnemyConfig', 'EnemyTemplateConfig', 'EnemyPoolConfig',
      'WeaponConfig', 'ArmorConfig', 'SkillConfig', 'LevelCurve',
      'ZoneConfig', 'QuestConfig', 'ActivityConfig', 'TownNarrative', 'LevelNarrative'
    ];
    for (var i = 0; i < required.length; i++) {
      if (!cfg.configs[required[i]]) issues.push({ level: 'error', msg: 'Missing table: ' + required[i] });
    }

    // 检查 ActivityConfig 中的属性名一致性
    var actTable = cfg.configs['ActivityConfig'];
    if (actTable) {
      var validStats = ['STR', 'AGI', 'CON', 'INT', 'CHA', 'WIL'];
      for (var id in actTable) {
        var act = actTable[id];
        var rewards = act.rewards || {};
        var stats = rewards.stats || {};
        for (var stat in stats) {
          if (validStats.indexOf(stat) < 0) {
            issues.push({ level: 'warn', msg: 'Activity ' + id + ' has unknown stat: ' + stat });
          }
        }
      }
    }

    // 检查 EnemyPoolConfig 引用的敌人是否在 EnemyTemplateConfig 或 EnemyConfig 中存在
    var epTable = cfg.configs['EnemyPoolConfig'];
    var eTable = cfg.configs['EnemyConfig'];
    var etTable = cfg.configs['EnemyTemplateConfig'] || {};
    var hasTemplates = Object.keys(etTable).length > 0;
    if (epTable && eTable) {
      for (var zone in epTable) {
        var pool = epTable[zone] || {};
        // 修复：数据已全面迁移到 formations 格式（模板 key），旧 'enemies' 管道已废弃。
        // 优先对齐 EnemyTemplateConfig.json 单一事实源校验未知敌人引用。
        if (pool.formations && pool.formations.length > 0) {
          pool.formations.forEach(function(fm, fi) {
            var keys = (fm.front || []).concat(fm.back || []);
            if (keys.length === 0) {
              issues.push({ level: 'warn', msg: 'EnemyPool "' + zone + '" formation[' + fi + '] is empty' });
            }
            if (hasTemplates) {
              keys.forEach(function(k) {
                if (!etTable[k] && !eTable[k]) {
                  issues.push({ level: 'warn', msg: 'EnemyPool "' + zone + '" formation[' + fi + '] refs unknown: ' + k });
                }
              });
            }
          });
        } else {
          // 旧格式兼容校验
          var enemies = (pool.enemies || '').split('|');
          for (var ei = 0; ei < enemies.length; ei += 2) {
            var eKey = enemies[ei];
            if (eKey && !eTable[eKey]) {
              issues.push({ level: 'warn', msg: 'EnemyPool "' + zone + '" refs unknown: ' + eKey });
            }
          }
        }
      }
    }

    // 检查武器/防具价格是否为数字
    ['WeaponConfig', 'ArmorConfig'].forEach(function(tn) {
      var table = cfg.configs[tn];
      if (!table) return;
      for (var id in table) {
        var item = table[id];
        if (item.cost && isNaN(parseInt(item.cost))) {
          issues.push({ level: 'warn', msg: tn + ' ' + id + ' cost not numeric: ' + item.cost });
        }
        if (item.atkBonus && isNaN(parseInt(item.atkBonus))) {
          issues.push({ level: 'warn', msg: tn + ' ' + id + ' atkBonus not numeric' });
        }
      }
    });

    // 检查 SkillConfig.effectKey 是否在 SkillEffects 中存在（Step 2 契约对齐）
    var skTable = cfg.configs['SkillConfig'];
    var fxTable = cfg.configs['SkillEffects'];
    if (skTable && fxTable && Object.keys(fxTable).length > 0) {
      for (var sid in skTable) {
        var sk = skTable[sid];
        if (sk && sk.effectKey && !fxTable[sk.effectKey]) {
          issues.push({ level: 'warn', msg: 'SkillConfig "' + sid + '" refs unknown effectKey: ' + sk.effectKey });
        }
      }
    }

    if (issues.length === 0) return [];
    return issues;
  }

  validateWithSchemas() {
    var cfg = window.Config;
    if (!cfg || !cfg.configs) return [{ level: 'fatal', msg: 'Config not loaded' }];
    var schemas = (window.DRL && window.DRL.ConfigSchemas) || window.ConfigSchemas;
    if (schemas && typeof schemas.validateAllTables === 'function') {
      return schemas.validateAllTables(cfg.configs);
    }
    return this.validate();
  }

  printReport() {
    var issues = this.validate();
    if (issues.length === 0) {
      console.log('%c[ConfigValidator] All checks passed', 'color:#60c060');
      return;
    }
    var errors = issues.filter(function(i) { return i.level === 'error' || i.level === 'fatal'; });
    var warns = issues.filter(function(i) { return i.level === 'warn'; });
    if (errors.length > 0) {
      console.error('%c[ConfigValidator] ' + errors.length + ' errors found:', 'color:#f04040;font-weight:bold');
      errors.forEach(function(i) { console.error('  - ' + i.msg); });
    }
    if (warns.length > 0) {
      console.warn('%c[ConfigValidator] ' + warns.length + ' warnings:', 'color:#f0a040');
      warns.forEach(function(i) { console.warn('  - ' + i.msg); });
    }
  }
}

DRL.register('Validator', new ConfigValidator());
