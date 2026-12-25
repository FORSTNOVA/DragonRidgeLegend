// Convert the repository's four original Web Audio scripts into native playback data.
// This runs only against the engine checked out alongside godot/, never user mods.
"use strict";
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const engine = path.resolve(__dirname, "../../src/engine");
const output = path.resolve(__dirname, "../Data/Synth.json");
const scripts = ["system","sfx_bank","bgm","ambience"].map(name =>
    fs.readFileSync(path.join(engine,"audio_" + name + ".js"), "utf8"));
const [system, sfx, bgm, ambience] = scripts;
const round = x => {
    assert.ok(Number.isFinite(x), "Non-numeric Web Audio event");
    return +x.toFixed(9);
};
const matches = (s, pattern) => [...s.matchAll(pattern)].map(m => m[1]);
const table = (text, name) => {
    const literal = text.match(new RegExp("const " + name + " = (\\{[^;]+\\});"))[1];
    return vm.runInNewContext("(" + literal + ")");
};

// Simulate the original timer queue, including delayed echoes. Nothing is played
// here. Gain and pitch automation are read relative to each oscillator's start.
const queue = [];
let now, sample, batch;
const window = {};
const context = vm.createContext({
    window, DRL: { register: (key, service) => { window[key] = service; } },
    Math: Object.assign(Object.create(Math), { random: () => sample() }),
    setTimeout(fn, ms) {
        const entry = { fn, at: round(now + ms / 1000) };
        queue.push(entry);
        queue.sort((a,b) => a.at - b.at);
        return entry;
    },
    clearTimeout(entry) {
        if (entry !== null) {
            const index = queue.indexOf(entry);
            assert.ok(index >= 0, "Unknown pending timer in the source program");
            queue.splice(index,1);
        }
    },
    setInterval(fn, ms) { assert.equal(ms, 5000); return fn; }
});
scripts.forEach((source,i) => vm.runInContext(source, context, { filename: "audio-" + i }));
const Audio = window.AudioSys.constructor;
function next() {
    const event = queue.shift();
    now = event.at;
    event.fn();
}
function param() {
    return {
        events: [],
        setValueAtTime(value, at) { this.events.push(["set",value,at]); },
        linearRampToValueAtTime(value, at) { this.events.push(["linear",value,at]); },
        exponentialRampToValueAtTime(value, at) { this.events.push(["exp",value,at]); }
    };
}
function player(random) {
    now = 0;
    queue.length = 0;
    sample = random;
    batch = [];
    const sys = new Audio();
    function connect(node) { this.dest = node; }
    sys.ctx = {
        get currentTime() { return now; },
        createOscillator: () => ({
            connect, frequency: param(),
            start(at) { this.at = at; batch.push(this); },
            stop(at) { this.end = at; }
        }),
        createGain: () => ({connect, gain:param()}),
        createBiquadFilter: () => ({connect, frequency:param()})
    };
    sys.musicGain = sys.ctx.createGain();
    sys.sfxGain = sys.ctx.createGain();
    sys.ambienceGain = sys.ctx.createGain();
    sys._heartbeatGain = sys.ctx.createGain();
    return sys;
}

const Patches = [];
const patchIds = new Map();
function clip(osc, start, dest) {
    const node = osc.dest;
    const filter = node.dest;
    const low = filter !== dest;
    if (low) {
        assert.equal(filter.type, "lowpass");
        assert.equal(filter.dest, dest);
    }
    const points = node.gain.events.map(([type,value,at]) => {
        assert.ok(type === "linear" || type === "set");
        return { At:round(at-osc.at), Level:round(value) };
    });
    const patch = {
        Wave:osc.type, Length:osc.end === undefined ? 0 : round(osc.end-osc.at),
        LowPass:low ? filter.frequency.value : 0, Points:points
    };
    const hash = JSON.stringify(patch);
    if (!patchIds.has(hash)) { patchIds.set(hash,Patches.length); Patches.push(patch); }
    return { Patch:patchIds.get(hash), At:round(osc.at-start), Hz:round(osc.frequency.value) };
}

