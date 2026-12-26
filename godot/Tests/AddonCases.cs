using DragonRidge;
using System.Security.Cryptography;

static class AddonCases
{
    internal static PluginIdentity Install(TestMod mod,string native,string source,string filename)
    {
        string file=Path.Combine(mod.Root,"Mods","Patch","native",filename);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.Copy(Path.Combine(native,source),file,true);
        return new("Patch/native/"+filename,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))));
    }

    internal static void Fails<T>(Action action,string message,Action<bool,string> check) where T:Exception
    {
        try { action(); }
        catch (T error)
        {
            check(error.Message.Contains(message,StringComparison.OrdinalIgnoreCase),error.ToString());
            return;
        }
        throw new Exception("Expected "+typeof(T).Name+" containing "+message);
    }

    public static void Verify(string path,string native,string electron,Action<bool,string> check)
    {
        string host=Path.GetFullPath(Path.Combine(native,"DragonRidge.PluginHost.exe"));
        var session=new NativeSession(host) { ElectronPath=electron };
        const string manifest="mod.manifest.json";
        const string direct="""{"nativePlugins":["bin/星 砧.node"]}""";
        var mod=new TestMod(path+" 中文 模组");
        mod.Write(manifest,direct);
        var anvil=Install(mod,native,"Anvil.node","bin/星 砧.node");
        Fails<PluginApprovalRequired>(()=>mod.Load(session),anvil.Sha256,check);
        session.Approve(anvil);
        var pack=mod.Load(session);
        check(pack.Variant.Length==16 && pack.Report.Contains("Electron .node    bin/星 砧.node"),"named addon slot");
        var game=Adventure.Begin(pack.Chapter,7);
        check(game.S.Gold==pack.Chapter.Hero.Gold+7,"real Electron native hook");
        game.Save(path);
        check(Adventure.Load(pack.Chapter,path).S.Gold==game.S.Gold,"no duplicate start");
        const string library="""{"jsScripts":["import.js"],"nodeModules":{"smith":"bin/星 砧.node"}}""";
        mod.Write(manifest,library);
        mod.Write("js/import.js","""
            const smith=require("smith");
            if (typeof process!=="undefined" || typeof System!=="undefined") throw Error("exposed host");
            function onGameStart(ctx) {
                drl.gold(smith.onGameStart(ctx)[0][1] + smith.onBossPhase({phase: 3})[0][1]);
            }
            """);
        var imports=mod.Load(session);
        check(imports.Variant!=pack.Variant,"package import identity");
        var linked=Adventure.Begin(imports.Chapter,7);
        check(linked.S.Gold==imports.Chapter.Hero.Gold+16,"Jint imports non-enumerable Node-API methods");
        Console.WriteLine("PASS direct Electron game hooks, Unicode paths, approved package imports and saves");

        var guide=new TestMod(path+".guide");
        var published=Install(guide,native,"Anvil.node","Anvil.node");
        session.Approve(published);
        guide.Write(manifest,ScriptCases.Example("Anvil","json"));
        var example=guide.Load(session);
        check(Adventure.Begin(example.Chapter,7).S.Gold==pack.Chapter.Hero.Gold+7,"direct guide example");
        guide.Write(manifest,ScriptCases.Example("Anvil","json",2));
        guide.Write("js/smith.js",ScriptCases.Example("Anvil","js"));
        var smith=guide.Load(session);
        check(smith.Variant!=example.Variant && Adventure.Begin(smith.Chapter,7).S.Gold==pack.Chapter.Hero.Gold+7,
            "guide library example without double subscription");

        // A second package is not entitled to even a known alias.
        string other=Path.Combine(mod.Root,"Mods","Other");
        Directory.CreateDirectory(Path.Combine(other,"js"));
        File.WriteAllText(Path.Combine(other,manifest),"""{"priority":99,"jsScripts":["no_access.js"]}""");
        File.WriteAllText(Path.Combine(other,"js","no_access.js"),"require('smith');");
        Fails<ScriptFault>(()=>mod.Load(session),"no_access.js",check);

        var v8=new TestMod(path+".abi");
        v8.Write(manifest,"""{"nativePlugins":["check.node"]}""");
        var old=Install(v8,native,"WrongAbi.node","check.node");
        var current=new NativeSession(host) { ElectronPath=electron };
        current.Approve(old);
        Fails<ScriptFault>(()=>v8.Load(current),"NODE_MODULE_VERSION 999",check);
        var pending=Install(v8,native,"Anvil.node","unapproved.node");
        v8.Write(manifest,"""{"nativePlugins":["check.node","unapproved.node"]}""");
        Fails<PluginApprovalRequired>(()=>v8.Load(current),pending.Id,check);
        v8.Write(manifest,"""{"nativePlugins":["check.node"]}""");
        var lib=Install(v8,native,"Library.node","check.node");
        Fails<PluginApprovalRequired>(()=>v8.Load(current),lib.Sha256,check);
        current.Approve(lib);
        Fails<ScriptFault>(()=>v8.Load(current),"No exported game hooks",check);
        v8.Write(manifest,"""{"jsScripts":["use.js"],"nodeModules":{"tools":"check.node"}}""");
        v8.Write("js/use.js","""
            const tools=require("tools");
            if (tools.abi !== 119) throw Error("wrong Electron SDK");
            function onGameStart(c) {
                const data=tools.echo({id:"星砧", bytes:new Uint8Array([1, 255, 0]), arr:[c.hp, null]});
                if (data.id !== "星砧" || !(data.bytes instanceof Uint8Array) ||
                    data.bytes[1] !== 255 || data.arr[0] !== c.hp || data.arr[1] !== null) throw Error("wire types");
                drl.gold(tools(3,1)+tools.temper(1,3));
            }
            """);
        var libraryGame=v8.Load(current);
        check(Adventure.Begin(libraryGame.Chapter,45).S.Gold==pack.Chapter.Hero.Gold+8,"V8 ABI 119 library call");
        foreach (var (code,detail) in new (string,string)[]{
            ("require('fs')","undeclared nodeModules alias"),
            ("require('../check.node')","undeclared nodeModules alias"),
            ("require('tools').temper('bad')","expected two integers"),
            ("require('tools').echo(NaN)","expected JSON arguments"),
            ("require('tools').echo({$drlBytes:[0]})","reserved addon byte tag"),
            ("require('tools').echo('x'.repeat(66000))","exceeds 64 KiB"),
            ("require('tools').echo('x'.repeat(132000))","exceeds 128 KiB")
        })
        {
            v8.Write("js/use.js","function onGameStart(){"+code+"}");
            var bad=v8.Load(current);
            Fails<ScriptFault>(()=>Adventure.Begin(bad.Chapter,73),detail,check);
        }
        v8.Write("js/use.js","function onGameStart(){drl.gold(2)}");
        var aliasA=v8.Load(current);
        v8.Write(manifest,"""{"jsScripts":["use.js"],"nodeModules":{"other":"check.node"}}""");
        var aliasB=v8.Load(current);
        check(aliasB.Variant!=aliasA.Variant,"an alias change splits JS library saves");
        var nativeHook=Install(v8,native,"TestHook.node","check.node");
        Fails<ScriptFault>(()=>Adventure.Begin(libraryGame.Chapter,45),"changed after approval",check);
        Fails<PluginApprovalRequired>(()=>v8.Load(current),nativeHook.Sha256,check);
        current.Approve(nativeHook);
        check(v8.Load(current).Variant!=aliasB.Variant,"a new native library splits old saves");
        Console.WriteLine("PASS V8 ABI 119, incompatible ABI rejected, import scope, JSON, bytes, output limits and library hash");

        const string combined="""
            {"nativePlugins":["check.node","Forge.dll","Anvil.node"],"jsScripts":["use.js"],"luaScripts":["shop.lua"]}
            """;
        v8.Write(manifest,combined);
        v8.Write("lua/shop.lua","function onItemBuy() drl.gold(1) end");
        v8.Write("js/use.js","function onGameStart(){drl.gold(2)} function onItemBuy(){drl.gold(3)}");
        var forge=Install(v8,native,"Forge.dll","Forge.dll");
        var second=Install(v8,native,"Anvil.node","Anvil.node");
        check(second.IsNode && !forge.IsNode && second.Sha256==anvil.Sha256,"same bytes, independent file identity");
        Fails<PluginApprovalRequired>(()=>v8.Load(current),forge.Sha256,check);
        current.Approve(forge);
        Fails<PluginApprovalRequired>(()=>v8.Load(current),second.Id,check);
        current.Approve(second);
        var all=v8.Load(current);
        var shop=Adventure.Begin(all.Chapter,11);
        const string counter="Patch/native/check.node/visits";
        check(shop.S.Gold==pack.Chapter.Hero.Gold+2+13+5+7 && shop.Flag("star_stamp") &&
            shop.Flag("forge_oath") && shop.P.Story.Variables![counter]==1,"DLL, JS and both addons on one event");
        shop.ReadPage(true);
        shop.S.Potions=0;
        shop.S.Gold=100+shop.PotionPrice;
        shop.Do(Errand.Shop);
        check(shop.S.Gold==100+1+3+4 && shop.P.Story.Variables![counter]==2,"Lua, JS and V8 share a purchase");
        shop.Save(path);
        var loaded=Adventure.Load(all.Chapter,path);
        check(loaded.S.Gold==108 && loaded.P.Story.Variables![counter]==2,"native variable and reward reload");
        foreach (var (gold,message) in new (int,string)[]{
            (111,"0x0000002A"),(112,"TimeoutException"),(113,"integer"),(114,"Invalid operation hook"),(115,"array"),
            (116,"Expected JSON data"),(117,"TimeoutException")
        })
        {
            var a=Adventure.Begin(all.Chapter,19);
            a.ReadPage(true);
            a.S.Potions=0;
            a.S.Gold=gold+a.PotionPrice;
            a.Save(path);
            byte[] before=File.ReadAllBytes(path);
            uint? seed=a.P.Story.LuaSeed;
            Fails<ScriptFault>(()=>a.Do(Errand.Shop),message,check);
            check(a.S.Gold==gold && a.P.Story.Variables![counter]==1 && a.P.Story.LuaSeed==seed &&
                before.SequenceEqual(File.ReadAllBytes(path)),"atomic effects and previous save after "+message);
        }
        Fails<PluginApprovalRequired>(()=>v8.Load(new NativeSession(host){ElectronPath=electron}),nativeHook.Sha256,check);
        var missing=new NativeSession(host){ElectronPath=Path.Combine(v8.Root,"missing.exe")};
        missing.Approve(nativeHook);
        Fails<FileNotFoundException>(()=>v8.Load(missing),"DRL_ELECTRON",check);
        Install(v8,native,"Library.node","check.node");
        Fails<ScriptFault>(()=>Adventure.Begin(all.Chapter,2),"changed after approval",check);
        Console.WriteLine("PASS opt-in per file and launch, mixed scripts and DLL, timeout, crash, rollback and relaunch");

        foreach (var (json,why) in new (string,string)[]{
            ("""{"nodeModules":{"a":"check.node"}}""","jsScripts"),
            ("""{"jsScripts":["use.js"],"nodeModules":[]}""","nodeModules"),
            ("""{"jsScripts":["use.js"],"nodeModules":{"bad/name":"check.node"}}""","alias"),
            ("""{"jsScripts":["use.js"],"nodeModules":{"a":"Forge.dll"}}""","nodeModules"),
            ("""{"jsScripts":["use.js"],"nodeModules":{"x":"check.node","y":"CHECK.node"}}""","duplicate"),
            ("""{"jsScripts":["use.js"],"nativePlugins":["check.node"],"nodeModules":{"x":"check.node"}}""","duplicate"),
            ("""{"nativePlugins":["../check.node"]}""","Invalid path"),
            ("""{"nativePlugins":["check.node.js"]}""","nativePlugins"),
            ("""{"nativePlugins":["check.node","CHECK.NODE"]}""","duplicate")
        })
        {
            v8.Write(manifest,json);
            v8.Reject(why,check);
        }
        v8.Write(manifest,combined);
        string Read(string file)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,file));
        var safe=Mods.Load(v8.Root,Read("Chapter.json"),Read("Bindings.json"),true,missing);
        check(safe.Variant=="" && safe.Chapter.Extra.Scripts.Length==0,"safe mode skips all hosts and manifests");
    }

    public static void OriginalAddons(string path,string electron,string binary,string typescript,Action<bool,string> check)
    {
        var mod=new TestMod(path+".css");
        using var session=new NativeSession(Path.Combine(mod.Root,"unused.exe")) { ElectronPath=electron };
        var library=Install(mod,Path.GetDirectoryName(binary)!,Path.GetFileName(binary),"style.node");
        mod.Write("mod.manifest.json","""{"jsScripts":["css.js"],"nodeModules":{"css":"style.node"}}""");
        mod.Write("js/css.js","""
            const css=require("css");
            function onGameStart(c) {
                const rule=".star {color: rgb(255,0,0)}";
                const code=new Uint8Array(Array.from(rule, char=>char.charCodeAt(0)));
                const result=css.transform({filename:"star.css",code,minify:true});
                if (!(result.code instanceof Uint8Array) || String.fromCharCode(...result.code)!==".star{color:red}")
                    throw Error("Unexpected CSS transform");
                drl.gold(result.code.length);
            }
            """);
        Fails<PluginApprovalRequired>(()=>mod.Load(session),library.Sha256,check);
        session.Approve(library);
        var pack=mod.Load(session);
        var game=Adventure.Begin(pack.Chapter,7);
        check(game.S.Gold==pack.Chapter.Hero.Gold+".star{color:red}".Length,"unaltered addon transformed real CSS");
        Console.WriteLine("PASS unmodified lightningcss Node-API binary, Uint8Array, Buffer and JS reward");

        var compiler=Install(mod,Path.GetDirectoryName(typescript)!,Path.GetFileName(typescript),"compiler.node");
        mod.Write("mod.manifest.json","""
            {"jsScripts":["css.js","ts.js"],"nodeModules":{"css":"style.node","ts":"compiler.node"}}
            """);
        mod.Write("js/ts.js","""
            const ts=require("ts");
            function onGameStart() {
                const js=ts.transformSync("star.ts","const amount: number = 7;",{});
                if (js.errors.length || js.code.trim()!=="const amount = 7;") throw Error("Unexpected TS transform");
                drl.gold(parseInt(js.code.split("=")[1],10));
            }
            """);
        Fails<PluginApprovalRequired>(()=>mod.Load(session),compiler.Sha256,check);
        session.Approve(compiler);
        var both=mod.Load(session);
        check(both.Variant!=pack.Variant && Adventure.Begin(both.Chapter,7).S.Gold==game.S.Gold+7,
            "CSS and Rolldown rewards share one event");
        Console.WriteLine("PASS unmodified Rolldown transformSync, TypeScript and CSS in one package");

        mod.Write("mod.manifest.json","""
            {"jsScripts":["objects.js"],"nodeModules":{"ts":{"file":"compiler.node","session":true}}}
            """);
        mod.Write("js/objects.js","""
            const ts=require("ts");
            async function onGameStart(){
                const text="const reward: number = 11;";
                const source=new ts.BindingMagicString(text);
                if (source.original!==text || source.offset!==0) throw Error("property read");
                source.offset=2;
                if (source.offset!==2) throw Error("property write");
                source.offset=0;
                if (source.append("\nconst more: number = 5;")!==source) throw Error("chain identity");
                const copy=source.clone();
                if (copy===source || copy.toString()!==source.toString()) throw Error("clone identity");
                ts.$keep("source",copy);
                ts.$release(source);
                const pending=ts.transform("lamp.ts",copy.toString(),{});
                if (!(pending instanceof Promise)) throw Error("missing native Promise");
                const output=await pending.then(result=>result.code);
                if (output.trim()!=="const reward = 11;\nconst more = 5;") throw Error("incorrect TypeScript");
                drl.gold(parseInt(output.split("=")[1],10));
            }
            async function onItemBuy(){
                const source=ts.$get("source");
                if (source!==ts.$get("source")) throw Error("changed handle");
                const {code}=await ts.transform("shop.ts",source.toString(),{});
                drl.gold(parseInt(code.split("=")[2],10));
                ts.$release(source);
                if (ts.$has("source")) throw Error("not released");
            }
            """);
        var stateful=mod.Load(session);
        var run=Adventure.Begin(stateful.Chapter,8);
        check(run.S.Gold==stateful.Chapter.Hero.Gold+11,"actual async transform and native accessors");
        run.ReadPage(true);
        run.Save(path);
        var loaded=Adventure.Load(stateful.Chapter,path);
        loaded.S.Gold=100+loaded.PotionPrice;
        loaded.S.Potions=0;
        loaded.Do(Errand.Shop);
        check(loaded.S.Gold==105,"reused native clone after same-session save and reload");
        mod.Write("js/objects.js","""
            function onGameStart(){
                const ts=require("ts");
                const source=new ts.BindingMagicString("input");
                source.original="overwrite";
            }
            """);
        var readOnly=mod.Load(session);
        Fails<ScriptFault>(()=>Adventure.Begin(readOnly.Chapter,7),"original",check);
        Console.WriteLine("PASS unmodified Rolldown async transform, BindingMagicString properties, clone, chain and release");
    }
}
