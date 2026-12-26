// Bind source table IDs and fields to the compact native Chapter model. Mod
// files can change values, never the save indices, speaker IDs, or code paths.
const fs=require("node:fs"), path=require("node:path");
module.exports=({chapter,read,d,project,pageSources})=>{
    const tables={}, builtins={}, art={};
    const raw=table=>{
        switch(table){
        case "AchievementReward": case "AchievementConfig": return read("GeneratedData_Achievement/"+table);
        case "NpcConfig": return read("GeneratedData_Npc/"+table);
        case "LocalText_zh-CN": return read("GeneratedData_Loc/"+table);
        case "TownNarrative": case "LevelNarrative": case "QuestConfig": return read("GeneratedData_Story/"+table);
        default: return d(table);
        }
    };
    const rule=(path,kind,min,max)=>({Paths:[path],Kind:kind,Min:min,Max:max});
    const num=(path,min,max)=>rule(path,"number",min,max);
    const int=(path,min,max)=>rule(path,"integer",min,max);
    const str=(path,max)=>rule(path,"text",1,max);
    const bind=(table,id,fields)=>{
        if(!Object.hasOwn(builtins,table))builtins[table]=raw(table);
        const baseline=builtins[table][id];
        if(!baseline)throw Error("Missing row "+table+"/"+id);
        if(!Object.hasOwn(tables,table))tables[table]={};
        const row={Source:baseline,Fields:fields};
        for(const [key,f] of Object.entries(fields)){
            for(const address of f.Paths){
                const target=address.split(".").reduce((n,k)=>n[k],chapter);
                if(typeof target!==(f.Kind==="boolean"?"boolean":["text","decimalText","passage","travelFlag"].includes(f.Kind)?"string":"number"))throw Error("Bad target "+address);
            }
            if(key!=="" && key.split(".").reduce((n,k)=>n[k],baseline)===undefined)throw Error("Missing field "+id+"."+key);
        }
        tables[table][id]=row;
    };
    const loc=(key,to,max)=>{
        const table="LocalText_zh-CN";
        if (Object.hasOwn(tables,table) && Object.hasOwn(tables[table],key)) {
            const field=tables[table][key].Fields["zh-CN"];
            field.Paths.push(to);
            field.Max=Math.min(max,field.Max);
        }
        else bind(table,key,{"zh-CN":str(to,max)});
    };
    const foet=d("EnemyTemplateConfig");
    chapter.Foes.forEach((f,i)=>{
        const prefix="Foes."+i+".", row=foet[f.Key];
        const fields={name:str(prefix+"Name",8),hp:int(prefix+"Hp",f.Key==="netharion"?20:1,50000),atk:int(prefix+"Attack",0,5000),
            def:int(prefix+"Defense",0,5000),xp:int(prefix+"Experience",0,10000),
            "gold.0":int(prefix+"GoldMin",0,100000),"gold.1":int(prefix+"GoldMax",0,100000),
            special:str(prefix+"Special",32),story:str(prefix+"Story",122),boss:rule(prefix+"Boss","boolean",0,1)};
        if(Object.hasOwn(row,"dodge"))fields.dodge=num(prefix+"Dodge",0,.9);
        bind("EnemyTemplateConfig",f.Key,fields);
    });
    const zoneTable=d("ZoneConfig");
    for(const [i,area] of chapter.World.Regions.entries()){
        const prefix="World.Regions."+i+".",fields={};
        for(const [j] of area.Groups.entries()){
            const weight=int(prefix+"Groups."+j+".Weight",1,100);
            if(area.Key==="woods")weight.Paths.push("Foes."+area.Groups[j].Members[0]+".Weight");
            fields["formations."+j+".weight"]=weight;
        }
        bind("EnemyPoolConfig",area.Key,fields);
        if(area.Key==="dream_realm") continue; // Only the enemy pool exists in the source.
        const id="zone_"+area.Key,z=zoneTable[id];
        bind("ZoneConfig",id,{minLevel:int(prefix+"Level",1,20)});
        loc(z.nameKey,prefix+"Name",8);
        loc(z.descKey,prefix+"Desc",48);
        if(["woods","cavern","peak"].includes(area.Key)){
            const cost=int(prefix+"Cost",1,10);
            if(area.Key==="woods")cost.Paths.push("ForestCost");
            bind("ActivityConfig","act_explore_"+area.Key,{costAP:cost});
        }
    }
    chapter.World.Towns.forEach((t,i)=>{
        const prefix="World.Towns."+i+".";
        const fields={name:str(prefix+"Name",9),minLevel:int(prefix+"Level",1,20)};
        const row=d("TownConfig")[t.Key];
        const town="Extra.TownDetails."+t.Key+".";
        fields.desc=str(town+"Description",36);
        fields.order=int(town+"Order",1,999);
        fields.unlockFlag=rule(town+"Flag","travelFlag",0,0);
        for (const field of ["zones","hiddenZones"]) {
            row[field].forEach((area,j)=>{
                let index=chapter.World.Regions.findIndex(r=>r.Key===area.key);
                const target="World.Regions."+index+".";
                fields[field+"."+j+".name"]=str(target+"Name",8);
                fields[field+"."+j+".desc"]=str(target+"Desc",48);
                fields[field+"."+j+".minLvl"]=int(target+"Level",1,20);
                if(field==="hiddenZones"){
                    fields[field+"."+j+".requireFlag"]=rule("Extra.Doors."+area.key+".Flag","travelFlag",0,0);
                    fields[field+"."+j+".requireMsg"]=str("Extra.Doors."+area.key+".Message",36);
                }
            });
        }
        bind("TownConfig",t.Key,fields);
    });
    for(const [table,kind,bonus] of [["WeaponConfig","Weapons","atkBonus"],["ArmorConfig","Armor","defBonus"]]){
        Object.entries(d(table)).forEach(([id,row],i)=>{
            const prefix="World."+kind+"."+i+".";
            bind(table,id,{cost:int(prefix+"Price",1,99999),[bonus]:int(prefix+"Bonus",0,2000)});
            loc(row.nameKey,prefix+"Name",8);
            loc(row.descKey,prefix+"Description",38);
        });
    }
    for(const [key,activity] of Object.entries(chapter.Schedule.Jobs)){
        const prefix="Schedule.Jobs."+key+".";
        const fields={name:str(prefix+"Name",7),costAP:int(prefix+"Cost",1,5),
            "rewards.fatigue":int(prefix+"Fatigue", -50,50)};
        if(key==="inn")fields.costGold=int(prefix+"Gold",1,5000);
        const rewards=d("ActivityConfig")[activity.Id].rewards;
        for(const stat of Object.keys(activity.Stats))fields["rewards.stats."+stat]=num(prefix+"Stats."+stat,.1,10);
        if (Object.hasOwn(rewards,"mood"))fields["rewards.mood"]=int(prefix+"Mood",-50,50);
        if (Object.hasOwn(rewards,"gold"))fields["rewards.gold"]=int(prefix+"Income",1,999);
        if (Object.hasOwn(rewards,"courseScore"))fields["rewards.courseScore"]=int(prefix+"Score",1,100);
        bind("ActivityConfig",activity.Id,fields);
    }
    const mood=d("FatigueMoodConfig");
    for(const [table,key] of [["fatigueTiers","Fatigue"],["moodTiers","Mood"]]){
        const fields={};
        Object.keys(mood[table]).forEach((id,i)=>{
            const prefix="Schedule."+key+"."+i+".";
            fields[id+".eff"]=num(prefix+"Rate",.1,3);
            fields[id+".label"]=str(prefix+"Label",4);
        });
        bind("FatigueMoodConfig",table,fields);
    }
    bind("FatigueMoodConfig","weeklyDecay",{
        fatigueDecay:int("Schedule.FatigueDecay",1,100),moodRegression:int("Schedule.MoodRegression",0,100),
        moodNeutral:int("Schedule.Neutral",0,100)
    });
    const shop=d("ShopConfig").shop_blacksmith;
    bind("ShopConfig","shop_blacksmith",{
        npcKey:str("Extra.Shopkeeper",96), weaponPool:str("Schedule.WeaponPool",4096), armorPool:str("Schedule.ArmorPool",4096)
    });
    loc(d("InnConfig").inn_boar_rest.nameKey,"Schedule.InnName",10);
    const bottle=d("ConsumableConfig").consumable_potion;
    loc(bottle.nameKey,"Schedule.PotionName",8);
    loc(bottle.descKey,"Schedule.PotionDescription",50);
    loc(shop.nameKey,"Schedule.Merchant",9);
    loc(shop.greetingKey,"Schedule.Greeting",32);
    const hero={heroName:str("Hero.Name",4),heroBaseHp:int("Hero.Health",1,5000),heroBaseAtk:int("Hero.Attack",1,500),
        heroStartGold:int("Hero.Gold",0,100000),heroStartPotions:int("Hero.Potions",0,99)};
    for(const [id,r] of Object.entries(d("HeroConfig")))if(Object.hasOwn(hero,r.key))bind("HeroConfig",id,{value:hero[r.key]});
    bind("InnConfig","inn_boar_rest",{npcKey:str("Extra.Innkeeper",96),baseCost:int("InnCost",1,10000),costPerLevel:int("InnStep",1,500),maxCost:int("InnCap",1,10000)});
    bind("ConsumableConfig","consumable_potion",{sfxKey:str("Extra.PotionSound",96),healPercent:num("PotionRatio",.01,1),cost:int("PotionCost",2,5000),maxCarry:int("PotionLimit",1,99)});
    const game={
        innCostBase:int("InnCost",1,10000),innCostPerLevel:int("InnStep",1,500),innCostCap:int("InnCap",1,10000),
        potionHealPercent:num("PotionRatio",.01,1),potionCost:int("PotionCost",2,5000),maxPotions:int("PotionLimit",1,99),
        defendExtraDef:int("DefenseBonus",0,999),energyStart:int("EnergyStart",0,999),energyGainOnAttack:int("EnergyGain",0,999),
        energyCostActive:int("EnergyCost",0,999),goblinScoutDodgeBonus:num("DodgeBonus",0,.9),
        enemySpecialChance:num("SpecialChance",0,1),enemyChargeChance:num("ChargeChance",0,1),
        dropPotionChance:num("PotionChance",0,1),dropGoldChance:num("GoldChance",0,1)
    };
    game.goblinScoutDodgeBonus.Paths.push("Foes."+chapter.Foes.findIndex(f=>f.Key==="goblin_scout")+".Dodge");
    for(const key of Object.keys(chapter.Tuning)){
        const path="Tuning."+key;
        const value=["EnergyMax","EnergyGainOnHitMax","ComboMaxLevel"].includes(key) ? int(path,1,999) :
            num(path,0,key.endsWith("Multiplier")?10:1);
        game[key[0].toLowerCase()+key.slice(1)]=value;
    }
    for(const [id,r] of Object.entries(d("GameParams")))if(Object.hasOwn(game,r.key))bind("GameParams",id,{value:game[r.key]});
    Object.entries(d("LevelCurve")).forEach(([id,r],i)=>{
        const prefix="Levels."+i+".";
        bind("LevelCurve",id,{xpRequired:int(prefix+"Experience",1,100000),hpGain:int(prefix+"Health",0,500),
            atkGain:int(prefix+"Attack",0,100),defGain:int(prefix+"Defense",0,100)});
        if(r.titleKey)loc(r.titleKey,prefix+"Title",6);
    });
    for (const [id,r] of Object.entries(d("TitleConfig"))) {
        const i=Object.values(d("LevelCurve")).findIndex(x=>x.titleKey===r.key);
        if(i>=0)bind("TitleConfig",id,{"zh-CN":str("Levels."+i+".Title",6)});
    }
    for(const [move,clip] of Object.entries(chapter.Cinematics)){
        const prefix="Cinematics."+move+".";
        bind("SkillCinematicConfig",clip.Key,{flashDuration:int(prefix+"Flash",0,1500),
            shake:int(prefix+"Shake",0,12),freeze:int(prefix+"Freeze",0,800)});
    }
    const skills=d("SkillConfig");
    for(const [move,ranks] of Object.entries(chapter.Skills))ranks.forEach((rank,i)=>{
        const prefix="Skills."+move+"."+i+".",r=skills[rank.Key];
        const fields={unlockLevel:int(prefix+"Level",1,20),cooldown:int(prefix+"Cooldown",0,10)};
        if(ranks.length===2 && i===0)fields.upgradeLevel=int("Skills."+move+".1.Level",2,20);
        bind("SkillConfig",rank.Key,fields);
        loc(r.nameKey,prefix+"Name",7);
        const effects={};
        for(const key of Object.keys(rank.Values)){
            const at=prefix+"Values."+key;
            effects[key]=/duration|rallyStacks|cdAccel/i.test(key)?int(at,1,10):num(at,.01,/multiplier/i.test(key)?10:1);
        }
        bind("SkillEffects",r.effectKey,effects);
    });
    for (const [id,s] of Object.entries(skills)) if(s.category==="passive"){
        const prefix="Guild.Passives."+s.effect+".";
        const val=["healOnKill","combatShield","dodgeBonus"].includes(s.effect)?
            num(prefix+"Value",.01,1):int(prefix+"Value",1,50);
        bind("SkillConfig",id,{unlockLevel:int(prefix+"Level",1,20),value:val});
        loc(s.nameKey,prefix+"Name",7);
        loc(s.descKey,prefix+"Description",42);
    }
    const awards=read("GeneratedData_Achievement/AchievementConfig");
    for(const [id,a] of Object.entries(awards)){
        let i=chapter.Awards.findIndex(m=>m.Key===a.key);
        const prefix="Awards."+i+".";
        loc(a.nameKey,prefix+"Name",8);
        loc(a.descKey,prefix+"Description",22);
        if(["hero_level","skills_learned","kill_count","gold_amount","combo_streak"].includes(a.conditionType))
            bind("AchievementConfig",id,{conditionParam:rule(prefix+"Parameter","decimalText",1,1000000)});
    }
    Object.entries(raw("AchievementReward")).forEach(([id,reward],i)=>{
        if(reward.rewardType==="title"){
            const key=Object.keys(d("TitleConfig")).find(t=>d("TitleConfig")[t].key===reward.rewardKey);
            const field=tables.TitleConfig[key].Fields["zh-CN"];
            field.Paths.push("Prizes."+i+".Title");
        } else bind("AchievementReward",id,{rewardAmount:int("Prizes."+i+".Amount",1,reward.rewardType==="gold"?100000:99)});
    });
    const dialogue=read("GeneratedData_Npc/NpcDialogue");
    Object.values(dialogue).forEach((r,i)=>{
        const chat=chapter.Conversations[i];
        for(const [tag,id] of Object.entries({...r.conditionalDialogues,default:r.defaultTextKey})){
            const key=id==="dialogue_hans_level4"?"dialogue_hans_level4_text":id;
            loc(key,"Conversations."+i+".Lines."+tag,84);
            chapter.Guild.Greetings[chat.Key].forEach((line,j)=>{
                if(line.Body===chat.Lines[tag])loc(key,"Guild.Greetings."+chat.Key+"."+j+".Body",84);
            });
        }
    });
    chapter.Guild.Residents.forEach((n,i)=>{
        const id="npc_"+n.Key, prefix="Guild.Residents."+i+".";
        const npc=read("GeneratedData_Npc/NpcConfig")[id];
        loc(npc.nameKey,prefix+"Name",7);
        loc(npc.titleKey,prefix+"Title",10);
        bind("NpcConfig",id,{location:rule(prefix+"Town","town",0,3)});
    });
    Object.entries(d("CalendarEvents")).forEach(([id,r],i)=>{
        const prefix="Guild.Calendar."+i+".", fields={};
        loc(r.nameKey,prefix+"Name",12);
        if(Object.hasOwn(r,"descKey"))loc(r.descKey,prefix+"Description",62);
        const dates={year:int(prefix+"Year",1,999),month:int(prefix+"Month",1,12),week:int(prefix+"Week",1,4),
            totalWeeks:int(prefix+"Total",1,47952),season:rule(prefix+"Month","season",1,12)};
        for(const field of Object.keys(r.trigger))fields["trigger."+field]=dates[field];
        bind("CalendarEvents",id,fields);
    });
    Object.values(raw("QuestConfig")).forEach((q,i)=>{
        loc(q.nameKey,"World.Quests."+i+".Name",15);
        loc(q.descKey,"World.Quests."+i+".Brief",58);
    });
    const localization=raw("LocalText_zh-CN");
    const clean=s=>s.replace(/[\n ]/g,"");
    for(const field of ["Opening","Forest","Growth"]){
        chapter[field].forEach((line,i)=>{
            const id=Object.keys(localization).find(k=>clean(localization[k]["zh-CN"])===clean(line.Body));
            if(!id)throw Error("Missing localized line "+field+i);
            loc(id,field+"."+i+".Body",field==="Opening" && i>=4 && i<=6?39:84);
        });
    }
    // Track the exact original page range for each passage. Mod edits can
    // change its length without eating the adjacent speaker's dialogue.
    const passage=Paths=>({Paths,Kind:"passage",Min:1,Max:4096});
    const ranges=new Map();
    for(const [scene,episode] of Object.entries(chapter.World.Scenes)){
        const path=i=>"World.Scenes."+scene+".Lines."+i+".Body";
        episode.Lines.forEach((line,i)=>{
            if(!pageSources.has(line) || scene==="level_5")return;
            const key=pageSources.get(line);
            if(!ranges.has(key))ranges.set(key,[]);
            ranges.get(key).push(path(i));
        });
    }
    for (const [key,targets] of ranges){
        if(tables["LocalText_zh-CN"][key]){
            if(targets.length!==1)throw Error("Mixed multi-page and short dialogue: "+key);
            loc(key,targets[0],84);
        } else bind("LocalText_zh-CN",key,{"zh-CN":passage(targets)});
    }
    const pagesFor=scene=>chapter.World.Scenes[scene].Lines.map((_,i)=>"World.Scenes."+scene+".Lines."+i+".Body");
    for(let lv=3;lv<=19;lv++){
        const pages=pagesFor("level_"+lv);
        if(lv===4)pages.pop(); // Hans speaks independently after the level-up narration.
        bind("LevelNarrative",String(lv),{text:passage(pages)});
    }
    bind("LevelNarrative","_completed",{text:passage(pagesFor("afterlight"))});
    for(const town of chapter.World.Towns){
        const fields={};
        town.Notes.forEach((note,i)=>{fields[i+".text"]=passage(pagesFor(note.Id));});
        bind("TownNarrative",town.Key,fields);
    }
    bind("TownNarrative","_global_completed",{"":passage(pagesFor("evermore"))});
    Object.values(read("GeneratedData_Story/ScenarioGraph/Scenario_Elena"))[0].nodes.node_leo_response.choices
        .forEach((choice,i)=>loc(choice.textKey,"World.Replies."+i,23));
    // Keep the complete original row, including structural fields. Whole table
    // exports can then pass through unchanged. Only bound values can be edited.
    const root=path.resolve(project,"../DragonRidgeLegend_Data/StreamingAssets");
    const paths={};
    for (const file of fs.readdirSync(root,{recursive:true}).filter(f=>f.endsWith(".json")).sort()) {
        const table=path.basename(file,".json"), data=read(file.slice(0,-5));
        if (Object.hasOwn(paths,table)) throw Error("Duplicate table name: "+table);
        paths[table]="/"+file.split(path.sep).join("/");
        if (!Object.hasOwn(tables,table)) tables[table]={};
        for (const [key,Source] of Object.entries(data))
            if (!Object.hasOwn(tables[table],key)) tables[table][key]={Source,Fields:{}};
    }
    tables["LocalText_zh-CN"].game_title.Fields["zh-CN"]=str("Cover.Title",8);
    tables["LocalText_zh-CN"].game_subtitle.Fields["zh-CN"]=str("Cover.Subtitle",25);
    tables.LocalText_en.game_title.Fields.en=str("Cover.English",27);
    tables["LocalText_zh-CN"].hero_name_rio.Fields["zh-CN"]=str("Hero.Name",4);
    tables["LocalText_zh-CN"].hero_unarmed_weapon.Fields["zh-CN"]=str("Hero.Unarmed",8);
    tables["LocalText_zh-CN"].hero_unarmed_armor.Fields["zh-CN"]=str("Hero.Unarmored",8);
    tables.NpcSchedule.schedule_elena.Fields.schedule=rule("ElenaChance","elenaSchedule",0,1);
    for(const [move,clip] of Object.entries(chapter.Cinematics)){
        const prefix="Cinematics."+move+".";
        tables.SkillCinematicConfig[clip.Key].Fields.flash={Paths:[prefix+"Color",prefix+"Opacity"],Kind:"rgba",Min:0,Max:1};
    }
    // EnemyConfig is the old keyed table, EnemyTemplateConfig the live battle
    // template. Bind deviations to the same native monster in both dialects.
    const aliases={slime:"shadow_slime",boar:"forest_boar",skeleton:"skeleton_guard",
        dark_knight:"shadow_knight",dragon_boss:"netharion"};
    for (const [id,row] of Object.entries(tables.EnemyConfig)) {
        const stem=id.slice("enemy_".length);
        const key=Object.hasOwn(aliases,stem)?aliases[stem]:stem;
        const index=chapter.Foes.findIndex(f=>f.Key===key);
        if(index<0)throw Error("No active enemy for "+id);
        const active=tables.EnemyTemplateConfig[key].Fields;
        row.Fields={baseHp:active.hp,baseAtk:active.atk,baseDef:active.def,xpReward:active.xp,
            goldMin:active["gold.0"],goldMax:active["gold.1"],special:active.special,
            dodgeBonus:num("Foes."+index+".Dodge",0,.9)};
        tables["LocalText_zh-CN"][row.Source.nameKey].Fields["zh-CN"]=active.name;
        tables["LocalText_zh-CN"][row.Source.storyKey].Fields["zh-CN"]=active.story;
    }
    // Key indirections (localization, NPC speech and dialogue graph nodes)
    // can refer to strings supplied by another package, in either file order.
    // Resolve localized references only to fields that actually consume them.
    // The raw bilingual catalog below is kept separate from these destinations.
    for(const key of Object.keys(chapter.Extra.Terms)){
        const max=/^npc_|^special_name/.test(key)?14:key.startsWith("zone_tip_")?36:
            /^(story|scenario)_name_/.test(key)?14:key.startsWith("pool_name_")?12:key.startsWith("skill_desc_")?150:80;
        tables["LocalText_zh-CN"][key].Fields["zh-CN"]=str("Extra.Terms."+key,max);
    }
    for(const row of Object.values(tables.TitleConfig))
        row.Fields.desc=str("Extra.Terms."+row.Source.key+"_desc",80);
    chapter.Extra.Store.forEach((store,i)=>{
        const prefix="Extra.Store."+i+".";
        Object.assign(tables.ActivityConfig[store.Id].Fields,{
            name:str(prefix+"Name",10), description:str(prefix+"Text",46),
            costAP:int(prefix+"Action",0,10), shopCategory:rule(prefix+"Shelf","shelf",0,0)
        });
    });
    for(const [id,row] of Object.entries(tables.ActivityConfig))
        row.Fields.costPatience=int("Extra.Patience."+id,0,3);
    for(const row of Object.values(tables.NpcSchedule))
        row.Fields.alwaysPresent=int(row.Source.npcKey==="npc_elena" ? "Extra.ElenaAlways" : "Extra.Residents."+row.Source.npcKey.slice(4),0,1);
    function links(table,row,obj,parent=""){
        for(const [field,value] of Object.entries(obj)){
            const name=parent+field;
            if(value!==null && typeof value==="object") {
                links(table,row,value,name+".");
                continue;
            }
            if (typeof value!=="string" || !(/Key(?:Low|Normal)?$/.test(field) || parent==="conditionalDialogues."))continue;
            if(["key","npcKey","speakerKey","questKey","dialogueKey","effectKey","storyKey"].includes(field) &&
                !(table==="EnemyConfig" && field==="storyKey"))continue;
            const key=Object.hasOwn(tables.DialogueConfig,value)?tables.DialogueConfig[value].Source.textKey:value;
            if(!Object.hasOwn(tables["LocalText_zh-CN"],key))continue;
            const rule=tables["LocalText_zh-CN"][key].Fields["zh-CN"];
            if(rule)row.Fields[name]={...rule,Kind:"ref/"+rule.Kind};
        }
    }
    for(const [table,rows] of Object.entries(tables)) {
        for(const row of Object.values(rows))
            if(typeof row.Source==="object")links(table,row,row.Source);
    }
    // A level or prize can point at a new title without renaming every use
    // of the old translation. Prize order comes from the original table.
    for (const [id,row] of Object.entries(tables.LevelCurve)) {
        if (row.Source.titleKey) row.Fields.titleKey.Paths=["Levels."+(Number(id)-1)+".Title"];
    }
    Object.entries(raw("AchievementReward")).forEach(([id,reward],i)=>{
        if (reward.rewardType==="title") tables.AchievementReward[id].Fields.rewardKey.Paths=["Prizes."+i+".Title"];
    });
    for(const [lang,section] of [["zh-CN","Chinese"],["en","English"]]){
        for(const [key,row] of Object.entries(tables["LocalText_"+lang]))
            if (!Object.hasOwn(row.Fields,lang)) row.Fields[lang]=str("Catalog."+section+"."+key,4096);
    }
    for(const id of ["2","3"])tables.GameParams[id].Fields.value=int(id==="2"?"Hero.BaseXp":"Hero.XpStep",id==="2"?1:0,10000);
    for(const id of ["6","9"])tables.HeroConfig[id].Fields.value=
        id==="6"?int("Hero.Level",1,20):int("Hero.Experience",0,99999);
    for(const id of ["10","11"])tables.HeroConfig[id].Fields.value=
        str(id==="10"?"Hero.Unarmed":"Hero.Unarmored",8);
    tables.HeroConfig[2].Fields.value=rule("Hero.Name","ref/text",1,4);
  tables.HeroConfig[5].Fields.value=int("Extra.Defense",0,500);
  const advanced={
    maxLevel:int("Extra.MaxLevel",1,99),hpGainOnLevelUp:int("Extra.Health",0,500),
    atkGainOnLevelUp:int("Extra.Attack",0,100),defGainOnLevelUp:int("Extra.Armor",0,100),
    enemyScalingPerLevel:num("Extra.LevelScaling",0,1),
    deathGoldLossPercent:num("Extra.LossPercent",0,1),deathGoldLossCap:int("Extra.LossCap",0,1000000),
    enemyPoisonDmgPercent:num("Extra.EnemyPoison",0,1),autoSaveIntervalMs:int("Extra.SaveMs",1000,86400000)
  };
  for(const row of Object.values(tables.GameParams))
    if(Object.hasOwn(advanced,row.Source.key)) row.Fields.value=advanced[row.Source.key];
  for(const [key,tag] of Object.entries(chapter.Extra.Targets)){
      if(tag!=="self") tables.SkillConfig[key].Fields.targetTag=rule("Extra.Targets."+key,"attackTag",0,0);
  }
  for(const key of Object.keys(chapter.Extra.Effects))
    tables.SkillConfig[key].Fields.effectKey=str("Extra.Effects."+key,96);
  for(const key of Object.keys(chapter.Extra.Ailments))
    tables.SkillEffects[skills[key].effectKey].Fields.debuff=rule("Extra.Ailments."+key,"ailment",0,0);
  for(const key of ["power_strike","whirlwind","battle_cry","last_stand"]){
    const dest=tables.SkillEffects["eff_"+key],source=tables.SkillEffects["skill_effect_"+key];
    for(const [name,binding] of Object.entries(source.Fields))
        if(Object.hasOwn(dest.Source,name))dest.Fields[name]=binding;
  }
  tables.LevelNarrative[2].Fields.text=passage(["Growth.0.Body"]);
  for (const file of fs.readdirSync(path.join(project,"Art")).filter(n=>n.endsWith(".png")).sort()){
        const b=fs.readFileSync(path.join(project,"Art",file));
        art[file]=[b.readUInt32BE(16),b.readUInt32BE(20)];
    }
    const body=Object.entries(tables).map(([name,rows])=>
        "    "+JSON.stringify(name)+": {\n"+Object.entries(rows).map(([key,row])=>
            "      "+JSON.stringify(key)+": "+JSON.stringify(row)).join(",\n")+"\n    }").join(",\n");
    fs.writeFileSync(path.join(project,"Data/Bindings.json"),
        '{\n  "Art": '+JSON.stringify(art)+',\n  "Paths": '+JSON.stringify(paths)+',\n  "Tables": {\n'+body+'\n  }\n}\n');
};
