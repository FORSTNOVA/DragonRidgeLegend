// Read the original Electron project's tables and scripts without executing them.
const fs = require("fs");
const path = require("node:path");
module.exports = function world({read, d, text, chapter, project}) {
    const s = key => read("GeneratedData_Story/" + key);
    const js = name => fs.readFileSync(path.join(project, "../src", name + ".js"), "utf8");
    const story = name => Object.values(s("StoryGraph/Story_" + name))[0];
    const event = name => Object.values(s("ScenarioGraph/Scenario_" + name))[0];
    const dialogue = s("DialogueConfig"), levels = s("LevelNarrative"), townText = s("TownNarrative");
    const plain = html => html.replace(/<br\s*\/?>/g,"\n").replace(/<[^>]+>/g,"")
        .replace(/\p{Extended_Pictographic}[\uFE0F]?/gu,"").replaceAll("\uFE0F","").trim();
    function paginate(html) {
        const lines = plain(html).split(/\n+/).map(t => t.trim()).filter(Boolean);
        const pages = [];
        for(let value of lines) {
            while(value.length > 88) {
                const points = [...value.slice(0,85).matchAll(/[。？！；，、…][”」"]?/gu)];
                const end = points.length ? points.at(-1).index + points.at(-1)[0].length : 82;
                pages.push(value.slice(0,end));
                value = value.slice(end);
            }
            if(value.length) pages.push(value);
        }
        if (!pages.length) throw Error("Blank story");
        return pages;
    }
    const page = (speaker,raw) => paginate(raw).map(Body=>({Voice:speaker,Body}));
    const narrative = html => page("旁白",html);
    const speeches = {narrator:"旁白", npc_elder_allen:"艾伦长老",npc_hans:"铁匠汉斯",npc_elena:"艾琳娜",
        npc_mordred:"莫德雷德",npc_netharion:"奈萨里奥",npc_mystery_voice:"神秘的声音"};
    const sceneText = node => {
        if (node.type === "cutscene") return narrative(text(node.textKey));
        if (node.type !== "dialogue" || !Object.hasOwn(speeches,node.speaker)) throw Error(JSON.stringify(node));
        const key = Object.hasOwn(dialogue,node.textKey) ? dialogue[node.textKey].textKey : node.textKey;
        return page(speeches[node.speaker],text(key));
    };
    const scenes = {};
    function add(id,heading,bg,lines) {
        if (Object.hasOwn(scenes,id) || !lines.length || !heading || !bg) throw Error("Invalid scene " + id);
        scenes[id] = {Title:heading,Art:bg,Lines:lines};
    }
    // Extract contiguous playable text segments from the story graphs. Decisions,
    // conditions, battles and persistent effects are implemented in Chronicle.cs.
    function segment(graph,node) {
        const nodes = {...graph.nodes,...graph.midNodes};
        const pages = [];
        const visited = new Set();
        while (true) {
            if(visited.has(node))throw Error("Story cycle "+node);
            visited.add(node);
            const current = nodes[node];
            if(!current)throw Error("Missing story node "+node);
            if (!["dialogue","cutscene"].includes(current.type)) break;
            pages.push(...sceneText(current));
            node=current.next;
        }
        return pages;
    }
    const forest=story("Forest"), cave=story("Cavern"), peak=story("Peak"), home=story("Epilogue");
    const elena=event("Elena"), dream=event("Dream"), blade=event("Shop");
    add("forest_clear","森林的试炼","Whisper",segment(forest,"node_forest_clear_narrative"));
    add("elena","林间的相遇","Elena",segment(elena,elena.startNode));
    for(const [i,c] of elena.nodes.node_leo_response.choices.entries())
        add(["polite","challenge"][i],text(elena.nameKey),"Elena",segment(elena,c.next));
    add("dream",text(dream.nameKey),"Dream",segment(dream,dream.startNode));
    add("blade",text(blade.nameKey),"Blade",segment(blade,blade.startNode));
    add("zeras","暗法师的末路","Cavern",segment(cave,"node_zeras_narrative"));
    // The early graph compressed the two intervening towns into one sentence.
    // Keep the ridge approach for the day we actually reach the mountain.
    const leaving = scenes.zeras.Lines.at(-1);
    const turn = leaving.Body.indexOf("穿过磐石镇");
    if (turn < 0) throw Error("Unexpected cavern finale");
    const approaching = leaving.Body.slice(turn);
    leaving.Body = leaving.Body.slice(0,turn);
    add("mordred_intro","暗影骑士","Mordred",segment(peak,"node_mordred_speech"));
    add("mordred_win","银发剑士的誓言","Mordred",segment(peak,"node_mordred_defeat"));
    add("dragon_intro","封印之间","Netharion",segment(peak,"node_dragon_speech"));
    add("dragon_win","三百年之战","Peak",segment(peak,"node_dragon_defeat"));
    const travel = js("ui/town_ui").match(/TownUI\._travelStories = \{([\s\S]*?)\};/)[1];
    const zonesSource = js("ui/zone_ui"), finale = js("engine/ending_system");
    const entrances = zonesSource.match(/const narratives = \{([\s\S]*?)\};/)[1];
    const hidden = zonesSource.match(/const hiddenNarratives = \{([\s\S]*?)\};/)[1];
    function literal(source,key){
        const matches = [...source.matchAll(new RegExp("^\\s*"+key+": '(.+)'[,]?\\s*$","gm"))];
        if(matches.length !== 1)throw Error("Expected one story string for "+key+", got "+matches.length);
        return matches[0][1];
    }
    const settlement=js("ui/battle_settlement");
    const bossIntro = settlement.match(/_showFinalChoice\(flags, hero\) \{\s*window\.Renderer\.setStory\('(.+)'\);/);
    // Several scenes live only in settlement or exploration UI, outside StoryGraph.
    function standalone(source, start) {
        const entries=[...source.matchAll(/window\.Renderer\.setStory\('([^']+)'\);/g)]
            .map(m=>m[1]).filter(s=>s.startsWith(start));
        if(entries.length!==1)throw Error("Expected one story: "+start);
        return narrative(entries[0]);
    }
    for(const [id,name,bg,start] of [
        ["shadow_whelp","金色的眼睛","Silver","暗影幼龙倒在地上"],
        ["wild_guardian","石巨人的军礼","Wilds","石巨人的左眼里"],
        ["ancient_dragon_golem","辉光核心","Shrine","守护龙像胸腔里"],
        ["memory_of_selvator","初代勇者的认可","Shrine","塞尔瓦托的幻影收起了剑"],
        ["void_voice","深渊徽章","Peak","深渊徽章——碎了"]
    ])add("victory_"+id,name,bg,standalone(settlement,start));
    add("tear","女神之泪","Shrine",standalone(zonesSource,"塞尔瓦托的幻影微笑着消散了"));
    add("scale","银白色的鳞片","Wilds",standalone(zonesSource,"在荒野的石缝中"));
    add("cave_elena","洞窟里的银发少女","CaveElena",standalone(zonesSource,"在暗影洞窟的深处，你遇到了一个银发"));
    const defeat = settlement.match(/window\.Renderer\.setStory\('(<span class="danger">你倒在了战场上[^']+)'.*? \+ '(<span style="color:#c0a0f0;">但你的力量[^']+)'\);/);
    if(!defeat)throw Error("Missing defeat text");
    add("revival","女神的眷顾","Ashford",narrative(defeat[1]+defeat[2]));
    add("decision","深渊裂隙","Peak",narrative(bossIntro[1]));
    const endNames={corruption:"DarkEnd",sacrifice:"LightEnd",purification:"GoldEnd"};
    const endings = [];
    const extra = {};
    for(const x of finale.matchAll(/ending_(\w+): \{\s*title: '([^']+)',\s*subtitle: '([^']+)',\s*sceneText: '(.+)',/g)){
        const [_,id,title,sub,lines] = x;
        if (Object.hasOwn(endNames,id)) {
            add("end_"+id,title,endNames[id],narrative(lines));
            endings.push({Key:id,Title:title,Tag:sub,Art:endNames[id]});
        } else extra[id] = {title,sub,lines:paginate(lines)};
    }
    if(endings.length !== 3 || Object.keys(extra).length !== 3) throw Error("Ending tables changed");
    fs.writeFileSync(path.join(project, "Docs/UnlinkedEndings.json"),JSON.stringify(extra,null,2)+"\n");
    add("afterlight","守夜人的归途","GoldEnd",narrative(levels._completed.text));
    const returning = segment(home,home.startNode);
    // The expanded level script records Allen's death at the summit. Treat the old
    // epilogue's words as his message in the compartment, never a resurrection.
    for(const line of returning) if(line.Voice==="艾伦长老")line.Voice="艾伦留下的信";
    add("home","终章  ·  英雄归来","Home",returning.concat(segment(home,"node_final_scene")));
    add("evermore","黎明守夜","Home",narrative(townText._global_completed.replaceAll("{townName}","阿什福德村")));
    const townArt={ashford:"Ashford",boulder:"Boulder",luminara:"Luminara",capital:"Capital"};
    const areaArt={woods:"Whisper",cavern:"Cavern",eastern_wilds:"Wilds",boulder_mines:"Mine",
        boulder_pass:"Pass",luminara_plains:"Plains",luminara_ruins:"Ruins",dragon_shrine:"Shrine",
        capital_road:"Road",capital_underground:"Crypt",peak:"Peak"};
    const names = ["","", "成长的力量","旋风斩","英雄之刃","公会的请柬","北矿山道的委托","银发的挑战者","剑骨微光",
        "回忆  ·  云端的银翼","辉石学院","第一道契印","龙鳞古书","城墙上的约定","守誓剑","白垩王城","金色预言","议会的真面目","封印崩塌","最后的守护"];
    const namesArt = ["","","Ashford","Whisper","Blade","Boulder","Boulder","Pass","Blade","Silver","Luminara",
        "Silver","Ruins","Plains","Luminara","Capital","Capital","Crypt","Peak","Peak"];
    for(let lv=3;lv<=19;lv++){
        let lines=narrative(levels[lv].text);
        if(lv===4) lines.push(...sceneText(cave.midNodes.node_hans_surprise));
        if(lv===5) lines[0]=sceneText(peak.midNodes.node_level5_narrative)[0];
        add("level_"+lv,names[lv],namesArt[lv],lines);
    }
    const atlas=[
        ["goblin_warrior","skeleton_guard","dark_mage","dark_cultist","venom_spider","forest_spirit"],
        ["shadow_wolf","rock_golem","shadow_whelp","bandit_scout","mountain_bandit","corrupt_knight"],
        ["shadow_stalker","corrupted_mage","shadow_beast","crystal_scorpion","ancient_guardian","dragon_spirit"],
        ["shadow_knight","royal_traitor","shadow_assassin","shadow_elite","dark_bishop","corrupt_priest"],
        ["wild_guardian","dragon_tooth_soldier","rift_creature","dragon_blood_berserker","ancient_dragon_golem","memory_of_selvator"],
        ["wind_drake","flesh_golem","void_knight","void_voice","netharion","fire_lizard"]
    ];
    const monsters=d("EnemyTemplateConfig");
    for(const m of chapter.Foes){m.Boss=false;m.Atlas="Fighters";m.Dodge=m.Key==="goblin_scout"?chapter.DodgeBonus:0;}
    for(const [sheet,rows] of atlas.entries())for(const [index,key] of rows.entries()){
        const t=monsters[key];
        const story = key==="shadow_knight"
            ? "银发剑士莫德雷德握紧了巨剑，紫色的暗影纹路沿着脸颊蔓延。诅咒正在吞噬他的意志。"
            : plain(t.story);
        chapter.Foes.push({Key:key,Weight:0,Name:plain(t.name),Hp:t.hp,Attack:t.atk,Defense:t.def,Experience:t.xp,
            GoldMin:t.gold[0],GoldMax:t.gold[1],Special:t.special,Story:story,Frame:index,Atlas:"Foes"+(sheet+1),
            Boss:t.boss,Dodge:Object.hasOwn(t,"dodge")?t.dodge:0});
    }
    const index=k=>{const i=chapter.Foes.findIndex(f=>f.Key===k);if(i===-1)throw Error("Unknown foe "+k);return i};
    const townData=d("TownConfig"), allZones=d("ZoneConfig"), pools=d("EnemyPoolConfig");
    const regions=[],towns=[];
    for(const key of Object.keys(townArt)){
        const t=townData[key],art=townArt[key], flags=[];
        if(key!=="ashford")add("travel_"+key,"抵达"+t.name,art,narrative(literal(travel,key)));
        for (const [i,r] of townText[key].entries()){
            const id=key+"_rumor_"+i;
            const rule={Id:id,Level:1,Flags:[]};
            if(Object.hasOwn(r,"minLevel"))rule.Level=r.minLevel;
            if(Object.hasOwn(r,"requireFlags"))rule.Flags=r.requireFlags;
            flags.push(rule);
            add(id,t.name+"  ·  见闻",art,narrative(r.text));
        }
        towns.push({Key:key,Name:t.name,Level:t.minLevel,Art:art,Notes:flags});
        for (const z of [...t.zones,...t.hiddenZones]){
            const area=z.key,cfg=allZones["zone_"+area],bg=areaArt[area];
            if(z.minLvl!==+cfg.minLevel)throw Error("Mismatched unlock level "+area);
            const groups=pools[area].formations.map(x=>({Weight:x.weight,Members:x.front.concat(x.back).map(index)}));
            regions.push({Key:area,Town:towns.length-1,Name:z.name,Desc:z.desc,Level:z.minLvl,Art:bg,Cost:area==="peak"?3:2,
                Secret:t.hiddenZones.includes(z),Groups:groups});
            if(area!=="woods"){
                let pages;
                if(area==="cavern")pages=segment(cave,cave.startNode);
                else if(area==="peak")pages=[...narrative(approaching),...segment(peak,peak.startNode)];
                else pages=narrative(literal(t.hiddenZones.includes(z)?hidden:entrances,area));
                add("visit_"+area,z.name+"  ·  初探",bg,pages);
            }
        }
    }
    const mission=Object.values(s("QuestConfig")).map(x=>({Key:x.questKey,Name:text(x.nameKey),Brief:text(x.descKey)}));
    const armor=Object.values(d("ArmorConfig")).map(x=>({Name:text(x.nameKey),Price:+x.cost,Bonus:+x.defBonus}));
    const weapons=Object.values(d("WeaponConfig")).map(x=>({Name:text(x.nameKey),Price:+x.cost,Bonus:+x.atkBonus}));
    return {Towns:towns,Regions:regions,Scenes:scenes,Endings:endings,Quests:mission,Armor:armor,
        Weapons:weapons,
        Replies:elena.nodes.node_leo_response.choices.map(c=>text(c.textKey).replaceAll('"',""))};
};
