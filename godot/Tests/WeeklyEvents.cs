using DragonRidge;
using System.Text.Json.Nodes;

static class WeeklyEvents
{
    private static void Weather(Chapter data, string path, Action<bool,string> check)
    {
        void Enter(Adventure run, string area)
        {
            run.Depart(area);
            while (run.S.Stage == Stage.Story) run.ReadPage(true);
            check(run.S.Stage == Stage.Battle, "weather encounter " + area);
        }
        void Win(Adventure run)
        {
            for (int i=0; i<40 && run.S.Stage==Stage.Battle; i++) ChapterRoute.Step(run,0);
            check(run.S.Stage==Stage.Report && run.S.Report!.Outcome==Outcome.Victory, "weather route victory");
        }

        // Play to the same encounter one week apart. Weekly draws do not change
        // combat RNG, so the difference is attributable to the weather modifier.
        var surge = Adventure.Begin(data,7838);
        for (int step=0; step<256 && !(surge.S.Stage==Stage.Village && ChapterRoute.Route(surge)=="eastern_wilds"); step++)
            ChapterRoute.Step(surge,0);
        while (surge.S.Week < 8) ChapterRoute.PassWeek(surge);
        check(!surge.ThisWeek("shadow_surge") && surge.S.Level==4, "ordinary week at wilds");
        surge.Save(path);
        var normal = Adventure.Load(data,path);
        ChapterRoute.PassWeek(surge);
        check(surge.ThisWeek("shadow_surge"), "surge week");
        Enter(normal,"eastern_wilds");
        Enter(surge,"eastern_wilds");
        check(normal.Foe.Key=="wild_guardian" && normal.Foe==surge.Foe && normal.Battle.Intent==Intent.Attack &&
            surge.Battle.Power-normal.Battle.Power == surge.Foe.Attack/5, "20 percent stronger wild guardian");
        Win(normal);
        Win(surge);
        check(surge.S.Seed == normal.S.Seed && surge.S.Level==6 && surge.S.Report!.Experience == normal.S.Report!.Experience*3/2 &&
            surge.S.Report.Gold==normal.S.Report.Gold*3/2, "surge multiplies both rewards once");
        surge.Save(path);
        surge = Adventure.Load(data,path);
        surge.ReturnHome();
        while (surge.S.Stage==Stage.Story) surge.ReadPage(true);
        check(surge.P.Read.IndexOf("level_5")>=0 && surge.P.Read.IndexOf("level_5")<surge.P.Read.IndexOf("level_6") &&
            !surge.GrowthRecaps().Any(),"intermediate level survives report reload");

        var volcano = CompanionRoute.Prepare(data,738);
        volcano.Save(path);
        normal = Adventure.Load(data,path);
        ChapterRoute.PassWeek(volcano);
        check(!normal.ThisWeek("volcano_eruption") && volcano.ThisWeek("volcano_eruption"), "volcano week");
        Enter(normal,"peak");
        Enter(volcano,"peak");
        check(normal.Foe.Key=="void_voice" && normal.Foe==volcano.Foe && volcano.Battle.Intent==Intent.Special &&
            volcano.Battle.Power==volcano.Foe.Attack*3/2*350/100, "peak power before special");
        // The planner would switch to Counter only in the more dangerous week.
        // Match the same legal turns here so both gold rolls use the same seed.
        foreach (Move move in new[] { Move.Skill, Move.Cry, Move.Skill })
        {
            normal.Act(move);
            volcano.Act(move);
            check(normal.S.Seed == volcano.S.Seed, "identical commands and rolls");
        }
        check(normal.S.Report!.Outcome == Outcome.Victory && volcano.S.Report!.Outcome == Outcome.Victory &&
            volcano.S.Report.Experience == normal.S.Report!.Experience*2 &&
            volcano.S.Report.Gold == normal.S.Report.Gold*2, "peak rewards doubled");
        Console.WriteLine("PASS matched combat with and without surge and volcano, level 4 to 6 via report reload");
    }

