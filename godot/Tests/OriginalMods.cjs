// Execute ModManager from Electron against the same sample shipped with Godot.
const fs = require("node:fs"), path = require("node:path"), vm = require("node:vm");
const assert = require("node:assert/strict");
const dir=path.resolve(__dirname,"../Docs/OriginalMod");
const read=file=>JSON.parse(fs.readFileSync(path.join(dir,file),"utf8"));
const manifest=read("mod.manifest.json");
const window={gameAPI:{
    async listMods(){return [{name:"OriginalMod",manifest}]},
    async getModConfig(name,file){
        assert.equal(name,"OriginalMod");
        return read(path.join("config",file));
    }
}};
const source=fs.readFileSync(path.resolve(__dirname,"../../src/engine/mod_manager.js"),"utf8");
vm.runInNewContext(source,{window,DRL:{register(name,value){window[name]=value}},console},{timeout:1000});
async function check(){
    const mods=window.ModMgr;
    await mods.init();
    const result=await mods.applyOverrides({EnemyPoolConfig:{woods:{}}});
    assert.equal(mods.mods[0].priority,0);
    assert.equal(mods.conflictLog.length,1);
    assert.equal(result.EnemyPoolConfig.woods.formations[3].front[0],"ash_wolf");
    assert.equal(result.EnemyTemplateConfig.ash_wolf.hp,24);
    const shop=result.ShopConfig.shop_blacksmith;
    assert.equal(shop.weaponPool.split("|")[4],"weapon_ash");
    assert.equal(shop.armorPool.split("|")[4],"armor_oak");
    function zh(key){return result["LocalText_zh-CN"][key]["zh-CN"]}
    assert.equal(zh(result.WeaponConfig.weapon_ash.nameKey),"白蜡木短枪");
    assert.match(zh(result.NpcDialogue.npc_talk_hans.defaultTextKey),/灰狼/);
    assert.match(zh(result.DialogueConfig.dialogue_elder_gives_sword.textKey),/前爪/);
    assert.equal(zh(result.QuestConfig.quest_prologue.nameKey),"林边的脚印");
    await mods.init(true);
    assert.equal(Object.keys(await mods.applyOverrides({})).length,0);
    console.log("PASS original ModManager accepted the packaged nine-table expansion and safe mode");
}
check();
