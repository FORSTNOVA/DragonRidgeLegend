using DragonRidge;
using System.Text.Json.Nodes;

static class FormationCases
{
    public static void Verify(string path, Action<bool,string> check)
    {
        var root = path + ".ranks";
        var dir = Path.Combine(root, "Mods", "PatrolMod");
        var pack = Path.Combine(AppContext.BaseDirectory, "PatrolMod");
        Directory.CreateDirectory(Path.Combine(dir, "config"));
        foreach (var file in Directory.EnumerateFiles(pack, "*.json", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(dir, Path.GetRelativePath(pack, file)), true);
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Chapter.json"));
        string map = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Bindings.json"));
        ModPack Load() => Mods.Load(root, source, map, false);
        var mod = Load();
        Chapter data = mod.Chapter;
        check(mod.Variant=="B3151988431BC43B","PatrolMod retains its 0.8 save slot");
        ResidentCases.Verify(data,path,check);
        PlanCases.Verify(data,path,check);
        MapCases.Verify(data,path,check);
        SiteCases.Verify(data,path,check);
        QuestCases.Verify(data,path,check);
        Adventure Start(Chapter chapter, params string[] allies)
        {
            var game = Adventure.Begin(chapter, 1499);
            game.ReadPage(true);
            foreach (var key in allies)
            {
                game.P.Read.Add("invite_" + key);
                game.G.Lineup.Add(key, false);
            }
            game.Depart();
            game.ReadPage(true);
            return game;
        }
        void Reject<T>(Action action, string context) where T : Exception
        {
            try { action(); }
            catch (T error)
            {
                check(error.Message.Contains(context, StringComparison.OrdinalIgnoreCase), error.Message);
                return;
            }
            throw new Exception($"Expected {typeof(T).Name} for {context}.");
        }
        var a = Start(data);
        EnemyView[] Line() => a.FormationViews();
        check(a.InFormation && a.HasRear && a.FormationTargets(Move.Strike, "", false).Length == 2 &&
              Line().Select(u => u.Front).SequenceEqual([true,true,false,false]) &&
              Line()[0].Foe == Line()[1].Foe, "two independent slimes, protected rear");
        uint seed = a.S.Seed;
        Reject<ArgumentOutOfRangeException>(() => a.Act(Move.Strike, guard:2), "unreachable");
        Reject<InvalidOperationException>(() => a.Act(Move.Strike, true), "rear");
        check(a.S.Seed == seed && a.Round == 1, "illegal selection consumes no turn or randomness");
        var strike = a.Act(Move.Skill, guard:1);
        check(strike.Damage > 0 && Line()[0].Health == 40 && Line()[1].Health == 40 - strike.Damage &&
              strike.Support is { Slot:0, Next:{Slot:2,Next:{Slot:3,Next:null}} }, "selected duplicate and remaining responses");
        a.Save(path);
        var b = Adventure.Load(data, path);
        check(b.FormationViews().SequenceEqual(Line()) && a.Act(Move.Wheel) == b.Act(Move.Wheel) &&
              Line().All(u => u.Bleed > 0 && u.Health < u.Foe.Hp) && Line().SequenceEqual(b.FormationViews()),
              "ranked attack and all bleeds repeat across reload");
        a.Save(path);
        var damaged = JsonNode.Parse(File.ReadAllText(path))!;
        var others = damaged["Path"]!["Effects"]!["Line"]!["Others"]!;
        others[0]!["Slot"] = 0;
        File.WriteAllText(path, damaged.ToJsonString());
        Reject<InvalidDataException>(() => Adventure.Load(data, path), "enemy formation");

        a = Start(data with { Hero = data.Hero with { Level = 12 } });
        a.Battle.Energy = a.Rules.EnergyMax;
        a.Act(Move.Legend, true, 1);
        check(Line().Select(u => u.Slot).SequenceEqual([0,1,2]) && Line().All(u => u.Health == u.Foe.Hp),
              "legend reaches selected back row without redirecting");
        a.Save(path);
        a = Adventure.Load(a.Data, path);
        check(a.Effects.Fallen.Count == 1 && Line().Length == 3, "save after a rear kill");
        a = Start(data, "elena","lina");
        var elena = a.Assist("elena", true, 1);
        check(Line()[3].Health == Line()[3].Foe.Hp - elena.Damage && elena.Damage > 0 &&
              Line().Take(3).All(u => u.Health == u.Foe.Hp), "ranged ally hits second rear target");
        var burst = a.Assist("lina");
        check(burst.Events.Hits is { Next:{ Next:{} } } && Line().All(u => u.Health < u.Foe.Hp),
              "companion area damage reaches all four slots");

        var resilient = data with {
            Hero = data.Hero with { Level = 12 },
            Foes = data.Foes.Select(f => f with { Hp = 400 }).ToArray()
        };
        a = Start(resilient);
        a.Act(Move.Break, guard:1);
        check(Line()[1].Shatter > 0 && Line()[0].Shatter == 0, "armor break belongs to target");
        a.Save(path);
        b = Adventure.Load(resilient, path);
        check(b.FormationViews().SequenceEqual(Line()) && a.Act(Move.Guard) == b.Act(Move.Guard),
              "independent intents and armor timers after reload");

        a = Start(data with { Hero = data.Hero with { Attack = 150 } });
        var foes = Line();
        for (int n = 0; n < 30 && a.S.Stage == Stage.Battle; n++)
        {
            if (!a.MustRecover && Line().Length == 2)
                check(!a.HasRear && a.FormationTargets(Move.Strike,"",false).Length == 2, "exposed rear");
            a.Act(a.MustRecover ? Move.Recover : Move.Strike);
            a.Save(path);
            a = Adventure.Load(a.Data, path);
        }
        check(a.S.Report is { Outcome:Outcome.Victory } report && report.Experience == foes.Sum(u => u.Foe.Experience) &&
              !a.InFormation && a.L.Kills == 4 && a.P.Defeated.Count == 3 &&
              a.Cleared(a.Zone("woods")) && !a.Cleared(a.Zone("lamp_hill")) && !a.Cleared(a.Zone("mist_road")), "one reward per seat and unique compendium entries");
        a = Start(data);
        a.S.Health = 1;
        a.Battle.Poison = 2;
        check(a.Act(Move.Guard).Events.Interrupted && a.S.Report!.Outcome == Outcome.Defeat && !a.InFormation,
              "interrupted ranked battle cleans up all actors");
        string pool = Path.Combine(dir, "config", "EnemyPoolConfig.json");
        var pools=JsonNode.Parse(File.ReadAllText(pool))!;
        ModPack Layout(int front, int back)
        {
            string[] Row(int n) => Enumerable.Repeat("shadow_slime", n).ToArray();
            pools["woods"]=System.Text.Json.JsonSerializer.SerializeToNode(new {
                formations = new[] { new { formationId = "test", weight = 1, front = Row(front), back = Row(back) } }
            });
            File.WriteAllText(pool,pools.ToJsonString());
            return Load();
        }
        foreach (var (front,back) in new[] { (3,0), (0,0), (2,3) })
            Reject<InvalidDataException>(() => Layout(front,back), "1 to 4 enemies");
        var backs = Layout(0,4);
        a = Start(backs.Chapter);
        check(!a.HasRear && a.FormationTargets(Move.Strike, "", false).Length == 4 &&
              Line().All(u => !u.Front) && backs.Variant != Layout(1,3).Variant, "back-only formation and save isolation");
        Console.WriteLine("PASS ranked encounters, duplicates, area effects, exposed rear, allies, reload and invalid formations");
    }
}
