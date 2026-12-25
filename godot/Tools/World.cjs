// Read the original Electron project's tables and scripts without executing them.
const fs = require("fs");
const path = require("node:path");
module.exports = function world({read, d, text, chapter, project, pageSources}) {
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
        const cutscene=node.type==="cutscene";
        if (!cutscene && (node.type!=="dialogue" || !Object.hasOwn(speeches,node.speaker))) throw Error(JSON.stringify(node));
        const key = !cutscene && Object.hasOwn(dialogue,node.textKey) ? dialogue[node.textKey].textKey : node.textKey;
        const lines=page(cutscene?"旁白":speeches[node.speaker],text(key));
        for (const line of lines) pageSources.set(line,key);
        return lines;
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
    const facilities = js("ui/town_ui");
    const guildBranches = [...facilities.slice(facilities.indexOf("TownUI._showGuildHall ="),facilities.indexOf("TownUI._showAcademy ="))
        .matchAll(/冒险者公会 — ([^<]+)<\/div>[\s\S]*?<p class="[^"]+">([^<]+)<\/p>/g)];
    if (guildBranches.length!==3) throw Error("Guild offices changed");
    for(const [i,key] of ["boulder","luminara","capital"].entries()) {
        const [,office,body]=guildBranches[i];
        add("guild_"+key, "冒险者公会 · "+office, ["Boulder","Luminara","Capital"][i], narrative(body));
    }
    const palace = facilities.match(/艾尔德兰王宫<\/div>[\s\S]*?<p class="[^"]+">([^<]+)<\/p>[\s\S]*?⚜ ([^<]+)<\/span>/);
    if(!palace) throw Error("Royal palace text changed");
    add("palace","艾尔德兰王宫","Capital",narrative(palace[1]+"<br>"+palace[2]));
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
    const endNames={
        corruption:["DarkEnd","吞噬裂隙中的暗影"],
        sacrifice:["LightEnd","摆脱暗蚀，选择毁灭裂隙"],
        purification:["GoldEnd","摆脱暗蚀，选择净化魔龙"],
        hermit_sword:["SwordEnd","立下剑之誓，最后放下英雄之刃"],
        hermit_wisdom:["SageEnd","立下书之誓，最后放下英雄之刃"],
        mortal:["MortalEnd","立下归乡誓愿，最后放下英雄之刃"]
    };
    const endings = [];
    for(const x of finale.matchAll(/ending_(\w+): \{\s*title: '([^']+)',\s*subtitle: '([^']+)',\s*sceneText: '(.+)',/g)){
        const [_,id,title,sub,lines] = x;
        const [Art,Hint]=endNames[id];
        add("end_"+id,title,Art,narrative(lines));
        endings.push({Key:id,Title:title,Tag:sub,Art,Hint});
    }
    if(endings.length !== 6) throw Error("Ending tables changed");
    const dreams = [...js("ui/shop_ui").matchAll(/dreamText = '([^']+)';/g)].map(m=>m[1]).filter(Boolean);
    if(dreams.length!==4)throw Error("Inn scenes changed");
    const nights = [
        ["dream_dragon","云层之上","Silver"],["dream_goddess","骄傲的眼泪","Sanctuary"],
        ["dream_call","遥远的呼唤","Dream"],["dream_rest","一夜无梦","Ashford"]
    ];
    nights.forEach(([key,name,art],i)=>add(key,name,art,narrative(dreams[i])));
    const [,introPlus] = js("ui/dialog_ui").match(/newGamePlus\(\) \{[\s\S]*?setStory\('([^']+)'\);/);
    add("new_plus","重返阿什福德","Dawn",narrative(introPlus));
    const wards=[...finale.matchAll(/auto: true,\s*msg: '([^']+)'/g)];
    if(wards.length!==3)throw Error("Expected three trials of will");
    for(const [i,id] of ["first","second","final"].entries())
        add("ward_"+id,"不动的意志", i===2?"Crypt":"Dream",narrative(wards[i][1]));
    // The original defines these route flags without playable prompts.
    for (const [key,title,art,body] of [
        ["way_vow","村口的誓言","Oath","艾伦把磨得发亮的旧剑搁在书上。“记住你为什么出发，里奥。等你走到最后一扇门前，才会知道该把什么带回家。”"],
        ["way_warning","银发剑士的警告","Mordred","莫德雷德拦在矿道口，手腕上的暗纹隐隐作痛。“听我说。别循着那串脚印走。今晚，议会在等你。”"],
        ["way_village","两处火光","Boulder","暗影幼龙掠过山脊。山下的警钟随即响起，火星沿着木屋的檐角蹿上去。你只能赶上一处。"],
        ["way_first","梦中的低语","Dream","“把你最害怕的那件事交给我。等你醒来，谁也伤不了你。”窗外的月光停在剑上，像一只睁开的眼睛。"],
        ["way_second","裂隙的回声","Cavern","裂隙深处传来低语。“你还要一个人走多久？让我替你握一会儿剑吧。”"],
        ["way_final","深渊的邀请","Crypt","“你已经走到了这里。”奈萨里奥的影子从石壁上探出手。“还差最后一步。把你的名字留下，我就把我的力量给你。”"],
        ["claimed","暗蚀蔓延","Dream","梦里的那句话终于有了回音。你低下头，看到第二道暗纹顺着手心爬上剑柄。女神像前，也许还有挽回的机会。"],
        ["awaken_blade","第一缕微光","Blade","英雄之刃在你手中发出了第一缕微光！剑开始觉醒了！"],
        ["contract","龙之契约","Silver","龙之契约缔结！银翼的生命力与你的命印开始共鸣！"],
        ["mine_scale","矿脉中的鳞片","Mine","在矿脉深处发现了一块龙鳞碎片——泛着银白色的光泽！"],
        ["visit_dream_realm","梦境回廊","Dream","床边的篝火还亮着，脚下却已是倒悬的天穹。远处有两个影子，一次次试着从裂隙中攀上来。"],
        ["inscriptions","第五行龙语","Ruins","五片铭文拼成了一句话。你原以为那是束缚巨龙的咒语，读出来时才发现，那是一个人向朋友许下的承诺。"]
    ])add(key,title,art,narrative(body));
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
    // Append to preserve all previous save indices.
    const spawn=monsters.void_spawn;
    chapter.Foes.push({Key:"void_spawn",Weight:0,Name:spawn.name,Hp:spawn.hp,Attack:spawn.atk,
        Defense:spawn.def,Experience:spawn.xp,GoldMin:spawn.gold[0],GoldMax:spawn.gold[1],Special:spawn.special,
        Story:plain(spawn.story),Frame:0,Atlas:"Voidling",Boss:spawn.boss,Dodge:spawn.dodge});
    for (const [frame,key] of ["shadow_ranger","shadow_wolf_pup"].entries()) {
        const t=monsters[key];
        chapter.Foes.push({Key:key,Weight:frame===0?7:6,Name:t.name,Hp:t.hp,Attack:t.atk,Defense:t.def,
            Experience:t.xp,GoldMin:t.gold[0],GoldMax:t.gold[1],Special:t.special,Story:plain(t.story),
            Frame:frame,Atlas:"Patrol",Boss:t.boss,Dodge:t.dodge});
    }
    const index=k=>{const i=chapter.Foes.findIndex(f=>f.Key===k);if(i===-1)throw Error("Unknown foe "+k);return i};
    const townData=d("TownConfig"), allZones=d("ZoneConfig"), pools=d("EnemyPoolConfig");
    const regionValues=js("engine/battle_system").match(/_getZoneMultiplier\(zoneKey\)\s*\{[\s\S]*?var multipliers\s*=\s*\{([^}]+)\}/)[1];
    const multipliers=Object.fromEntries([...regionValues.matchAll(/(\w+):\s*([\d.]+)/g)].map(m=>[m[1],Number(m[2])]));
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
            if(!Object.hasOwn(multipliers,area))throw Error("Missing zone multiplier "+area);
            const groups=pools[area].formations.map(x=>({Weight:x.weight,Front:x.front.length,Members:x.front.concat(x.back).map(index)}));
            regions.push({Key:area,Town:towns.length-1,Name:z.name,Desc:z.desc,Level:z.minLvl,Art:bg,Cost:area==="peak"?3:2,
                Secret:t.hiddenZones.includes(z),Scale:multipliers[area],Groups:groups});
            if(area!=="woods"){
                let pages;
                if(area==="cavern")pages=segment(cave,cave.startNode);
                else if(area==="peak")pages=[...narrative(approaching),...segment(peak,peak.startNode)];
                else pages=narrative(literal(t.hiddenZones.includes(z)?hidden:entrances,area));
                add("visit_"+area,z.name+"  ·  初探",bg,pages);
            }
        }
    }
    regions.push({Key:"dream_realm",Town:1,Name:"梦境回廊",Desc:"从旅店的梦里，再次走入那片倒悬的天穹。",
        Level:13,Art:"Dream",Cost:2,Secret:true,Scale:1,
        Groups:pools.dream_realm.formations.map(x=>({Weight:x.weight,Front:x.front.length,Members:x.front.concat(x.back).map(index)}))});
    const mission=Object.values(s("QuestConfig")).map(x=>({Key:x.questKey,Name:text(x.nameKey),Brief:text(x.descKey)}));
    const armor=Object.entries(d("ArmorConfig")).map(([Id,x])=>({Id,Key:x.key,Name:text(x.nameKey),Description:text(x.descKey),Price:+x.cost,Bonus:+x.defBonus}));
    const weapons=Object.entries(d("WeaponConfig")).map(([Id,x])=>({Id,Key:x.key,Name:text(x.nameKey),Description:text(x.descKey),Price:+x.cost,Bonus:+x.atkBonus}));
    return {Towns:towns,Regions:regions,Scenes:scenes,Endings:endings,Quests:mission,Armor:armor,
        Weapons:weapons,
        Replies:elena.nodes.node_leo_response.choices.map(c=>text(c.textKey).replaceAll('"',""))};
};
