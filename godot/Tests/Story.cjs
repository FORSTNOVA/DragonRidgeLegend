// Cross-check the generated, playable text against the original game in the parent directory.
require("./Original.cjs");
const fs = require("node:fs");
const path = require("node:path");
const assert = require("node:assert/strict");
const project = path.resolve(__dirname, "..");
const source = path.resolve(project, "../DragonRidgeLegend_Data/StreamingAssets");
const json = file => JSON.parse(fs.readFileSync(file, "utf8").replace(/^\uFEFF/, ""));
const config = key => json(path.join(source, "GeneratedData_Story", key + ".json"));
const locale = json(path.join(source, "GeneratedData_Loc/LocalText_zh-CN.json"));
const speakers = config("DialogueConfig");
const d = json(path.join(project, "Data/Chapter.json"));
const world = d.World;
const clean = s => s.replace(/<[^>]*>/gu, "").replace(/[\s【】\uFE0F\p{Extended_Pictographic}]/gu, "");
const body = lines => clean(lines.map(l => l.Body).join(""));
const scene = id => body(world.Scenes[id].Lines);
const episodes = [body(d.Opening), body(d.Forest), body(d.Growth), ...Object.keys(world.Scenes).map(scene)];
let graphs = 0, passages = 0;
for (const folder of ["StoryGraph", "ScenarioGraph"]) {
    const dir = path.join(source, "GeneratedData_Story", folder);
    for (const file of fs.readdirSync(dir).filter(f => f.endsWith(".json"))) {
        for (const graph of Object.values(json(path.join(dir, file)))) {
            graphs++;
            for (const [id, n] of Object.entries({...graph.nodes, ...graph.midNodes})) {
                if (n.type === "dialogue" || n.type === "cutscene") {
                    const key = Object.hasOwn(speakers, n.textKey) ? speakers[n.textKey].textKey : n.textKey;
                    const line = clean(locale[key]["zh-CN"]);
                    // The original exit contains a time jump. The second half now plays at the peak.
                    const found = id === "node_cavern_exit" ? (scene("zeras") + scene("visit_peak")).includes(line)
                        : episodes.some(ep => ep.includes(line));
                    assert.ok(line && found, file + " / " + id + " / " + key);
                    passages++;
                }
            }
        }
    }
}
assert.equal(graphs, 8);
assert.equal(passages, 43);
const level = config("LevelNarrative");
for (let n = 3; n <= 19; n++) {
    const paragraphs = level[n].text.split(/(?:<br\s*\/?>)+/);
    for (const p of paragraphs) assert.ok(scene("level_" + n).includes(clean(p)), "Level " + n + " / " + p);
}
assert.equal(scene("afterlight"), clean(level._completed.text));
const towns = config("TownNarrative");
let news = 0;
for (const t of world.Towns) {
    assert.equal(t.Notes.length, towns[t.Key].length);
    for (const [index, note] of t.Notes.entries()) {
        assert.equal(scene(note.Id), clean(towns[t.Key][index].text));
        news++;
    }
}
for (const name of new Set([...Object.values(world.Scenes).map(s => s.Art), ...world.Towns.map(t => t.Art),
    ...world.Regions.map(r => r.Art), ...d.Foes.map(f => f.Atlas)]))
    assert.ok(fs.statSync(path.join(project, "Art", name + ".png")).size > 0, name);
console.log("PASS", graphs, "graphs,", passages, "dialogue and cutscene nodes, levels 3–19, epilogue,", news, "town entries, illustration paths");

// Check the port against the source files, independent of the snapshot importer.
const table = (folder, name) => json(path.join(source, folder, name + ".json"));
const generated = key => table("GeneratedData",key);
const script = file => fs.readFileSync(path.join(project,"../src/engine",file+".js"),"utf8").replaceAll("\r","");
const guild = d.Guild;
const names = key => locale[key]["zh-CN"];
const people = Object.values(table("GeneratedData_Npc","NpcConfig"))
    .filter(n => !["netharion","zeras","mystery_voice"].includes(n.key));
