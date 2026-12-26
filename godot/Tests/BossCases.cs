using DragonRidge;
using System.Text.Json.Nodes;

static class BossCases
{
    private static Adventure Start(Chapter data,int choice,bool classic=false,uint seed=117)
    {
        var game=Adventure.Begin(data,seed,classic);
        game.ReadPage(true);
        game.ReadPage(true);
        game.PickStoryChoice(choice);
        game.Depart();
        game.ReadPage(true);
        return game;
    }

    public static void Verify(string path,Action<bool,string> check)
    {
        Adventure Reload(Adventure a)
        {
            a.Save(path);
            return Adventure.Load(a.Data,path);
        }
        var mod=new TestMod(path+".tide");
        string sample=Path.Combine(AppContext.BaseDirectory,"TideMod");
        foreach (string file in Directory.EnumerateFiles(sample,"*",SearchOption.AllDirectories))
            mod.Write(Path.GetRelativePath(sample,file),File.ReadAllText(file));
        var pack=mod.Load();
        var data=pack.Chapter;
        check(data.CustomMain && data.Endings.Length==3 && data.Extra.Bosses.Count==1,"TideMod loads with three conclusions");
        var book=new RecordBook();
        foreach (int route in new[]{0,1,2})
        {
            var a=Start(data,route==0 ? 0 : 1,route==1);
            check(a.CustomBoss && a.Foe.Key=="bell_keeper" && a.BossBarrier==4 && a.BossPhaseNumber==1 &&
                a.Telegraph==(route==0 ? "余音" : "钟槌") && a.Flag("bell_echo")== (route==0),"Lua chooses the opening telegraph");
            bool lose=route==2;
            var phases=new HashSet<int>();
            int turns=0;
            while (a.S.Stage==Stage.Battle && ++turns<=64)
            {
                int phase=a.BossPhaseNumber;
                phases.Add(phase);
                string move=a.Telegraph;
                int hp=a.Battle.Health;
                int barrier=a.BossBarrier;
                int power=a.Incoming(false);
                int time=a.Effects.Boss!.Turn;
                a=Reload(a);
                check(a.P.Story.Variables!.Single().Value==phase && move==a.Telegraph && time==a.Effects.Boss!.Turn &&
                    barrier==a.BossBarrier && power==a.Incoming(false),"load does not rerun phase or selection");
                if (lose) a.S.Health=1;
                var turn=a.Act(lose ? Move.Guard : Move.Strike);
                if (a.S.Stage==Stage.Battle && phase!=a.BossPhaseNumber)
                {
                    check(!turn.Countered && a.BossPhaseNumber==phase+1 && a.Effects.Boss!.Turn==1 &&
                        a.Battle.Health==a.Foe.Hp*a.BossPlan.Phases[phase].HpPercent/100,
                        "one threshold, no counter or skipped phase");
                    check(a.Airborne==(phase==1) && a.Flag("bell_undertow"),"summons and entry action");
                }
                else if (a.S.Stage==Stage.Battle && barrier>0 && !lose)
                    check(hp+barrier-a.Battle.Health-a.BossBarrier==turn.Damage,"shield absorbs before HP");
            }
            a=Reload(a);
            check(a.S.Stage==Stage.Report && a.S.Report!.Outcome==(lose ? Outcome.Defeat : Outcome.Victory) &&
                !a.CustomBoss && !a.Escorted && a.P.Story.Quest=="" && phases.Count==(lose ? 1 : 3),
                "scripted boss report after save");
            a.ReturnHome();
            if (!lose)
            {
                check(a.StoryBranch && a.StoryChoices[0].Enabled==(route==0),"player promise changes ending options");
                a.PickStoryChoice(route);
            }
            a=Reload(a);
            a.ReadPage(true);
            a=Reload(a);
            check(a.S.Stage==Stage.Finale && a.Ending.Key==new[]{"bell_home","bell_watch","bell_flood"}[route],
                "TideMod ending "+route);
            book.Capture(a);
        }
        check(book.Endings.Count==3,"gallery retains three endings");
        CheckRolls(mod,path,check);
        LegacyFoes(path,check);
        Console.WriteLine("PASS TideMod promise, three phases, persistent Lua decisions, escorts, defeat and three endings");
    }

