using DragonRidge;
using System.Security.Cryptography;

static class RuntimeCases
{
    public static void JavaScript(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".js");
        const string manifest="""{"jsScripts":["nested/story.js","export.js"],"luaScripts":["coin.lua"]}""";
        mod.Write("mod.manifest.json",manifest);
        mod.Write("lua/coin.lua","function onGameStart(c) drl.gold(2) end");
        const string file="js/nested/story.js";
        const string script="""
            if (typeof System!=="undefined" || typeof require!=="undefined" || typeof process!=="undefined" ||
                typeof Date!=="undefined" || typeof importNamespace!=="undefined" || typeof fetch!=="undefined" ||
                typeof SharedArrayBuffer!=="undefined" || typeof Temporal!=="undefined") throw Error("host leak");
            drl.var("seen",0);
            drl.var("roll",0);
            drl.var("paid",0);
            drl.define("start","give_gold|4|set_flag|dawn");
            function onGameStart(json, c) {
                if (JSON.parse(json).gold!==c.gold || c.json!==json) throw Error("JSON mismatch");
                drl.run("start");
                drl.set("seen",1);
            }
            JSRT.registerHook("onGameStart","onGameStart");
            registerHook("onStoryNode", c=>{
                if (!c.flags.dawn || !c.nodeKey) throw Error("missing story context");
                drl.set("seen",c.vars.seen+1);
            });
            drl.on("onItemBuy", c=>{
                if (c.price<=0 || !c.itemKey) throw Error("missing purchase");
                drl.set("paid",c.vars.paid+c.price);
                drl.set("roll",Math.floor(Math.random()*10000));
                drl.gold(7);
            });
            exports.onBattleStart=c=>{
                if (!c.enemyKey || c.round!==1) throw Error("missing battle context");
                drl.energy(2);
            };
            """;
        mod.Write(file,script);
        mod.Write("js/export.js","""
            drl.var("seen",1);
            module.exports={onGameStart(c){drl.set("seen",c.vars.seen+3);drl.gold(1)}};
            """);
        var pack=mod.Load();
        var data=pack.Chapter;
        int Count(Adventure a,string key) => a.P.Story.Variables!["Patch/"+file+"/"+key];
        var game=Adventure.Begin(data,700);
        check(game.S.Gold==data.Hero.Gold+7 && game.Flag("dawn") && Count(game,"seen")==2 &&
            game.P.Story.Variables!["Patch/js/export.js/seen"]==4,"script-local state and named/global callback deduplication");
        game.ReadPage(true);
        game.S.Gold=1000;
        game.S.Potions=0;
        game.Save(path);
        var clone=Adventure.Load(data,path);
        uint seed=game.S.Seed;
        int price=game.PotionPrice;
        game.Do(Errand.Shop);
        clone.Do(Errand.Shop);
        check(game.S.Gold==1007-price && Count(game,"paid")==price && Count(game,"roll")==Count(clone,"roll") &&
            game.S.Seed==seed && game.P.Story.LuaSeed==clone.P.Story.LuaSeed,"deterministic JS awards on reload");
        game.Depart();
        game.ReadPage(true);
        check(Count(game,"seen")==3 && game.Battle.Energy==data.EnergyStart+2,"JS battle event and forest story");
        mod.Write(file,"\uFEFF"+script.ReplaceLineEndings("\r\n"));
        check(mod.Load().Variant==pack.Variant,"JS newline and BOM normalization");
        mod.Write(file,script+"\n// change");
        check(mod.Load().Variant!=pack.Variant,"changed JS creates a new variant");

