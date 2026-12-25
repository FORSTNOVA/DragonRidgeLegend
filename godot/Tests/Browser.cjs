// Optional integration test: electron Tests/Browser.cjs
// Use the original SaveManager and a fresh profile. No installed game data is opened.
const {app,BrowserWindow}=require("electron");
const fs=require("node:fs"), path=require("node:path"), os=require("node:os");
const assert=require("node:assert/strict");
const dir=fs.mkdtempSync(path.join(os.tmpdir(),"ridge-web-"));
app.setPath("userData",dir);
app.setPath("sessionData",dir);
const data=require("./Fixtures/electron.json")[2];
const awards={achieve_rich:{earned:true}};
const shell=path.join(dir,"game.html");
fs.writeFileSync(shell,'<!doctype html><meta charset="utf-8"><title>Dragon Ridge save export test</title>');
const src=fs.readFileSync(path.resolve(__dirname,"../../src/engine/save_manager.js"),"utf8");
const exporter=fs.readFileSync(path.resolve(__dirname,"../Tools/ExportWebSave.js"),"utf8");
async function verify() {
    await app.whenReady();
    const win=new BrowserWindow({show:false,webPreferences:{partition:"save-export",sandbox:true}});
    await win.loadFile(shell);
    const wc=win.webContents;
    await wc.executeJavaScript("window.DRL={register:(k,v)=>window[k]=v};\n"+src+"\n"+exporter+"\nvoid 0;");
    for(const method of ["indexedDB","localStorage"]){
        const target=path.join(dir,"DragonRidge-"+method+"-2.json");
        const downloaded=new Promise((resolve,reject)=>{
            wc.session.once("will-download",(event,item)=>{
                item.setSavePath(target);
                item.once("done",(event,state)=>state==="completed"?resolve():reject(new Error(state)));
            });
        });
        // Explicitly select SaveManager's localStorage branch on the second run.
        const select=method==="indexedDB" ? "" : "SaveMgr._db.close(); SaveMgr._db=null;";
        await wc.executeJavaScript("(async()=>{ await SaveMgr._ensureDB();"+select+
            "await SaveMgr.saveGame(2,"+JSON.stringify(data)+");"+
            "await SaveMgr.saveGlobal('achievements',"+JSON.stringify(awards)+");"+
            "await exportDragonRidgeSave('"+method+"',2); })()",true);
        await downloaded;
        const output=JSON.parse(fs.readFileSync(target,"utf8"));
        assert.equal("slot" in output,method==="indexedDB");
        assert.deepEqual(output.data,data);
        assert.deepEqual(output.achievements,awards);
        assert(output.timestamp>0);
        console.log("PASS",target);
    }
    win.destroy();
}
const timeout=setTimeout(()=>{console.error("Browser export timed out",dir);app.exit(1)},30000);
verify().then(()=>{clearTimeout(timeout);app.quit()},err=>{console.error(err);app.exit(1)});
