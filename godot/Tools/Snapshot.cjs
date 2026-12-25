const fs=require("fs");
const path=require("node:path");
const project=path.resolve(__dirname,"..");
const root=path.resolve(project,"../DragonRidgeLegend_Data/StreamingAssets");
const read=n=>JSON.parse(fs.readFileSync(path.join(root,n+'.json'),'utf8').replace(/^\uFEFF/,''));
const d=n=>read('GeneratedData/'+n);
const loc=read('GeneratedData_Loc/LocalText_zh-CN');
const text=k=>loc[k]['zh-CN'];

function paragraph(k){
    const body=text(k);
    if(k==="narrative_departure_village") return body.replace("——「","——\n「").replace("。钟楼","。\n钟楼");
    if(k==="narrative_forest_first_entry") return body.replace("，空气中","，\n空气中");
    return body;
}
const story=(keys)=>keys.split(' ').map(k=>({Voice:k.startsWith("dialogue_elder")?"艾伦长老":"旁白",Body:paragraph(k)}));
const frames={shadow_slime:3,forest_boar:1,goblin_scout:2};
const parameters=Object.fromEntries(Object.values(d("GameParams")).map(t=>[t.key,+t.value]));
const hero=Object.fromEntries(Object.values(d("HeroConfig")).map(t=>[t.key,t.value]));
const moves=Object.values(d("ActivityConfig"));
const activity=(id)=>moves.find(t=>t.key===id);
const inn = d("InnConfig").inn_boar_rest;
const elena=read("GeneratedData_Npc/NpcSchedule").schedule_elena.schedule;
if(!/^woods\|random\|[\d.]+\|cavern\|always\|peak\|always$/.test(elena))throw Error("Unexpected Elena schedule");
const chapter={
    Cover:{Title:text("game_title"),English:read("GeneratedData_Loc/LocalText_en").game_title.en,Subtitle:text("game_subtitle")},
    ElenaChance:+elena.split("|")[2],
    Opening:story("cinematic_intro_01 cinematic_intro_02 cinematic_intro_03 cinematic_intro_04 dialogue_elder_gives_sword_text dialogue_elder_quote_start_text dialogue_elder_forest_advice_text narrative_departure_village"),
    Forest:story("narrative_forest_first_entry narrative_forest_first_hint"),
    Growth:story("narrative_level2_growth dialogue_elder_level2_text dialogue_elder_forest_continue_text"),
    Foes:d("EnemyPoolConfig").woods.formations.map(f=>{
        if(f.front.length!==1||!Object.hasOwn(frames,f.front[0]))throw new Error("Unknown formation "+f.formationId);
        const key=f.front[0],t=d("EnemyTemplateConfig")[key];
        return {Key:key,Weight:f.weight,Name:t.name,Hp:t.hp,Attack:t.atk,Defense:t.def,Experience:t.xp,GoldMin:t.gold[0],GoldMax:t.gold[1],Special:t.special,Story:t.story,Frame:frames[key]};
    }),
    Levels:Object.values(d('LevelCurve')).map(t=>({Title:t.titleKey?text(t.titleKey):"",Experience:+t.xpRequired,Health:+t.hpGain,Attack:+t.atkGain,Defense:+t.defGain})),
    Hero:{Name:hero.heroName,Health:+hero.heroBaseHp,Attack:+hero.heroBaseAtk,Gold:+hero.heroStartGold,Potions:+hero.heroStartPotions,
        Level:+hero.heroStartLevel,Experience:+hero.heroStartXp,Unarmed:hero.unarmedWeaponName,Unarmored:hero.unarmedArmorName,
        BaseXp:parameters.baseXpNeeded,XpStep:parameters.xpPerLevelIncrease},
    ForestCost:+activity("act_explore_woods").costAP,InnCost:+inn.baseCost, InnStep:+inn.costPerLevel, InnCap:+inn.maxCost,
    PotionCost:parameters.potionCost,PotionLimit:parameters.maxPotions,DefenseBonus:parameters.defendExtraDef,
    EnergyStart:parameters.energyStart, EnergyCost:parameters.energyCostActive, EnergyGain:parameters.energyGainOnAttack,
    DodgeBonus:parameters.goblinScoutDodgeBonus,SpecialChance:parameters.enemySpecialChance, ChargeChance:parameters.enemyChargeChance,
    PotionChance:parameters.dropPotionChance,GoldChance:parameters.dropGoldChance,
};
const pageSources=new WeakMap();
chapter.World=require("./World.cjs")({read,d,text,chapter,project,pageSources});
chapter.Guild=require("./Guild.cjs")({read,text,chapter,project});
chapter.Awards=Object.entries(read("GeneratedData_Achievement/AchievementConfig")).map(([Id,a])=>({
    Key:a.key,Name:text(a.nameKey),Description:text(a.descKey),Condition:a.conditionType,Parameter:a.conditionParam,Id
}));
const finalBoss = fs.readFileSync(path.join(project,"../src/engine/battle_boss_ai.js"),"utf8");
const knight = finalBoss.match(/var frenzyLines = \[([\s\S]*?)\];/)[1];
chapter.Frenzy = [...knight.matchAll(/'💬 "([^"]+)"'/g)].map(m=>m[1]);
if(chapter.Frenzy.length!==4) throw Error("Mordred monologue changed");
const rewards = read("GeneratedData_Achievement/AchievementReward");
const titles = Object.values(d("TitleConfig"));
chapter.Prizes = Object.values(rewards).map(row=>{
    const award = read("GeneratedData_Achievement/AchievementConfig")[row.achieveKey];
    if (!["gold","potion","title"].includes(row.rewardType)) throw Error("Unsupported reward "+row.achieveKey);
    const title = row.rewardType==="title";
    return {Key:award.key,Kind:row.rewardType,Amount:title?0:+row.rewardAmount,
        Title:title?titles.find(t=>t.key===row.rewardKey)["zh-CN"]:""};
});
chapter.Conversations = Object.values(read("GeneratedData_Npc/NpcDialogue")).map(row=>{
    const speaker = read("GeneratedData_Npc/NpcConfig")[row.npcKey];
    const lines = {...row.conditionalDialogues,default:row.defaultTextKey};
    // This row is named with a suffix in LocalText_zh-CN.
    const lookup = id=>id==="dialogue_hans_level4"?"dialogue_hans_level4_text":id;
    return {Key:speaker.key,Lines:Object.fromEntries(Object.entries(lines).map(([rule,id])=>[rule,text(lookup(id))]))};
});
chapter.Schedule=require("./Schedule.cjs")({d,text});
chapter.PotionRatio=+d("ConsumableConfig").consumable_potion.healPercent;
Object.assign(chapter,require("./Rules.cjs")({d,text,parameters}));
const words=(source,lang)=>Object.fromEntries(Object.entries(source).map(([key,text])=>[key,text[lang]]));
chapter.Catalog={Chinese:words(loc,"zh-CN"), English:words(read("GeneratedData_Loc/LocalText_en"),"en"), Changed:[]};
chapter.Extra=require("./Extra.cjs")({d,read,hero,parameters,loc});
fs.writeFileSync(path.join(project,"Data/Chapter.json"),JSON.stringify(chapter,null,2)+"\n");
require("./Bindings.cjs")({chapter,read,d,project,pageSources});
