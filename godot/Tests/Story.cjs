// Cross-check the generated, playable text against the original game in the parent directory.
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
