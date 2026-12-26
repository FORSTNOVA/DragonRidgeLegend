// Table values that the web runtime only used on some paths. Keep legacy defaults
// for unmodified campaigns. Scaling and bounded losses are opt-in overrides.
module.exports = ({d,read,hero,parameters,loc}) => {
    const effects=d("SkillEffects"), skills=d("SkillConfig");
    const ailments={};
    for(const [key,row] of Object.entries(skills)) if(row.targetTag==="aoe"){
        const effect=effects[row.effectKey];
        if(effect.debuff!=="bleed") throw Error("Unknown baseline ailment "+key);
        ailments[key]=effect.debuff;
    }
    if(Object.keys(ailments).length!==2) throw Error("Expected two whirlwind ranks");
    const activities=Object.values(d("ActivityConfig")), schedules=read("GeneratedData_Npc/NpcSchedule");
    const market=activities.filter(a=>a.uiAction==="showShop").map(a=>({
        Id:a.key, Name:a.name, Text:a.description, Action:+a.costAP, Shelf:a.shopCategory
    }));
    const towns=Object.values(d("TownConfig")).filter(t=>Object.hasOwn(t,"zones"));
    const townDetails=Object.fromEntries(towns.map(t=>[t.key,{
        Description:t.desc, Order:t.order, Flag:t.unlockFlag, Services:t.services
    }]));
    const doors=Object.fromEntries(towns.flatMap(t=>t.hiddenZones.map(z=>[
        z.key,{Flag:z.requireFlag,Message:z.requireMsg}
    ])));
    const residents=Object.values(schedules).filter(r=>!r.schedule).map(r=>[r.npcKey.slice(4),+r.alwaysPresent]);
    const citizens=Object.values(read("GeneratedData_Npc/NpcConfig")).filter(r=>Object.hasOwn(d("TownConfig"),r.location));
    const profiles=Object.fromEntries(citizens.map(n=>[n.key,{Age:n.age,Role:n.role,Weight:+n.weight}]));
    const scenarios={};
    for(const [scene,file] of [["dream","Dream"],["elena","Elena"],["blade","Shop"]]){
        const g=Object.values(read("GeneratedData_Story/ScenarioGraph/Scenario_"+file))[0];
        scenarios[scene]={When:g.triggerType,Condition:Object.hasOwn(g,"triggerCondition")?g.triggerCondition:"",Custom:false};
    }
    const quests=read("GeneratedData_Story/QuestConfig"), narrative=read("GeneratedData_Story/LevelNarrative");
    const leads=Object.fromEntries(Object.entries(narrative).filter(([,n])=>Object.hasOwn(quests,n.quest))
        .map(([level,n])=>[level==="_completed"?0:level,n.quest]));
    const shown=/^(?:inn_greeting_|skill_desc_|npc_(?:name|title)_(?:zeras|mystery_voice|netharion)$|zone_tip_|pool_name_|special_name_|title_.*_desc$|story_name_|scenario_name_)/;
    return {
        Shopkeeper:d("ShopConfig").shop_blacksmith.npcKey, Innkeeper:d("InnConfig").inn_boar_rest.npcKey,
        PotionSound:d("ConsumableConfig").consumable_potion.sfxKey, SkillCues:{},
        Store:market, Hidden:[], Plans:[], Requirements:{}, Scenarios:scenarios, Interludes:{}, Graphs:{}, Hooks:{}, Scripts:[], MainStory:"", Conclusions:[], Bosses:{}, Mechanics:{}, Arts:{}, Programs:{}, Visits:{}, ElenaAlways:+schedules.schedule_elena.alwaysPresent,
        TownDetails:townDetails, Doors:doors, LastVisit:read("GeneratedData_Story/TownNarrative")._global_completed,
        Leads:leads, Links:Object.fromEntries(Object.values(quests).filter(q=>q.nextQuest).map(q=>[q.questKey,q.nextQuest])),
        Requests:[],
        OpeningArt:["Ashford","Ashford","Dawn","Dawn","Oath","Oath","Oath","Ashford"],
        ClassicFoes:[], Aim:{}, Costs:{}, Once:Object.values(skills).filter(s=>s.oncePerBattle).map(s=>s.key), Bonuses:{},
        Patience:Object.fromEntries(activities.map(a=>[a.key,+a.costPatience])),
        Residents:Object.fromEntries(residents), Profiles:profiles, Orders:{},
        Terms:Object.fromEntries(Object.keys(loc).filter(k=>shown.test(k)).map(k=>[k,loc[k]["zh-CN"]])) ,
        Defense:+hero.heroBaseDef,
        MaxLevel:parameters.maxLevel,
        Health:parameters.hpGainOnLevelUp,
        Attack:parameters.atkGainOnLevelUp,
        Armor:parameters.defGainOnLevelUp,
        LevelScaling:parameters.enemyScalingPerLevel,
        Scaled:false,
        LossPercent:parameters.deathGoldLossPercent,
        LossCap:parameters.deathGoldLossCap,
        LimitedLoss:false,
        EnemyPoison:parameters.enemyPoisonDmgPercent,
        SaveMs:parameters.autoSaveIntervalMs,
        Targets:Object.fromEntries(Object.values(skills).filter(s=>s.effectKey).map(s=>[s.key,s.targetTag])),
        Ailments:ailments,
        Effects:Object.fromEntries(Object.values(skills).filter(s=>s.effectKey).map(s=>[s.key,s.effectKey]))
    };
};