assert.equal(people.length,34);
assert.deepEqual(guild.Residents.map(n=>n.Key),people.map(n=>n.key));
for (const [index,npc] of people.entries()) {
    const person = guild.Residents[index];
    assert.equal(person.Name,names(npc.nameKey));
    assert.equal(person.Title,names(npc.titleKey));
    assert.equal(world.Towns[person.Town].Key,npc.location);
    assert.equal(person.Frame,index);
    for(const stage of ["first","trust"]) {
        const memory = guild.Scenes[stage+"_"+person.Key];
        assert.equal(memory.Lines[1].Voice,person.Name);
        assert.ok(memory.Lines[1].Body.length>8);
    }
}
const dialogues = script("dialogue_engine");
let greetings = 0;
for (const [id,lines] of Object.entries(guild.Greetings)) {
    assert.ok(lines.some(l => l.Minimum===1 && l.Maximum===20 && l.Flags.length===0), "unconditional greeting "+id);
    // Reynard has no greeting in the source. Some source lines join an optional suffix.
    if(id!=="reynard") for (const line of lines) {
        assert.ok(dialogues.includes(line.Body) || lines.some(l => l !== line && line.Body.startsWith(l.Body)
            && dialogues.includes(line.Body.slice(l.Body.length))), "greeting " + id);
    }
    greetings += lines.length;
}
assert.equal(greetings,115);
const party = script("party_system");
assert.equal(guild.Companions.length,6);
for (const [i,c] of guild.Companions.entries()) {
    const start = party.indexOf("key: '"+c.Key+"'");
    assert.ok(start>=0);
    const definition = party.slice(start,party.indexOf("\n      }",start));
    for(const token of ["name: '"+c.Name+"'","title: '"+c.Title+"'","maxHp: "+c.Hp,"def: "+c.Defense,
        "row: '"+(c.Front?"front":"back")+"'","name: '"+c.Skill+"'","cooldown: "+c.Cooldown,
        "joinStory: '"+guild.Scenes["invite_"+c.Key].Lines[0].Body+"'"])
        assert.ok(definition.includes(token), c.Key+" / "+token);
    assert.equal(c.Frame,i);
}
const skills = Object.values(generated("SkillConfig")).filter(s=>s.category==="passive");
assert.equal(skills.length,6);
for (const s of skills) assert.deepEqual(guild.Passives[s.effect],{
    Name:names(s.nameKey), Description:names(s.descKey), Level:Number(s.unlockLevel), Value:s.value
});
const tree = fs.readFileSync(path.join(project,"Core/Talents.cs"),"utf8");
const talents = [...script("skill_system").matchAll(/key: '(\w+)', (?:tier: \d, )?name: '([^']+)',\s+cost: (\d+), reqLevel: (\d+)/g)];
assert.equal(talents.length,19);
for (const [,key,name,cost,level] of talents)
    assert.ok(tree.includes('new("'+key+'","'+name+'",'+cost+','+level+','),key);
assert.deepEqual(guild.Calendar.map(e=>e.Name),Object.values(generated("CalendarEvents")).map(e=>names(e.nameKey)));
const original = script("random_events");
assert.equal(Object.keys(guild.Events).length,23);
let decisions = 0;
for (const [id,event] of Object.entries(guild.Events)) {
    const entry = guild.Scenes["week_"+id];
    const story = entry.Lines.map(p=>p.Body).join("");
    const start = original.indexOf("key: '"+id+"', weight: "+event.Weight);
    assert.ok(start>=0);
    const definition = original.slice(start,original.indexOf("\n      }",start));
    assert.ok(definition.includes("title: '"+entry.Title+"'") && definition.includes("text: '"+story+"'"),id);
    for (const label of event.Options) {
        assert.ok(definition.includes("text: '"+label+"'"),id+" / "+label);
        decisions++;
    }
}
assert.equal(decisions,6);
for(const art of new Set(["Academy","Camp","Allies","Faces1","Faces2","Faces3",...Object.values(guild.Scenes).map(e=>e.Art)]))
    assert.ok(fs.statSync(path.join(project,"Art",art+".png")).size>0,art);