function score(key, value) {
    const phrases = [];
    const audio = player(() => {
        // The engine makes one jitter draw at the beginning of each step.
        batch = [];
        phrases.push({ time:now, notes:batch });
        return value;
    });
    const first = batch;
    audio.playBGM(key);
    while (phrases.length < 32) next();
    const loop = queue.length > 0;
    const lead = phrases[0].time;
    const step = round(phrases[1].time - lead);
    const sequence = phrases.map(({time, notes},i) => {
        assert.equal(time,round(lead+step*i));
        return notes.map(node=>clip(node,time,audio.musicGain));
    });
    assert.deepEqual(sequence.slice(16),sequence.slice(0,16));
    return {
        Loop:loop, Lead:lead, Step:step, Intro:first.map(node=>clip(node,0,audio.musicGain)),
        Steps:sequence.slice(0,16)
    };
}
const Music = {};
const Scores = {};
for (const key of matches(system,/case '(bgm_\w+)':/g)) {
    const a = score(key,0), b = score(key,1);
    for (const [i,notes] of a.Steps.entries()) {
        for (const [j,n] of notes.entries()) n.Spread = round(b.Steps[i][j].Hz - n.Hz);
    }
    for (const n of a.Intro) n.Spread = 0;
    assert.equal(a.Loop,!key.startsWith("bgm_story_"));
    // Underground and cavern share a score. Prove equality before deduplicating.
    const id = key === "bgm_zone_underground" ? "bgm_zone_cavern" : key;
    if (id !== key) assert.deepEqual(a,Scores[id],key);
    else Scores[key] = a;
    Music[key] = id;
}
assert.equal(Object.keys(Scores).length,Object.keys(table(bgm,"styleMap")).length);

// Sampling both ends of the random range preserves the original variations
// instead of freezing one rendering of each attack, chirp or noise burst.
function capture(run, random, call) {
    const audio = player(random);
    const notes = [];
    audio._createOsc = (Wave,Hz,Gain,at,duration) => {
        notes.push({Wave,At:round(now+at),Hz,Gain,Length:duration});
    };
    audio._createNoise = (Length,Gain,Hz,delay=0) => {
        notes.push({Wave:"noise",At:round(now+delay),Hz,Gain,Length});
    };
    audio._duckMusic = (gain,seconds) => { assert.deepEqual([gain,seconds],[.5,.8]); };
    run(audio);
    if (call) {
        next();
        assert.equal(queue.length,1);
    } else {
        while (queue.length) next();
    }
    assert.ok(notes.length>0);
    return { wait:now, notes };
}
function range(run, call=false) {
    // The optional second bird syllable is controlled in the native scheduler.
    function once(value) {
        let i = 0;
        return capture(run, () => call && ++i === 4 ? 0 : value, call);
    }
    const a = once(0), b = once(1);
    assert.equal(a.notes.length,b.notes.length);
    const notes = a.notes.map((n,i) => {
        const m = b.notes[i];
        assert.equal(n.Wave,m.Wave);
        assert.equal(n.Gain,m.Gain);
        if (call) n.At = round(n.At-a.wait);
        assert.equal(n.At,round(m.At-(call ? b.wait : 0)));
        return {...n,Spread:round(m.Hz-n.Hz),Stretch:round(m.Length-n.Length)};
    });
    return call ? { Min:a.wait, Max:b.wait, Notes:notes } : notes;
}

const Effects = {};
const standard = matches(system,/name === '(sfx_\w+)'/g);
const cases = fn => matches(sfx.match(new RegExp("  "+fn+"\\(\\w+\\) \\{([^]*?)\\n  \\}"))[1],/case '(\w+)':/g);
const statuses = cases("_synthStatusApply").map(name=>"sfx_status_"+name);
const skills = cases("_synthSkillByName");
for (const key of [...standard,...statuses,...skills.filter(s=>/^[a-z]/.test(s)).map(s=>"sfx_skill_"+s)])
    Effects[key] = range(sys=>sys.playSfx(key));
for (let i=0;i<skills.length;i+=2)
    assert.deepEqual(Effects["sfx_skill_"+skills[i]],range(sys=>sys.playSfx("sfx_skill_"+skills[i+1])));
Effects.critical_alarm = range(sys=>sys.playCriticalAlarm());
const Speakers = table(system,"nameMap");
for (const voice of Object.keys(table(system,"toneMap"))) {
    const name = Object.keys(Speakers).find(k=>Speakers[k]===voice);
    assert.ok(name);
    Effects["voice_"+voice] = range(sys=>sys.playDialogueTone(name));
}
assert.deepEqual(Effects.voice_male,range(sys=>sys.playDialogueTone("")));
for (let count=1;count<=13;count++) {
    Effects["combo_"+count] = range(sys=>sys.playComboSFX(count));
    if (count<=9) Effects["break_"+count] = range(sys=>sys.playComboBreak(count));
}
assert.deepEqual(Effects.combo_13,range(sys=>sys.playComboSFX(50)));
assert.deepEqual(Effects.break_9,range(sys=>sys.playComboBreak(50)));
function heartbeat() {
    const sys = player(()=>0);
    sys._startHeartbeat();
    const [[kind,level,time]] = sys._heartbeatGain.gain.events;
    assert.deepEqual([kind,time],["set",0]);
    // Fold the dedicated pulse bus into the effect fader at its nominal volume.
    const Scale = level/sys.sfxVolume;
    return batch.map(n=>{
        const [[initial,hz,t],[slide,to,until]] = n.frequency.events;
        const [[set,gain,t0],[decay,min,last]] = n.dest.gain.events;
        assert.deepEqual([initial,slide,set,decay,t,t0,min],["set","exp","set","exp",n.at,n.at,.001]);
        assert.equal(n.dest.dest,sys._heartbeatGain);
        return { At:t, Length:round(n.end-t), Hz:hz, EndHz:to, Glide:round(until-t),
            Gain:gain, Decay:round(last-t), Scale };
    });
}
const Heart = heartbeat();

