using DragonRidge;

static class Tactics
{
    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        var duel = ChapterRoute.Showdown(data);
        check(duel.Foe.Key == "netharion" && duel.Foe.Hp == 360 && duel.CanPeek && duel.Stat(3) >= 60 &&
            duel.Team.Allies.Count == 2 && duel.S.Visits > 30, "showdown starts with real exploration and two allies");
        duel.Peek();
        duel.Act(Move.Skill);
        check(duel.Airborne && duel.Dragon.Guards.Count == 3, "showdown opens a ranged attack window");
        duel.Save(path);
        duel = Adventure.Load(data,path);
        int dragonHealth = duel.Battle.Health;
        duel.Assist("elena", true);
        check(duel.Battle.Health < dragonHealth && duel.Team.Allies["elena"].Cooldown == 3 && !duel.CanPeek,
            "Elena can hit the airborne dragon after reload");
        for (int n=0; n<80 && duel.S.Stage != Stage.Choice; n++) ChapterRoute.Step(duel,0);
        check(duel.S.Stage == Stage.Choice && duel.S.Level == 20, "showdown reaches actual ending choice");
        duel.Decide("retire");
        while (duel.S.Stage == Stage.Story) duel.ReadPage(true);
        check(duel.S.Stage == Stage.Finale && duel.Ending.Key == "hermit_sword", "showdown retires under the original sword vow");
        Console.WriteLine("PASS classic showdown, three guards, Elena's rear attack, saved prediction and retirement");
        var party = CompanionRoute.Start(data);
        check(!party.CanPeek && !party.L.Classic, "default trial difficulty and insight threshold");
        party.G.Intellect = 60;
        party.Battle.Energy = party.Rules.EnergyMax;
        check(party.CanPeek && party.Insight.Contains(party.Foe.Name) && party.Insight.Contains(party.Rear.Name),
            "insight reveals both ranks");
        party.Save(path);
        var control = Adventure.Load(data, path);
        party.Peek();
        check(!party.CanPeek && party.S.Seed == control.S.Seed && party.L.Seed == control.L.Seed &&
            party.Round == 1 && party.L.Turns.Count == 0 && party.Prediction.Contains("第 1 回合"), "peek is read-only");
        party.Save(path);
        var loaded = Adventure.Load(data,path);
        check(!loaded.CanPeek && loaded.Prediction == party.Prediction, "forecast persists through save");
        check(loaded.Act(Move.Guard) == control.Act(Move.Guard) &&
            loaded.Prediction.Contains($"剩余生命 {loaded.S.Health}，") && loaded.Prediction.Contains(loaded.Telegraph),
            "actual reply matches preview without changing rolls");
        int hp = party.Battle.Health;
        var turn = party.Act(Move.Legend, true);
        check(turn.Splash > 0 && turn.Damage == 0 && party.Battle.Health == hp && !party.HasRear &&
            party.Effects.UltimateUsed && party.L.Turns.Single().Contains("贯穿"), "legend targets the rear only");
        party.Save(path);
        party = Adventure.Load(data, path);
        check(party.L.Turns.Count == 1 && party.L.Turns[0].Contains("贯穿") && !party.Can(Move.Legend),
            "rear kill and ultimate use survive reload");
        while (party.S.Stage == Stage.Battle) party.Act(ChapterRoute.Turn(party));
        check(party.S.Report!.Rounds == party.L.Turns.Count, "entire battle retained on report");