console.log("PASS 34 residents,",greetings,"greetings including Reynard, 68 memories, 6 companions, 19 talents, 6 passives, 9 occasions, 23 events, 6 options");

// Data parity for the late campaign. Compare published content, not generated
// IDs alone. A single changed formation, multiplier, reward or page must fail.
const sourceEndings = script("ending_system");
const finale = [...sourceEndings.matchAll(/ending_(\w+):\s*\{\s*title: '(.+)',\s*subtitle: '(.+)',\s*sceneText: '(.+)',/g)];
assert.equal(finale.length,6);
assert.deepEqual(world.Endings.map(e=>e.Key),finale.map(m=>m[1]));
for (const [i,[,key,title,tag,lines]] of finale.entries()) {
    assert.equal(world.Endings[i].Title,title);
    assert.equal(world.Endings[i].Tag,tag);
    assert.equal(scene("end_"+key),clean(lines),key);
}
const dreams = [...script("../ui/shop_ui").matchAll(/dreamText = '(.+?)';/g)];
assert.equal(dreams.length,4);
for (const [i,id] of ["dream_dragon","dream_goddess","dream_call","dream_rest"].entries())
    assert.equal(scene(id),clean(dreams[i][1]),id);
for(const line of d.Frenzy) assert.ok(script("battle_boss_ai").includes(line));
assert.equal(d.Frenzy.length,4);
for(const row of Object.values(config("QuestConfig"))) {
    const quest=world.Quests.find(q=>q.Key===row.questKey);
    assert.equal(quest.Name,names(row.nameKey));
    assert.equal(quest.Brief,names(row.descKey));
}
const foeTable = generated("EnemyTemplateConfig"), pools = generated("EnemyPoolConfig");
assert.deepEqual(d.Foes.map(f=>f.Key).sort(),Object.keys(foeTable).sort());
for(const f of d.Foes) {
    const m=foeTable[f.Key];
    assert.deepEqual([f.Hp,f.Attack,f.Defense,f.Experience,f.GoldMin,f.GoldMax,f.Boss,f.Special],
        [m.hp,m.atk,m.def,m.xp,...m.gold,m.boss,m.special],f.Key);
}
assert.deepEqual(world.Regions.map(r=>r.Key).sort(),Object.keys(pools).sort());
const multipliers=script("battle_system").match(/var multipliers\s*=\s*\{([^}]+)\}/)[1];
for (const zone of world.Regions) {
    assert.deepEqual(zone.Groups.map(g=>[g.Weight,g.Front,...g.Members.map(i=>d.Foes[i].Key)]),
        pools[zone.Key].formations.map(g=>[g.weight,g.front.length,...g.front,...g.back]),zone.Key);
    const value=zone.Key==="dream_realm" ? 1 : Number(multipliers.match(new RegExp("\\b"+zone.Key+":\\s*([\\d.]+)"))[1]);
    assert.equal(zone.Scale,value,zone.Key+" classic scaling");
}
const effects = generated("SkillEffects"), active = generated("SkillConfig");
const moves = Object.values(d.Skills).flat();
assert.equal(Object.keys(d.Skills).length,9);
assert.deepEqual(moves.map(s=>s.Key).sort(),Object.keys(active).filter(k=>k.startsWith("skill_")).sort());
for(const step of moves) {
    const skill=active[step.Key];
    assert.deepEqual([step.Name,step.Level,step.Cooldown],[names(skill.nameKey),+skill.unlockLevel,+skill.cooldown]);
    for (const [field,value] of Object.entries(step.Values))
        assert.equal(value,Number(effects[skill.effectKey][field]),step.Key+" / "+field);
}
const parameters=Object.values(generated("GameParams"));
for (const [key,value] of Object.entries(d.Tuning))
    assert.equal(value,+parameters.find(p=>p.key.toLowerCase()===key.toLowerCase()).value,key);
