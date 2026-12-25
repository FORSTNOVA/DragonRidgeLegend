using DragonRidge;

internal static class OriginalCases
{
    private record CostRow(string Key,int Level,int Energy,int Limit,int Guard);
    private record TickRow(int Level,int Hp,int Poison,int Burn,bool Dead,int Remaining,int PoisonLeft,int BurnLeft);
    private record DateRow(int Week, int Year, int Month, int Local, string[] Events);
    private record LevelRow(int Level, int Xp, int Health, int Attack, int Defense);
    private record PriceRow(int Level, double Charm, bool Sale, int Inn, int Potion, int[] Gear);
    private record SocialRow(int Affection, string Title, string[] Actions);
    private record SkillRow(Move Move, int Level, uint Seed, bool Boost, int Hp, int Attack, int Damage, int Rally);
    private record StrikeRow(int Level,int Combo,uint Seed,bool Hit,bool Crit,int Damage,int Energy,int After);
    private record AttackRow(string Key, int Attack, int Shield, int Damage, int Blocked, int Poison, int Stun,
        int Blessings, int Cry, int Health, int Defense, int Power);
    private record StatusRow(int Will, uint Seed, double Resist, int Erosion, int Burn, double Skip);
    private record Reference(CostRow[] Costs, TickRow[] Ticks, DateRow[] Calendar, LevelRow[] Levels, PriceRow[] Prices, SocialRow[] Social,
        double[][] Conditions, string[] Exams, SkillRow[] Hits, StrikeRow[] Strikes, AttackRow[] Attacks, StatusRow[] Afflictions);

    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "original.json");
        var original = Documents.Read<Reference>(File.ReadAllText(fixture));
        Adventure Village()
        {
            var a = Adventure.Begin(data,700);
            a.ReadPage(true);
            return a;
        }
        var g = Village();
        check(g.WeekNumber == 1 && !g.WeekList(0).Any(w=>w.Events.Contains("长老")) &&
            !g.Occasions(9).Any() && g.Occasions(13).All(e=>e.Key == "birthday"), "calendar hides unmet conditions");
        g.P.Entered.UnionWith(["woods", "cavern"]);
        foreach (var day in original.Calendar)
        {
            var events = g.Occasions(g.S.Week).Select(e => e.Key)
                .Concat(g.Exams.Where(e => e.Week == g.WeekNumber).Select(e=>"exam_"+e.Grade)).Order(StringComparer.Ordinal);
            var next = g.WeekList(0)[0];
            check(g.Year == day.Year && g.Month == day.Month && g.WeekNumber == day.Week &&
                next.Week == day.Week && next.Date == $"{day.Year} 年 {day.Month} 月第 {day.Local} 周" &&
                events.SequenceEqual(day.Events), $"original calendar week {day.Week}");
            ChapterRoute.PassWeek(g);
        }

        foreach (var row in original.Levels)
        {
            var a = Village();
            a.S.Level = row.Level;
            check(a.MaxHealth == row.Health && a.Attack == row.Attack && a.Defense == row.Defense &&
                a.Rank.Experience == row.Xp, $"level curve {row.Level}");
        }
        foreach (var row in original.Prices)
        {
            var a = Village();
            a.S.Level = row.Level;
            a.G.Charm = row.Charm;
            if (row.Sale) a.G.Weekly = new Gazette(5,"集市","本周优惠","market_discount","优惠",-1);
            var stock = a.WeaponStock.Select(n=>a.Map.Weapons[n-1]).Concat(a.ArmorStock.Select(n=>a.Map.Armor[n-1]));
            check(a.PotionPrice == row.Potion && a.InnPrice == row.Inn && stock.Select(a.GearPrice).SequenceEqual(row.Gear),
                $"original prices Lv.{row.Level}, charm={row.Charm}, market={row.Sale}");
        }
        foreach (var row in original.Social)
        {
            var a = Village();
            var bond = a.Relation("hans");
            bond.Affection = row.Affection;
            var options = a.Outings.Where(x => a.SocialReason("hans", x) == "").Select(x=>$"{x.Key}/{x.Cost}/{x.Patience}");
            check(bond.Title == row.Title && options.SequenceEqual(row.Actions), $"friendship at {row.Affection}");
        }
        foreach (var row in original.Conditions)
        {
            var a = Village();
            a.S.Fatigue = (int)row[0];
            a.S.Mood = (int)row[1];
            double factor = a.TrainingFactor;
            a.Do(Errand.NextWeek);
            check(a.EventOfWeek == null && a.S.Actions == row[2] && a.S.Fatigue == row[3] && a.S.Mood == row[4] &&
                Math.Abs(factor - row[5]) < 1e-10, $"fatigue, mood, AP, recovery: {string.Join("/", row)}, got {a.S.Actions} {a.S.Fatigue} {a.S.Mood} {factor} {a.Bulletin.EventKey}");
        }
        foreach (var spec in original.Exams)
        {
            string[] parts = spec.Split('/');
            var a = Village();
            var exam = a.Exams.Single(e=>e.Grade == parts[0]);
            int value = int.Parse(parts[1]);
            Action<int>[] set = [v=>a.S.Strength=v,v=>a.G.Agility=v,v=>a.S.Constitution=v,
                v=>a.G.Charm=v,v=>a.G.Intellect=v,v=>a.G.Will=v];
            int passed = 0;
            foreach (var change in set)
            {
                change(value);
                if (a.Qualified(exam) >= exam.Count) passed++;
            }
            check(passed == int.Parse(parts[2]), $"exam {spec}");
        }
        var visitor = Village();
        var woods = visitor.Zone("woods");
        foreach (var (level, danger) in new[] { (1,"危险"), (2,"挑战"), (3,"挑战"), (4,"轻松") })
        {
            visitor.S.Level = level;
            check(visitor.Risk(woods)==danger, "zone danger at level " + level);
        }
        var pupil = Village();
        pupil.S.Strength = 18;
        ChapterRoute.PassWeek(pupil);
        ChapterRoute.PassWeek(pupil);
        check(!pupil.CanResit(pupil.Exams[0]) && !pupil.G.Passed.Any(), "no early exam");
        ChapterRoute.PassWeek(pupil);
        check(pupil.WeekNumber == 4 && pupil.G.Passed.SequenceEqual(["D"]), "D awarded in week four");
        Console.WriteLine("PASS original rules, 96 calendar weeks, 20 levels, 40 shops, 17 social thresholds, 182 conditions and 50 exam cases");

        var foes = data.Foes.Select(m => m.Key == "forest_boar" ? m with { Hp=10000, Defense=15 } : m).ToArray();
        var arena = data with { Foes = foes };
        foreach (var row in original.Hits)
        {
            var a = Adventure.Begin(arena,700);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            a.S.Level = row.Level;
            a.S.Seed = row.Seed;
            a.Battle.Energy = a.Rules.EnergyMax;
            a.Battle.Health = row.Hp;
            a.S.Health = 20;
            if (row.Boost)
            {
                a.G.Intellect = 63.5;
                a.Effects.Cry = a.Effects.Awake = a.Effects.Rally = 2;
                a.G.Blessings = 1;
            }
            check(a.Foe.Key == "forest_boar" && a.AttackNow == row.Attack, $"buff order {row}");
            int bleed = row.Move == Move.Wheel ? (int)(a.Foe.Hp * a.Rules.EnemyBleedDmgPercent) : 0;
            var turn = a.Act(row.Move);
            check(turn.Damage == row.Damage + bleed && a.Effects.Rally == row.Rally,
                $"skill {row}, actual damage {turn.Damage} including bleed {bleed}");
        }
        Console.WriteLine($"PASS {original.Hits.Length} JavaScript/C# skill hits, bonuses, ranks, rally and exact 30% threshold");
        foreach (var row in original.Strikes)
        {
            var a = Adventure.Begin(arena,700);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            a.S.Level = row.Level;
            a.S.Seed = row.Seed;
            a.Battle.Combo = a.L.Criticals = a.L.BestStreak = row.Combo;
            var turn = a.Act(Move.Strike);
            check(!turn.Events.Missed == row.Hit && turn.Critical == row.Crit && turn.Damage == row.Damage &&
                turn.EnergyAfterMove == row.Energy && a.Battle.Combo == row.After && a.L.Criticals == row.After &&
                a.L.BestStreak == Math.Max(row.After,row.Combo) && turn.Events.BrokenCombo == (row.Combo >= 3 && row.After == 0 ? row.Combo : 0) &&
                turn.Events.CriticalStreak == (row.Crit ? row.After : 0),
                $"strike {row} produced {turn.Damage} damage, energy {turn.EnergyAfterMove} and combo {a.Battle.Combo}");
        }
        var streak = Adventure.Begin(arena,700);
        streak.ReadPage(true);
        streak.Depart();
        streak.ReadPage(true);
        streak.Battle.Combo = streak.Rules.ComboMaxLevel;
        streak.L.Criticals = streak.L.BestStreak = 12;
        var critical = original.Strikes.First(s => s.Crit);
        streak.S.Level = critical.Level;
        streak.S.Seed = critical.Seed;
        var thirteenth = streak.Act(Move.Strike);
        check(thirteenth.Critical && thirteenth.Events.CriticalStreak == 13 &&
            streak.Battle.Combo == streak.Rules.ComboMaxLevel, "sound streak independent of combat bonus cap");
        Console.WriteLine($"PASS {original.Strikes.Length} JavaScript/C# attacks, critical chains, misses, breaks and energy");
        VerifyStarts(data,original,path,check);
        VerifyDefense(data,original,check);
        var dev = Village();
        int gold = dev.S.Gold;
        foreach (string bad in new[] { "", "level 99", "level -1", "mood 101", "fatigue abc", "gold -99",
            "gold 2147483647", "gold 1 2", "battle xyz", "event missing", "eval 0", "battle peak" })
            check(dev.DeveloperCommand(bad).Action == DebugAction.Message, "refused command " + bad);
        check(dev.S.Gold == gold && dev.S.Stage == Stage.Village && dev.S.Mood == 100 && dev.S.Level == 1,
            "invalid commands leave the journey unchanged");
        check(dev.DeveloperCommand("gold +7").Action == DebugAction.Save && dev.S.Gold == gold+7 &&
            dev.DeveloperCommand("mood 55").Action == DebugAction.Save && dev.S.Mood == 55 &&
            dev.DeveloperCommand("event blade").Action == DebugAction.Scene &&
            dev.DeveloperCommand("endgame").Action == DebugAction.Showdown, "developer operations");
        dev.DeveloperCommand("level 5");
        dev.Save(path);
        dev = Adventure.Load(data,path);
        check(dev.S.Level == 5 && dev.P.HasBlade && dev.S.Stage == Stage.Story, "developer promotion saves and grants milestones");
        while (dev.S.Stage is Stage.Story or Stage.Crossroad) ChapterRoute.Step(dev,0);
        check(dev.Known("level_3") && dev.Known("way_vow") && dev.Known("blade") && dev.Known("level_5"), "promotion queue");
        Console.WriteLine("PASS development commands, input validation, promotion replay and real story flags");
    }

    private static void VerifyStarts(Chapter data, Reference original, string path, Action<bool,string> check)
    {
        Adventure Forest(Chapter chapter,int level)
        {
            var a = Adventure.Begin(chapter,700,true);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            a.S.Level = level;
            a.S.Health = a.MaxHealth;
            return a;
        }
        foreach (var row in original.Costs)
        {
            var a = Forest(data,row.Level);
            var move = data.Skills.Single(s=>s.Value.Any(r=>r.Key==row.Key)).Key;
            if (row.Limit>0)
            {
                var fixedHp = data.Hero with {Health = data.Hero.Health+400-a.MaxHealth};
                a = Forest(data with {Hero=fixedHp},row.Level);
                a.S.Health = row.Limit;
                check(a.MaxHealth==400 && !a.Can(move), "strict counter threshold "+row);
                a.S.Health--;
            }
            a.Battle.Energy = row.Energy;
            check(a.GuardBonus==row.Guard && a.Cost(move)==row.Energy && a.Can(move) &&
                a.Act(move).EnergyAfterMove==0, "skill cost and classic guard "+row);
        }
        foreach (var row in original.Ticks)
        {
            var a = Forest(data,row.Level);
            a.Battle.Poison = row.Poison;
            a.Dragon.Burn = row.Burn;
            a.S.Health = row.Hp;
            a.L.Seed = 700;
            var encounter = a.Battle;
            var dragon = a.Dragon;
            int forecast = a.StartDamage;
            var turn = a.Act(Move.Potion);
            check(forecast==turn.Poison+turn.Burn && (forecast>=row.Hp)==row.Dead, "status forecast "+row);
            check(turn.Events.Interrupted == row.Dead && encounter.Poison == row.PoisonLeft &&
                dragon.Burn == row.BurnLeft && Math.Max(0,row.Hp-turn.Poison-turn.Burn)==row.Remaining &&
                turn.Heal == (row.Dead ? 0 : Math.Min(a.PotionHeal,a.MaxHealth-row.Remaining)),"turn start "+row);
            if (row.Dead)
                check(!turn.Countered && a.S.Potions==data.Hero.Potions &&
                    (a.S.Report is { Outcome:Outcome.Defeat } || a.S.Health==1 && a.Team.DeathSaves==1),
                    "poison interrupted potion or passive saved life "+row);
        }
        var saved = Forest(data,1);
        saved.L.Seed = 1972;
        saved.S.Health = 1;
        saved.Battle.Poison = 1;
        var intent = (saved.Battle.Intent,saved.Battle.Power,saved.Battle.Energy,saved.S.Seed);
        var interrupted = saved.Act(Move.Potion);
        saved.Save(path);
        var loaded = Adventure.Load(data,path);
        check(interrupted.Events.Interrupted && loaded.S.Health==1 && loaded.L.WillSaved && loaded.L.Survived &&
            loaded.Round==2 && loaded.S.Potions==data.Hero.Potions && loaded.Battle.Poison==0 &&
            intent==(loaded.Battle.Intent,loaded.Battle.Power,loaded.Battle.Energy,loaded.S.Seed) &&
            saved.Act(Move.Potion)==loaded.Act(Move.Potion), "interrupted action preserved across reload");
        foreach (var move in new[]{Move.Escape,Move.Strike,Move.Skill})
        {
            var a = Forest(data,2);
            a.L.Seed = 700;
            a.S.Health = a.Battle.Health = a.Battle.Poison = 1;
            var b = a.Battle;
            var t = a.Act(move);
            check(t.Events.Interrupted && !t.Countered && t.Damage==0 && b.Health==1 && b.Energy==data.EnergyStart &&
                a.S.Report is {Outcome:Outcome.Defeat, Rounds:1}, $"lethal poison before {move}");
        }
        Console.WriteLine($"PASS {original.Costs.Length} skill costs and guard values, {original.Ticks.Length} turn starts, status death and saved action");
    }

    private static void VerifyDefense(Chapter data, Reference original, Action<bool,string> check)
    {
        Adventure Battle(Chapter chapter)
        {
            var a = Adventure.Begin(chapter,700);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            a.S.Constitution = 97;
            a.S.Health = a.MaxHealth;
            return a;
        }
        int boar = Array.FindIndex(data.Foes, f=>f.Key=="forest_boar");
        foreach (var row in original.Attacks)
        {
            var foes = data.Foes.ToArray();
            foes[boar] = foes[boar] with { Hp=1000, Defense=15, Attack=row.Attack, Special=row.Key };
            var run = Battle(data with { Foes = foes, SpecialChance = 1 });
            run.Battle.Health = 600;
            run.G.Will = 80;
            run.Effects.Cry = 3;
            run.G.Blessings = 5;
            run.Team.Shield = row.Shield;
            check(run.Incoming(true)==row.Damage, $"preview {row.Key}: {run.Incoming(true)} vs {row.Damage}");
            var t = run.Act(Move.Guard);
            check(t.Received==row.Damage && run.S.Health==195-row.Damage && run.Team.Shield==row.Shield-row.Blocked &&
                t.Events.ShieldBroken==(row.Shield>0 && row.Blocked==row.Shield), $"absorb {row}");
            check(run.Battle.Poison==row.Poison && run.Effects.Stun==row.Stun && t.Events.Stunned==(row.Stun>0)
                && t.Events.Poisoned==(row.Poison>0) && run.G.Blessings==row.Blessings && run.Effects.Cry==row.Cry-1,
                $"status {row}");
            check(run.Battle.Health==row.Health && run.EnemyDefense==row.Defense &&
                run.Foe.Attack + run.Effects.EnrageAttack == row.Power,
                $"special {row}: enemy now at {run.Battle.Health} HP, defense {run.EnemyDefense}");
        }
        foreach (var row in original.Afflictions)
        {
            var run = Battle(data);
            run.G.Will = row.Will;
            run.L.Seed = row.Seed;
            run.Dragon.Marks.Add("hero",new(1,2));
            void Guard(Intent move)
            {
                run.Battle.Intent=move;
                run.Battle.Power=35;
                run.Act(Move.Guard);
            }
            check(Math.Abs(run.Resistance-row.Resist)<1e-10 && Math.Abs(run.FearChance-row.Skip)<1e-10,
                "will and fear " + row);
            Guard(Intent.Breath);
            check(run.Dragon.Marks["hero"]==new Erosion(2,row.Erosion), "refresh erosion " + row);
            Guard(Intent.FallingFire);
            check(run.Dragon.Burn==row.Burn, "burn duration " + row);
        }
        var crit = Battle(data);
        crit.Battle.Power = 53;
        crit.Battle.Intent = Intent.Critical;
        crit.Team.Shield = 10;
        crit.S.Seed = 700;
        check(crit.Incoming(true)==18 && crit.Act(Move.Guard).Received==18 && crit.Team.Shield==0,
            "shield before critical multiplier in both preview and actual damage");
        Console.WriteLine($"PASS {original.Attacks.Length} JavaScript enemy skills and {original.Afflictions.Length} status observations, shield before crit");
    }
}
