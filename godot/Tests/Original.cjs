// Run original, deterministic rules against their own tables. These observations
// are fixtures for the native test binary, never an input to the shipped game.
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const assert = require("node:assert/strict");
const root = path.resolve(__dirname, "../..");
const js = name => fs.readFileSync(path.join(root, "src/engine", name + ".js"), "utf8");
const table = name => JSON.parse(fs.readFileSync(path.join(root, "DragonRidgeLegend_Data",
    "StreamingAssets", "GeneratedData", name + ".json"), "utf8").replace(/^\uFEFF/, ""));
const tables = Object.fromEntries(["CalendarEvents","LevelCurve","GameParams","InnConfig","ShopConfig",
    "EnemyTemplateConfig","WeaponConfig","ArmorConfig","ConsumableConfig","SkillConfig","SkillEffects"].map(name => [name,table(name)]));
const locale=JSON.parse(fs.readFileSync(path.join(root,"DragonRidgeLegend_Data","StreamingAssets",
    "GeneratedData_Loc","LocalText_zh-CN.json"),"utf8").replace(/^\uFEFF/, ""));
const Config = {
    getTable(name) { assert.ok(Object.hasOwn(tables,name), name); return tables[name]; },
    getById(name,id) { return this.getTable(name)[id]; },
    getParamNum(key) { return Number(Object.values(tables.GameParams).find(x=>x.key === key).value); },
    get(key) { return locale[key]["zh-CN"]; }
};
const window = {Config};
const scope = vm.createContext({window, DRL:{register(name, value) {window[name] = value;}}});
for (const name of ["time_system","level_system","shop_system","mood_system","npc_relation_system"])
    vm.runInContext(js(name), scope, {filename:name+".js",timeout:1000});
const {TimeSys, LevelSys, ShopSys, MoodSys, NPCRelSys} = window;
const method = js("core").match(/^  _createDefaultSchedule\(\) \{[\s\S]+?^  \}/m);
assert.ok(method);
const initial = vm.runInContext("({"+method[0]+"})._createDefaultSchedule()",scope);
const calendar = [];
window.Game = {storyState:{woods_entered:true,cavern_entered:true}};
for (let i=0; i<96; i++) {
    const events = i===0 ? TimeSys.checkGlobalEvents(initial) : TimeSys.advanceWeek(initial);
    calendar.push({Week:initial.totalWeeks, Year:initial.year, Month:initial.month, Local:initial.week,
        Events:events.map(key=>key.replace(/^event_/,"")).sort()});
}
delete window.Game;
const levels = [], prices = [], social = [], conditions = [], exams = [];
const hero = {level:1,hp:50,xp:0,skills:[],stats:{STR:5,AGI:5,CON:5,CHA:5,INT:5,WIL:5}};
LevelSys.recalcCombatStats(hero);
for(let level=1;level<=20;level++){
    if(level>1) {
        hero.xp = LevelSys.xpNeeded(level-1);
        LevelSys.checkLevelUp(hero);
    }
    assert.equal(hero.level,level);
    levels.push({Level:level,Xp:LevelSys.xpNeeded(level),Health:hero.maxHp,Attack:hero.baseAtk,Defense:hero.baseDef});
}
const stock = [...ShopSys.getWeapons(), ...ShopSys.getArmors()];
for (const level of [1,8,15,20]) for (const value of [5,23.5,50,99.8,100]) for (const sale of [false,true]){
    const actor = {level, stats:{CHA:value},_marketDiscountWeek:sale};
    const cost = x => ShopSys.getDiscountedCost(actor,Number(x.cost));
    prices.push({Level:level,Charm:value,Sale:sale,Inn:ShopSys.getInnCost(actor),
        Potion:cost(ShopSys.getPotionInfo()),Gear:stock.map(cost)});
}
for (const value of [0,1,9,10,19,20,34,35,39,40,49,50,69,70,99,100,200]){
    const game={npcRelations:{hans:{affection:value}},scheduleState:{}};
    const items=NPCRelSys.getAvailableInteractions("hans",game);
    social.push({Affection:value,Title:NPCRelSys.getAffectionLevel(value).title,
        Actions:items.map(x=>[x.id.replace(/^act_social_/,""),x.costAP,x.costPatience].join("/"))});
}
for (const fatigue of [0,19,20,29,30,39,40,59,60,79,80,89,90,100])
for (const mood of [0,19,20,39,40,49,50,51,59,60,79,80,100]){
    const s={mood,fatigue};
    const factor=MoodSys.getStatGainMultiplier(s);
    TimeSys.refreshActionPoints(s);
    MoodSys.applyWeeklyDecay(s);
    conditions.push([fatigue,mood,s.actionPoints,s.fatigue,s.mood,factor]);
}
for(const grade of "DCBAS") for (const value of [17,18,34,35,44,45,54,55,64,65]){
    const stats=Object.fromEntries(Object.keys(hero.stats).map(k=>[k,value]));
    const count=Object.keys(stats).filter((_,i)=>{
        const mixed={...stats};
        Object.keys(stats).slice(i+1).forEach(k=>mixed[k]=5);
        return LevelSys.evaluateExam({stats:mixed},grade).passed;
    }).length;
    exams.push([grade,value,count].join("/"));
}
// Inputs below vary the rank, rounding order, buffs and execute boundary.
// Reuse the native game's first random sample so both calculations see the same die.
for (const name of ["skill_system","status_effects","battle_system"])
    vm.runInContext(js(name), scope, {filename:name+".js",timeout:1000});