const awards=table("GeneratedData_Achievement","AchievementConfig");
const rewards=table("GeneratedData_Achievement","AchievementReward");
assert.equal(Object.keys(awards).length,13);
assert.equal(Object.keys(rewards).length,7);
assert.equal(d.Awards.length,13);
assert.equal(d.Prizes.length,7);
for(const row of Object.values(awards)) {
    const a=d.Awards.find(a=>a.Key===row.key);
    assert.deepEqual([a.Name,a.Description,a.Condition,a.Parameter],
        [names(row.nameKey),names(row.descKey),row.conditionType,row.conditionParam]);
}
for (const r of Object.values(rewards)) {
    const p=d.Prizes.find(p=>p.Key===awards[r.achieveKey].key);
    assert.equal(p.Kind,r.rewardType);
    if(p.Kind==="title")assert.equal(p.Title,Object.values(generated("TitleConfig")).find(t=>t.key===r.rewardKey)["zh-CN"]);
    else assert.equal(p.Amount,Number(r.rewardAmount));
}
let conversations=0;
for (const row of Object.values(table("GeneratedData_Npc","NpcDialogue"))) {
    const npc=table("GeneratedData_Npc","NpcConfig")[row.npcKey];
    const lines=d.Conversations.find(c=>c.Key===npc.key).Lines;
    for (const [condition,key] of Object.entries({default:row.defaultTextKey,...row.conditionalDialogues})) {
        assert.equal(lines[condition],names(key==="dialogue_hans_level4" ? "dialogue_hans_level4_text" : key));
        conversations++;
    }
}
assert.equal(conversations,15);
const audio = fs.readFileSync(path.join(project,"Core/Extensions.cs"),"utf8");
const keys = field => [...audio.match(new RegExp(field+" = \\[([^\\]]+)\\]"))[1].matchAll(/"(\w+)"/g)].map(m=>m[1]).sort();
const music = [...script("audio_system").matchAll(/case '(bgm_\w+)':/g)].map(m=>m[1]).sort();
const ambience = [...script("audio_ambience").matchAll(/^\s+(\w+):\s*\{\s*drone:/gm)].map(m=>m[1]).sort();
assert.deepEqual(keys("MusicKeys"),music);
assert.deepEqual(keys("AmbienceKeys"),ambience);
const effectNames = [...script("audio_system").matchAll(/name === '(sfx_\w+)'/g),
    ...script("status_effects").matchAll(/playSfx\('(sfx_status_\w+)'\)/g)].map(m=>m[1]).sort();
assert.deepEqual(keys("EffectKeys"), effectNames);
const specialCues = Object.fromEntries([...audio.matchAll(/\["(\w+)"\] = "(sfx_\w+)"/g)].map(m=>[m[1],m[2]]));
const jsCues = Object.fromEntries([...script("battle_system").match(/const sfxMap = \{([^}]+)}/)[1]
    .matchAll(/(\w+):'(sfx_\w+)'/g)].map(m=>[m[1],m[2]]));
// fireBreath is absent from the playable roster. The fleshMend ability has a dedicated heal sound.
delete jsCues.fireBreath;
jsCues.fleshMend = "sfx_special_heal";
assert.deepEqual(specialCues, jsCues);
const ui = path.join(project, "UI");
const soundUses = fs.readdirSync(ui).filter(file=>file.endsWith(".cs") && !/Walk|Reel/.test(file))
    .flatMap(file=>[...fs.readFileSync(path.join(ui,file),"utf8").matchAll(/sfx_\w+/g)].map(m=>m[0]));