        var pilgrim = Adventure.Begin(data,700);
        pilgrim.ReadPage(true);
        pilgrim.Do(Errand.Smith);
        int gold = pilgrim.S.Gold;
        pilgrim.Pray();
        pilgrim.Pray();
        check(pilgrim.S.Gold == gold-20 && pilgrim.G.Blessings == 2, "prayers cost ten gold each");
        for (int n=0; n<40 && pilgrim.S.Stage != Stage.Report; n++) ChapterRoute.Step(pilgrim,0);
        check(pilgrim.S.Report!.Outcome == Outcome.Victory && pilgrim.G.Blessings == 1, "victory consumes one prayer");
        var lost = ChapterRoute.Start(data, "capital_road");
        while (lost.S.Stage != Stage.Battle) ChapterRoute.Step(lost,0);
        check(lost.BladeEquipped && lost.S.Gold > 0 && lost.P.Armor > 0, "equipped before loss");
        for (int n=0; n<1000 && lost.S.Stage==Stage.Battle; n++)
            lost.Act(lost.Can(Move.Recover) ? Move.Recover : Move.Guard);
        check(lost.S.Report!.Outcome == Outcome.Defeat && lost.S.Gold == 0 && lost.P.Armor == 0 &&
            lost.G.Blessings == 0 && lost.WeaponTier == 0 && lost.L.LostBlade && lost.Contact, "defeat and story flag");
        lost.ReturnHome();
        lost.Save(path);
        lost = Adventure.Load(data,path);
        check(lost.S.Stage == Stage.Story && lost.CurrentScene == "revival", "defeat triggers revival");
        lost.ReadPage(true);
        for (int n=0; n<200 && lost.S.Gold < lost.GearPrice(lost.Map.Blade); n++)
        {
            if (lost.S.Actions < 2) ChapterRoute.PassWeek(lost);
            else if (lost.S.Fatigue >= 60) lost.Train("home");
            else lost.Do(Errand.Smith);
        }
        lost.BuyWeapon(lost.Map.Weapons.Length);
        check(lost.BladeEquipped && lost.WeaponTier == 4 && lost.S.Stage == Stage.Village, "recover weapon without repeating story");
        Console.WriteLine("PASS insight, non-mutating forecast, rear ultimate, battle log, prayer, defeat and blade recovery");
        Classic(data,path,check);
    }

    private static void Classic(Chapter data, string path, Action<bool,string> check)
    {
        var book = new RecordBook();
        int fights = 0, saves = 0, losses = 0;
        bool tested = false;
        var openings = new HashSet<int>();
        for (uint seed = 700; seed < 712; seed++)
        {
            var a = Adventure.Begin(data, seed, true);
            for (int n=0; n<3200 && a.S.Stage != Stage.Choice; n++)
            {
                if (!tested && a.S.Stage == Stage.Village && ChapterRoute.Route(a) == "peak")
                {
                    a.Save(path);
                    DragonCases.Flight(Adventure.Load(data,path), path, check);
                    tested = true;
                }
                if (a.S.Stage == Stage.Village && a.S.Strength < 64 && a.S.Level >= 4)
                {
                    if (a.S.Actions < 1) ChapterRoute.PassWeek(a);
                    else a.Train(a.S.Fatigue >= 28 ? "home" : "strength");
                }
                else
                {
                    if (a.S.Stage == Stage.Battle && a.Round == 1)
                    {
                        var enemy = data.Foes[a.Battle.Monster];
                        double factor = a.Area.Scale;
                        if (enemy.Key == "netharion") openings.Add(a.Dragon.Guards.Count);
                        check(a.Foe.Hp == (int)(factor*enemy.Hp) && a.Foe.Attack == (int)(factor*enemy.Attack) &&
                            a.Foe.Defense == (int)(factor*enemy.Defense) && a.Foe.Experience == (int)(factor*enemy.Experience) &&
                            a.Foe.GoldMax == enemy.GoldMax, "scaled enemy " + enemy.Key);
                        fights++;
                    }
                    if (a.S.Stage == Stage.Report && a.S.Report!.Outcome == Outcome.Defeat) losses++;
                    ChapterRoute.Step(a,0);
                }
                book.Capture(a);
                if (seed == 700 || a.S.Stage == Stage.Report)
                {
                    a.Save(path);
                    a = Adventure.Load(data,path);
                    check(a.L.Classic && !book.Capture(a), "classic save and idempotent collection");
                    saves++;
                }
            }
            check(a.S.Stage == Stage.Choice, $"classic {seed} stalled, {a.Area.Key}, level {a.S.Level}, {a.S.Visits} trips, {losses} losses");
            a.Decide("purification");
            while (a.S.Stage == Stage.Story) a.ReadPage(true);
            check(a.NewPlus(seed+1).L.Classic, "difficulty inherited by next cycle");
        }
        check(tested && openings.SetEquals([0,1]), "boss arrival with and without a hatchling");
        // Include ordinary solo trips where a player keeps swinging through low HP.
        for (uint seed=0; seed<6000 && book.Earned.Count < data.Awards.Length; seed++)
        {
            var a = Adventure.Begin(data,seed);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            while (a.S.Stage == Stage.Battle) a.Act(Move.Strike);
            book.Capture(a);
        }
        check(book.Earned.Count == data.Awards.Length, "unearned awards: " +
            string.Join(",",data.Awards.Select(x=>x.Key).Except(book.Earned)));
        book.Save(path);
        var saved = RecordBook.Load(path,data);
        check(saved.Earned.SetEquals(book.Earned) && saved.Kills == book.Kills, "complete achievement archive");
        var claimant = Adventure.Begin(data,800);
        claimant.ReadPage(true);
        string title = claimant.Title;
        int coins = claimant.S.Gold, stock = claimant.S.Potions;
        check(!claimant.Prizes(new RecordBook()).Any(x => x.Enabled), "unearned awards inaccessible");
        foreach (var prize in data.Prizes)
        {
            claimant.TakePrize(saved,prize.Key);
            if (prize.Kind == "title")
            {
                check(claimant.Title == prize.Title, "title selection");
                claimant.TakePrize(saved,prize.Key);
                check(claimant.Title == title, "restore level title");
            }
        }
        claimant.Save(path);
        claimant = Adventure.Load(data,path);
        check(claimant.S.Gold == coins+150 && claimant.S.Potions == stock+6 &&
            claimant.Prizes(saved).Count(x => x.Enabled) == 3, "cash and potion receipts survive reloading");
        var pack = Adventure.Begin(data,801);
        pack.ReadPage(true);
        pack.S.Potions = data.PotionLimit-2;
        check(!pack.Prizes(saved).Single(x=>x.Key=="forest_clear").Enabled && pack.L.Collected.Count==0,
            "wait until there is room for all potions");
        var topics = new HashSet<string>();
        void ReadLines()
        {
            foreach (var actor in data.Conversations) topics.Add(claimant.NewsFrom(actor));
        }
        ReadLines();
        claimant.S.Level=2; ReadLines();
        claimant.S.Level=4; ReadLines();
        claimant.S.Level=6;
        claimant.P.HasBlade=true;
        claimant.P.Read.Add("elena");
        claimant.S.Health=1;
        ReadLines();
        claimant.P.Defeated.Add(Array.FindIndex(data.Foes,f=>f.Key=="dark_mage"));
        ReadLines();
        claimant.S.Health=claimant.MaxHealth;
        claimant.P.Endings.Add("purification");
        ReadLines();
        check(topics.SetEquals(data.Conversations.SelectMany(c => c.Lines.Values)), "15 conditional conversations");
        Console.WriteLine($"PASS 12 classic campaigns, {fights} fights, {losses} defeats, {saves} reloads, all {book.Earned.Count} awards");
    }
}
