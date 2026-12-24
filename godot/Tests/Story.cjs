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