const named = [...script("audio_sfx_bank").matchAll(/case '([a-z_]+)':/g)].map(m=>m[1]);
const extra = keys("ExtraKeys");
const skillSounds = named.filter(name=>name.includes("_")).map(name=>"sfx_skill_"+name);
assert.deepEqual(extra.filter(s=>s.startsWith("sfx_skill_")),skillSounds.sort());
const status = named.filter(name=>!name.includes("_")).map(name=>"sfx_status_"+name);
const used = [...new Set([...soundUses,...Object.values(specialCues)])];
assert.deepEqual(used.filter(x=>!extra.includes(x)).sort(),effectNames);
assert.ok(status.every(key=>used.includes(key)));
console.log("PASS",effectNames.length,"effect names and",Object.keys(specialCues).length,"enemy special cues");
const extensionGuide = fs.readFileSync(path.join(project,"Docs/Extensions.md"),"utf8");
const mapping = json(path.join(project,"Data/Bindings.json"));
const mentioned = new Set(extensionGuide.match(/[A-Za-z0-9_]+(?:-CN)?/g));
for (const item of [...music,...ambience,...effectNames,...extra,...Object.keys(mapping.Tables)])
    assert.ok(mentioned.has(item), "missing from extension guide: " + item);
const catalogs=fs.readdirSync(source,{recursive:true}).filter(f=>f.startsWith("GeneratedData") && f.endsWith(".json"));
assert.equal(catalogs.length,39);
assert.equal(Object.keys(mapping.Tables).length,catalogs.length);
assert.equal(Object.keys(mapping.Paths).length,catalogs.length);
let bound=0,originalRows=0;
for (const file of catalogs){
    const table=path.basename(file,".json");
    assert.equal(mapping.Paths[table],"/"+file.split(path.sep).join("/"));
    const records=mapping.Tables[table], original=json(path.join(source,file));
    assert.deepEqual(Object.keys(records).sort(),Object.keys(original).sort(),table);
    for(const [id,entry] of Object.entries(records)){
        assert.deepEqual(entry.Source,original[id],table+"/"+id);
        originalRows++;
        if(Object.keys(entry.Fields).length)bound++;
    }
}
assert.equal(originalRows,916);
assert.equal(bound,914);
for (const [id,row] of Object.entries(mapping.Tables.LevelCurve)) {
  if(row.Source.titleKey)assert.deepEqual(row.Fields.titleKey.Paths,[`Levels.${Number(id)-1}.Title`]);
}
for (const row of Object.values(mapping.Tables.AchievementReward)) {
  if(row.Source.rewardType==="title"){
    const key=mapping.Tables.AchievementConfig[row.Source.achieveKey].Source.key;
    const index=d.Prizes.findIndex(p=>p.Key===key);
    assert.ok(index>=0,key);
    assert.deepEqual(row.Fields.rewardKey.Paths,[`Prizes.${index}.Title`]);
  }
}
for(const [table,rows] of Object.entries(mapping.Tables))
  for(const [id,row] of Object.entries(rows))
    if(id!=="_comment") assert.ok(Object.keys(row.Fields).length,table+"/"+id);
for (const [lang,section] of [["zh-CN","Chinese"],["en","English"]]) {
  const expected=Object.fromEntries(Object.entries(mapping.Tables["LocalText_"+lang]).map(([id,row])=>[id,row.Source[lang]]));
  assert.deepEqual(d.Catalog[section],expected);
}
assert.ok(Object.values(mapping.Tables).every(rows=>Object.values(rows).some(r=>Object.keys(r.Fields).length>0)));
const addressedPages=new Set();
for(const table of Object.values(mapping.Tables))for(const row of Object.values(table))
for(const rule of Object.values(row.Fields)){
    if(rule.Kind!=="passage")continue;
    if(rule.Paths[0]==="Growth.0.Body"){
    assert.deepEqual(rule.Paths,["Growth.0.Body"]);
    addressedPages.add(rule.Paths[0]);
    continue;
  }
  const [_,__,scene,field,start]=rule.Paths[0].split(".");
    assert.equal(field,"Lines");
    const pages=world.Scenes[scene].Lines;
    for (const [i,where] of rule.Paths.entries()){
        assert.equal(where,"World.Scenes."+scene+".Lines."+(Number(start)+i)+".Body");
        assert.equal(pages[Number(start)+i].Voice,pages[Number(start)].Voice);
        assert.ok(!addressedPages.has(where),where);
        addressedPages.add(where);
    }
}
console.log("PASS",catalogs.length,"original tables,",originalRows,"rows,",bound,"editable,",addressedPages.size,"narrative pages");
assert.deepEqual(mapping.Art["Dawn.png"],[1672,941]);
console.log("PASS 6 endings, 4 inn stories, 42 enemies, 12 encounter pools, 9 skills + 4 upgrades, 13 awards, 7 rewards, 15 local conversations,",music.length,"music and",ambience.length,"ambience keys");

