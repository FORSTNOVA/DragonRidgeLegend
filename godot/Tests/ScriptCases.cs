using DragonRidge;
using System.Text.Json.Nodes;

static class ScriptCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".lua");
        const string manifest="""{"luaScripts":["a.lua","nested/b.lua"]}""";
        const string source="""
            assert(_VERSION=="Lua 5.4")
            assert(not debug and not string.dump and not load and not package and not os and not io and not require)
            assert(not _G and not collectgarbage and not pcall and not coroutine and not getmetatable)
            drl.var("visits",0)
            drl.var("turn",0)
            drl.var("kills",0)
            drl.var("bought",0)
            drl.var("died",0)
            drl.var("leveled",0)
            drl.define("collect","give_gold|13|set_flag|cargo")
            drl.on("onGameStart",function(c) drl.run("collect") end)
            function track(json,c)
                assert(type(json)=="string" and json:sub(1,1)=="{" and c.flags.cargo)
                drl.set("visits",c.vars.visits+1)
            end
            LuaRT.registerHook("onStoryNode","track")
            function onBattleStart(c)
                assert(c.round==1 and c.enemyHp>0 and c.enemyKey~="")
                drl.energy(4)
            end
            function onTurnStart(c) drl.set("turn",c.vars.turn+1) end
            function onBattleEnd(c)
                assert(c.round==c.vars.turn)
                if c.outcome=="Victory" then drl.set("kills",c.vars.kills+1) end
            end
            function onItemBuy(c)
                assert(c.price>0 and c.itemKey~="")
                drl.set("bought",c.vars.bought+1)
                drl.gold(2)
            end
            function onDeath(c) drl.set("died",1) end
            return {onLevelUp=function(c) drl.set("leveled",c.level) end}
            """;
        mod.Write("mod.manifest.json",manifest);
        mod.Write("lua/a.lua",source);
        mod.Write("lua/nested/b.lua","drl.var('visits',0)\nfunction onGameStart(c) drl.set('visits',9) end");
        var pack=mod.Load();
        int Count(Adventure a,string key)=>a.P.Story.Variables!["Patch/lua/a.lua/"+key];
        Adventure Reload(Adventure a)
        {
            a.Save(path);
            return Adventure.Load(a.Data,path);
        }
        var data=pack.Chapter;
        var a=Adventure.Begin(data,700);
        check(pack.Variant!="" && a.S.Gold==data.Hero.Gold+13 && a.Flag("cargo") && Count(a,"visits")==1 &&
            a.P.Story.Variables!["Patch/lua/nested/b.lua/visits"]==9,"Lua startup, JSON named hook and script-local state");
        a=Reload(a);
        check(Count(a,"visits")==1 && a.S.Gold==data.Hero.Gold+13,"no fresh hook on load");
        a.ReadPage(true);
        a.S.Gold=5000;
        a.S.Potions=0;
        int price=a.PotionPrice;
        a.Do(Errand.Shop);
        check(Count(a,"bought")==1 && a.S.Gold==5002-price,"Lua shop");
        a.BuyWeapon(1);
        a.BuyArmor(1);
        check(Count(a,"bought")==3,"weapon and armor raise purchase");
        a.S.Experience=a.Rank.Experience-1;
        a.Depart();
        a.ReadPage(true);
        check(Count(a,"turn")==1 && Count(a,"visits")==2 && a.Battle.Energy==data.EnergyStart+4,"Lua forest to battle");
        var loser=Reload(a);
        loser.S.Health=1;
        loser.Battle.Poison=1;
        loser.Act(Move.Strike);
        check(loser.S.Report is {Outcome:Outcome.Defeat} && Count(Reload(loser),"died")==1,"Lua defeat and save");
        for (int turn=0;turn<16 && a.S.Stage==Stage.Battle;turn++)
        {
            a=Reload(a);
            a.Act(Move.Strike);
        }
        check(a.S.Report is {Outcome:Outcome.Victory} && Count(a,"turn")==a.Effects.TotalRounds &&
            Count(a,"leveled")==a.S.Level && Count(Reload(a),"kills")==1,"Lua level up, end, turn and persisted results");
        uint? cursor=a.P.Story.LuaSeed;
        a.P.Story.LuaSeed=null;
        bool missingSeed=false;
        try { Reload(a); }
        catch (InvalidDataException e) when (e.Message.Contains("script state")) { missingSeed=true; }
        check(missingSeed,"reject saved variable values without the random stream");
        a.P.Story.LuaSeed=cursor;
        a.P.Story.Variables!["invented"]=1;
        bool refused=false;
        try { Reload(a); }
        catch (InvalidDataException e) when (e.Message.Contains("script state")) { refused=true; }
        check(refused,"reject undeclared saved variable");
        mod.Write("lua/a.lua",source+"\n-- another revision");
        check(mod.Load().Variant!=pack.Variant,"script content scopes save files");
        mod.Write("lua/a.lua",source.ReplaceLineEndings("\r\n"));
        check(mod.Load().Variant==pack.Variant,"Lua line endings do not change slots");
        foreach (var (code,error) in new (string,string)[] {
            ("while true do end","instruction limit"),("local s='a' for i=1,80 do s=s..s end","memory"),
            ("function f() return 1+f() end f()","memory"),("local s=('a'):rep(9999)","rep"),
            ("io.open('nothing')","io"),("require('math')","require"),("load('return 3')","load"),
            ("registerHook('missing',function() end)","unknown"),("error('broken')","broken"),
            ("function broken(","a.lua"),("drl.var('q',1)","No Lua event"),
            ("drl.define('w','unknown|op') function onGameStart() end","Invalid story action")})
        {
            mod.Write("lua/a.lua",code);
            mod.Reject(error,check);
        }
        mod.Write("mod.manifest.json","""{"files":["LocalText_en.json"],"luaScripts":["a.lua"]}""");
        mod.Table("LocalText_en","""{"game_title":{"en":"Bell Trial"}}""");
        mod.Write("lua/a.lua","function onBossTurn(c) if");
        mod.Reject("unexpected symbol",check);
        mod.Write("mod.manifest.json",manifest);
        var safe=Mods.Load(mod.Root,File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Chapter.json")),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")),true);
        check(safe.Variant=="" && safe.Chapter.Extra.Scripts.Length==0,"safe mode never loads the broken mod");
        mod.Write("lua/a.lua","function onItemBuy(c) drl.gold(91) end");
        foreach (string code in new[]{"while true do end","error('bad event')","drl.gold(-1)","drl.energy(8)","drl.run('unknown')"})
        {
            mod.Write("lua/nested/b.lua","function onItemBuy(c) "+code+" end");
            var shopper=Adventure.Begin(mod.Load().Chapter,8);
            shopper.ReadPage(true);
            shopper.S.Potions=0;
            shopper.S.Gold=1000;
            shopper.Save(path);
            bool failed=false;
            try { shopper.Do(Errand.Shop); }
            catch (ScriptFault e) when (e.Message.Contains("nested/b.lua") && e.Message.Contains("onItemBuy")) { failed=true; }
            check(failed && shopper.S.Gold==1000-shopper.PotionPrice && Adventure.Load(shopper.Data,path).S.Gold==1000,
                "script error aborts pending hook effects and leaves disk alone");
        }
        mod.Write("lua/nested/b.lua","drl.define('money','give_gold|80|set_flag|paid') function onItemBuy() drl.run('money') end");
        var wealthy=Adventure.Begin(mod.Load().Chapter,8);
        wealthy.ReadPage(true);
        wealthy.S.Gold=int.MaxValue-90;
        wealthy.S.Potions=0;
        int left=wealthy.S.Gold-wealthy.PotionPrice;
        bool overflow=false;
        try { wealthy.Do(Errand.Shop); }
        catch (ScriptFault e) when (e.Message.Contains("Gold rewards") && e.Message.Contains("nested/b.lua")) { overflow=true; }
        check(overflow && !wealthy.Flag("paid") && wealthy.S.Gold==left,"preflight direct and grouped rewards across modules");
        Console.WriteLine("PASS native Lua 5.4 hooks, script isolation, saves, resource limits, boundary errors and safe mode");
        LuaApi(path,check);
        var lua=new TestMod(path+".lua-guide");
        lua.Write("mod.manifest.json","""{"luaScripts":["coin.lua"]}""");
        lua.Write("lua/coin.lua",Example("TideMod","lua"));
        GuideJourney(lua,path,check);
        var js=new TestMod(path+".js-guide");
        js.Write("mod.manifest.json",Example("CinderMod","json"));
        js.Write("js/spark.js",Example("CinderMod","js"));
        GuideJourney(js,path,check);
        RuntimeCases.JavaScript(path,check);
        MainCampaign(path,check);
        Objectives(path,check);
        BossCases.Verify(path,check);
        SpecialBossCases.Verify(path,check);
        OriginalCampaign(path,check);
    }

    internal static string Example(string name,string language,int block=1)
    {
        string guide=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,name+".md")).ReplaceLineEndings("\n");
        return guide.Split("```"+language+"\n")[block].Split("\n```")[0];
    }

    private static void GuideJourney(TestMod mod,string path,Action<bool,string> check)
    {
        var data=mod.Load().Chapter;
        var a=Adventure.Begin(data,700);
        check(a.S.Gold==data.Hero.Gold+3,"new game reward from guide");
        for (int step=0;step<120 && a.S.Wins<3;step++)
        {
            int before=a.S.Gold;
            ChapterRoute.Step(a,0);
            if (a.S.Report is { Outcome:Outcome.Victory } victory)
            {
                a.Save(path);
                a=Adventure.Load(data,path);
                check(a.S.Gold==before+victory.Gold+(a.S.Wins==3 ? 1 : 0) &&
                    a.P.Story.Variables!.Values.Single()==a.S.Wins,"guide grants one extra coin every third victory");
            }
        }
        check(a.S.Wins==3,"three wins in guide "+mod.Root);
    }

    private static void LuaApi(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".api");
        const string manifest="""{"luaScripts":["api.lua"]}""";
        mod.Write("mod.manifest.json",manifest);
        const string source="""
            drl.var("roll",0)
            drl.define("meet","unlock_companion|elena")
            function onGameStart(json,c)
                assert(json:find('"event":"onGameStart"',1,true) and c.json==json)
                assert(utf8.len("钟声")==2 and c.vars.roll==0)
                drl.run("meet")
                drl.gold(3)
            end
            LuaRT:registerHook("onGameStart","onGameStart")
            registerHook("onGameStart","onGameStart")
            registerHook("onItemBuy",function(c)
                assert(c.party.elena and c.flags.companion_elena_unlocked)
                drl.set("roll",math.random(1,1000000000))
            end)
            """;
        mod.Write("lua/api.lua",source);
        var data=mod.Load().Chapter;
        var first=Adventure.Begin(data,717);
        check(first.S.Gold==data.Hero.Gold+3 && first.S.Seed==717,"named JSON hook runs once without using game RNG");
        first.ReadPage(true);
        check(first.JoinReason("elena")=="","Lua unlocks a companion at level one");
        first.ChangeParty("elena");
        first.ReadPage(true);
        first.S.Potions=0;
        first.S.Gold=2000;
        int previous=0;
        for (int i=0;i<3;i++)
        {
            first.Save(path);
            var second=Adventure.Load(data,path);
            uint seed=first.S.Seed;
            uint? before=first.P.Story.LuaSeed;
            first.Do(Errand.Shop);
            second.Do(Errand.Shop);
            int roll=first.P.Story.Variables!.Values.Single();
            check(first.S.Seed==seed && first.P.Story.LuaSeed!=before && first.P.Story.LuaSeed==second.P.Story.LuaSeed &&
                roll!=previous && second.P.Story.Variables!.Values.Single()==roll,"separate reproducible Lua random sequence");
            previous=roll;
        }
        foreach (var (entries,needle) in new (string[],string)[]{
            (["api.lua","API.LUA"],"duplicate"),(["../api.lua"],"invalid path"),(["api.dll"],"luaScripts"),
            (Enumerable.Range(1,33).Select(n=>n+".lua").ToArray(),"32 script")})
        {
            if (entries.Length==33)
                foreach (string file in entries) mod.Write("lua/"+file,"function onItemBuy() end");
            mod.Write("mod.manifest.json",System.Text.Json.JsonSerializer.Serialize(new { luaScripts=entries }));
            mod.Reject(needle,check);
        }
        mod.Write("mod.manifest.json",manifest);
        foreach (var (code,needle) in new (string,string)[]{
            ("","bytes"),(new string(' ',65537),"bytes"),("return\0","null byte"),
            ("drl.var('x',1) drl.var('x',2)","duplicate"),("math.random()","needs an event"),
            ("registerHook('onGameStart','unknown')","missing function"),
            ("for i=1,129 do drl.var('v'..i,0) end","128 operations")})
        {
            mod.Write("lua/api.lua",code);
            mod.Reject(needle,check);
        }
        File.WriteAllBytes(Path.Combine(mod.Root,"Mods","Patch","lua","api.lua"),[0xC3,0x28]);
        mod.Reject("UTF-8",check);
        Console.WriteLine("PASS Lua JSON hook, companion invitation, deterministic random stream and manifest validation");
    }

    private static void MainCampaign(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".main");
        const string manifest="""{"mainStory":"story_prologue","files":["Story_Prophecy.json","Story_Forest.json","LocalText_zh-CN.json"],"luaScripts":["start.lua"]}""";
        m.Write("mod.manifest.json",manifest);
        m.Write("lua/start.lua","drl.var('count',0) function onStoryNode(c) drl.set('count',c.vars.count+1) end");
        m.Table("LocalText_zh-CN","""
            {
                "test_title":{"zh-CN":"钟声之后"},"test_body":{"zh-CN":"雾中有条回家的路。"},
                "test_tag":{"zh-CN":"雨停了"},"test_hint":{"zh-CN":"穿过树林"},
                "test_question":{"zh-CN":"渡河吗？"},"test_yes":{"zh-CN":"好"},"test_no":{"zh-CN":"等一等"}
            }
            """);
        const string intro="""
            {"story_prologue":{"storyKey":"story_prologue","triggerType":"game_start","chapter":"1","nameKey":"test_title",
                "startNode":"greet","nodes":{
                    "greet":{"type":"dialogue","textKey":"test_body","next":"job"},
                    "job":{"type":"action","action":"set_quest|quest_forest_start|give_gold|2","next":"walk"},
                    "walk":{"type":"wait","event":"zone_enter|woods","next":"link"},
                    "link":{"type":"end","nextStory":"story_forest"}
            }}}
            """;
        m.Table("Story_Prophecy",intro);
        const string last="""
            {"story_forest":{"nameKey":"test_title","triggerType":"linked","startNode":"pick","nodes":{
                "pick":{"type":"branch","textKey":"test_question","choices":[{"textKey":"test_yes","next":"yes"},{"textKey":"test_no","next":"no"}]},
                "yes":{"type":"ending","endingKey":"rain","titleKey":"test_title","tagKey":"test_tag","hintKey":"test_hint","textKey":"test_body","art":"Whisper"},
                "no":{"type":"ending","endingKey":"sun","titleKey":"test_tag","tagKey":"test_title","hintKey":"test_hint","textKey":"test_body","art":"Dawn"}
            }}}
            """;
        m.Table("Story_Forest",last);
        var pack=m.Load();
        var data=pack.Chapter;
        var book=new RecordBook();
        for(int route=0;route<2;route++)
        {
            Adventure Reload(Adventure a)
            {
                a.Save(path);
                return Adventure.Load(data,path);
            }
            var a=Adventure.Begin(data,702,route==1);
            check(data.CustomMain && data.CampaignTitle=="钟声之后" && a.CurrentScene=="graph/story_prologue/greet" &&
                a.Pages.Single().Body=="雾中有条回家的路。","replacement for original prologue");
            a=Reload(a);
            a.ReadPage(true);
            check(a.S.Stage==Stage.Village && a.P.Story.Graph!.Waiting=="@story_prologue/$walk" &&
                a.S.Gold==data.Hero.Gold+2 && a.QuestPages()[a.CurrentQuest].Brief==a.Guide,"world objective");
            a=Reload(a);
            a.Depart();
            check(a.StoryBranch && a.P.Formation.Count!=0 && a.CurrentScene=="graph/story_forest/pick","custom forest entry");
            int nodes=a.P.Story.Variables!.Values.Single();
            a=Reload(a);
            check(a.P.Story.Variables!.Values.Single()==nodes && a.P.Story.Graph!.Waiting==null,"one story hook per entered node");
            a.PickStoryChoice(route);
            check(a.S.Stage==Stage.Story && a.P.Formation.Count==0 && a.P.Resume==Stage.Finale,"cancel pending encounter at ending");
            a=Reload(a);
            a.ReadPage(true);
            a=Reload(a);
            check(a.S.Stage==Stage.Finale && a.Ending.Key==(route==0 ? "rain" : "sun"),"custom ending after reload");
            check(book.Capture(a),"custom ending captured");
            book.Save(path+".book");
            book=RecordBook.Load(path+".book",data);
            int hooks=a.P.Story.Variables!.Values.Single();
            a.ContinueAfterEnding();
            a.RevisitEnding();
            a.ReadPage(true);
            check(a.S.Stage==Stage.Finale && a.S.Gold==data.Hero.Gold+2 && a.P.Story.Variables!.Values.Single()==hooks,"replay without rewards or hooks");
            a=Reload(a.NewPlus(99));
            check(a.L.Cycle==2 && a.CurrentScene=="graph/story_prologue/greet" && a.P.Story.Variables!.Values.Single()==1,
                "custom NG+ starts from own opening with fresh script variables");
        }
        check(book.Endings.SetEquals(["rain","sun"]),"gallery of authored endings");
        m.Table("Story_Prophecy",intro.Replace("zone_enter|woods","manual"));
        m.Reject("world event",check);
        m.Table("Story_Prophecy",intro.Replace("game_start","manual"));
        m.Reject("game_start",check);
        m.Table("Story_Prophecy",intro);
        m.Table("Story_Forest",last.Replace("\"sun\"","\"rain\""));
        m.Reject("Duplicate ending",check);
        m.Write("mod.manifest.json",manifest.Replace("story_prologue","unknown"));
        m.Reject("mainStory",check);
        Console.WriteLine("PASS campaign replaces original graphs, waits for world events, two conclusions, gallery and NG+");
    }

    private static void Objectives(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".objectives");
        const string manifest="""{"mainStory":"road","files":["Story_Road.json","EnemyPoolConfig.json"]}""";
        m.Write("mod.manifest.json",manifest);
        const string road="""
            {"road":{"triggerType":"game_start","nameKey":"story_name_epilogue","startNode":"opener","nodes":{
                "opener":{"type":"action","action":"give_gold|500|set_flag|boulder_town_unlocked","next":"sleep"},
                "sleep":{"type":"wait","event":"inn_rest","next":"buy"},
                "buy":{"type":"wait","event":"item_purchased|health_potion","next":"again"},
                "again":{"type":"wait","event":"item_purchased|consumable_potion","next":"trip"},
                "trip":{"type":"wait","event":"town_enter|boulder","next":"enter"},
                "enter":{"type":"wait","event":"zone_enter|woods|first","next":"hunt"},
                "hunt":{"type":"wait","event":"enemy_defeated|enemy_slime","next":"last"},
                "last":{"type":"ending","endingKey":"road_end","titleKey":"story_name_epilogue",
                    "hintKey":"story_name_epilogue","tagKey":"story_name_epilogue","art":"Dawn","textKey":"story_name_epilogue"}
            }}}
            """;
        m.Table("Story_Road",road);
        m.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"first","weight":1,"front":["shadow_slime"],"back":[]}]}}
            """);
        foreach (string signal in new[]{"enemy_defeated|enemy_slime","enemy_encounter|shadow_slime","level_up|2"})
        {
            m.Table("Story_Road",road.Replace("enemy_defeated|enemy_slime",signal));
            var a=Adventure.Begin(m.Load().Chapter,719);
            void Waiting(string node,Stage stage=Stage.Village)
            {
                a.Save(path);
                a=Adventure.Load(a.Data,path);
                check(a.S.Stage==stage && a.P.Story.Graph!.Waiting=="@road/$"+node,"resumed "+node+" in "+stage);
            }
            Waiting("sleep");
            a.S.Potions=0;
            a.Do(Errand.Shop);
            Waiting("sleep");
            a.Do(Errand.Inn);
            Waiting("buy");
            a.Do(Errand.Shop);
            Waiting("again");
            a.Do(Errand.Shop);
            Waiting("trip");
            a.Travel(1);
            Waiting("enter");
            check(a.P.Story.Graph!.Towns!.SetEquals(["boulder"]) && !a.P.Read.Contains("travel_boulder"),"custom arrival");
            a.S.Experience=a.Rank.Experience-1;
            a.Depart();
            Waiting("hunt",Stage.Battle);
            while (a.S.Stage==Stage.Battle && a.Round<=15) a.Act(Move.Strike);
            Waiting("hunt",Stage.Report);
            a.ReturnHome();
            check(a.S.Stage==Stage.Story && a.Ending.Key=="road_end" && a.S.Level==2 && a.S.Wins==1,
                "settlement resumes suspended objective "+signal);
            a.ReadPage(true);
            a.Save(path);
            check(Adventure.Load(a.Data,path).S.Stage==Stage.Finale,"objective ending");
        }
        m.Table("Story_Road",road.Replace("inn_rest\",\"next\":\"buy","inn_rest\",\"next\":\"sleep"));
        m.Reject("Unreachable",check);
        m.Table("Story_Road",road);
        var other=Path.Combine(m.Root,"Mods","Second");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other,"mod.manifest.json"),"""{"mainStory":"another"}""");
        m.Reject("Multiple mainStory",check);
        Console.WriteLine("PASS mainStory waits across shop, inn, travel, zone, encounter, defeat and level-up saves");
    }

    // No level edits, encounter overrides or debug commands. Use the original
    // eight graph rows with ordinary travel, training, purchases and battle input.
    private static void PlayOriginal(Chapter data,string path,Action<bool,string> check)
    {
        foreach (bool classic in new[]{false,true})
        {
            var a=Adventure.Begin(data,707,classic);
            for (int i=0;i<3400 && a.S.Stage!=Stage.Finale;i++)
            {
                if (a.S.Stage==Stage.Story || a.S.Stage==Stage.Battle && a.Foe.Boss || a.S.Stage==Stage.Report)
                {
                    a.Save(path);
                    a=Adventure.Load(data,path);
                }
                if (a.StoryBranch) { a.PickStoryChoice(0); continue; }
                if (a.S.Stage!=Stage.Village) { ChapterRoute.Step(a,0); continue; }
                int level=a.S.Level;
                if (level>=4 && a.Stat(0)<40)
                {
                    string course=a.S.Fatigue>=28 ? "home" : "strength";
                    if (a.S.Actions<data.Schedule.Jobs[course].Cost) a.Do(Errand.NextWeek);
                    else a.Train(course);
                    continue;
                }
                string zone=level switch {
                    <3=>"woods", _ when !a.Cleared(a.Zone("woods"))=>"woods",
                    <5=>"cavern", _ when !a.Defeated("dark_mage")=>"cavern",
                    <7=>"boulder_mines", <10=>"boulder_pass", <12=>"luminara_plains",
                    <15=>"luminara_ruins", <17=>"capital_road",
                    _ when !a.Defeated("shadow_knight")=>"capital_road", <18=>"capital_underground", _=>"peak"
                };
                int armor=ChapterRoute.ArmorUpgrade(a);
                if (!a.BladeEquipped && a.GearPrice(a.Map.Blade)+a.InnRest.Gold<=a.S.Gold)
                    a.BuyWeapon(a.Map.Weapons.Length);
                else if (armor>0 && a.GearPrice(a.Map.Armor[armor-1])+a.InnRest.Gold<=a.S.Gold)
                    a.BuyArmor(armor);
                else if (a.S.Fatigue>=55 || a.S.Health<a.MaxHealth*(zone=="peak" ? 1 : .75))
                    a.Do(a.Can(Errand.Inn) ? Errand.Inn : a.Can(Errand.Smith) ? Errand.Smith : Errand.NextWeek);
                else if (a.CanGo(a.Zone(zone))) a.Depart(zone);
                else a.Do(Errand.NextWeek);
            }
            var started=a.P.Story.Graph!.Started;
            check(data.Extra.Hooks.Keys.Where(id=>!id.Contains('/')).All(started.Contains),
                "all five original stories and three scenarios were played");
            check(a.S.Stage==Stage.Finale && a.HasMedallion && a.Flag("game_completed") && a.Ending.Key=="story_epilogue",
                $"organic original story stalled at {a.S.Stage} level {a.S.Level} zone {a.P.Region} after {a.S.Visits} visits");
            Console.WriteLine($"PASS original graphs at normal progression classic={classic}, level={a.S.Level}, wins={a.S.Wins}/{a.S.Visits}, {string.Join(',',started.Where(id=>!id.Contains('/')))}");
        }
    }

    private static void OriginalCampaign(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".eight");
        var tables=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")))!["Tables"]!.AsObject();
        var files=new List<string>();
        // Use every raw story and scenario from Electron, including their
        // triggers, reserved flags, legacy enemy IDs and the ordinary end node.
        foreach (var (name,table) in tables.Where(t=>t.Key.StartsWith("Story_") || t.Key.StartsWith("Scenario_")))
        {
            var rows=new JsonObject();
            foreach (var (key,row) in table!.AsObject()) rows.Add(key,row!["Source"]!.DeepClone());
            mod.Table(name,rows.ToJsonString());
            files.Add(name+".json");
        }
        void Manifest()=>mod.Write("mod.manifest.json",System.Text.Json.JsonSerializer.Serialize(new { mainStory="story_prologue",files }));
        Manifest();
        var native=mod.Load().Chapter;
        check(files.Count==8 && native.Endings.Single().Key=="story_epilogue","unmodified Electron campaign graphs");
        PlayOriginal(native,path,check);
        var a=Adventure.Begin(native,707);
        Adventure Reload(Adventure game)
        {
            game.Save(path);
            return Adventure.Load(game.Data,path);
        }
        void ReadAll()
        {
            int count=0;
            while (a.S.Stage==Stage.Story && ++count<100)
            {
                a=Reload(a);
                if (a.StoryBranch) a.PickStoryChoice(0);
                else a.ReadPage(true);
            }
            check(count<100,"bounded story playback");
        }
        ReadAll();
        check(a.S.Stage==Stage.Village && a.P.Story.Quest=="quest_prologue" && a.Flag("zone_woods_unlocked") &&
            !a.P.Story.Graph!.Started.Contains("@story_forest"),"prologue returns to the map");
        a.Depart();
        check(a.CurrentScene.StartsWith("graph/story_forest/"),"stock forest starts on first entry");
        ReadAll();
        check(a.S.Stage==Stage.Battle && a.P.Story.Quest=="quest_forest_start","forest actions before fight");

        files.AddRange(["EnemyPoolConfig.json","BossConfig.json"]);
        mod.Table("EnemyPoolConfig","""
            {"peak":{"formations":[{"formationId":"last","weight":1,"front":["netharion"],"back":[]}]}}
            """);
        mod.Table("BossConfig","""
            {"netharion":{"phases":[{"nameKey":"npc_name_netharion","hintKey":"story_name_epilogue","hpPercent":100,"order":["hold"]}],
              "moves":{"hold":{"nameKey":"npc_name_netharion","hintKey":"story_name_epilogue","powerPercent":0,"target":"hero"}}}}
            """);
        Manifest();
        var data=mod.Load().Chapter;
        a=Adventure.Begin(data,707);
        ReadAll();
        a.S.Level=20;
        a.S.Strength=100;
        a.Depart("peak");
        ReadAll();
        check(a.S.Stage==Stage.Battle && a.CustomBoss && a.Foe.Key=="netharion" && a.BossPlan.Phases.Length==1,
            "authored solo profile supersedes native dragon AI");
        for (int i=0;i<50 && a.S.Stage==Stage.Battle;i++)
        {
            a=Reload(a);
            a.Act(Move.Strike);
        }
        check(a.S.Report?.Outcome==Outcome.Victory && a.Effects.Fallen.Count==1,"no scripted flight or extra wave");
        a.ReturnHome();
        ReadAll();
        check(a.S.Stage==Stage.Finale && a.Ending.Key=="story_epilogue" && a.HasMedallion && a.Flag("learned_origin") &&
            a.P.Story.Awards.Contains("first_boss") && a.P.Story.Quest=="quest_game_completed" && a.S.Wins==1,
            "alias victory consumed once, game_completed triggers original epilogue");
        a=Reload(a);
        a.RevisitEnding();
        check(a.Pages.Length==5 && a.Scene.Art=="Home","linear epilogue preserved for replay");
        ReadAll();
        check(a.S.Stage==Stage.Finale && a.S.Wins==1,"epilogue replay keeps victory count");
        Console.WriteLine("PASS all eight original graphs, native trigger timing, peak override, enemy alias, medallion and epilogue");
    }
}
