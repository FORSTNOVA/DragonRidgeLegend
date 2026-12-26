using DragonRidge;
using System.Security.Cryptography;
using static AddonCases;

static class LanternCases
{
    private const string Manifest="mod.manifest.json";
    private const string Library="""
        {"jsScripts":["lens.js"],"nodeModules":{"lens":{"file":"Lens.node","session":true}}}
        """;

    private static PluginIdentity Page(TestMod mod,string file,string html)
    {
        mod.Write("web/"+file,html);
        return new("Patch/web/"+file,Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(html))));
    }

    private static void Buy(Adventure game)
    {
        game.S.Potions=0;
        game.S.Gold=100+game.PotionPrice;
        game.Do(Errand.Shop);
    }

    private static void ManifestCases(TestMod mod,Action<bool,string> check)
    {
        Page(mod,"sky.html","<!doctype html>");
        foreach (var (fields,reason) in new (string,string)[]{
            (""" "electronPages":[] ""","requires HTML"),
            (""" "electronPages":["sky.js"],"jsScripts":["lens.js"] ""","requires HTML"),
            (""" "electronPages":["sky.html"] ""","requires HTML"),
            (""" "electronPages":["a.html","A.html"] ""","Duplicate electronPages"),
            (""" "electronPages":["../a.html"],"jsScripts":["lens.js"] ""","Invalid path"),
            (""" "electronPages":["a.html"],"jsScripts":["lens.js"],"nodeModules":{"electron":"Lens.node"} ""","Invalid nodeModules alias"),
            (""" "jsScripts":["lens.js"],"nodeModules":{"optics":{"file":"Lens.node","session":false}} ""","session: true"),
            (""" "nativePlugins":[{"file":"Lens.dll","callbacks":["onDeath"]}] ""","Expected an Electron .node"),
            (""" "nativePlugins":[{"file":"Lens.node","callbacks":[]}] ""","Expected nativePlugins callbacks"),
            (""" "nativePlugins":[{"file":"Lens.node","callbacks":["late"]}] ""","unknown callbacks"),
            (""" "nativePlugins":[{"file":"Lens.node","callbacks":["onDeath","onDeath"]}] ""","Duplicate"),
            (""" "nativePlugins":[{"file":"Lens.node","callbacks":["load"],"exe":"run"}] ""","Unexpected options")
        })
        {
            mod.Write(Manifest,"{"+fields+"}");
            mod.Reject(reason,check);
        }
        mod.Write(Manifest,"""{"jsScripts":["lens.js"],"electronPages":["sky.html"]}""");
        Page(mod,"sky.html",new string('x',65537));
        mod.Reject("64 KiB",check);
        Page(mod,"sky.html","abc\0d");
        mod.Reject("null byte",check);
        File.WriteAllBytes(Path.Combine(mod.Root,"Mods","Patch","web","sky.html"),[0xc0,0xaf]);
        mod.Reject("UTF-8",check);
        Console.WriteLine("PASS callback, session and page manifest boundaries");
    }

    private static void LibraryCases(string path,TestMod mod,string host,string native,string electron,
        PluginIdentity lens,Action<bool,string> check)
    {
        using var isolated=new NativeSession(host){ElectronPath=electron};
        isolated.Approve(lens);
        mod.Write(Manifest,Library);
        mod.Write("js/lens.js","""
            const api=require("lens");
            async function onGameStart(){
                api.charge(-1,(err,value)=>{
                    if (!err || !err.message.includes("negative charge") || value!==undefined) throw Error("callback contract");
                    api.charge(1,async (err,n)=>{
                        if (err) throw err;
                        drl.gold(n + await api.charge(2).then(v=>v));
                    });
                });
                drl.gold(await api.charge(-1).catch(e=>{
                    if (!e.message.includes("negative charge")) throw e;
                    return 1;
                }));
                api.charge(3).then(value=>drl.gold(value));
            }
            """);
        var library=mod.Load(isolated);
        check(Adventure.Begin(library.Chapter,5).S.Gold==library.Chapter.Hero.Gold+13,
            "error-first, chained callbacks, then and catch in the same event");
        mod.Write(Manifest,"""{"jsScripts":["lens.js"],"nodeModules":{"lens":"Lens.node"}}""");
        var oneShot=mod.Load(isolated);
        check(oneShot.Variant!=library.Variant && Adventure.Begin(oneShot.Chapter,5).S.Gold==library.Chapter.Hero.Gold+13,
            "one-shot and stateful asynchronous calls use different save identities");
        var other=Install(mod,native,"Lens.node","Other.node");
        isolated.Approve(other);
        mod.Write(Manifest,"""
            {"jsScripts":["lens.js"],"nodeModules":{
              "lens":{"file":"Lens.node","session":true},"other":{"file":"Other.node","session":true}
            }}
            """);
        mod.Write("js/lens.js","""
            const api=require("lens"), other=require("other");
            async function onItemBuy(c){
                drl.gold(5);
                Math.random();
                switch(c.gold) {
                    case 201: await api.charge(-1); break;
                    case 202: api.charge(1,()=>{throw Error("callback failed")}); break;
                    case 203: api.charge(-1); break;
                    case 204: await new Promise(()=>{}); break;
                    case 205: api.readLens({$drlHandle:"forged"}); break;
                    case 206: other.readLens(new api.Lens()); break;
                    case 207: {const o=new api.Lens(); api.$release(o); o.read(); break;}
                    case 208: api.$keep("one",new api.Lens()); api.$keep("one",new api.Lens()); break;
                    case 209: other.$get("one"); break;
                    case 210: api.$keep("../invalid",new api.Lens()); break;
                    case 211: for (let i=0;i<33;i++) api.$has("one"); break;
                    case 212: for (let i=0;i<32;i++) new other.Lens(); break;
                    default: throw Error("unknown test");
                }
            }
            """);
        var pack=mod.Load(isolated);
        var game=Adventure.Begin(pack.Chapter,5);
        game.ReadPage(true);
        foreach (var (gold,reason) in new (int,string)[]{
            (201,"negative charge"),(202,"callback failed"),(203,"Unhandled promise rejection"),
            (204,"Timeout"),(205,"reserved addon handle tag"),(206,"foreign or invalid object handle"),
            (207,"released object handle"),(208,"Duplicate handle label"),(209,"Missing handle label"),
            (210,"Invalid handle label"),(211,"More than 32 bridge operations")
        }) AssertFailedBuy(game,path,gold,reason,check);
        for (int batch=0;batch<2;batch++)
        {
            game.S.Potions=0;
            game.S.Gold=212+game.PotionPrice;
            game.Do(Errand.Shop);
            check(game.S.Gold==217,"32 live object handles in one event");
        }
        AssertFailedBuy(game,path,212,"Maximum 64 live object handles",check);
        Console.WriteLine("PASS handle ownership, quotas, async errors and no partial script rewards");

        var trap=Install(mod,native,"TestHook.node","Trap.node");
        isolated.Approve(trap);
        mod.Write(Manifest,"""{"nativePlugins":[{"file":"Trap.node","callbacks":["load"]}]}""");
        var registrations=mod.Load(isolated);
        check(Adventure.Begin(registrations.Chapter,11).S.Gold==registrations.Chapter.Hero.Gold+13,
            "load(done) registers actions and variables");
        mod.Write(Manifest,"""{"nativePlugins":[{"file":"Trap.node","callbacks":["onGameStart"]}]}""");
        var twice=mod.Load(isolated);
        Fails<ScriptFault>(()=>Adventure.Begin(twice.Chapter,11),"completed more than once",check);
        mod.Write(Manifest,"""{"jsScripts":["lens.js"],"nodeModules":{"trap":{"file":"Trap.node","session":true}}}""");
        mod.Write("js/lens.js","""
            const trap=require("trap");
            async function onGameStart(){
                let signalled=false;
                trap.listen((err,a,b)=>{
                    if (err) throw err;
                    if (!signalled) throw Error("early callback");
                    drl.gold(a+b);
                });
                const reading=trap.nextReading();
                if (trap.signal()!==undefined) throw Error("void native call");
                signalled=true;
                drl.gold(await reading);
            }
            """);
        var signalled=mod.Load(isolated);
        check(Adventure.Begin(signalled.Chapter,9).S.Gold==signalled.Chapter.Hero.Gold+12,
            "callback and promise started before a separate native signal");
        mod.Write("js/lens.js","""
            const trap=require("trap");
            async function onGameStart(){
                trap.listen((err,a,b)=>{
                    if (err) throw err;
                    drl.gold(a+b);
                });
                const reading=trap.nextReading();
                await Promise.resolve();
                trap.signal();
                drl.gold(await reading);
            }
            """);
        var afterYield=mod.Load(isolated);
        check(Adventure.Begin(afterYield.Chapter,9).S.Gold==afterYield.Chapter.Hero.Gold+12,
            "drain JS continuations before waiting for the native signal");
        mod.Write("js/lens.js","""
            const trap=require("trap");
            async function onGameStart(){
                trap.listen((err,a,b)=>{
                    if (err) throw err;
                    drl.gold(a+b);
                });
                const reading=trap.nextReading();
                trap.load((err,entries)=>{
                    if (err) throw err;
                    drl.gold(entries.length);
                    trap.signal();
                });
                drl.gold(await reading);
            }
            """);
        var reordered=mod.Load(isolated);
        check(Adventure.Begin(reordered.Chapter,9).S.Gold==reordered.Chapter.Hero.Gold+14,
            "a later native callback releases both earlier operations in its own worker");
        mod.Write(Manifest,"""
            {"jsScripts":["lens.js"],"nodeModules":{
              "trap":{"file":"Trap.node","session":true},"lens":{"file":"Lens.node","session":true}
            }}
            """);
        mod.Write("js/lens.js","""
            const trap=require("trap"), lens=require("lens");
            async function onItemBuy(c){
                trap.listen((err,a,b)=>{
                    if (err) throw err;
                    drl.gold(a+b);
                });
                const reading=trap.nextReading();
                lens.charge(c.gold===215 ? -1 : 2,async (err,n)=>{
                    if (err) throw err;
                    drl.gold(n);
                    if (c.gold===217) {
                        trap.signal();
                        throw Error("aborted after dispatch");
                    }
                    if (c.gold===216) {
                        lens.charge(1,()=>{throw Error("inner callback failed");});
                        return;
                    }
                    const more=await lens.charge(1);
                    drl.gold(more);
                    trap.signal();
                });
                drl.gold(await reading);
            }
            """);
        var multi=Adventure.Begin(mod.Load(isolated).Chapter,9);
        multi.ReadPage(true);
        Buy(multi);
        check(multi.S.Gold==118,"a second worker resolves an earlier V8 callback and Promise via Node-API");
        AssertFailedBuy(multi,path,215,"negative charge",check);
        AssertFailedBuy(multi,path,216,"inner callback failed",check);
        AssertFailedBuy(multi,path,217,"aborted after dispatch",check);
        Buy(multi);
        check(multi.S.Gold==118,"a rejected callback does not contaminate a subsequent JS realm");
        Console.WriteLine("PASS JavaScript microtasks and out-of-order completion within and across workers");
        mod.Write(Manifest,"""{"jsScripts":["lens.js"],"nodeModules":{"trap":{"file":"Trap.node","session":true}}}""");
        mod.Write("js/lens.js","function onItemBuy(c){drl.gold(5);require('trap').onItemBuy(c);}");
        foreach (var (gold,reason) in new (int,string)[]{(111,"Electron session"),(117,"TimeoutException")})
        {
            var run=Adventure.Begin(mod.Load(isolated).Chapter,5);
            run.ReadPage(true);
            AssertFailedBuy(run,path,gold,reason,check);
            AssertFailedBuy(run,path,100,"session ended",check);
        }
        check(Adventure.Begin(library.Chapter,5).S.Gold==library.Chapter.Hero.Gold+13,"independent session still runs");
        isolated.Dispose();
        Fails<ObjectDisposedException>(()=>isolated.Approve(lens),"NativeSession",check);
        Fails<ObjectDisposedException>(()=>Adventure.Begin(library.Chapter,5),"NativeSession",check);
        Console.WriteLine("PASS crashed, stalled and disposed workers stay closed");
    }

    private static void AssertFailedBuy(Adventure game,string path,int gold,string reason,Action<bool,string> check)
    {
        game.S.Potions=0;
        game.S.Gold=gold+game.PotionPrice;
        game.Save(path);
        var before=File.ReadAllBytes(path);
        uint? seed=game.P.Story.LuaSeed;
        Fails<ScriptFault>(()=>game.Do(Errand.Shop),reason,check);
        check(game.S.Gold==gold && game.P.Story.LuaSeed==seed && before.SequenceEqual(File.ReadAllBytes(path)),
            "failed hook must not commit commands, random state or save bytes: "+reason);
    }

    private static void PageCases(TestMod page,NativeSession session,Action<bool,string> check)
    {
        var second=Page(page,"night.html","<!doctype html><title>Night</title><input id='dial' value='9'>");
        page.Write(Manifest,"""{"jsScripts":["sky.js"],"electronPages":["sky.html","night.html"]}""");
        page.Write("js/sky.js","""
            const ui=require("electron");
            async function onGameStart() {
                const w=new ui.BrowserWindow({show:false});
                await w.loadFile("sky.html");
                const id=w.id;
                if (!Number.isInteger(id) || ui.BrowserWindow.fromId(id)!==w ||
                    ui.BrowserWindow.getAllWindows()[0]!==w || ui.BrowserWindow.getFocusedWindow()!==null ||
                    w.isFocused()) throw Error("window registry");
                const [x,y]=await w.webContents.executeJavaScript("[screen.availLeft+10,screen.availTop+10]");
                w.setSize(390,350);
                w.setPosition(x,y);
                const pos=w.getPosition(), rect=w.getBounds();
                if (Math.abs(pos[0]-x)>2 || Math.abs(pos[1]-y)>2 || rect.x!==pos[0] ||
                    rect.y!==pos[1] || Math.abs(rect.width-390)>3) throw Error("window position");
                const old=w.document.body;
                await w.loadFile("night.html");
                if (w.document.title!=="Night") throw Error("wrong page");
                const stale=await Promise.resolve().then(()=>old.id).catch(e=>e.message);
                if (stale!=="Document was replaced") throw Error("stale DOM state");
                drl.gold(Number(w.document.getElementById("dial").value));
                w.close();
                if (!w.isDestroyed() || ui.BrowserWindow.fromId(id)!==null ||
                    ui.BrowserWindow.getAllWindows().length!==0) throw Error("close did not finish");
                ui.$release(w);
            }
            """);
        Fails<PluginApprovalRequired>(()=>page.Load(session),second.Sha256,check);
        session.Approve(second);
        var multi=page.Load(session);
        check(Adventure.Begin(multi.Chapter,6).S.Gold==multi.Chapter.Hero.Gold+9,"two approved pages and reload");
        var another=page.Load(session);
        var revised=Page(page,"night.html","<title>Never authorized</title>");
        Fails<PluginApprovalRequired>(()=>page.Load(session),revised.Sha256,check);
        Fails<ScriptFault>(()=>Adventure.Begin(another.Chapter,7),"page changed after approval",check);
        session.Approve(revised);
        check(page.Load(session).Variant!=multi.Variant,"a changed page needs a different slot");
        page.Write(Manifest,"""{"jsScripts":["sky.js"],"electronPages":["sky.html"]}""");
        page.Write("js/sky.js","""
            const ui=require("electron");
            async function onItemBuy(c){
                switch (c.gold) {
                    case 301: new ui.BrowserWindow({webPreferences:{nodeIntegration:true}}); break;
                    case 302: new ui.BrowserWindow({width:-3}); break;
                    case 303: new ui.BrowserWindow(5); break;
                    case 304: {
                        const w=new ui.BrowserWindow({show:false});
                        await w.loadFile("../night.html");
                        break;
                    }
                    case 305: {
                        const w=new ui.BrowserWindow({show:false});
                        drl.gold(w.document.title.length);
                        break;
                    }
                    case 306: {
                        const w=new ui.BrowserWindow({show:false});
                        await w.loadFile("sky.html");
                        await w.webContents.executeJavaScript("throw new Error('bad renderer result')");
                        break;
                    }
                    case 307: {
                        const w=new ui.BrowserWindow({show:false});
                        await w.loadFile("sky.html");
                        if (w.document.querySelector("#missing")!==null) throw Error("query miss");
                        w.destroy();
                        w.getTitle();
                        break;
                    }
                    case 308: new ui.BrowserWindow({show:false}); new ui.BrowserWindow({show:false}); break;
                    default: throw Error("unexpected window test");
                }
            }
            """);
        var pack=page.Load(session);
        foreach (var (gold,reason) in new (int,string)[]{
            (301,"Unsupported BrowserWindow option"),(302,"Invalid window width"),(303,"Expected BrowserWindow options"),
            (304,"Undeclared electronPages file"),(305,"Use loadFile"),(306,"bad renderer result"),
            (307,"Window closed"),(308,"Maximum four open windows")
        })
        {
            var game=Adventure.Begin(pack.Chapter,6);
            game.ReadPage(true);
            game.S.Gold=gold+game.PotionPrice;
            game.S.Potions=0;
            Fails<ScriptFault>(()=>game.Do(Errand.Shop),reason,check);
        }
        var changed=Page(page,"sky.html","<title>Changed</title>");
        Fails<PluginApprovalRequired>(()=>page.Load(session),changed.Sha256,check);
        var affected=Adventure.Begin(pack.Chapter,6);
        affected.ReadPage(true);
        affected.S.Potions=0;
        affected.S.Gold=301+affected.PotionPrice;
        Fails<ScriptFault>(()=>affected.Do(Errand.Shop),"changed after approval",check);
        Console.WriteLine("PASS per-page approval, document replacement, changed bytes, window limits and renderer errors");
    }

    // Use the game's original registry and loaders in Chromium, with the real
    // preload and IPC. Only the test page and the calling mod are fixtures.
    internal static void OriginalPage(string path,string source,string electron,Action<bool,string> check)
    {
        var page=new TestMod(path+".original-page");
        page.Write(Manifest,"""
            {"version":"1.0","jsScripts":["page.js"],"electronPages":["original.html"],
             "files":["GeneratedData/HeroConfig.json"],"luaScripts":["mark.lua"]}
            """);
        page.Write("config/GeneratedData/HeroConfig.json","""{"7":{"key":"heroStartGold","value":"38","descKey":""}}""");
        page.Write("lua/mark.lua","function onDeath() drl.gold(1) end");
        string script(string file)=>"<script>"+File.ReadAllText(Path.Combine(source,file))+"\n</script>\n";
        string html="<!doctype html><body><section id='bars'></section><i id='save-indicator'></i>"+
            script("engine/module_registry.js")+script("engine/config_loader.js")+
            script("engine/mod_manager.js")+script("ui/components.js")+"""
            <script>
            async function verify() {
                const {Config,ModMgr,Components}=DRL;
                await Config.init('en');
                if (Config.get('game_title')!=='Dragon Ridge Legend' || Object.keys(Config.configs).length!==39)
                    throw Error('original configuration');
                const before=Number(Config.getHeroConfig().heroStartGold);
                await ModMgr.init(false);
                Config.configs=await ModMgr.applyOverrides(Config.configs);
                await ModMgr.loadLuaScripts();
                const after=Number(Config.getHeroConfig().heroStartGold);
                if (ModMgr.getActiveMods()[0].name!=='Patch' ||
                    ModMgr.getConflictReport()[0].table!=='HeroConfig' ||
                    ModMgr.activeLuaScripts[0].code!=='function onDeath() drl.gold(1) end')
                    throw Error('original mod manager');
                const bars=document.getElementById('bars');
                bars.innerHTML=Components.buildHpBar(20,50,'health');
                bars.addEventListener('click',()=>Components.showSaveIndicator());
                const health=bars.querySelector('.health');
                if (health.style.width!=='40%' || health.offsetWidth<=0) throw Error('original HP bar');
                return [before,after];
            }
            </script>
            """;
        var identity=Page(page,"original.html",html);
        page.Write("js/page.js","""
            const ui=require("electron");
            async function onGameStart(ctx){
                const w=new ui.BrowserWindow({show:false});
                await w.loadFile("original.html");
                const [original,modded]=await w.webContents.executeJavaScript("verify()");
                if (original!==30 || modded!==38 || modded!==ctx.gold) throw Error("original merge");
                w.document.getElementById("bars").click();
                if (!w.document.getElementById("save-indicator").classList.contains("show")) throw Error("original click");
                drl.gold(modded-original);
                ui.$release(w);
            }
            """);
        using var session=new NativeSession(Path.GetFullPath("DragonRidge.PluginHost.exe")){ElectronPath=electron};
        Fails<PluginApprovalRequired>(()=>page.Load(session),identity.Sha256,check);
        session.Approve(identity);
        var game=Adventure.Begin(page.Load(session).Chapter,6);
        check(game.S.Gold==46,"original UI and mod table output applied in Godot");
        Console.WriteLine("PASS original Chromium module registry, config loader, mod manager and UI components");
    }

    public static void Verify(string path,string native,string electron,Action<bool,string> check)
    {
        string host=Path.GetFullPath(Path.Combine(native,"DragonRidge.PluginHost.exe"));
        var mod=new TestMod(path+".lantern");
        var lens=Install(mod,native,"Lens.node","Lens.node");
        using var session=new NativeSession(host){ElectronPath=electron};
        mod.Write(Manifest,ScriptCases.Example("Lantern","json"));
        Fails<PluginApprovalRequired>(()=>mod.Load(session),lens.Sha256,check);
        session.Approve(lens);
        var pack=mod.Load(session);
        var start=Adventure.Begin(pack.Chapter,51);
        check(start.S.Gold==pack.Chapter.Hero.Gold+2,"native thread callback creates gold");
        start.ReadPage(true);
        Buy(start);
        check(start.S.Gold==102,"Promise-returning native hook");
        mod.Write(Manifest,"""{"nativePlugins":["Lens.node"]}""");
        var sync=mod.Load(session);
        check(sync.Variant!=pack.Variant && Adventure.Begin(sync.Chapter,51).S.Gold==pack.Chapter.Hero.Gold+2,
            "Promise on direct start and callback slot identity");
        mod.Write(Manifest,"""{"nativePlugins":[{"file":"Lens.node","callbacks":["onBossPhase"]}]}""");
        Fails<ScriptFault>(()=>mod.Load(session),"Missing callback export",check);
        Console.WriteLine("PASS direct Node-API callback and Promise game events");

        mod.Write(Manifest,Library);
        mod.Write("js/lens.js","""
            const api=require("lens");
            async function onGameStart(c) {
                const lens=new api.Lens();
                api.$keep("crown",lens);
                let returned=false;
                api.charge(4,(err,value)=>{
                    if (err) throw err;
                    if (!returned) throw Error("synchronous callback");
                    lens.light=value;
                    if (lens.light!==value || lens.read()!==value) throw Error("native accessor");
                    drl.gold(api.readLens(lens));
                });
                returned=true;
                drl.gold(await api.$async.charge(2).then(n=>n));
            }
            function onItemBuy() {
                const lens=api.$get("crown");
                if (lens !== api.$get("crown")) throw Error("identity changed");
                drl.gold(lens.light);
                api.$release(lens);
                if (api.$has("crown")) throw Error("stale label");
            }
            """);
        var active=mod.Load(session);
        var played=Adventure.Begin(active.Chapter,51);
        check(played.S.Gold==active.Chapter.Hero.Gold+12,"deferred JS callback and await");
        played.ReadPage(true);
        played.Save(path);
        using (var restart=new NativeSession(host){ElectronPath=electron})
        {
            restart.Approve(lens);
            var reload=Adventure.Load(mod.Load(restart).Chapter,path);
            Fails<ScriptFault>(()=>Buy(reload),"Missing handle label",check);
        }
        var restored=Adventure.Load(active.Chapter,path);
        Buy(restored);
        check(restored.S.Gold==108,"native object survived a different event in a fresh JS realm");
        Fails<ScriptFault>(()=>Buy(restored),"Missing handle label",check);
        Console.WriteLine("PASS persistent native objects, round-trip handles, release and callback order");

        var guide=new TestMod(path+".lantern-guide");
        Install(guide,native,"Lens.node","Lens.node");
        guide.Write(Manifest,ScriptCases.Example("Lantern","json",2));
        var html=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"lantern.html"));
        var lamp=Page(guide,"lantern.html",html);
        guide.Write("js/lantern.js",ScriptCases.Example("Lantern","js"));
        Fails<PluginApprovalRequired>(()=>guide.Load(session),lamp.Sha256,check);
        session.Approve(lamp);
        var objects=Adventure.Begin(guide.Load(session).Chapter,5);
        check(objects.S.Gold==pack.Chapter.Hero.Gold+8,"documented constructor and round trip");
        objects.ReadPage(true);
        Buy(objects);
        check(objects.S.Gold==108,"documented named handle");
        guide.Write("js/lantern.js",ScriptCases.Example("Lantern","js",2));
        var jade=Adventure.Begin(guide.Load(session).Chapter,5);
        check(jade.S.Gold==pack.Chapter.Hero.Gold,"documented DOM click selected jade");
        var safe=Mods.Load(guide.Root,File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Chapter.json")),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")),true);
        check(safe.Variant=="" && Adventure.Begin(safe.Chapter,5).S.Gold==pack.Chapter.Hero.Gold,
            "safe mode bypasses both declared native code and windows");
        guide.Write("js/lantern.js",ScriptCases.Example("Lantern","js",3));
        var linked=Adventure.Begin(guide.Load(session).Chapter,5);
        check(linked.S.Gold==pack.Chapter.Hero.Gold+6,"second window and native callback resolve pending click in the first");
        Console.WriteLine("PASS all five examples in Lantern.md, safe mode, two simultaneous local pages, native callback and DOM click");

        ManifestCases(mod,check);
        LibraryCases(path,mod,host,native,electron,lens,check);

        var page=new TestMod(path+".window");
        page.Write(Manifest,"""
            {"electronPages":["sky.html"],"jsScripts":["sky.js"],"luaScripts":["mark.lua"],"files":["config/HeroConfig.json"]}
            """);
        page.Write("config/HeroConfig.json","""{"7":{"value":"180"}}""");
        page.Write("lua/mark.lua","function onDeath() drl.gold(1) end");
        string art=Path.Combine(page.Root,"Mods","Patch","assets","web");
        Directory.CreateDirectory(art);
        File.WriteAllBytes(Path.Combine(art,"pin.png"),Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        var sky=Page(page,"sky.html","""
            <!doctype html><html><head><title>Moon</title></head><body>
            <button id="probe">星灯</button><output>0</output><script>
            document.querySelector('button').addEventListener('click',()=>{
                document.querySelector('output').textContent='6';
            });
            </script></body></html>
            """);
        page.Write("js/sky.js","""
            const ui=require("electron");
            async function onGameStart(){
                const w=new ui.BrowserWindow({width:420,height:320,show:false});
                await w.loadFile("sky.html");
                ui.$keep("window",w);
                if (w.isVisible() || w.document.readyState!=="complete") throw Error("page state");
                if (w.document.getElementById("probe").textContent!=="星灯") throw Error("encoding");
                w.document.getElementById("probe").click();
                const out=w.document.querySelector("output");
                if (out.textContent!=="6") throw Error("click");
                const result=await w.webContents.executeJavaScript('new Promise(resolve=>setTimeout(()=>resolve(document.title),15))');
                if (result!=="Moon") throw Error("renderer promise");
                if (!await w.webContents.executeJavaScript("typeof process==='undefined' && typeof require==='undefined' && typeof Buffer==='undefined'"))
                    throw Error("unexpected Node access");
                const data=await w.webContents.executeJavaScript(`(async()=>{
                    const [mod]=await window.gameAPI.listMods();
                    const mode=await window.gameAPI.getLaunchMode();
                    const table=await window.gameAPI.getModConfig(mod.name,mod.manifest.files[0]);
                    const text=await window.gameAPI.getModLua(mod.name,'mark.lua');
                    const source=await window.gameAPI.loadConfig('GeneratedData/HeroConfig.json');
                    const tables=await window.gameAPI.loadAllConfigs();
                    if (Object.keys(tables).length!==39 || source['7'].value===table['7'].value ||
                        JSON.stringify(source)!==JSON.stringify(tables['/GeneratedData/HeroConfig.json']) ||
                        !tables['/GeneratedData_Story/StoryGraph/Story_Forest.json']) throw Error('source tables');
                    const img=new Image();
                    img.src=await window.gameAPI.getModAssetPath(mod.name,'web/pin.png');
                    await img.decode();
                    if (window.gameAPI.saveGame || window.gameAPI.getRootDir) throw Error('privileged preload');
                    const denied=await Promise.allSettled([
                        window.gameAPI.getModConfig(mod.name,'../HeroConfig.json'),
                        window.gameAPI.getModConfig(mod.name,'HeroConfig.json'),
                        window.gameAPI.getModLua('Other','mark.lua'),
                        window.gameAPI.loadConfig('../GeneratedData/HeroConfig.json'),
                        window.gameAPI.setWindowSize('typo')
                    ]);
                    await window.gameAPI.setWindowSize('small');
                    return [mod.name,mode.safeMode,table['7'].value,text,img.naturalWidth,denied.filter(e=>e.status==='rejected').length];
                })()`);
                if (data[0]!=="Patch" || data[1]!==false || data[2]!=="180" || !data[3].includes("onDeath") ||
                    data[4]!==1 || data[5]!==5) throw Error("gameAPI contract "+JSON.stringify(data));
                const [width,height]=w.getSize();
                // At 175% scaling Electron rounds the native frame on setSize and again on center.
                // OriginalMods also checks the exact requests sent to the Electron API.
                if (Math.abs(width-520)>3 || Math.abs(height-720)>3) throw Error("window size "+width+"x"+height);
                const browser=await w.webContents.executeJavaScript(`(()=>{
                    const canvas=document.createElement('canvas');
                    const g=canvas.getContext('2d');
                    g.fillStyle='#123456';
                    g.fillRect(0,0,1,1);
                    return [g.getImageData(0,0,1,1).data[1],window.open('about:blank')===null,
                        typeof window.nodes,typeof window.require,typeof window.ipcRenderer];
                })()`);
                if (String(browser)!=="52,true,undefined,undefined,undefined") throw Error("renderer isolation "+browser);
                const caught=await w.webContents.executeJavaScript("Promise.reject(new Error('page denied'))")
                    .catch(e=>e.message);
                if (!caught.includes("page denied")) throw Error("renderer rejection");
                out.textContent="9";
                drl.gold(Number(out.textContent));
            }
            function onItemBuy(){
                const w=ui.$get("window");
                const doc=w.document, body=doc.body, old=doc.getElementById("probe");
                old.id="changed";
                const next=doc.createElement("button");
                next.id="probe";
                next.classList.add("lit");
                next.textContent="新";
                next.setAttribute("data-moon","6");
                body.appendChild(next);
                if (doc.querySelector("#probe")!==next || body.querySelectorAll("button")[0]!==old ||
                    old.textContent!=="星灯" || !next.classList.contains("lit") ||
                    next.getAttribute("data-moon")!=="6" || next.getBoundingClientRect().width<=0) throw Error("DOM identity");
                body.removeChild(next);
                if (next.isConnected || doc.getElementById("probe")!==null) throw Error("removed DOM node");
                drl.gold(Number(doc.querySelector("output").textContent));
                w.destroy();
                if (!w.isDestroyed()) throw Error("window still open");
                ui.$release(w);
            }
            """);
        Fails<PluginApprovalRequired>(()=>page.Load(session),sky.Sha256,check);
        session.Approve(sky);
        var browser=page.Load(session);
        var imageChanged=page.Load(session);
        string pin=Path.Combine(art,"pin.png");
        byte[] original=File.ReadAllBytes(pin);
        File.WriteAllBytes(pin,[..original,1]);
        Fails<ScriptFault>(()=>Adventure.Begin(imageChanged.Chapter,7),"image changed after inspection",check);
        File.WriteAllBytes(pin,original);
        var example=Adventure.Begin(browser.Chapter,7);
        check(example.S.Gold==browser.Chapter.Hero.Gold+9,"DOM update and renderer result");
        example.ReadPage(true);
        Buy(example);
        check(example.S.Gold==109,"retained window across events");
        Console.WriteLine("PASS sandboxed Electron BrowserWindow, DOM events, JS promises, eight gameAPI methods and close");
        PageCases(page,session,check);
    }
}
