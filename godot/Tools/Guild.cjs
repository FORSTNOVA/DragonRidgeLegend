// Read data literals from the original project. Never run a game script as an importer.
const fs = require("node:fs");
const path = require("node:path");

module.exports = function guild({read, text, project, chapter}) {
    const source = name => fs.readFileSync(path.join(project,"../src/engine",name+".js"),"utf8").replaceAll("\r","");
    const party = source("party_system");
    const dialogue = source("dialogue_engine");
    const effects = {
        elena:"远程冰箭，造成攻击的 120% + 5 点伤害",
        mordred:"近战斩击，造成攻击的 150% + 8 点伤害，眩晕一回合",
        adrian:"远程圣光，造成攻击的 80% 伤害，回复主角 15% 生命",
        silverwing:"远程吐息，造成攻击的 250% + 15 点伤害",
        alwyn:"贯穿前排，造成攻击的 150% + 5 点伤害",
        lina:"对敌方全体各造成攻击的 180% + 8 点伤害"
    };
    const Companions = [], Residents = [], Greetings = {}, Scenes = {};
    for(const match of party.matchAll(/^      (\w+): \{\n([\s\S]*?)^      \},?$/gm)){
        const [,Key,block]=match;
        const [,Name,Title]=block.match(/name: '([^']+)',\s+title: '([^']+)'/);
        const [,hp,row,def]=block.match(/maxHp: (\d+),\s+row: '(\w+)', def: (\d+)/);
        const [,Invite]=block.match(/joinStory: '([^']+)'/);
        const [,passive]=block.match(/passive: \{ type: '\w+', desc: '([^']+)'/);
        const [,Skill,cd]=block.match(/combatAction: \{\s+name: '([^']+)', desc: '[^']+', cooldown: (\d+)/);
        if(!Object.hasOwn(effects,Key)) throw Error("Unexpected companion "+Key);
        Companions.push({Key,Frame:Companions.length,Name,Title,Hp:+hp,Defense:+def,Front:row==="front",
            Passive:passive.replace("：","  ·  "),Skill,Cooldown:+cd,Effect:effects[Key]});
        Scenes["invite_"+Key]={Title:Name+"  ·  同行",Art:"Camp",Lines:[{Voice:"旁白",Body:Invite}]};
    }
    if(Companions.map(x=>x.Key).join()!==Object.keys(effects).join()) throw Error("Check party atlas order.");
    function speech(condition, Body) {
        const Flags=[];
        let Minimum=1,Maximum=20;
        for(const test of condition.split(" && ")){
            if(test.startsWith("hero.level >= ")) Minimum=+test.slice(14);
            else if(test==="hero.level < 10")Maximum=9;
            else if(test==="hero.hp < hero.maxHp * 0.5")Flags.push("wounded");
            else if(/^!?flags\.\w+$/.test(test))Flags.push(test.replace("flags.",""));
            else if(test!=="" && test!=="hero")throw Error("Unknown condition "+test);
        }
        if(!(Minimum>=1) || Body.length>104)throw Error("Invalid greeting "+Body);
        return {Minimum,Maximum,Flags,Body};
    }
    function speeches(key){
        const line=dialogue.split("\n").find(l=>l.startsWith("      case 'npc_"+key+"': return { speaker:"));
        // The source only supplies a name and occupation for this guard.
        if(key==="reynard"){
            if(line) throw Error("Review the new source greeting for Reynard.");
            return [speech("","皇家卫队长向你行了一个军礼，随后转身继续巡视城门。")];
        }
        if(!line) throw Error("Missing source greeting for "+key);
        const body=line.split("text: ")[1].split(" };")[0];
        if(body.startsWith("this.")){
            const fn=body.split("(")[0].slice(5);
            const block=dialogue.split("\n  "+fn+"(")[1].split("\n  }")[0];
            const lines=[];
            for(const raw of block.split("\n").slice(1)){
                const s=raw.split("//")[0].trim();
                if(!s)continue;
                // These conditions remove the resident from the roster in Residents.cs.
                if(key==="edmond" && s==="if (flags.edmond_sacrificed) return null;" ||
                    key==="otto" && s==="if (flags.shadow_council_exposed) return null;")continue;
                const quoted=s.match(/^(?:if \((.+)\) )?return '([^']+)'(.*);$/);
                if(!quoted)throw Error("Unrecognized line in "+key+": "+s);
                const [,condition="",value,tail]=quoted;
                if(tail){
                    const [,extra,add]=tail.match(/^ \+ \((flags\.\w+) \? '([^']+)' : ''\)$/);
                    lines.push(speech(extra,value+add));
                }
                lines.push(speech(condition,value));
            }
            return lines;
        }
        if(body.includes(" ? ")){
            const [test,values]=body.split(" ? ");
            const [a,b]=values.split(" : ");
            if(test==="flags.shadow_council_exposed" && key==="king_ordwin" && b==="null")
                return [speech("",a.slice(1,-1))];
            if(test==="flags.shadow_council_exposed" && key==="klaude" && a==="null")
                return [speech("",b.slice(1,-1))];
            if(a==="null" || b==="null")throw Error("Unknown roster condition for "+key+": "+test);
            return [speech(test,a.slice(1,-1)),speech("",b.slice(1,-1))];
        }
        if(!/^'[^']+'$/.test(body)) throw Error("Invalid greeting "+key);
        return [speech("",body.slice(1,-1))];
    }
    const extra = require("./Memories.cjs");
    for(const entry of Object.values(read("GeneratedData_Npc/NpcConfig"))){
        const Key=entry.key;
        if(["netharion","zeras","mystery_voice"].includes(Key))continue; // Story-only speakers
        const Town=chapter.World.Towns.findIndex(t=>t.Key===entry.location);
        if(Town<0)throw Error("Unknown town for "+Key);
        const Name=text(entry.nameKey),Title=text(entry.titleKey);
        Residents.push({Key,Name,Title,Town,Frame:Residents.length});
        Greetings[Key]=speeches(Key);
        const Art=chapter.World.Towns[Town].Art;
        const [memory,confide]=extra[Key];
        Scenes["first_"+Key]={Title:Name+"  ·  初遇",Art,Lines:[
            {Voice:"旁白",Body:"你们共同回忆起了第一次相遇的场景……"},{Voice:Name,Body:memory}]};
        Scenes["trust_"+Key]={Title:Name+"  ·  心声",Art,Lines:[
            {Voice:"旁白",Body:"对方似乎有什么话想对你说……"},{Voice:Name,Body:confide}]};
    }
    if(Residents.length!==34 || Residents.map(r=>r.Key).join()!==Object.keys(extra).join())throw Error("Check resident portraits.");
    const firstMonth = {spring:3, summer:6, autumn:9, winter:12};
    const Calendar = Object.values(read("GeneratedData/CalendarEvents")).map(event=>{
        const t = event.trigger;
        const keys = Object.keys(t).sort().join();
        if(!["month,week,year","month,week","totalWeeks","season,week"].includes(keys) ||
            "season" in t && !Object.hasOwn(firstMonth,t.season))throw Error("Unknown date rule "+event.key);
        return {
            Key:event.key, Name:text(event.nameKey), Description:"descKey" in event ? text(event.descKey) : "",
            Year:"year" in t ? t.year : null,
            Month:"season" in t ? firstMonth[t.season] : "month" in t ? t.month : null,
            Week:"week" in t ? t.week : null,
            Total:"totalWeeks" in t ? t.totalWeeks : null,
            Gate:"conditionFlag" in event ? event.conditionFlag : null,
            Season:null, Probability:1, Category:event.category
        };
    });
    const Passives=Object.fromEntries(Object.values(read("GeneratedData/SkillConfig"))
        .filter(s=>s.category==="passive").map(s=>[s.effect,{
            Name:text(s.nameKey),Description:text(s.descKey),Level:+s.unlockLevel,Value:s.value
        }]));
    const Events = require("./Weekly.cjs")(source("random_events"),Scenes);
    return {Companions,Residents,Greetings,Scenes,Calendar,Passives,Events};
};