    private static void SavedReports(Chapter data, string path, Action<bool,string> check)
    {
        foreach (var (elapsed, key, wrong) in new[] {
            (4, "hidden_chest", "volcano_eruption"), (12, "rainy_week", "hidden_chest") })
        {
            var run = Adventure.Begin(data,700);
            run.ReadPage(true);
            while (run.S.Week < elapsed-1) ChapterRoute.PassWeek(run);
            run.Do(Errand.NextWeek);
            // v3 and early v4 used elapsed weeks to pick the pool. These reports
            // have already been paid, so opening the file must never reroll them.
            run.G.Weekly = run.Bulletin with { EventKey = key, Choice = -1, Outcome = "已结算" };
            run.Save(path);
            var loaded = Adventure.Load(data,path);
            check(loaded.Bulletin == run.Bulletin && loaded.WeekNumber == elapsed+1 &&
                loaded.G.EventSeed == run.G.EventSeed && loaded.S.Gold == run.S.Gold, "old pool at " + elapsed);
            var invalid = JsonNode.Parse(File.ReadAllBytes(path))!;
            loaded.LeaveWeek();
            loaded.Save(path);
            check(Adventure.Load(data,path).Known("week_" + key), "old report kept in journal");
            invalid["Guild"]!["Weekly"]!["EventKey"] = wrong;
            File.WriteAllText(path,invalid.ToJsonString());
            try
            {
                Adventure.Load(data,path);
                throw new Exception("Read an event outside both weekly pools");
            }
            catch (InvalidDataException e)
            {
                check(e.Message.Contains("Invalid weekly choice") && e.Message.Contains(path), "bad pool at " + elapsed);
            }
        }
    }

    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        SavedReports(data, path, check);
        Weather(data, path, check);
        var events = new HashSet<string>();
        var choices = new HashSet<string>();
        bool charmDenied = false;
        var calendar = new HashSet<string>();

        void Rejected(Action operation, string tag)
        {
            try { operation(); }
            catch (InvalidOperationException e) { check(e.Message.Length > 0, tag); return; }
            throw new Exception("Forbidden weekly command succeeded: " + tag);
        }

        void Once(Adventure a)
        {
            uint seed = a.S.Seed;
            a.Do(Errand.NextWeek);
            check(a.S.Stage == Stage.Weekly && a.Bulletin.Week == a.S.Week && a.S.Seed == seed, "week and battle streams");
            foreach (var entry in data.Guild.Calendar.Where(e => a.Festival.Contains(e.Name))) calendar.Add(entry.Key);
            var item = a.EventOfWeek;
            if (item != null)
            {
                check(item.Tier == (a.WeekNumber <= 4 ? 1 : a.WeekNumber <= 12 ? 2 : 3), "correct weekly pool");
                bool first = events.Add(item.Key);
                if (first)
                {
                    a.Save(path);
                    var read = Adventure.Load(data,path);
                    check(read.Bulletin == a.Bulletin && read.EventOfWeek == item, "event reload: " + item.Key);
                    check(read.S.Health == a.S.Health && read.S.Gold == a.S.Gold && read.G.Blessings == a.G.Blessings,
                        "automatic reward unchanged at reload");
                    if (item.Key == "rainy_week")
                    {
                        check(Math.Abs(a.CourseFactor("agility") / a.CourseFactor("magic") - .7) < 1e-8 &&
                            a.CourseFactor("magic") == a.CourseFactor("books"), "rain affects outdoor training only");
                        check(read.SoundFor("Ashford").Ambience == "ashford_village_rain" &&
                            read.SoundFor("Whisper").Ambience == "forest_rain" &&
                            read.SoundFor("Plains").Ambience == "plains_rain", "rain cues survive a weekly save");
                        read.S.Actions = 2;
                        check(read.SoundFor("Ashford").Ambience == "ashford_village_rain" &&
                            read.SoundFor("Capital").Ambience == "capital_night", "rain before night where available");
                    }
                    if (item.Key == "market_discount")
                        check(a.PotionPrice == (int)(data.PotionCost * (1-a.CharmDiscount)) * 8 / 10 &&
                            a.InnPrice == (int)(Math.Min(data.InnCost + a.S.Level * data.InnStep,data.InnCap) *
                            (1-a.CharmDiscount)) * 8 / 10, "market and charm stack");
                    if (item.Key == "merlin_scroll") check(a.G.Scrolls > 0 && a.Known("travel_luminara"), "scroll gate");
                    if (item.Key == "allens_letter") check(a.Known("level_19") && a.WeeklyStory.Lines.Length == 2, "last letter");
                    if (item.Key == "silver_wing_sighting") check(a.G.Blessings > 0 && a.Known("first_elsa"), "blessing gate");
                    if (item.Key == "dark_temptation") check(a.G.Darkness >= 8, "temptation");
                }
                if (a.Choosing)
                {
                    if (first)
                    {
                        Rejected(a.LeaveWeek,"skip choice");
                        Rejected(() => a.ChooseWeek(2),"third option");
                        Rejected(() => a.Do(Errand.NextWeek),"unresolved choice");
                        var invalid = JsonNode.Parse(File.ReadAllBytes(path))!;
                        invalid["Guild"]!["Weekly"]!["Choice"] = 3;
                        File.WriteAllText(path, invalid.ToJsonString());
                        try
                        {
                            Adventure.Load(data,path);
                            throw new Exception("Accepted a nonexistent event reply");
                        }
                        catch (InvalidDataException e) { check(e.Message.Contains(path), "invalid weekly save"); }
                    }
                    bool blocked = a.ChoiceReason(0) != "";
                    if (blocked)
                    {
                        check(item.Key == "villager_panic" && a.Stat(4) < 35, "charm gate");
                        Rejected(() => a.ChooseWeek(0), "low charm");
                        charmDenied = true;
                    }
                    for (int option = blocked ? 1 : 0; option < 2; option++)
                    {
                        if (choices.Add(item.Key + option))
                        {
                            a.Save(path);
                            var route = Adventure.Load(data,path);
                            int affection = route.Relation("hans").Affection;
                            double strength = route.BaseStat(0), charm = route.BaseStat(4);
                            int mood = route.S.Mood;
                            route.ChooseWeek(option);
                            route.Save(path);
                            route = Adventure.Load(data,path);
                            check(route.Bulletin.Choice == option && route.Bulletin.Outcome != "" && !route.Choosing,
                                "chosen reward preserved");
                            Rejected(() => route.ChooseWeek(1-option), "choice already consumed");
                            if (option == 0 && item.Key == "hans_ore")
                                check(route.Relation("hans").Affection == affection+3 && route.BaseStat(0) == strength+2, "ore accepted");
                            if (option == 0 && item.Key == "wandering_knight")
                                check(route.G.ElenaRumor && route.BaseStat(4) == charm+2, "knight rumor");
                            if (option == 0 && item.Key == "villager_panic")
                                check(route.BaseStat(4) == Math.Min(100,charm+2) && route.S.Mood == Math.Min(100,mood+10),
                                    "villagers calmed");
                            if (option == 1)
                                check(route.BaseStat(4) == charm && route.BaseStat(0) == strength &&
                                    route.S.Mood == (item.Key == "villager_panic" ? Math.Max(0,mood-5) : mood), "decline");
                            route.LeaveWeek();
                            Rejected(route.LeaveWeek, "repeat report");
                        }
                    }
                    a.ChooseWeek(blocked ? 1 : 0);
                }
            }
            a.LeaveWeek();
            while (a.S.Stage is Stage.Story or Stage.Crossroad) ChapterRoute.Step(a,0);
            if (item != null) check(a.P.Read.Count(s => s == "week_" + item.Key) == 1, "one journal entry");
        }