const engine=window.SkillSys;
vm.runInContext("Math.random=()=>sample",scope);
const hits=[];
const strikeMethods={
    Skill:"power_strike", Wheel:"whirlwind", Counter:"last_stand", Break:"armor_break",
    Vital:"vital_strike", Legend:"legend_strike"
};
for(const [move,stem] of Object.entries(strikeMethods)){
    const ranks=Object.values(tables.SkillConfig).filter(s=>s.key==="skill_"+stem || s.key==="skill_"+stem+"_ii");
    for(const rank of ranks) for(const seed of [1738,932,1890]) for(const boosted of [false,true]){
        const level=Number(rank.unlockLevel);
        const health=seed===1738?2999:seed===932?3000:3001;
        const actor={level,stats:{INT:boosted?63.5:5},baseAtk:levels[level-1].Attack,hp:20,maxHp:100,
            rallyStacks:boosted?2:0,atkBuff:boosted?2:0,atkBuffMult:level>=11?0.75:0.5,
            _awakeningTurns:boosted?2:0,_awakeningAtkBuff:0.4,blessingStacks:boosted?1:0};
        const enemy={key:"forest_boar",row:move==="Legend"?"back":"front",hp:health,maxHp:10000,def:15};
        const effect=engine.getSkillEffect(rank.effectKey);
        const result={messages:[]};
        scope.sample=((Math.imul(1664525,seed)+1013904223)>>>0)/4294967296;
        const handler=({Break:"_execArmorBreakWithPosition",Vital:"_execVitalStrikeWithPosition",
            Legend:"_execLegendStrikeWithPosition"})[move];
        if(["Skill","Wheel","Counter"].includes(move))
            engine._execDamageWithPosition(effect,actor,enemy,result,rank.targetTag);
        else engine[handler](effect,actor,enemy,result,rank.targetTag);
        assert.ok(enemy.hp>0,"skill sample clipped to remaining HP");
        hits.push({Move:move,Level:level,Seed:seed,Boost:boosted,Hp:health,
            Attack:engine.getHeroAtk(actor),Damage:health-enemy.hp,Rally:actor.rallyStacks});
    }
}
const attacks=[];
const specials=[...new Set(Object.values(tables.EnemyTemplateConfig).map(m=>m.special))].filter(k=>k!=="0");
assert.equal(specials.length,38);
for (const key of specials) for (const attack of [27,47]) for (const shield of [0,9]) {
    const target = {level:1, stats:{CON:97, WIL:80}, hp:195, maxHp:195, baseDef:29, skills:[],
        blessingStacks:5, atkBuff:3, _combatShield:shield, poisonTurns:0, stunTurns:0};
    target._defendStance=engine.getDefendExtraDef(target);
    const enemy = {name:key, special:key, hp:600, maxHp:1000, def:15, defBuff:0, atk:attack};
    const hit=window.BattleSys._enemySpecial(target,enemy,{ref:target});
    assert.ok(!hit.heroDead && target.hp===195-hit.dmg, key);
    attacks.push({Key:key,Attack:attack,Shield:shield,Damage:hit.dmg,Blocked:shield-target._combatShield,
        Poison:target.poisonTurns,Stun:target.stunTurns,Blessings:target.blessingStacks,Cry:target.atkBuff,
        Health:enemy.hp,Defense:enemy.def+enemy.defBuff,Power:enemy.atk});
}
function setRolls(seed) {
    let state=seed;
    scope.nextRoll=()=>{
        state=(Math.imul(1664525,state)+1013904223)>>>0;
        return state/4294967296;
    };
}
vm.runInContext("Math.random=()=>nextRoll()",scope);
const strikes=[];
for(const level of [1,20]) for(const combo of [0,1,3,5,9]) for(const seed of [1972,31,700,21,896,1]) {
    setRolls(seed);
    const bs=window.BattleSys;
    const actor={level,stats:{AGI:5},hp:50,maxHp:50,baseAtk:levels[level-1].Attack,
        passives:level===20?["passive_fatal_chain"]:[]};
    const enemy={key:"forest_boar",row:"front",position:0,hp:10000,maxHp:10000,def:15};
    Object.assign(bs,{currentEnemies:[enemy],inBattle:true,heroEnergy:20,energyMax:100,comboCount:combo});
    const hit=bs.playerAttack(actor,0);
    assert.ok(hit.dmg>=0 && hit.dmg===10000-enemy.hp && enemy.hp>0);
    strikes.push({Level:level,Combo:combo,Seed:seed,Hit:hit.hit,Crit:hit.crit,
        Damage:hit.dmg,Energy:bs.heroEnergy,After:bs.comboCount});
}
const afflictions=[];
for(const will of [5,20,25,50,75,100]) for(const seed of [1,1972,31,3379,1929,896,700]){
    const target={stats:{WIL:will},shadowErosionTurns:2,shadowErosionStacks:1};
    setRolls(seed);
    window.StatusFX.applyShadowErosion(target,1,3);
    window.StatusFX.applyBurn(target,3);
    window.StatusFX.applyFear(target,1);
    afflictions.push({Will:will,Seed:seed,Resist:LevelSys.getStatusResist(target),
        Erosion:target.shadowErosionTurns,Burn:target.burnTurns,Skip:window.StatusFX.getFearSkipChance(target)});
}
const costs=[];
for(const def of Object.values(tables.SkillConfig).filter(s=>s.category!=="passive")){
    const level=Number(def.unlockLevel);
    const key=def.category==="upgrade"?def.replaces:def.key;
    const hero={level,skills:[key,def.key],hp:100,maxHp:400,
        passives:Object.values(tables.SkillConfig).filter(s=>s.category==="passive" && Number(s.unlockLevel)<=level).map(s=>s.key)};
    window.BattleSys.heroEnergy=100;
    const effective=engine.getEffectiveSkillDef(key,hero);
    assert.equal(effective.key,def.key);
    const energy=engine._getEnergyCost(effective);
    assert.ok(engine.canUse(key,hero).ok, "regular skill use "+key);
    const effect=engine.getSkillEffect(effective.effectKey);
    const limit=effect.type==="conditional_damage"?Number(effect.hpThresholdPercent)*hero.maxHp:0;
    if(limit){
        hero.hp=limit;
        assert.equal(engine.canUse(key,hero).reason,"hp_too_high");
        hero.hp--;
        assert.ok(engine.canUse(key,hero).ok);
    }
    costs.push({Key:def.key,Level:level,Energy:energy,Limit:limit,Guard:window.BattleSys.playerDefend(hero).extraDef});
}
const ticks=[];
for (const level of [1,10,20]) for(const hp of [1,4,16,50]) for(const [poison,burn] of [[2,0],[0,2],[2,2]]) {
    const actor={hp,maxHp:levels[level-1].Health,poisonTurns:poison,burnTurns:burn};
    const dead=window.StatusFX.processPlayerTurn(actor);
    ticks.push({Level:level,Hp:hp,Poison:poison,Burn:burn,Dead:dead,Remaining:actor.hp,
        PoisonLeft:actor.poisonTurns,BurnLeft:actor.burnTurns});
}
const groups={Costs:costs,Ticks:ticks,Calendar:calendar,Levels:levels,Prices:prices,Social:social,Conditions:conditions,Exams:exams,Hits:hits,Strikes:strikes,Attacks:attacks,Afflictions:afflictions};
const expected="{\n"+Object.entries(groups).map(([key,rows])=>
    "  "+JSON.stringify(key)+": [\n"+rows.map(row=>"    "+JSON.stringify(row)).join(",\n")+"\n  ]").join(",\n")+"\n}\n";
const file=path.join(__dirname,"Fixtures/original.json");
if (require.main===module && process.argv[2]==="--write") fs.writeFileSync(file,expected);
assert.ok(fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n")===expected,"Original engine observations changed. Inspect Tests/Original.cjs before refreshing.");
console.log("PASS original JavaScript engine, 96 weeks, 20 levels, 40 shops, 17 social thresholds, 182 conditions, 50 exam cases, 54 skill hits, 60 normal attacks, 13 skill costs, 36 turn starts, 152 enemy specials, 42 status cases");