const Calls = {};
for (const name of matches(ambience,/^  _schedule(\w+)\(nodes\) \{/gm))
    Calls[name] = range(sys=>{ sys._currentAmbienceKey = name; sys["_schedule"+name]([]); },true);
const Ambience = {};
for (const zone of Object.keys(table(ambience,"ambMap"))) {
    const sys = player(()=>0);
    const layer = { Wind:0, Rain:false, Calls:[] };
    sys._createAmbientNoise = (gain,hz)=>{ layer.Noise=gain; layer.HighPass=hz; };
    sys._createWindLayer = gain=>{ layer.Wind=gain; };
    sys._createRainLayer = ()=>{ layer.Rain=true; };
    for (const name of Object.keys(Calls)) sys["_schedule"+name] = ()=>layer.Calls.push(name);
    sys.playAmbience(zone);
    assert.equal(batch.length,1);
    const [osc] = batch;
    assert.equal(osc.type,"sine");
    assert.deepEqual(osc.dest.gain.events,[["set",.02,0]]);
    Ambience[zone] = { Drone:osc.frequency.value, ...layer };
}
// Capture the actual app.js switchTownBGM/switchZoneBGM/switchAmbience calls
// as an independent reference for the original seasonal rules.
const app = fs.readFileSync(path.join(engine,"../app.js"),"utf8").replace(/\r\n/g,"\n");
const audioEntry = app.match(/function _initAudio\(\)[^]*?window\.DRL\.register\('GameAudio', \{[^]*?\n\}\);/)[0];
const input = { Game:{scheduleState:{}}, DRL:{register:(k,v)=>{ input[k] = v; }} };
vm.runInNewContext(audioEntry,{ window:input });
const routes = [];
const world = require("../Data/Chapter.json").World;
for (const [town,places] of [[true,world.Towns],[false,world.Regions.filter(r=>r.Key!=="dream_realm")]]) {
    for (const place of places) {
        for (const season of ["spring","summer","autumn","winter"]) {
            input.Game.scheduleState.season = season;
            const route = { Art:place.Art };
            input.AudioSys = {
                playBGM(key) { route.Music=key; },
                playAmbience(key) { route.Ambience=key; }
            };
            if (town) input.GameAudio.switchTownBGM(place.Key);
            else input.GameAudio.switchZoneBGM(place.Key);
            input.GameAudio.switchAmbience(place.Key);
            assert.ok(Music[route.Music] && Ambience[route.Ambience],place.Key);
            routes.push(route);
        }
    }
}
assert.equal(routes.length,60);
const reference = path.resolve(__dirname,"../Tests/Fixtures/AudioRoutes.json");
const routeData = "[\n" + routes.map(r=>"  "+JSON.stringify(r)).join(",\n") + "\n]";

const bank = { Music, Scores, Patches, Ambience, Calls, Effects, Speakers, Heart };
const data = JSON.stringify(bank);
if (process.argv[2] === "--check") {
    assert.ok(fs.readFileSync(reference,"utf8").trimEnd()===routeData, "Original seasonal audio routing changed");
    assert.ok(fs.readFileSync(output,"utf8").trimEnd()===data, "Rebuild Data/Synth.json with node Tools/Synth.cjs");
} else {
    assert.equal(process.argv.length,2,"Expected --check or no options");
    fs.writeFileSync(reference, routeData+"\n");
    fs.writeFileSync(output, data+"\n");
}
console.log("PASS original audio", Object.keys(Music).length,"music keys,", Object.keys(Scores).length,
    "programs,", Object.keys(Ambience).length,"environments,", Object.keys(Calls).length,
    "calls,", Object.keys(Effects).length,"one-shots + heartbeat");