        for (uint seed = 0; seed < 90; seed++)
        {
            var run = Adventure.Begin(data,seed*971+25);
            run.ReadPage(true);
            for (int week = 1; week <= 18; week++)
            {
                Once(run);
                if (week >= 13) check(run.Bulletin.EventKey is "" or "dark_temptation" or "volcano_eruption" or "villager_panic",
                    "unmet characters cannot send events");
            }
        }

        var late = CompanionRoute.Prepare(data,700);
        for (int step = 0; late.S.Stage != Stage.Choice && step < 300; step++) ChapterRoute.Step(late,0);
        late.Decide("purification");
        while (late.S.Stage == Stage.Story) late.ReadPage(true);
        late.ContinueAfterEnding();
        for (int i = 0; i < 12 && !late.Known("first_elsa"); i++)
        {
            Once(late);
            late.Talk("elsa","gen_praise");
            while (late.S.Stage == Stage.Story) late.ReadPage(true);
        }
        check(late.Known("first_elsa"), "goddess blessing unlocked");
        for (int i = 0; i < 300; i++)
        {
            Once(late);
            check(late.Festival.Contains("夏日祭典") == (late.Month == 6 && late.S.Week % 4 == 2) &&
                late.Festival.Contains("秋收节") == (late.Month == 9 && late.S.Week % 4 == 3) &&
                late.Festival.Contains("冬至祭") == (late.Month == 12 && late.S.Week % 4 == 1), "one festival per season");
        }
        var traveler = ChapterRoute.Start(data,"cavern");
        for (int step = 0; step < 100 && traveler.S.Stage != Stage.Village; step++)
            ChapterRoute.Step(traveler,0);
        check(traveler.S.Stage == Stage.Village && traveler.S.Week < 10, "returned from cavern before elder visit");
        while (traveler.S.Week < 14) Once(traveler);
        check(calendar.SetEquals(data.Guild.Calendar.Select(c => c.Key)),
            "missing calendar " + string.Join(",",data.Guild.Calendar.Select(c => c.Key).Except(calendar)));
        check(events.SetEquals(data.Guild.Events.Keys), "missing weekly " + string.Join(",",data.Guild.Events.Keys.Except(events)));
        check(charmDenied && choices.Count == 6,"both answers and the charm check");
        Console.WriteLine($"PASS {calendar.Count} occasions, {events.Count} weekly events, {choices.Count} decisions, eligibility and no replay");
    }
}
