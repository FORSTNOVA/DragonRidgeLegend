using DragonRidge;
using System.Text.Json;
using System.Text.Json.Nodes;

// Only the test assembly gets this adapter. Inject the same raw damage that
// the original JS passes to its transition functions, after player modifiers.
namespace DragonRidge
{
    public sealed partial class Adventure
    {
        internal bool ReferenceHit(int damage) => ChangePhase(damage);
        internal void ReferencePlan() => Plan(false);
        internal double ReferenceDefense => SkillDefense;
    }
}

static class SpecialBossCases
{
    private static Adventure Start(Chapter data,int route,uint seed=117,uint roll=1)
    {
        var a=Adventure.Begin(data,seed);
        a.ReadPage(true);
        a.L.Seed=roll;
        a.PickStoryChoice(route);
        return a;
    }

    private static int Count(Adventure game,string name) => game.P.Story.Variables!["Patch/js/forge.js/"+name];

    public static void Verify(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".cinder");
        string source=Path.Combine(AppContext.BaseDirectory,"CinderMod");
        foreach (string file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories))
            mod.Write(Path.GetRelativePath(source,file),File.ReadAllText(file));
        var pack=mod.Load();
        var data=pack.Chapter;
        check(data.Extra.Mechanics.Count==2 && data.Extra.Bosses.Count==1 && data.Endings.Length==4,"CinderMod");
        Adventure Reload(Adventure a)
        {
            a.Save(path);
            return Adventure.Load(a.Data,path);
        }
        foreach(int route in new[]{0,1,2})
        {
            var game=Start(data,route);
            int turn=0;
            var phases=new HashSet<int>();
            while(game.S.Stage==Stage.Battle && ++turn<=36)
            {
                phases.Add(game.Effects.Phase);
                int decisions=Count(game,"decisions");
                string move=game.Telegraph;
                game=Reload(game);
                check(Count(game,"decisions")==decisions && Count(game,"phases")==phases.Count &&
                    game.Telegraph==move && game.Incoming(false)>=0,"exactly one event per decision");
                if (turn==1 && route==0) check(game.Battle.Intent==Intent.Breath && game.Rear.Key=="coal_sprite","JS selected breath and a custom escort");
                if (route==2 && game.Effects.Phase==2) check(game.Exhausted && game.Flag("red_hot"),"JS overrides authored phase");
                var use=game.MustRecover ? Move.Recover : game.Airborne && game.Can(Move.Skill) ? Move.Skill : Move.Strike;
                game.Act(use);
            }
            check(game.S.Report?.Outcome==Outcome.Victory && phases.Count==(route==1 ? 2 : 3) &&
                !game.Defeated("netharion") && !game.Defeated("shadow_knight"),"independent forge victory and story flags "+route);
            game=Reload(game);
            game.ReturnHome();
            game.ReadPage(true);
            string[] endings=["forge_wing","forge_oath","forge_mill"];
            check(game.S.Stage==Stage.Finale && Reload(game).Ending.Key==endings[route],"forge ending "+route);
        }
        var defeat=Start(data,0);
        defeat.S.Health=1;
        defeat.Battle.Poison=1;
        defeat.Act(Move.Guard);
        check(Reload(defeat).S.Report?.Outcome==Outcome.Defeat,"defeat settlement");
        defeat.ReturnHome();
        defeat.ReadPage(true);
        check(defeat.S.Stage==Stage.Finale && defeat.Ending.Key=="forge_cold","cold ending");
        CompareOriginal(data,check);
        var engine=Start(data,2);
        engine.Effects.Bleed=1;
        engine.Effects.Shatter=1;
        check(engine.ReferenceHit(59) && engine.Effects.Phase==3 && engine.Battle.Health==23 &&
            engine.BossBarrier==0 && engine.Effects.Bleed==0 && engine.Effects.Shatter==0 && Count(engine,"phases")==3 &&
            engine.Flag("red_hot"),"barriers, entry cost, cleanse, two entries in one hit");
        engine.Effects.TotalRounds++;
        engine.Battle.Round++;
        engine.ReferencePlan();
        for (int turn=1;turn<=4;turn++)
        {
            engine=Reload(engine);
            check(engine.Effects.Boss!.Turn==turn && engine.Effects.Armor==1-turn &&
                engine.Battle.Power==(turn==4 ? 0 : 6*(100+20*(turn-1))/100),"authored armor and power ramp");
            if (turn==4) check(engine.Telegraph=="自毁" && engine.Incoming(false)==0,"telegraph self destruction");
            var hit=engine.Act(Move.Guard);
            if (turn==4) check(hit.Victims==0 && engine.S.Report?.Outcome==Outcome.Victory,"collapse before attack");
        }
        // Mordred normally cancels retaliation. He cannot move either
        // self-destruct clock into a sixth / fifth turn that cannot be loaded.
        foreach (int route in new[]{1,2})
        {
            var final=Start(data,route);
            final.ReferenceHit(route==1 ? 31 : 54);
            final.Effects.TotalRounds++;
            final.Battle.Round++;
            final.ReferencePlan();
            int stop=route==1 ? 5 : 4;
            for (int i=1;i<stop;i++) final.Act(Move.Guard);
            final=Reload(final);
            final.G.Lineup.Add("mordred",true);
            final.Team.Allies.Add("mordred",new Ally { Hp=final.Member("mordred").Hp });
            int hp=final.Battle.Health;
            var last=final.Assist("mordred");
            check(last.Damage<hp && last.Victims==0 && final.S.Report?.Outcome==Outcome.Victory,
                $"collapse on stun, route {route}, damage {last.Damage} against {hp}");
        }
        var sample=Start(data,0);
        sample.S.Strength=86;
        sample.S.Seed=700;
        var blow=sample.Act(Move.Strike);
        check(sample.S.Stage==Stage.Battle && sample.Effects.Phase==3 && !sample.Escorted &&
            sample.Battle.Health==76-blow.Damage && Count(sample,"phases")==3 &&
            Count(sample,"decisions")==2 && Reload(sample).Battle.Intent==Intent.Roar,
            $"direct chained transition, no skipped or extra decisions for {blow.Damage} damage");
        var malformed=Reload(sample);
        malformed.Effects.SpecialTurn=99;
        malformed.Save(path);
        bool rejected=false;
        try { Adventure.Load(data,path); }
        catch (InvalidDataException error) when (error.Message.Contains("special boss")) { rejected=true; }
        check(rejected,"tampered boss clock");
        string raw=File.ReadAllText(Path.Combine(source,"config","BossConfig.json"));
        void Reject(Action<JsonNode> change,string message)
        {
            var edit=JsonNode.Parse(raw)!;
            change(edit);
            mod.Table("BossConfig",edit.ToJsonString());
            mod.Reject(message,check);
        }
        Reject(n=>n["kiln_drake"]!["mechanic"]="unknown","Invalid mechanic");
        Reject(n=>n["kiln_drake"]!["trustFlag"]="sentry_remembers","Invalid mechanic");
        Reject(n=>n["oath_sentry"]!["trustFlag"]="unknown","Unknown story flag");
        Reject(n=>n["oath_sentry"]!["moves"]=new JsonObject(),"either mechanic");
        Reject(n=>n["ember_core"]!["phases"]![0]!["rules"]=new JsonObject{["carryDamage"]=true},"carryDamage");
        Reject(n=>n["ember_core"]!["phases"]![1]!["rules"]!["entryCostPercent"]=50,"entryCostPercent");
        Reject(n=>n["ember_core"]!["phases"]![1]!["rules"]!["collapseTurn"]=2,"collapseTurn");
        Reject(n=>n["ember_core"]!["phases"]![1]!["rules"]!["cleanse"]=1,"boolean");
        Reject(n=>n["ember_core"]!["phases"]![2]!["rules"]!["attackStepPercent"]=101,"attackStepPercent");
        mod.Table("BossConfig",raw);
        mod.Write("js/forge.js","""
            drl.define('flag','set_flag|sentry_remembers');
            function onBossTurn(c) {
                if (c.preview) drl.intent('claws');
                if (c.phase===2) drl.intent('barrage');
            }
            """);
        var flight=Start(mod.Load().Chapter,0);
        flight.G.Intellect=60;
        uint? seed=flight.P.Story.LuaSeed;
        flight.Peek();
        check(flight.Prediction.Contains("龙爪撕裂") && flight.P.Story.LuaSeed==seed && flight.Round==1,
            "preview flag and private script random state");
        flight.Act(Move.Guard);
        check(flight.Battle.Intent==Intent.Breath,"live turn after preview");
        flight.ReferenceHit(40);
        flight.Battle.Round++;
        flight.Effects.TotalRounds++;
        flight.ReferencePlan();
        foreach (int expected in new[]{2,1,2})
        {
            flight.Dragon.Guards.Clear();
            check(flight.Battle.Intent==Intent.Barrage,"attack overridden");
            flight.Act(Move.Guard);
            check(flight.Dragon.Guards.Count==expected,"summon cycle independent from script intent");
        }
        mod.Write("js/forge.js","drl.define('flag','set_flag|sentry_remembers');function onBossTurn(c){drl.intent('roar')}");
        ExpectBadIntent(mod.Load().Chapter,check);
        Console.WriteLine("PASS CinderMod, four endings, reusable AI, JS decisions, overflow, cleanse, collapse and save validation");
    }

    private static void ExpectBadIntent(Chapter data,Action<bool,string> check)
    {
        try { Start(data,0); }
        catch (ScriptFault error) when (error.Message.Contains("onBossTurn") && error.Message.Contains("roar"))
        {
            check(true,"blocked early roar");
            return;
        }
        throw new Exception("Roar available in the first phase.");
    }

    private static void CompareOriginal(Chapter data,Action<bool,string> check)
    {
        using var reference=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fixtures","BossReference.json")));
        foreach (var row in reference.RootElement.GetProperty("dragons").EnumerateArray())
        {
            int N(string key)=>row.GetProperty(key).GetInt32();
            var a=Start(data,0,roll:(uint)N("start"));
            check(a.Dragon.Guards.Count==N("open"),"reference opening roll");
            foreach (var hit in row.GetProperty("damage").EnumerateArray())
            {
                a.Effects.Bleed=1;
                a.ReferenceHit(hit.GetInt32());
            }
            check(a.Battle.Health==N("hp") && a.Effects.Phase==N("phase") && a.Dragon.Guards.Count==N("guards") &&
                a.Effects.Excess==0 && Count(a,"phases")==N("cleansed")+1 && a.Effects.Bleed==N("bleed"),
                "original dragon "+row.GetRawText());
        }
        foreach (var row in reference.RootElement.GetProperty("knights").EnumerateArray())
        {
            int N(string key)=>row.GetProperty(key).GetInt32();
            var foes=data.Foes.Select(f=>f.Key=="oath_sentry" ? f with { Defense=N("armor") } : f).ToArray();
            var a=Start(data with { Foes=foes },1);
            if (!row.GetProperty("trust").GetBoolean()) a.P.Story.Flags.Remove("sentry_remembers");
            a.L.Seed=1;
            a.ReferenceHit(N("damage"));
            check(a.Battle.Health==N("hp") && a.Effects.Phase==N("phase") && a.EnemyDefense==N("def"),"original knight entry");
            if (N("phase")==2 && N("hp")>0) a.ReferencePlan();
            a.Team.Shield=15;
            foreach (var turn in row.GetProperty("turns").EnumerateArray())
            {
                int power=turn.GetProperty("power").GetInt32(),hp=turn.GetProperty("hp").GetInt32();
                double defense=turn.GetProperty("def").GetDouble();
                check(a.ReferenceDefense==defense && a.Battle.Power==power,
                    $"knight power {a.Battle.Power} and defense {a.ReferenceDefense} against {turn.GetRawText()}");
                check(a.StrikePreview(3)==Math.Max(1,(int)Math.Floor(a.AttackNow+3-defense)),"strike floors after defense");
                a.Effects.Shatter=1;
                check(a.EnemyDefense==turn.GetProperty("shattered").GetInt32(),"shattered knight defense");
                a.Effects.Shatter=0;
                int shield=a.Team.Shield;
                int expected=power==0 ? 0 : Math.Max(1,power-a.DefenseNow-a.GuardBonus);
                var result=a.Act(Move.Guard);
                check((hp==0 ? a.S.Report?.Outcome==Outcome.Victory && result.Victims==0 :
                    a.Battle.Health==hp && a.Team.Shield==Math.Max(0,shield-expected)) &&
                    result.Received==Math.Max(0,expected-shield),"original shield, self-cost and collapse");
            }
        }
        Console.WriteLine($"PASS {reference.RootElement.GetProperty("dragons").GetArrayLength()} original dragon and " +
            $"{reference.RootElement.GetProperty("knights").GetArrayLength()} knight input sequences from battle_boss_ai.js");
    }
}
