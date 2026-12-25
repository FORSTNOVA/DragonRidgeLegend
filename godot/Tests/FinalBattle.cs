using DragonRidge;

static class FinalBattle
{
    // Use the first summit encounter and the dragon reached by the chapter route.
    // Only these boundary tests set the power gauge and health to exact thresholds.
    public static void Verify(Chapter data, string path, Action<bool, string> check)
    {
        var a = ChapterRoute.Start(data, "peak");
        while (a.S.Stage == Stage.Story) a.ReadPage(true);
        check(a.Foe.Key == "void_voice" && a.S.Level == 18 && !a.Can(Move.Escape), "summit chapter at the seal");
        a.Save(path);
        Adventure Load() => Adventure.Load(data, path);
        var split = Load();
        var defense = split.EnemyDefense;
        var broken = split.Act(Move.Break);
        check(broken.Damage > 0 && split.Effects.Shatter == 3 && !split.Can(Move.Break)
            && split.EnemyDefense == (int)(defense * .7), "break duration and defense");
        split.Act(Move.Awaken);
        check(split.Effects.Awake == 3 && split.AttackNow > split.Attack && split.DefenseNow > split.Defense, "dragon awakening");
        split.Act(Move.Guard);
        check(!split.Effects.Timers.ContainsKey(Move.Break) && split.Effects.Timers[Move.Awaken] == 1, "accelerated timers");
        var counter = Load();
        counter.S.Health = counter.MaxHealth / 2 + 1;
        check(!counter.Can(Move.Counter), "counter above half health");
        counter.S.Health = (counter.MaxHealth - 1) / 2;
        check(counter.Can(Move.Counter) && counter.Act(Move.Counter).Damage > counter.Attack * 2, "counter threshold");
        var legend = Load();
        legend.Battle.Energy = 99;
        check(!legend.Can(Move.Legend), "ultimate energy cost");
        legend.Battle.Energy++;
        var blow = legend.Act(Move.Legend);
        check(blow.EnergyAfterMove == 0 && legend.Effects.UltimateUsed && blow.Damage >= legend.Attack * 5 - defense / 2, "ultimate penetration");
        legend.Battle.Energy = 100;
        check(!legend.Can(Move.Legend), "one ultimate per fight");
        var wheel = Load();
        var round = wheel.Act(Move.Wheel);
        check(round.Damage > wheel.Attack && wheel.Effects.Bleed == 3, "first tick of bleed");
        check(wheel.Act(Move.Guard).Damage == wheel.Foe.Hp / 20, "bleed during guard");
        var vital = Load();
        var normal = Load();
        vital.Battle.Health = (int)Math.Ceiling(vital.Foe.Hp * .30) - 1;
        normal.Battle.Health = vital.Battle.Health + 1;
        // Victory may level up the hero. Both boundaries use the pre-hit attack.
        int power = vital.AttackNow;
        var execute = vital.Act(Move.Vital);
        var ordinary = normal.Act(Move.Vital);
        check(execute.Damage == (int)(power * 4.5) - defense, "execute strictly below 30 percent");
        check(ordinary.Damage == power * 2 - defense,
            "ordinary damage one HP above 30 percent");
        check(!a.Can(Move.Rally) && a.SkillState(a.Arts.Single(t => t.Move == Move.Rally)) == "19 级解锁",
            "rally locked at 18");
        bool unlockedAt19 = false;
        for (int n = 0; n < 100 && !(a.S.Stage == Stage.Battle && a.Foe.Key == "netharion"); n++)
        {
            if (a.S.Stage == Stage.Battle && a.S.Level == 19 && a.Round == 1)
            {
                check(a.Can(Move.Rally),"rally first available at 19");
                unlockedAt19 = true;
            }
            if (a.S.Stage == Stage.Village && a.S.Level < 19 && ChapterRoute.Job(a) == "Explore")
                a.Depart("capital_underground");
            else ChapterRoute.Step(a, 0);
        }
        check((unlockedAt19 || a.S.Level == 19) && a.S.Level >= 19 && a.Known("level_19") &&
            a.Foe.Key == "netharion" && a.Can(Move.Rally),
            $"rift and rally at {a.S.Stage} Lv.{a.S.Level} after {a.S.Visits} trips");
        a.Act(Move.Rally);
        check(a.Effects.Rally == 3, "rally consumed by attacks only");
        a.Act(Move.Skill);
        check(a.Effects.Rally == 2 && a.Foe.Key == "fire_lizard" && a.P.Formation.Count == 2, "summons and rally across a wave");
        a.Save(path);
        a = Load();
        for (int n = 0; a.S.Stage == Stage.Battle && n < 30; n++) ChapterRoute.Step(a, 0);
        check(a.S.Stage == Stage.Report && a.S.Report!.Outcome == Outcome.Victory, "win from a summoned wave");
        check(a.Effects.Fallen.Select(i => data.Foes[i].Key).SequenceEqual(["fire_lizard", "fire_lizard", "netharion"]),
            "exactly two summons");
        check(a.S.Report!.Experience == a.Effects.Fallen.Sum(i => data.Foes[i].Experience), "one reward per defeated enemy");
        Console.WriteLine("PASS late skills, exact thresholds, summon reload, single settlement");
    }
}
