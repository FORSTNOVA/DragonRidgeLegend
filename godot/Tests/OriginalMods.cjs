// Execute ModManager from Electron against the same sample shipped with Godot.
const fs = require("node:fs"), path = require("node:path"), vm = require("node:vm");
const assert = require("node:assert/strict");
const dir=path.resolve(__dirname,"../Docs/OriginalMod");
const read=file=>JSON.parse(fs.readFileSync(path.join(dir,file),"utf8"));
const manifest=read("mod.manifest.json");
const window={gameAPI:{
    async listMods(){return [{name:"OriginalMod",manifest}]},
    async getModConfig(name,file){
        assert.equal(name,"OriginalMod");
        return read(path.join("config",file));
    }
}};
const source=fs.readFileSync(path.resolve(__dirname,"../../src/engine/mod_manager.js"),"utf8");
vm.runInNewContext(source,{window,DRL:{register(name,value){window[name]=value}},console},{timeout:1000});
// Compare the four actual setSize/center calls before OS scaling rounds the frame.
function compareWindowSizes() {
    const main=fs.readFileSync(path.resolve(__dirname,"../../main.js"),"utf8");
    const host=fs.readFileSync(path.resolve(__dirname,"../Tools/Native/WindowHost.cjs"),"utf8");
    const original=main.match(/const WINDOW_SIZES\s*=[\s\S]*?ipcMain\.handle\('set-window-size'[\s\S]*?\n\}\);/);
    const current=host.match(/const sizes=\{.*?\};/);
    const handler=host.match(/handle\('drl-size'[\s\S]*?\n\}\);/);
    assert.ok(original && current && handler,"Missing size definitions");
    const handlers=new Map(), calls=[];
    const handle=(name,fn)=>handlers.set(name,fn);
    const mainWindow={setSize(...args){calls.push(args)},center(){calls.push("center")}};
    vm.runInNewContext(original[0],{mainWindow,ipcMain:{handle}},{timeout:1000});
    vm.runInNewContext(current[0]+"\n"+handler[0],{handle},{timeout:1000});
    for (const size of ["small","medium","large","full"]) {
        assert.equal(handlers.get("set-window-size")({},size),true);
        const expected=calls.splice(0);
        assert.equal(handlers.get("drl-size")(mainWindow,size),true);
        assert.deepEqual(calls.splice(0),expected);
    }
    assert.throws(()=>handlers.get("drl-size")(mainWindow,"invalid"),/Unknown window size/);
    console.log("PASS original Electron window size requests and centering, all four presets");
}
compareWindowSizes();
async function check(){
    const mods=window.ModMgr;
    await mods.init();
    const result=await mods.applyOverrides({EnemyPoolConfig:{woods:{}}});
    assert.equal(mods.mods[0].priority,0);
    assert.equal(mods.conflictLog.length,1);
    assert.equal(result.EnemyPoolConfig.woods.formations[3].front[0],"ash_wolf");
    assert.equal(result.EnemyTemplateConfig.ash_wolf.hp,24);
    const shop=result.ShopConfig.shop_blacksmith;
    assert.equal(shop.weaponPool.split("|")[4],"weapon_ash");
    assert.equal(shop.armorPool.split("|")[4],"armor_oak");
    function zh(key){return result["LocalText_zh-CN"][key]["zh-CN"]}
    assert.equal(zh(result.WeaponConfig.weapon_ash.nameKey),"白蜡木短枪");
    assert.match(zh(result.NpcDialogue.npc_talk_hans.defaultTextKey),/灰狼/);
    assert.match(zh(result.DialogueConfig.dialogue_elder_gives_sword.textKey),/前爪/);
    assert.equal(zh(result.QuestConfig.quest_prologue.nameKey),"林边的脚印");
    assert.equal(result.LocalText_en[result.QuestConfig.quest_prologue.nameKey].en,"Tracks at the Forest Edge");
    assert.equal(result.LocalText_en[result.WeaponConfig.weapon_ash.nameKey].en,"Ash Spear");
    const patrol=path.resolve(dir,"../PatrolMod");
    const sample=file=>JSON.parse(fs.readFileSync(path.join(patrol,file),"utf8"));
    window.gameAPI.listMods=async()=>[{name:"PatrolMod",manifest:sample("mod.manifest.json")}];
    window.gameAPI.getModConfig=async(name,file)=>{
        assert.equal(name,"PatrolMod");
        return sample(path.join("config",file));
    };
    await mods.init();
    const baseline=Object.fromEntries(Object.entries(require("../Data/Bindings.json").Tables)
        .map(([key,rows])=>[key,Object.fromEntries(Object.entries(rows).map(([id,r])=>[id,r.Source]))]));
    const context={window,setTimeout,DRL:{register(name,value){window[name]=value}},console};
    for(const file of ["config_loader","battle_system","story_engine","dialogue_engine","achievement_system","time_system","npc_relation_system","mood_system","activity_system","core"]){
        const code=fs.readFileSync(path.resolve(__dirname,"../../src/engine",file+".js"),"utf8");
        vm.runInNewContext(code,context,{timeout:1000});
    }
    const cfg=window.Config, battle=window.BattleSys;
    cfg.configs=await mods.applyOverrides(baseline);
    await cfg.loadLocText();
    await window.StoryEng.loadAll();
    await window.DialogueEng.loadAll();
    assert.equal(cfg.configs.ShopConfig.shop_blacksmith.npcKey,"npc_bram");
    assert.equal(cfg.configs.InnConfig.inn_boar_rest.npcKey,"npc_iris");
    assert.equal(cfg.get(cfg.configs.ConsumableConfig.consumable_potion.nameKey),"松香露");
    assert.equal(cfg.configs.SkillEffects.eff_armor_break.vfxKey,"vfx_burn");
    const badges=window.AchieveSys;
    await badges.init();
    const state={level:Number(cfg.configs.HeroConfig["6"].value),gold:30,hp:93,maxHp:93};
    window.Game.storyState={};
    window.Game.hero=state;
    assert.equal(window.Game.canTravelTo("boulder"),false);
    window.Game.storyState.intro_shown=true;
    assert.equal(window.Game.canTravelTo("boulder"),true);
    assert.deepEqual(Array.from(window.Game.getAllTowns(),t=>t.key),["boulder","ashford","luminara","capital","pinepost"]);
    assert.equal(window.Game.getTownDef("ashford").hiddenZones[0].requireFlag,"met_elena");
    assert.equal(window.Game.canTravelTo("pinepost"),true);
    assert.equal(window.Game.getTownDef("pinepost").zones[0].key,"mist_road");
    assert.equal(window.Game.getTownDef("ashford").hiddenZones[1].key,"lamp_hill");
    console.log("PASS original GameCore, town order, story unlock and secret area requirement");
    await window.NPCRelSys.init(window.Game);
    const guide=window.Game.npcRelations.npc_iris;
    assert.equal(cfg.get(cfg.getById("NpcConfig","npc_iris").nameKey),"伊莉丝");
    assert.equal(guide.affection,0);
    guide.affection=50;
    assert.deepEqual(Array.from(window.NPCRelSys.checkRelationEvents("npc_iris",window.Game),r=>r.type),["memory","confession"]);
    assert.equal(window.NPCRelSys.checkRelationEvents("npc_iris",window.Game).length,0);
    console.log("PASS original NPCRelationSystem added residents, memories and one-time events");
    badges.checkAll(state);
    assert.equal(badges.achievements.achieve_rank_apprentice.earned,true);
    assert.equal(badges.achievements.achieve_rank_patrol.earned,false);
    const dates=window.TimeSys.checkGlobalEvents({year:1,month:3,season:"spring",week:1,totalWeeks:1});
    assert.ok(dates.includes("rank_oath"));
    window.Game.storyState.forest_entered=true;
    badges.checkAll(state);
    assert.equal(badges.achievements.achieve_rank_patrol.earned,true);
    assert.equal(cfg.configs.AchievementReward.reward_rank_apprentice.rewardKey,cfg.configs.TitleConfig["8"].key);
    assert.equal(badges.achievements.achieve_rank_patrol.name,"踏入林间");
    console.log("PASS original AchievementSystem + TimeSystem, mod level, forest flag and calendar event");
    const activity=window.ActivitySys;
    await activity.init();
    const schedule={season:"spring",totalWeeks:1,actionPoints:5,patiencePoints:3,mood:50,fatigue:0,courseScores:{},activitiesDone:[]};
    const fresh={...state,stats:{STR:5,CHA:5},xp:0};
    const start={...schedule,mood:100,actionPoints:10,activitiesDone:[]};
    activity.execute("act_work_tracks",{},{hero:fresh,scheduleState:start});
    assert.deepEqual([fresh.gold,fresh.stats.CHA,start.actionPoints],[46,5.72,9]);
    const student={...state,stats:{STR:5,AGI:5,CHA:5,INT:5},xp:0};
    Object.assign(window.Game,{hero:student,scheduleState:schedule});
    const visible=activity.getAvailableActivities(window.Game).map(a=>a.id);
    assert.equal(activity.definitions.act_explore_mist_road.category,"combat");
    assert.deepEqual(["costAP","costPatience","costGold"].map(k=>activity.definitions.act_explore_mist_road[k]),[3,1,4]);
    assert.ok(visible.includes("act_work_tracks") && !visible.includes("act_work_watch") && !visible.includes("act_work_ferry"));
    assert.equal(activity.execute("act_work_tracks",{},window.Game).success,true);
    assert.deepEqual([student.gold,student.stats.CHA,schedule.actionPoints,schedule.patiencePoints],[46,5.6,4,3]);
    assert.equal(activity.execute("act_study_trails",{},window.Game).success,true);
    assert.deepEqual([student.gold,student.stats.INT,schedule.courseScores.trails,schedule.fatigue],[41,6.2,5,1]);
    assert.equal(activity.execute("act_social_stars",{npcKey:"npc_iris"},window.Game).success,true);
    assert.deepEqual([guide.affection,guide.affinity,schedule.patiencePoints],[54,0.2,2]);
    console.log("PASS original ActivitySystem + MoodSystem, job, extra course and outing");
    const first=window.StoryEng.startStory("story_forest");
    const line=window.StoryEng.advance(first.next);
    assert.equal(line.speaker,"npc_hans");
    assert.equal(line.textKey,"dialogue_ranks");
    assert.match(window.DialogueEng.getText(line.textKey),/铁匠铺.*旋风斩/);
    const action=window.StoryEng.advance(line.next);
    assert.equal(action.type,"action");
    window.StoryEng.executeAction(action.action);
    assert.ok(window.Game.storyState.patrol_briefed && window.Game.storyState.zone_lamp_hill_unlocked);
    assert.equal(window.Game.currentQuest.name,"林中追迹");
    assert.equal(window.StoryEng.advance(action.next).textKey,"narrative_forest_first_hint");
    console.log("PASS original StoryEngine + DialogueEngine, inserted pages, flag, quest, zone and resume node");
    const lastNode=window.StoryEng.getCurrentNode();
    window.StoryEng.executeAction("set_flag|before_marker|set_dialogue|first_one|set_flag|after_marker");
    assert.ok(window.Game.storyState.before_marker && window.Game.storyState.after_marker);
    assert.equal(window.StoryEng.getCurrentNode(),lastNode);
    console.log("PASS original set_dialogue consumes its argument and preserves the cursor and subsequent actions");
    const lamp=window.StoryEng.triggerByType("enemy_defeated|forest_boar");
    assert.equal(window.StoryEng.evaluateCondition(lamp.condition),false);
    window.Game.setFlag("mist_road_entered");
    assert.equal(window.StoryEng.evaluateCondition(lamp.condition),true);
    const reply=window.StoryEng.advance(lamp.trueNode);
    assert.match(window.DialogueEng.getText(reply.textKey),/梯子.*小灯/);
    window.StoryEng.executeAction(window.StoryEng.advance(reply.next).action);
    assert.equal(window.Game.currentQuest.name,"灯火归途");
    assert.equal(window.StoryEng.evaluateCondition(lamp.condition),false);
    console.log("PASS original conditional victory scene, new quest, flag and no repeat");
    battle.startEncounter(0,"woods","ashford");
    const units=Array.from(battle.currentEnemies,e=>[e.key,e.position,e.row,e.hp]);
    assert.deepEqual(units,[["shadow_slime",0,"front",40],["shadow_slime",1,"front",40],
        ["forest_boar",2,"back",38],["goblin_scout",3,"back",36]]);
    assert.equal(battle.heroEnergy,80);
    for (const file of ["level_system","skill_system"]) {
        vm.runInNewContext(fs.readFileSync(path.resolve(__dirname,"../../src/engine",file+".js"),"utf8"),context,{timeout:1000});
    }
    const warrior={level:2,skills:["skill_power_strike"],xp:window.LevelSys.xpNeeded(2),stats:{STR:5,CON:5},
        maxHp:75,hp:75,talents:[],passives:[]};
    window.LevelSys.checkLevelUp(warrior);
    assert.equal(warrior.level,3);
    assert.ok(warrior.skills.includes("skill_armor_break") && warrior.skills.includes("skill_whirlwind"));
    const breaker=window.SkillSys.getSkillDef("skill_armor_break");
    assert.equal(breaker.targetTag,"ranged");
    assert.equal(window.SkillSys._getEnergyCost(breaker),0);
    for(const [tag,ratio] of [["ranged",.7],["magic",.7],["pierce",.8],["aoe",1],["melee",0]])
        assert.equal(battle.calcDamageModifier(battle.currentEnemies[3],tag),ratio);
    assert.equal(battle.getValidTargets("melee").length,2);
    assert.equal(battle.getValidTargets("ranged").length,4);
    console.log("PASS original LevelSystem + SkillSystem, extra unlock, front protection and five formation modifiers");
    window.Game.updateQuest(window.Game.getLevelStory(3).quest);
    assert.equal(window.Game.currentQuest.name,"林中追迹");
    assert.match(window.Game.currentQuest.desc,/斥候/);
    assert.match(window.Game.getTownStoryText(),/伊莉丝/);
    window.Game.storyState.boulder_town_unlocked=true;
    assert.match(window.Game.getTownStoryText(),/矿镇/);
    console.log("PASS original level quest and order of conditional town notices");
    battle.startEncounter(0,"mist_road","pinepost");
    assert.deepEqual(Array.from(battle.currentEnemies,e=>e.key),["forest_boar"]);
    console.log("PASS original GameCore and BattleSystem fifth town, appended hidden area and extra encounter");
    cfg.configs.EnemyPoolConfig.woods={enemies:"enemy_slime|0.25|enemy_boar|0.75"};
    assert.deepEqual(Array.from(cfg.getFormationsForZone("woods"),g=>g.weight),[25,75]);
    cfg.configs.EnemyPoolConfig.woods={formations:[{front:["enemy_slime","shadow_slime"],back:[],weight:1}]};
    battle.startEncounter(0,"woods","ashford");
    assert.deepEqual(Array.from(battle.currentEnemies,e=>e.hp),[47,40]);
    console.log("PASS original ConfigLoader + BattleSystem, PatrolMod ranks, legacy weights and split slime stats");
    const beacon=file=>JSON.parse(fs.readFileSync(path.join(dir,"../BeaconMod",file),"utf8"));
    window.gameAPI.listMods=async()=>[{name:"BeaconMod",manifest:beacon("mod.manifest.json")}];
    window.gameAPI.getModConfig=async(name,file)=>{
        assert.equal(name,"BeaconMod");
        return beacon(path.join("config",file));
    };
    await mods.init();
    cfg.configs=await mods.applyOverrides(baseline);
    const engine=window.StoryEng, skills=window.SkillSys;
    // Electron auto-registers eight stories. Exercise its actual node traversal
    // with the additional tables explicitly registered from ConfigLoader.
    engine.stories.story_beacon=cfg.getById("Story_Beacon","story_beacon");
    engine.stories.scenario_wake=cfg.getById("Scenario_Wake","scenario_wake");
    const river=engine.startStory("story_beacon");
    assert.equal(river.type,"cutscene");
    assert.equal(river.duration,"0");
    const hans=engine.advance(river.next), choices=engine.advance(hans.next).choices;
    assert.equal(hans.speaker,"npc_hans");
    for(const [language,label] of [["zh-CN","渡灯人"],["en","The Last Ferryman"]]){
        cfg.locale=language;
        await cfg.loadLocText();
        assert.equal(cfg.get(engine.activeStory.nameKey),label);
    }
    assert.equal(cfg.get(choices[0].textKey),"Light the bow lantern");
    assert.equal(choices.length,3);
    const light=engine.advance(choices[0].next), lesson=engine.advance(light.next);
    assert.equal(lesson.action.split("|")[1],"skill_lantern");
    const duel=engine.advance(engine.advance(lesson.next).next);
    assert.equal(duel.type,"battle");
    const wisp=battle.startScriptedBattle(duel.enemyKey);
    assert.deepEqual([wisp.key,wisp.name,wisp.hp,wisp.def],["river_wisp","Lost Wisp",64,6]);
    const finalNode=engine.advance(engine.advance(duel.next).next);
    assert.equal(engine.startStory(finalNode.nextStory).type,"condition");
    const lantern=skills.getSkillDef("skill_lantern");
    assert.equal(lantern.targetTag,"pierce");
    assert.equal(skills._getEnergyCost(lantern),20);
    assert.equal(skills.getEffectiveSkillDef(lantern.key,{skills:["skill_lantern_ii"]}).key,"skill_lantern_ii");
    const program=skills.getSkillEffect(lantern.effectKey);
    assert.deepEqual(program.steps.map(s=>s.op),["shatter","hit","burn","drain"]);
    assert.equal(cfg.getById("SkillCinematicConfig",lantern.key).file,"skill_last_stand.mp4");
    console.log("PASS original ConfigLoader/StoryEngine graph links, scripted enemy, localization, skill and effect lookups");
    // The same fixture is executed by GraphCases. Keep the original engine
    // and StoryUI code, supplying only the DOM surface its dialogue needs.
    const raw=JSON.parse(fs.readFileSync(path.resolve(__dirname,"Fixtures/Story_Drift.json"),"utf8")).drift;
    const shown=[],clicks=new Set();
    const box={style:{},addEventListener(event,fn){assert.equal(event,"click");clicks.add(fn)},
        removeEventListener(event,fn){assert.equal(event,"click");assert.ok(clicks.delete(fn))}};
    const choicesBox={};
    const document={getElementById(id){
        assert.ok(id==="dialog-box"||id==="dialog-choices");
        return id==="dialog-box"?box:choicesBox;
    }};
    window.DRL=context.DRL;
    window.Renderer={setStory(html){shown.push(html)}};
    vm.runInNewContext(fs.readFileSync(path.resolve(__dirname,"../../src/ui/story_ui.js"),"utf8"),
        {...context,document},{timeout:1000});
    const player=window.StoryUI;
    engine.stories.drift=raw;
    cfg.locale="zh-CN";
    await cfg.loadLocText();
    assert.ok(player.play(engine.startStory("drift")));
    assert.equal(player._queue.length,1);
    assert.equal(shown.length,0);
    battle.endBattle();
    player.flushQueue();
    assert.equal(shown[0],raw.nodes.road.text);
    assert.equal(clicks.size,1);
    [...clicks][0]();
    assert.ok(shown[1].endsWith(raw.nodes.sign.text));
    assert.ok(shown[1].includes("艾伦长老"));
    assert.equal(clicks.size,1);
    [...clicks][0]();
    assert.equal(clicks.size,0);
    assert.equal(player._active,false);
    console.log("PASS original StoryUI inline text, absent/empty choices, named dialogue and terminal line");
    // Check the original loader's lua/ contract and fixed story IDs. The
    // original collects this file; the native VM is exercised in BossCases.
    const tide=path.resolve(dir,"../TideMod");
    const tideFile=file=>fs.readFileSync(path.join(tide,file),"utf8");
    window.gameAPI.listMods=async()=>[{name:"TideMod",manifest:JSON.parse(tideFile("mod.manifest.json"))}];
    window.gameAPI.getModConfig=async(name,file)=>{
        assert.equal(name,"TideMod");
        return JSON.parse(tideFile(path.join("config",file)));
    };
    window.gameAPI.getModLua=async(name,file)=>{
        assert.equal(name,"TideMod");
        assert.equal(file,"bell.lua");
        return tideFile(path.join("lua",file));
    };
    await mods.init();
    await mods.loadLuaScripts();
    assert.equal(mods.activeLuaScripts.length,1);
    assert.equal(mods.activeLuaScripts[0].code,tideFile("lua/bell.lua"));
    cfg.configs=await mods.applyOverrides(baseline);
    assert.equal(cfg.getById("BossConfig","bell_keeper").phases.length,3);
    await engine.loadAll();
    assert.equal(engine.startStory("story_prologue").textKey,"tide_start");
    assert.equal(engine.startStory("story_forest").textKey,"tide_tower");
    for (const [language,label] of [["zh-CN","潮钟之誓"],["en","The Tidebell Oath"]]){
        cfg.locale=language;
        await cfg.loadLocText();
        assert.equal(cfg.get("tide_title"),label);
    }
    console.log("PASS original ModManager Lua source collection, both stock story IDs and TideMod translations");
    // The original loader understands the data side of the new examples.
    // Only the Godot host executes jsScripts and nativePlugins.
    const example=(name,file)=>JSON.parse(fs.readFileSync(path.resolve(dir,"..",name,file),"utf8"));
    window.gameAPI.listMods=async()=>["CinderMod","ForgePlugin","AnvilPlugin","LanternMod"].map(name=>({
        name,manifest:example(name,"mod.manifest.json")
    }));
    window.gameAPI.getModConfig=async(name,file)=>{
        assert.equal(name,"CinderMod");
        return example(name,path.join("config",file));
    };
    await mods.init();
    assert.equal(mods.mods.length,4);
    assert.equal(mods.mods[2].name,"AnvilPlugin");
    assert.deepEqual(mods.mods[2].manifest.nativePlugins,["Anvil.node"]);
    assert.equal(mods.mods[3].name,"LanternMod");
    assert.deepEqual(mods.mods[3].manifest.electronPages,["lantern.html"]);
    assert.deepEqual(mods.mods[3].manifest.nodeModules.optics,{file:"Lens.node",session:true});
    await mods.loadLuaScripts();
    assert.equal(mods.activeLuaScripts.length,0);
    cfg.configs=await mods.applyOverrides(baseline);
    await engine.loadAll();
    const door=engine.startStory("story_prologue");
    assert.equal(door.textKey,"ember_opening");
    const fire=engine.advance(door.next);
    assert.equal(fire.choices.length,3);
    for(const [choice,key] of ["kiln_drake","oath_sentry","ember_core"].entries()){
        const node=engine.advance(fire.choices[choice].next);
        assert.equal(node.enemyKey,key);
        assert.equal(battle.startScriptedBattle(key).hp,cfg.getById("EnemyTemplateConfig",key).hp);
    }
    for (const [language,label] of [["zh-CN","余烬铸坊"],["en","The Ember Forge"]]){
        cfg.locale=language;
        await cfg.loadLocText();
        assert.equal(cfg.get("ember_title"),label);
    }
    const strike=cfg.getById("SkillConfig","skill_power_strike");
    assert.equal(strike.targetTag,"aoe");
    assert.equal(strike.unlockLevel,"1");
    assert.ok(cfg.getById("SkillEffects",strike.effectKey));
    assert.equal(cfg.getById("BossConfig","kiln_drake").guardKey,"coal_sprite");
    console.log("PASS original loader accepted CinderMod data, three scripted enemies, both locales and the DLL, .node and Electron window manifests");
    await mods.init(true);
    await mods.loadLuaScripts();
    assert.equal(mods.activeLuaScripts.length,0);
    assert.equal(Object.keys(await mods.applyOverrides({})).length,0);
    console.log("PASS original ModManager accepted the packaged ten-table expansion and safe mode");
}
check();
