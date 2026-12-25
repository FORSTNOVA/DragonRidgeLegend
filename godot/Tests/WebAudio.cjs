// Optional independent comparison. Run Tools/TestAudio.ps1 with the original
// project's Electron runtime. No audio is played to the speakers or written to disk.
"use strict";
const {app,BrowserWindow} = require("electron");
const {spawn} = require("node:child_process");
const {once} = require("node:events");
const fs = require("node:fs"), path = require("node:path"), os = require("node:os");
const assert = require("node:assert/strict");
const dir = fs.mkdtempSync(path.join(os.tmpdir(),"ridge-audio-"));
app.setPath("userData",dir);
app.setPath("sessionData",dir);
const bank = require("../Data/Synth.json");

// Let Chromium render the engine's original Web Audio graph. Advance JS timers
// in sample order, since OfflineAudioContext never advances the wall clock.
async function render(key, channel, rate, count, speakers) {
    const audio = new window.AudioSys.constructor();
    const ctx = new OfflineAudioContext(1,count,rate);
    const tasks = [];
    let now = 0;
    function schedule(fn,ms,interval) {
        const task = { fn, delay:ms/1000, time:now+ms/1000, interval };
        tasks.push(task);
        return task;
    }
    window.setTimeout = (fn,ms)=>schedule(fn,ms,false);
    window.setInterval = (fn,ms)=>schedule(fn,ms,true);
    audio.ctx = new Proxy(ctx,{
        get(source,name) {
            if (name==="currentTime") return now;
            const value = source[name];
            return typeof value === "function" ? value.bind(source) : value;
        }
    });
    for (const field of ["musicGain","sfxGain","ambienceGain","_heartbeatGain"]) {
        audio[field] = ctx.createGain();
        audio[field].connect(ctx.destination);
    }
    audio.musicVolume = 1;
    // Match the deterministic inputs in the C# probe. The oscillator,
    // envelopes, filter and buffer synthesis still run in the original engine.
    const mid = ()=>.5;
    Math.random = mid;
    for (const name of ["_createNoise","_createAmbientNoise","_createWindLayer","_createRainLayer"]) {
        const source = audio[name];
        audio[name] = function(...args) {
            let seed = 37;
            Math.random = ()=>{
                seed ^= seed << 13;
                seed ^= seed >>> 17;
                seed ^= seed << 5;
                return (seed>>>0) / 4294967296;
            };
            const result = source.apply(this,args);
            Math.random = mid;
            return result;
        };
    }
    if (channel===1) audio.playBGM(key);
    else if (channel===2) audio.playAmbience(key);
    else if (key==="heartbeat") {
        const nominal = ctx.createGain();
        nominal.gain.value = 1/audio.sfxVolume;
        nominal.connect(ctx.destination);
        audio._heartbeatGain.disconnect();
        audio._heartbeatGain.connect(nominal);
        audio._startHeartbeat();
        tasks.length = 0; // compare a single complete double pulse
    }
    else if (key==="critical_alarm") audio.playCriticalAlarm();
    else if (key.startsWith("voice_")) {
        const name = Object.keys(speakers).find(k=>"voice_"+speakers[k]===key);
        if (!name) throw new Error("No original speaker for "+key);
        audio.playDialogueTone(name);
    }
    else if (key.startsWith("combo_")) audio.playComboSFX(Number(key.slice(6)));
    else if (key.startsWith("break_")) audio.playComboBreak(Number(key.slice(6)));
    else audio.playSfx(key);
    while (tasks.length) {
        tasks.sort((a,b)=>a.time-b.time);
        const entry = tasks.shift();
        now = entry.time;
        if (now*rate >= count) break;
        entry.fn();
        if (entry.interval) schedule(entry.fn,entry.delay*1000,true);
    }
    const result = await ctx.startRendering();
    return result.getChannelData(0);
}

async function verify() {
    await app.whenReady();
    const win = new BrowserWindow({show:false,webPreferences:{sandbox:true,partition:"audio-test"}});
    await win.loadURL("data:text/html,<title>Offline sound comparison</title>");
    const page = win.webContents;
    const sources = ["system","sfx_bank","bgm","ambience"].map(n=>
        fs.readFileSync(path.resolve(__dirname,"../../src/engine/audio_"+n+".js"),"utf8"));
    await page.executeJavaScript("window.DRL={register:(k,v)=>window[k]=v};\n" +
        sources.join("\n") + "\nwindow.renderSound=" + render.toString() + ";\nvoid 0");
    const program = path.resolve(__dirname,"bin/Debug/net10.0/Forest.Tests.dll");
    const probe = spawn("dotnet",[program,"--web-audio"],{stdio:["pipe","inherit","inherit"],windowsHide:true});
    const exited = once(probe,"close");
    try {
        const keys = [ [...Object.keys(bank.Effects),"heartbeat"],Object.keys(bank.Music),Object.keys(bank.Ambience) ];
        for (const rate of [44100,48000]) {
            for (const [channel,group] of keys.entries()) {
                for (const key of group) {
                    const seconds = channel===1 ? 20 : channel===2 ? 16 : 2;
                    const args = [key,channel,rate,rate*seconds,bank.Speakers];
                    const buffer = await page.executeJavaScript("renderSound(..."+JSON.stringify(args)+")");
                    assert.equal(buffer.length,rate*seconds,key);
                    const header = Buffer.alloc(13+key.length);
                    header.writeInt32LE(rate,0);
                    header.writeInt32LE(channel,4);
                    header.writeInt32LE(buffer.length,8);
                    header.writeUInt8(key.length,12);
                    header.write(key,13,"ascii");
                    probe.stdin.write(header);
                    if (!probe.stdin.write(Buffer.from(buffer.buffer))) await once(probe.stdin,"drain");
                }
            }
        }
    } finally {
        probe.stdin.end();
    }
    // Closing the last window before the native child exits quits Electron
    // on Windows, losing both the status and the final comparison result.
    const [exit] = await exited;
    assert.equal(exit,0,"DSP comparison failed");
    console.log("PASS Web Audio and native synthesis, 157 programs at two rates");
    win.destroy();
}
const timeout = setTimeout(()=>{console.error("Web Audio comparison timed out");app.exit(1)},210000);
verify().then(()=>{clearTimeout(timeout);app.quit()},err=>{console.error(err);app.exit(1)});
