// shop_system.js — 商店/旅店逻辑
// 从WeaponConfig, ArmorConfig, ConsumableConfig读取商品

class ShopSystem {
  getDiscountedCost(hero, baseCost) {
    var discount = window.LevelSys ? window.LevelSys.getShopDiscount(hero) : 0;
    discount = Math.min(discount, 0.30);
    var cost = Math.floor(baseCost * (1 - discount));
    if (hero && hero._marketDiscountWeek) cost = Math.floor(cost * 0.8);
    return Math.max(0, cost);
  }

  getWeapons() {
    const cfg = window.Config;
    const table = cfg ? cfg.getTable('WeaponConfig') : {};
    const all = Object.values(table).sort((a, b) => parseInt(a.tier) - parseInt(b.tier));
    // 修复：ShopConfig.json 的商品池此前从未被读取（商店无视分级上架）。
    // 现在优先按商店定义的 weaponPool（管道 id 列表）上架，无定义时回退全量。
    const shop = cfg ? cfg.getTable('ShopConfig') : {};
    const shopDef = shop && Object.values(shop)[0];
    if (shopDef && shopDef.weaponPool) {
      const pooled = [];
      String(shopDef.weaponPool).split('|').forEach(function(id) {
        const entry = id ? table[id] : null;
        if (entry) pooled.push(entry);
      });
      if (pooled.length > 0) return pooled;
    }
    return all;
  }

  getArmors() {
    const cfg = window.Config;
    const table = cfg ? cfg.getTable('ArmorConfig') : {};
    const all = Object.values(table).sort((a, b) => parseInt(a.tier) - parseInt(b.tier));
    const shop = cfg ? cfg.getTable('ShopConfig') : {};
    const shopDef = shop && Object.values(shop)[0];
    if (shopDef && shopDef.armorPool) {
      const pooled = [];
      String(shopDef.armorPool).split('|').forEach(function(id) {
        const entry = id ? table[id] : null;
        if (entry) pooled.push(entry);
      });
      if (pooled.length > 0) return pooled;
    }
    return all;
  }

  getPotionInfo() {
    const table = window.Config ? window.Config.getTable('ConsumableConfig') : {};
    for (const [_, entry] of Object.entries(table)) {
      if (entry.type === 'heal') return entry;
    }
    return { cost: '25', maxCarry: '10', healPercent: '0.40' };
  }

  canBuyWeapon(hero, weaponEntry) {
    const baseCost = parseInt(weaponEntry.cost);
    const cost = this.getDiscountedCost(hero, baseCost);
    if (hero.gold < cost) return { ok: false, reason: 'not_enough_gold' };
    const currentAtk = hero.weapon ? (parseInt(hero.weapon.atkBonus) || hero.weapon.atk || 0) : 0;
    const newAtk = parseInt(weaponEntry.atkBonus);
    if (currentAtk >= newAtk) return { ok: false, reason: 'already_have_better' };
    return { ok: true, cost, baseCost };
  }

  canBuyArmor(hero, armorEntry) {
    const baseCost = parseInt(armorEntry.cost);
    const cost = this.getDiscountedCost(hero, baseCost);
    if (hero.gold < cost) return { ok: false, reason: 'not_enough_gold' };
    const currentDef = hero.armor ? (parseInt(hero.armor.defBonus) || hero.armor.def || 0) : 0;
    const newDef = parseInt(armorEntry.defBonus);
    if (currentDef >= newDef) return { ok: false, reason: 'already_have_better' };
    return { ok: true, cost, baseCost };
  }

  canBuyPotion(hero) {
    const info = this.getPotionInfo();
    const baseCost = parseInt(info.cost || '25');
    const cost = this.getDiscountedCost(hero, baseCost);
    const max = parseInt(info.maxCarry || '10');
    if (hero.gold < cost) return { ok: false, reason: 'not_enough_gold' };
    if (hero.potions >= max) return { ok: false, reason: 'max_capacity' };
    return { ok: true, cost, baseCost };
  }

  buyWeapon(hero, weaponEntry) {
    const check = this.canBuyWeapon(hero, weaponEntry);
    if (!check.ok) return check;
    hero.gold -= check.cost;
    hero.weapon = weaponEntry;
    this._notify(['gold', 'weapon']);
    return { ok: true, cost: check.cost, item: weaponEntry };
  }

  buyArmor(hero, armorEntry) {
    const check = this.canBuyArmor(hero, armorEntry);
    if (!check.ok) return check;
    hero.gold -= check.cost;
    hero.armor = armorEntry;
    this._notify(['gold', 'armor']);
    return { ok: true, cost: check.cost, item: armorEntry };
  }

  buyPotion(hero) {
    const check = this.canBuyPotion(hero);
    if (!check.ok) return check;
    hero.gold -= check.cost;
    hero.potions++;
    this._notify(['gold', 'potions']);
    return { ok: true, cost: check.cost };
  }

  // Broadcast hero state change so the stat bar refreshes without an explicit
  // renderStats call at every call site. Legacy explicit calls stay in place;
  // Renderer dedupes redundant repaints via its state signature.
  _notify(keys) {
    if (window.Game && typeof window.Game.notifyHeroChange === 'function') {
      window.Game.notifyHeroChange(keys);
    }
  }

  getInnCost(hero) {
    const cfg = window.Config;
    var base = 30, perLevel = 2, cap = 60;
    if (cfg) {
      // 修复：优先读 InnConfig.json（此前整表从未被读取），缺失时回退 GameParams
      const innTable = cfg.getTable('InnConfig');
      const inn = innTable && Object.values(innTable)[0];
      if (inn && inn.baseCost !== undefined) {
        base = parseInt(inn.baseCost) || 30;
        perLevel = parseInt(inn.costPerLevel) || 2;
        cap = parseInt(inn.maxCost) || 60;
      } else {
        base = cfg.getParamNum('innCostBase', 30);
        perLevel = cfg.getParamNum('innCostPerLevel', 2);
        cap = cfg.getParamNum('innCostCap', 60);
      }
    }
    var rawCost = Math.min(base + hero.level * perLevel, cap);
    return this.getDiscountedCost(hero, rawCost);
  }

  canRest(hero) {
    const cost = this.getInnCost(hero);
    if (hero.gold < cost) return { ok: false, reason: 'not_enough_gold' };
    if (hero.hp >= hero.maxHp) return { ok: false, reason: 'already_full_hp' };
    return { ok: true, cost };
  }

  rest(hero) {
    const check = this.canRest(hero);
    if (!check.ok) return check;
    hero.gold -= check.cost;
    hero.hp = hero.maxHp;
    if (window.StatusFX) window.StatusFX.clearAll(hero);
    return { ok: true, cost: check.cost };
  }
}

DRL.register('ShopSys', new ShopSystem());
