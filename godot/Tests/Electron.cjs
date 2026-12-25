// Exercise the original GameCore -> SaveManager -> Electron IPC boundary.
// The game, configuration and serializer run unchanged. The IPC adapter is in memory.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const assert=require("node:assert/strict");
const base=path.resolve(__dirname,"../..");
const source=path.join(base,"DragonRidgeLegend_Data","StreamingAssets");
const fixture=path.join(__dirname,"Fixtures","electron.json");

async function snapshots() {
    const slots=[];
    const gameAPI={
        async loadAllConfigs(){
            const files=fs.readdirSync(source,{recursive:true})
                .filter(name=>name.startsWith("GeneratedData") && name.endsWith(".json"));
            return Object.fromEntries(files.map(name=>[path.basename(name,".json"),
                JSON.parse(fs.readFileSync(path.join(source,name),"utf8").replace(/^\uFEFF/,""))]));
        },
        async saveGame(slot,data) {
            slots[slot]=JSON.parse(JSON.stringify(data));
            return {success:true};
        }
    };
    const window={gameAPI};
    const engine=vm.createContext({window,console,Date:class extends Date { static now(){return 1778880000000;} },
        DRL:{register(name,obj){window[name]=obj;}}});
    for (const name of ["config_loader","save_manager","level_system","time_system","npc_relation_system",
        "skill_system","ending_system","achievement_system","party_system","core"]) {
        const file=path.join(base,"src","engine",name+".js");
        vm.runInContext(fs.readFileSync(file,"utf8"),engine,{filename:name+".js",timeout:1000});
    }
    const {Config,Game,LevelSys,NPCRelSys,PartySys,TimeSys,AchieveSys,SkillSys}=window;
    await Config.init();
    await PartySys.init();
    Game.newGame();
    await Game.saveGame(0);
    const hero=Game.hero, week=Game.scheduleState,flags=Game.storyState;
    flags.intro_shown=true;
    function level(target) {
        while(hero.level<target) {
            hero.xp=LevelSys.xpNeeded(hero.level);
            LevelSys.checkLevelUp(hero);
        }
    }
    function advance(target) {
        while(week.totalWeeks<target)TimeSys.advanceWeek(week);
    }
    level(4);
    flags.woods_entered=true;
    flags._zoneClearedEnemies={woods:["暗影史莱姆","地精斥候","暗影野猪"]};
    flags.forest_cleared=true;
    hero.gold=375;hero.potions=4;hero.xp=27;hero.hp=32;
    hero.armor=Config.getById("ArmorConfig","armor_2");
    hero.stats.STR=24.5;
    hero.blessingStacks=2;
    advance(4);
    week.examResults[4]=LevelSys.evaluateExam(hero,"D");
    week.courseScores.combat=6;
    Game._playTimeMin=34;
    AchieveSys.totalKills=14;
    SkillSys.cooldowns.skill_whirlwind=1;
    await Game.saveGame(1);

    level(13);advance(13);
    Object.assign(flags,{cavern_entered:true,defeated_zeras:true,met_elena:true,defeated_shadow_whelp:true,
        boulder_town_unlocked:true,luminara_city_unlocked:true,luminara_ruins_entered:true,
        blade_awakened:true,dragon_contract:true,dream_of_dragon:true,ancient_text_read:3,
        dragon_scale_collected:1,focus_sword:true});
    Game.currentTown="luminara";
    Game.currentQuest={key:"quest_cavern_cleared",name:"洞窟"};
    Object.assign(hero.stats,{STR:45,AGI:36,CON:51,CHA:12,WIL:42,INT:28});
    week.examResults[8]=LevelSys.evaluateExam(hero,"C");
    week.examResults[12]=LevelSys.evaluateExam(hero,"B");
    week.actionPoints=4;week.patiencePoints=2;week.darkValue=10;
    week.courseScores.magic=9;
    hero.talents.push("str_t1_sword_mastery");
    hero._talentGoldSpent=120;
    await NPCRelSys.init(Game);
    Object.assign(Game.npcRelations.npc_elena,{affection:53,affinity:2.3});
    NPCRelSys.checkRelationEvents("npc_elena",Game);
    NPCRelSys.recordInteraction("npc_elena",Game);
    assert(PartySys.recruit("elena",Game).ok);
    AchieveSys.totalKills=47;
    Game._playTimeMin=111;
    LevelSys.recalcCombatStats(hero);
    hero.hp=hero.maxHp-23;
    await Game.saveGame(2);

    level(20);advance(21);
    Game.currentTown="capital";
    flags.capital_unlocked=true;
    Object.assign(flags,{defeated_mordred:true,defeated_void_voice:true,peak_entered:true,capital_underground_entered:true,
        defeated_wild_guardian:true,defeated_ancient_dragon_golem:true,shadow_memory_witnessed:true,
        boss_defeated:true,game_completed:true,dragon_defeated:true,final_purify:true,netharion_purified:true});
    PartySys.dismiss("elena",Game);
    AchieveSys.totalKills=100;
    Game._playTimeMin=191;
    await Game.saveGame(3);
    level(22);
    hero.xp=71;
    await Game.saveGame(4);
    return slots;
}
module.exports=async function compare() {
    const slots=await snapshots();
    const json=JSON.stringify(slots,null,2)+"\n";
    if(process.argv.includes("--write"))fs.writeFileSync(fixture,json);
    assert.deepEqual(JSON.parse(fs.readFileSync(fixture,"utf8")),slots);
    console.log("PASS 5 original GameCore.saveGame captures, opening, forest, contract, ending, post-curve");
};
if (require.main===module) module.exports();
