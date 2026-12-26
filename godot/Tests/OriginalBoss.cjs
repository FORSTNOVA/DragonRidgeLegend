// Evaluate the actual Electron boss methods with deterministic draws. The
// corresponding C# tests consume the same damage and resulting state.
const fs=require("node:fs"), path=require("node:path"), vm=require("node:vm");
const assert=require("node:assert/strict");
let seed;
const root=path.resolve(__dirname,"../..");
const math=Object.create(Math);
math.random=()=>{seed=(1664525*seed+1013904223)>>>0;return seed/4294967296};
const window={Game:{addLog(){},storyState:{}}};
const scope=vm.createContext({window,Math:math,DRL:{register(k,v){window[k]=v}}});
for(const script of ["status_effects","battle_system","battle_boss_ai"]){
    const filename=path.join(root,"src/engine",script+".js");
    vm.runInContext(fs.readFileSync(filename,"utf8"),scope,{filename,timeout:1000});
}
const templates=JSON.parse(fs.readFileSync(path.join(root,"DragonRidgeLegend_Data",
    "StreamingAssets","GeneratedData","EnemyTemplateConfig.json"),"utf8").replace(/^\uFEFF/,""));
window.Config={getTable(name){assert.equal(name,"EnemyTemplateConfig");return templates}};
const Battle=window.BattleSys.constructor;
const clear=window.StatusFX.clearDebuffsOnly.bind(window.StatusFX);
window.StatusFX.clearDebuffsOnly=e=>{e.cleansed++;clear(e)};
const actors=JSON.parse(fs.readFileSync(path.join(__dirname,"../Docs/CinderMod/config/EnemyTemplateConfig.json"),"utf8"));

const dragons=[];
for(const start of [1,700]) for(const damage of [[39],[40],[46],[59],[60],[75],[76],[127],[40,19],[40,20],[44,25],[43,35]]) {
    seed=start;
    const game=new Battle();
    const e=game._createEnemyFromKey("netharion",{netharion:actors.kiln_drake},null,1,"peak");
    e.cleansed=0;
    game.currentEnemies=[e];
    game._initNetharionBoss({});
    const open=game._countAliveFireLizards();
    for(const hit of damage){
        e.bleedTurns=1;
        game._checkNetharionPhaseTransition(e,hit);
        while(game._phaseTransitionQueued) game._executeNetharionPhaseTransition({});
    }
    dragons.push({start,damage,open,hp:e.hp,phase:game.bossPhase,guards:game._countAliveFireLizards(),cleansed:e.cleansed,bleed:e.bleedTurns});
}
const knights=[];
for (const armor of [actors.oath_sentry.def,3,templates.shadow_knight.def])
for (const trust of [false,true]) for(const damage of [30,31,40,62,73]){
    seed=1;
    const b=new Battle(), hero={hp:200,baseDef:0};
    const template={...actors.oath_sentry,def:armor};
    const e=b._createEnemyFromKey("shadow_knight",{shadow_knight:template},null,1,"capital_road");
    window.Game.storyState.trusted_mordred=trust;
    const hit=b._checkMordredPhaseTransition(e,damage,hero);
    e.hp=Math.max(0,e.hp-hit.actualDmg);
    const turns=[];
    const event={armor,trust,damage,hp:e.hp,phase:hit.transition?2:1,def:e.def,turns};
    while(hit.transition && e.hp>0 && turns.length<5) {
        const result={messages:[],totalDmg:0};
        b._mordredP2Turn(e,hero,result);
        const def=window.StatusFX.getEffectiveDef(e);
        const shattered=window.StatusFX.getEffectiveDef({...e,defDebuffTurns:1,defDebuffPct:0.30});
        turns.push({hp:e.hp,def,shattered,power:result.totalDmg});
    }
    knights.push(event);
}
const data={dragons,knights};
const fixture=path.join(__dirname,"Fixtures/BossReference.json");
if(process.argv.includes("--write"))
    fs.writeFileSync(fixture,"{\n"+Object.entries(data).map(([name,list])=>
        "  "+JSON.stringify(name)+": [\n    "+list.map(row=>JSON.stringify(row)).join(",\n    ")+"\n  ]"
    ).join(",\n")+"\n}\n");
else
    assert.deepStrictEqual(data,JSON.parse(fs.readFileSync(fixture,"utf8")));
console.log("PASS original battle_boss_ai.js",dragons.length,"dragon damage sequences and",knights.length,"knight sequences");