        mod.Write("mod.manifest.json","""{"jsScripts":["nested/story.js"]}""");
        foreach (var (bad,reason) in new (string,string)[]{
            ("function (","syntax"),("drl.on('typo',()=>{})","unknown"),("module.exports=3","hook table"),
            ("drl.var('same',0);drl.var('same',2)","duplicate"),("drl.var('not valid',4)","identifier"),
            ("drl.var('x',1.5)","integer"),("registerHook('onDeath','missing')","missing function"),
            ("drl.define('q','bad|x');function onGameStart(){}","Invalid story action"),
            ("new Array(65537)","array size"),("while(true){}","statements"),("function f(){f()} f()","Recursion"),
            ("let a='x';for(let i=0;i<25;i++) a+=a;","memory"),("require('fs')","require"),("System.IO","System"),
            ("eval('2')","disabled"),("Function('return 2')()","disabled"),("Math.random()","event"),
            ("import('fs')","imports"),("async function onDeath(){}","synchronous"),
            ("function* onLevelUp(){}","synchronous"),("drl.gold(1)","early"),
            ("for(let i=0;i<129;i++) drl.var('k'+i,i)","128 operations"),("","bytes"),
            (new string('a',65537),"bytes"),("x\0","null byte")})
        {
            mod.Write(file,bad);
            mod.Reject(reason,check);
        }
        File.WriteAllBytes(Path.Combine(mod.Root,"Mods","Patch",file),[0xff,0xff]);
        mod.Reject("UTF-8",check);
        foreach (var (files,reason) in new (string[],string)[]{
            (["x.exe"],"jsScripts"),(["nested/story.js","nested/STORY.JS"],"duplicate"),(["../test.js"],"invalid path")})
        {
            mod.Write("mod.manifest.json",System.Text.Json.JsonSerializer.Serialize(new {jsScripts=files}));
            mod.Reject(reason,check);
        }
        mod.Write("mod.manifest.json",manifest);
        mod.Write(file,script);
        foreach (string fault in new[]{"drl.gold(0)","drl.set('absent',3)","drl.intent('fog')","throw Error('oops')",
            "while(true){}", "drl.heal(123456)", "drl.energy(1)"})
        {
            mod.Write("js/export.js","function onItemBuy(c){"+fault+"}");
            var failed=Adventure.Begin(mod.Load().Chapter,41);
            failed.ReadPage(true);
            failed.S.Potions=0;
            failed.S.Gold=700;
            failed.Save(path);
            ExpectFault(()=>failed.Do(Errand.Shop),"export.js / onItemBuy",check);
            check(failed.S.Gold==700-failed.PotionPrice && Adventure.Load(failed.Data,path).S.Gold==700 &&
                !failed.P.Story.Variables!.ContainsKey("Patch/"+file+"/paid"),"JS hook failure discards pending commands");
        }
        mod.Write("js/export.js","function onGameStart(c) {\n throw new Error('check this line');\n}");
        ExpectFault(()=>Adventure.Begin(mod.Load().Chapter,41),"export.js:2:",check);
        Console.WriteLine("PASS Jint scripts, cross-language effects, isolated state, reload, limits and explicit errors");
    }

    private static void ExpectFault(Action action,string detail,Action<bool,string> check)
    {
        try { action(); }
        catch (ScriptFault error)
        {
            check(error.Message.Contains(detail,StringComparison.OrdinalIgnoreCase),error.ToString());
            return;
        }
        throw new Exception("Missing script error: "+detail);
    }

    public static void Native(string path,string directory,Action<bool,string> check)
    {
        var mod=new TestMod(path+".forge");
        string root=Path.Combine(mod.Root,"Mods","Patch","native");
        Directory.CreateDirectory(root);
        string host=Path.GetFullPath(Path.Combine(directory,"DragonRidge.PluginHost.exe"));
        var session=new NativeSession(host);
        const string id="Patch/native/try.dll";
        string dll=Path.Combine(root,"try.dll");
        const string manifest="""{"nativePlugins":["try.dll"],"jsScripts":["mixed.js"],"luaScripts":["payment.lua"]}""";
        mod.Write("mod.manifest.json",manifest);
        mod.Write("js/mixed.js","function onGameStart(c){drl.gold(11)} function onItemBuy(){drl.gold(10)}");
        mod.Write("lua/payment.lua","function onItemBuy() drl.gold(1) end");
        PluginIdentity Install(string name)
        {
            File.Copy(Path.Combine(directory,name+".dll"),dll,true);
            return new(id,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dll))));
        }
        void Pending(PluginIdentity expected)
        {
            try { mod.Load(session); }
            catch (PluginApprovalRequired request)
            {
                check(request.Plugin==expected,"exact plugin consent");
                return;
            }
            throw new Exception("Unapproved plugin loaded");
        }
        var forge=Install("Forge");
        Pending(forge);
        session.Approve(forge with { Id="Changed/native/try.dll" });
        Pending(forge);
        var missing=new NativeSession(Path.Combine(root,"missing.exe"));
        missing.Approve(forge);
        bool rejected=false;
        try { mod.Load(missing); }
        catch (FileNotFoundException error) when (error.Message.Contains("missing.exe")) { rejected=true; }
        check(rejected,"missing host reported");
        session.Approve(forge);
        var pack=mod.Load(session);
        var blessing=Adventure.Begin(pack.Chapter,9);
        check(blessing.Flag("forge_oath") && blessing.S.Gold==pack.Chapter.Hero.Gold+16,"Forge sample and JS");
        blessing.Save(path);
        check(Adventure.Load(pack.Chapter,path).S.Gold==blessing.S.Gold,"native start is not replayed");
        var bad=Install("BadAbi");
        Pending(bad);
        ExpectFault(()=>Adventure.Begin(pack.Chapter,9),"changed after approval",check);
        session.Approve(bad);
        ExpectFault(()=>mod.Load(session),"missing drl_invoke_v1",check);
        File.WriteAllBytes(dll,[1,2,3]);
        session.Approve(new(id,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dll)))));
        ExpectFault(()=>mod.Load(session),"LoadLibraryExW",check);
        var fixture=Install("Fixture");
        Pending(fixture);
        session.Approve(fixture);
        var next=mod.Load(session);
        check(next.Variant!=pack.Variant,"native binary hash scopes slots");
        var shopper=Adventure.Begin(next.Chapter,7);
        shopper.ReadPage(true);
        const string key=id+"/calls";
        check(shopper.S.Gold==next.Chapter.Hero.Gold+14 && shopper.P.Story.Variables![key]==1,"native state registered");
        shopper.S.Potions=0;
        shopper.S.Gold=119+shopper.PotionPrice;
        shopper.Save(path);
        shopper.Do(Errand.Shop);
        check(shopper.S.Gold==119+11+7 && shopper.P.Story.Variables![key]==2,"Lua, JavaScript and native purchase");
        shopper.Save(path);
        check(Adventure.Load(next.Chapter,path).P.Story.Variables![key]==2,"native variable persisted");

        foreach (var (gold,message) in new (int,string)[]{
            (111,"0x0000002A"),(112,"TimeoutException"),(113,"invalid length"),(114,"-5"),(115,"missing"),
            (116,"response JSON"),(117,"integer"),(118,"Invalid operation hook")})
        {
            var a=Adventure.Begin(next.Chapter,19);
            a.ReadPage(true);
            a.S.Potions=0;
            a.S.Gold=gold+a.PotionPrice;
            a.Save(path);
            uint? seed=a.P.Story.LuaSeed;
            ExpectFault(()=>a.Do(Errand.Shop),message,check);
            check(a.S.Gold==gold && a.P.Story.Variables![key]==1 && a.P.Story.LuaSeed==seed &&
                Adventure.Load(next.Chapter,path).S.Gold==gold+a.PotionPrice,"no partial hook results after "+message);
        }

        foreach (var (files,reason) in new (string[],string)[]{
            (["x.exe"],"nativePlugins"),(["try.dll","TRY.DLL"],"duplicate"),(["../try.dll"],"invalid path")})
        {
            mod.Write("mod.manifest.json",System.Text.Json.JsonSerializer.Serialize(new {nativePlugins=files}));
            mod.Reject(reason,check);
        }
        mod.Write("mod.manifest.json",manifest);
        File.WriteAllBytes(dll,[]);
        mod.Reject("32 MiB",check);
        mod.Write("js/mixed.js","throw Error('safe mode executed JS')");
        var safe=Mods.Load(mod.Root,File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Chapter.json")),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")),true,session);
        check(safe.Variant=="" && safe.Chapter.Extra.Scripts.Length==0,"safe mode ignores all code, including malformed DLLs");
        Console.WriteLine("PASS native ABI, consent, replacement, state, mixed scripts, host failure, timeout, validation and safe mode");
    }
}