    private static void LegacyFoes(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".duel");
        m.Use("Story_Duel","EnemyConfig","BossConfig");
        m.Table("Story_Duel","""
            {"duel":{"triggerType":"manual","nameKey":"story_name_epilogue","startNode":"knight","nodes":{
                "knight":{"type":"battle","enemyKey":"enemy_dark_knight","next":"rival"},
                "rival":{"type":"battle","enemyKey":"enemy_rival","next":"win"},
                "win":{"type":"action","action":"set_flag|duel_won","next":"end"},
                "end":{"type":"end"}
            }}}
            """);
        m.Table("EnemyConfig","""
            {"enemy_dark_knight":{"boss":"1"},"enemy_rival":{"nameKey":"enemy_name_dark_knight",
             "baseHp":"120","baseAtk":"1","baseDef":"1","xpReward":"1","goldMin":"1","goldMax":"1",
             "special":"0","boss":"1","storyKey":"story_dark_knight","spriteKey":"shadow_knight"}}
            """);
        var phases=new JsonArray();
        foreach(int threshold in new[]{100,85,70,55,40,25})
            phases.Add(new JsonObject{["nameKey"]="story_name_epilogue",["hintKey"]="story_name_epilogue",
                ["hpPercent"]=threshold,["order"]=new JsonArray("rest")});
        const string moves="""{"rest":{"nameKey":"story_name_epilogue","hintKey":"story_name_epilogue","target":"hero","powerPercent":0}}""";
        m.Table("BossConfig","""
            {"enemy_dark_knight":{"guardKey":"enemy_slime","moves":MOVES,"phases":[
                {"nameKey":"story_name_epilogue","hintKey":"story_name_epilogue","hpPercent":100,"guards":1,"order":["rest"]}]},
             "enemy_rival":{"moves":MOVES,"phases":PHASES}}
            """.Replace("MOVES",moves).Replace("PHASES",phases.ToJsonString()));
        var data=m.Load().Chapter;
        var a=Adventure.Begin(data,702,true);
        a.ReadPage(true);
        a.S.Strength=150;
        a.StartStory(a.ManualStories.Single().Id);
        check(!data.CustomMain && a.CustomBoss && a.Foe.Key=="shadow_knight" && a.Foe.Hp==169 &&
            a.Rear.Key=="enemy_slime" && a.Rear.Hp==47,"authored knight profile with legacy stats and guard");
        var seen=new HashSet<int>();
        for (int turn=0;turn<24 && a.S.Stage!=Stage.Village;turn++)
        {
            a.Save(path);
            a=Adventure.Load(data,path);
            if (a.S.Stage==Stage.Battle)
            {
                if (a.Foe.Key=="enemy_rival") seen.Add(a.BossPhaseNumber);
                a.Act(Move.Strike);
            }
            else if (a.S.Stage==Stage.Report) a.ReturnHome();
            else a.ReadPage(true);
        }
        check(a.S.Stage==Stage.Village && a.S.Wins==2 && a.Flag("duel_won") && seen.SetEquals([1,2,3,4,5,6]),
            "six-phase EnemyConfig duel works alongside the built-in campaign without Lua");
        Console.WriteLine("PASS legacy EnemyConfig boss and escort, original campaign, six-phase scripted duel without Lua");
    }

    private static void CheckRolls(TestMod mod,string path,Action<bool,string> check)
    {
        string sample=Path.Combine(AppContext.BaseDirectory,"TideMod");
        string raw=File.ReadAllText(Path.Combine(sample,"config","BossConfig.json"));
        const string flags="drl.define('echo','set_flag|bell_echo') ";
        const string code=flags+"drl.var('t',0) function onBossTurn(c) drl.set('t',c.vars.t+1) end";
        mod.Write("lua/bell.lua",code);
        void Reject(Action<JsonObject> patch,string text)
        {
            var table=JsonNode.Parse(raw)!.AsObject();
            patch(table["bell_keeper"]!.AsObject());
            mod.Table("BossConfig",table.ToJsonString());
            mod.Reject(text,check);
        }
        Reject(o=>o["phases"]![0]!["hpPercent"]=99,"thresholds");
        Reject(o=>o["phases"]![1]!["hpPercent"]=100,"thresholds");
        Reject(o=>o["phases"]![1]!["hpPercent"]=30,"thresholds");
        Reject(o=>o["phases"]![1]!["order"]![0]="unknown","Unknown move");
        Reject(o=>o["phases"]![2]!["action"]="set_flag|oops!","Invalid story action");
        Reject(o=>o["phases"]![2]!["guards"]=4,"guards");
        Reject(o=>o["phases"]![1]!["reinforcements"]=0,"reinforcements");
        Reject(o=>o["guardKey"]="bell_keeper","non-boss");
        Reject(o=>o["moves"]!["clapper"]!["erosion"]=4,"erosion");
        Reject(o=>o["moves"]!["clapper"]!["fear"]=2,"fear");
        Reject(o=>o["moves"]!["clapper"]!["exhaust"]=1,"exhausted");
        Reject(o=>o["moves"]!["clapper"]!["target"]="everyone","Unknown target");
        Reject(o=>o["moves"]!["echo"]!["piercePercent"]=50,"pierce");
        Reject(o=>o["moves"]!["clapper"]!["powerPercent"]=601,"powerPercent");
        Reject(o=>o["moves"]!["clapper"]!["unlisted"]=1,"Unknown field");
        Reject(o=>o["moves"]!["extra"]=o["moves"]!["echo"]!.DeepClone(),"Unused moves");
        mod.Table("BossConfig",raw.Replace("\"bell_keeper\"","\"shadow_slime\""));
        mod.Reject("solo boss",check);
        mod.Table("BossConfig",raw);
        var data=mod.Load().Chapter;
        var initial=Start(data,1);
        initial.G.Intellect=60;
        int hp=initial.S.Health;
        int expected=initial.Incoming(true);
        initial.Peek();
        check(initial.Round==1 && initial.P.Story.Variables!.Values.Single()==1 &&
            initial.S.Health==hp && initial.Prediction.Contains((hp-expected).ToString()),"tactical preview isolates Lua effects");
        var turn=initial.Act(Move.Guard);
        check(turn.Received==expected && initial.P.Story.Variables!.Values.Single()==2,"telegraph matches actual guard result");
        initial.Save(path);
        void Forged(Action<Adventure> tamper,string reason)
        {
            var a=Adventure.Load(data,path);
            tamper(a);
            bool failed=false;
            try { a.ValidateState(path); }
            catch (InvalidDataException e) when (e.Message.Contains(reason,StringComparison.OrdinalIgnoreCase)) { failed=true; }
            check(failed,"reject tampered boss state "+reason);
        }
        Forged(a=>a.Effects.Boss!.Turn=0,"boss");
        Forged(a=>a.Effects.Boss!.Move="wave","boss");
        Forged(a=>a.Effects.Boss!.Reserves=5,"boss");
        Forged(a=>a.Effects.Boss!.Barrier=5,"boss");
        Forged(a=>a.Battle.Power++,"boss");
        Forged(a=>a.Battle.Health=1,"boss");
        Forged(a=>a.Battle.Intent=Intent.Attack,"boss");
        Forged(a=>a.Effects.Phase=4,"boss");
        Forged(a=>a.Effects.Boss=null,"encounter");
        Forged(a=>a.Dragon.Guards.Add(new Hatchling{Health=1}),"boss");
        Forged(a=>a.Dragon.Sequence=1,"dragon");
        Forged(a=>a.P.Story.Graph!.Started.Clear(),"custom story");
        mod.Write("lua/bell.lua",flags+"function onBossTurn(c) drl.intent('wave') end");
        bool refused=false;
        try { Start(mod.Load().Chapter,1); }
        catch (ScriptFault e) when (e.Message.Contains("intent wave") && e.Message.Contains("onBossTurn")) { refused=true; }
        check(refused,"reject Lua intent from another phase");
        mod.Write("lua/bell.lua",code);
        var multi=JsonNode.Parse(raw)!;
        var strike=multi["bell_keeper"]!["moves"]!["clapper"]!;
        strike["target"]="all";
        strike["action"]="give_gold|7";
        strike["piercePercent"]=100;
        strike["poison"]=2;
        strike["stun"]=1;
        strike["burn"]=2;
        strike["drainPercent"]=50;
        strike["healPercent"]=5;
        strike["barrier"]=7;
        mod.Table("BossConfig",multi.ToJsonString());
        var party=Start(mod.Load().Chapter,1);
        void Ally(Adventure a,string key,bool front)
        {
            a.G.Lineup.Add(key,front);
            a.P.Read.Add("invite_"+key);
            a.Team.Allies.Add(key,new Ally{Hp=a.Member(key).Hp});
        }
        Ally(party,"elena",false);
        Ally(party,"lina",true);
        party.Battle.Health=40;
        int gold=party.S.Gold;
        check(party.WideAttack && party.Incoming(false)==party.Incoming(true),"all-target piercing preview");
        var volley=party.Act(Move.Guard);
        check(volley.Victims==3 && party.S.Gold==gold+7 && party.BossBarrier==7 && party.Battle.Health==51 &&
            party.Team.Allies.Values.All(a=>a.Burn==2 && a.Poison==2 && a.Stun==1) &&
            party.MustRecover && party.Dragon.Burn==2 && party.Battle.Poison==2,
            "burn, poison, stun, drain per target and single heal, shield and action");
        party.Save(path);
        party=Adventure.Load(party.Data,path);
        int before=party.Team.Allies["lina"].Hp;
        party.Act(Move.Recover);
        check(party.Team.Allies["lina"].Hp<before && party.Team.Allies["lina"].Burn==1 &&
            party.Team.Allies["lina"].Poison==1 && party.S.Gold==gold+7 && !party.MustRecover,
            "allied statuses tick through save and recovery");
        foreach (var (target,victims,hero) in new[]{("hero",1,true),("melee",1,false),("ranged",1,false),
                ("back",1,false),("front",2,true)})
        {
            strike["target"]=target;
            mod.Table("BossConfig",multi.ToJsonString());
            var a=Start(mod.Load().Chapter,1);
            Ally(a,"elena",false);
            Ally(a,"lina",true);
            var hit=a.Act(Move.Guard);
            check(hit.Victims==victims && a.MustRecover==hero && (hero || hit.Target==(
                target=="melee" ? "lina" : "elena")),"pattern targeting "+target);
        }
        strike["target"]="all";
        strike["powerPercent"]=200;
        // Disable lifesteal so retaliation can reach the next threshold.
        strike["drainPercent"]=0;
        mod.Table("BossConfig",multi.ToJsonString());
        var retaliate=Start(mod.Load().Chapter,1);
        Ally(retaliate,"elena",false);
        retaliate.G.Talents.Add("con_t3_thorns");
        retaliate.S.Constitution=50;
        retaliate.S.Level=14;
        retaliate.Effects.Boss!.Barrier=0;
        retaliate.Battle.Health=36;
        var stopped=retaliate.Act(Move.Guard);
        check(stopped.Victims==1 && retaliate.BossPhaseNumber==2 && retaliate.Team.Allies["elena"].Hp==retaliate.Member("elena").Hp &&
            retaliate.S.Gold==gold && retaliate.BossBarrier==0,"retaliation stops old multi-target move and self effects");
        var shadow=JsonNode.Parse(raw)!["bell_keeper"]!;
        var claw=shadow["moves"]!["clapper"]!;
        claw["target"]="all";
        claw["erosion"]=2;
        claw["fear"]=1;
        shadow["moves"]!["echo"]!["exhaust"]=1;
        void Publish() => mod.Table("BossConfig","{\"bell_keeper\":"+shadow.ToJsonString()+"}");
        Publish();
        var cursed=Start(mod.Load().Chapter,1);
        Ally(cursed,"elena",false);
        cursed.L.Seed=1;
        cursed.Act(Move.Guard);
        cursed.Save(path);
        cursed=Adventure.Load(cursed.Data,path);
        check(cursed.Dragon.Afraid && cursed.Can(Move.Recover) && !cursed.Can(Move.Strike) &&
            cursed.MarksOn("hero")==2 && cursed.MarksOn("elena")==2 &&
            cursed.Exhausted && cursed.EnemyDefense==0,"fear, erosion and exhaustion survive a reload");
        cursed.Act(Move.Recover);
        check(!cursed.MustRecover && !cursed.Exhausted && cursed.EnemyDefense==1 &&
            cursed.Dragon.Marks["elena"].Remaining==2,"recover during exhaustion and age erosion");
        cursed.Act(Move.Guard);
        check(cursed.MarksOn("elena")==3 && cursed.Dragon.Marks["elena"].Remaining==3,"erosion cap and refresh");
        claw["target"]="highestHp";
        Publish();
        var strongest=Start(mod.Load().Chapter,1);
        Ally(strongest,"elena",false);
        strongest.S.Health=2;
        check(strongest.TargetKey=="elena" && strongest.Act(Move.Guard).Target=="elena" &&
            !strongest.Dragon.Afraid,"roar targets highest HP and fear only affects the hero");
        claw["target"]="falling";
        Publish();
        var rain=Start(mod.Load().Chapter,1);
        Ally(rain,"elena",false);
        string targetKey=rain.TargetKey;
        int aim=rain.Dragon.Aim;
        rain.Save(path);
        var loaded=Adventure.Load(rain.Data,path);
        check(loaded.Dragon.Aim==aim && loaded.TargetKey==targetKey && loaded.Act(Move.Guard).Target==targetKey &&
            loaded.Dragon.Aim==0,"falling fire keeps its row roll across a reload");
        Console.WriteLine("PASS boss state rejection, tactical preview, targeting, timed effects, retaliation and move validation");
    }
}