const activities = generated("ActivityConfig");
const rules = generated("FatigueMoodConfig");
const shop = generated("ShopConfig").shop_blacksmith;
const plan = d.Schedule;
assert.equal(Object.keys(plan.Jobs).length,9);
for (const job of Object.values(plan.Jobs)) {
    const task = activities[job.Id];
    const reward = task.rewards;
    assert.equal(job.Name,task.name);
    assert.equal(job.Cost,+task.costAP);
    assert.equal(job.Fatigue,+reward.fatigue);
    if ("mood" in reward) assert.equal(job.Mood,+reward.mood);
    if ("courseScore" in reward) assert.equal(job.Score,+reward.courseScore);
    if ("gold" in reward) assert.equal(job.Income,+reward.gold);
    if ("stats" in reward) assert.deepEqual(job.Stats,Object.fromEntries(
        Object.entries(reward.stats).map(([key,amount])=>[key,+amount])));
}
for (const [key,tiers] of [["Fatigue",rules.fatigueTiers],["Mood",rules.moodTiers]]) {
    assert.deepEqual(plan[key],Object.values(tiers).map(row=>({Min:row.min,Max:row.max,Label:row.label,Rate:row.eff})));
}
assert.equal(plan.FatigueDecay,rules.weeklyDecay.fatigueDecay);
assert.equal(plan.MoodRegression,rules.weeklyDecay.moodRegression);
assert.equal(plan.Neutral,rules.weeklyDecay.moodNeutral);
assert.equal(plan.Jobs.inn.Gold,+activities.act_rest_inn.costGold);
assert.equal(plan.InnName,names(generated("InnConfig").inn_boar_rest.nameKey));
assert.equal(plan.PotionName,names(generated("ConsumableConfig").consumable_potion.nameKey));
assert.equal(plan.PotionDescription,names(generated("ConsumableConfig").consumable_potion.descKey));
assert.equal(plan.WeaponPool,shop.weaponPool);
assert.equal(plan.ArmorPool,shop.armorPool);
for(const [inventory,source,attr] of [[world.Weapons,generated("WeaponConfig"),"atkBonus"],[world.Armor,generated("ArmorConfig"),"defBonus"]]){
    assert.deepEqual(inventory, Object.entries(source).map(([Id,v])=>({
        Id,Key:v.key,Name:names(v.nameKey), Description:names(v.descKey), Price:+v.cost,Bonus:+v[attr]
    })));
}
assert.equal(plan.Merchant,names(shop.nameKey));
assert.equal(plan.Greeting,names(shop.greetingKey));
const townSource=clean(script("../ui/town_ui"));
for (const key of ["guild_boulder","guild_luminara","guild_capital","palace"]) {
    const office=world.Scenes[key];
    assert.ok(office.Lines.length>0);
    for(const line of office.Lines) assert.ok(townSource.includes(clean(line.Body)),key);
}
console.log("PASS 9 activities, 10 mood/fatigue tiers, weekly recovery, blacksmith, 3 guild branches and royal palace");
