// Browser APIs are stubbed, the export script and original slot payload are real.
const assert = require("node:assert/strict"), vm = require("node:vm"), fs = require("node:fs");
const script = fs.readFileSync(require.resolve("../Tools/ExportWebSave.js"),"utf8");
const data = require("./Fixtures/electron.json")[2];
const awards = {achieve_rich:{earned:true}};
async function check() {
    const downloads = [];
    let closed = 0, aborted = false;
    const db = {
        close(){closed++},
        transaction(names,mode) {
            assert.deepEqual([...names], ["saves","globals"]);
            assert.equal(mode,"readonly");
            const tx = {objectStore:store=>({get(key) {
                if (store==="saves") return {result:key===2 ? {slot:key,data,timestamp:1} : undefined};
                assert.equal(key,"achievements");
                return {result:{key,value:awards}};
            }})};
            queueMicrotask(()=>tx.oncomplete());
            return tx;
        }
    };
    const context = vm.createContext({
        indexedDB:{open(name){
            assert.equal(name,"dragon_ridge_legend");
            const req = {result:db};
            queueMicrotask(()=>req.onsuccess());
            return req;
        }},
        localStorage:{getItem(key){
            if (key==="dragon_ridge_save_2") return JSON.stringify({data,timestamp:2});
            if (key==="dragon_ridge_global_achievements") return JSON.stringify(awards);
            return null; // Browser API contract.
        }},
        Blob,URL:{createObjectURL:blob=>blob,revokeObjectURL:blob=>assert(blob instanceof Blob)},
        document:{createElement(tag){
            assert.equal(tag,"a");
            return {click(){downloads.push(this)}};
        }},
        setTimeout:fn=>fn()
    });
    const run=vm.runInContext(script+"\nexportDragonRidgeSave",context);
    await run("indexedDB",2);
    await run("localStorage",2);
    assert.deepEqual(JSON.parse(await downloads[0].href.text()),{data,timestamp:1,slot:2,achievements:awards});
    assert.deepEqual(JSON.parse(await downloads[1].href.text()),{data,timestamp:2,achievements:awards});
    await assert.rejects(run("indexedDB",1),/为空/);
    await assert.rejects(run("localStorage",1),/为空/);
    await assert.rejects(run("unknown",1),/明确/);
    await assert.rejects(run("indexedDB",5),/0 到 4/);
    context.indexedDB.open=()=>{
        const req={transaction:{abort(){aborted=true}}};
        queueMicrotask(()=>req.onupgradeneeded());
        return req;
    };
    await assert.rejects(run("indexedDB",2),/没有原版/);
    assert(aborted);
    assert.equal(closed,2);
    assert.equal(downloads.length,2);
    console.log("PASS browser export, two read-only stores, no cross-store retry or database creation");
}
check();
