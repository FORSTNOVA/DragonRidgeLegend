using DragonRidge;
using System.Text.Json.Nodes;

static class LegacyCases
{
    public static void Select(Adventure a, Ending ending)
    {
        int vow = ending.Key switch { "hermit_sword" => 0, "hermit_wisdom" => 1, "mortal" => 2, _ => -1 };
        if (vow < 0)
        {
            if (a.S.Stage == Stage.Finale) a.RevisitEnding();
            a.Decide(ending.Key);
        }
        else
        {
            if (a.S.Stage == Stage.Finale) a.ContinueAfterEnding();
            a.ReviseVow();
            a.TakePath(vow);
            a.RevisitEnding();
            a.Decide("retire");
        }
    }
    private static void Story(Adventure a)
    {
        while (a.S.Stage is Stage.Story or Stage.Forest or Stage.Growth or Stage.Opening or Stage.Answer)
            ChapterRoute.Step(a, 0);
    }

    public static void Secrets(Adventure a, string path, HashSet<int> foes, HashSet<string> seen, Action<bool,string> check)
    {
        var data = a.Data;
        void Sleep()
        {
            if (a.S.Actions < 1) ChapterRoute.PassWeek(a);
            a.Do(Errand.Inn);
            Story(a);
        }
        for (int i=0; i<30 && !new[] {"dream","dream_dragon","dream_call","dream_rest","dream_goddess"}.All(a.Known); i++)
            Sleep();
        var dream = a.Zone("dream_realm");
        check(a.Unlock(dream) && a.Known("dream_dragon") && a.Known("dream_goddess"), "inn dreams unlock the passage");
        void Visit(string key)
        {
            if (a.S.Fatigue > 45 || a.S.Health < a.MaxHealth / 2) Sleep();
            if (a.S.Actions < a.Zone(key).Cost) ChapterRoute.PassWeek(a);
            a.Depart(key);
            Story(a);
            check(a.S.Stage == Stage.Battle,"found encounter in " + key);
            foes.Add(a.Battle.Monster);
            for (int j=0; j<60 && a.S.Stage != Stage.Village; j++) ChapterRoute.Step(a,0);
            check(a.S.Stage == Stage.Village,"return from " + key);
        }
        for (int i=0; i<24 && !a.Cleared(dream); i++) Visit("dream_realm");
        check(a.Cleared(dream) && a.Defeated("void_spawn") && a.P.Entered.Count == 12, "both dream enemies and twelfth region");
        for (int n=0; n<25 && !a.PatrolRoster.All(foes.Contains); n++)
        {
            if (!a.CanGo(a.Zone("woods"))) ChapterRoute.PassWeek(a);
            a.Depart("woods", true);
            Story(a);
            check(a.PatrolRoster.Contains(a.Battle.Monster), "patrol encounter");
            foes.Add(a.Battle.Monster);
            for (int j=0; j<60 && a.S.Stage != Stage.Village; j++) ChapterRoute.Step(a,0);
        }
        check(a.Defeated("shadow_ranger") && a.Defeated("shadow_wolf_pup") && a.Zone("woods").Roster().Length == 3,
            "patrol does not change introductory foes");
        Visit("cavern");
        for (int i=0; i<5 && a.L.Fragments < 5; i++) Visit("eastern_wilds");
        check(a.L.Fragments == 5 && a.Known("inscriptions") && a.Known("awaken_blade"), "runes and blade awakened");
        a.RevisitEnding();
        a.Decide("purification");
        Story(a);
        var book = new RecordBook();
        check(book.Capture(a) && book.Endings.Count == 6 && book.Kills == a.L.Kills && book.Kills > a.S.Wins &&
            !book.Capture(a), "idempotent campaign achievements and summon kills");
        book.Save(path + ".book");
        book = RecordBook.Load(path + ".book",data);
        check(book.Earned.Contains("first_boss") && book.Earned.Contains("fifty_kills") && book.Earned.Contains("all_skills"),
            "persistent boss, kills and skills");
        File.Delete(path + ".book");
        var plus = a.NewPlus(700);
        check(plus.S.Stage == Stage.Story && plus.CurrentScene == "new_plus" && plus.L.Cycle == 2 &&
            plus.S.Level == 1 && plus.S.Week == 0 && plus.P.Entered.Count == 0 &&
            plus.S.Actions == 10 && plus.P.Endings.Count == 0 && plus.L.Run != a.L.Run, "fresh new game+");
        Story(plus);
        plus.Depart();
        Story(plus);
        check(plus.S.Stage == Stage.Battle && plus.S.Actions == 8, "no repeat introduction");
        while (plus.S.Stage == Stage.Battle) plus.Act(Move.Strike);
        check(book.Capture(plus) && book.Kills == a.L.Kills + 1 && book.Endings.Count == 6, "two run high water marks");
        a.ContinueAfterEnding();
        seen.UnionWith(plus.P.Read.Where(data.World.Scenes.ContainsKey));
        Console.WriteLine("PASS dream corridor, five nights, fifth inscription, awakened sword, six gallery entries and NG+");
    }

    public static void Paths(Chapter data, string path, HashSet<string> seen, Action<bool,string> check)
    {
        foreach (var name in new[] {"ambush","intercept","summons","week","ore","report","choice","finale"})
        {
            var fixture = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"v3-{name}.json"));
            File.WriteAllBytes(path, fixture);
            var upgraded = Adventure.Load(data, path);
            check(upgraded.L.Run == Adventure.Load(data, path).L.Run && upgraded.L.Kills == upgraded.S.Wins,
                "stable v3 import " + name);
            check(upgraded.Contact == (upgraded.P.Entered.Contains("luminara_ruins") && upgraded.P.HasBlade &&
                upgraded.S.Level >= 11) && !upgraded.Known("awaken_blade"), "historic pact " + name);
            upgraded.Save(path);
            var before = JsonNode.Parse(fixture)!.AsObject();
            var after = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            after.Remove("Legacy");
            after["Version"] = 3;
            check(JsonNode.DeepEquals(before,after), "v3 original fields preserved " + name);
            var saved = Adventure.Load(data, path);
            saved.Save(path);
            var archive = Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".v3-*.bak").Single();
            check(fixture.SequenceEqual(File.ReadAllBytes(archive)), "exact v3 archive " + name);
            File.Delete(archive);
            for (int i=0; i<1200 && saved.S.Stage is not (Stage.Choice or Stage.Finale); i++)
                ChapterRoute.Step(saved,0);
            if (saved.S.Stage == Stage.Choice) saved.Decide("sacrifice");
            Story(saved);
            check(saved.S.Stage == Stage.Finale, "v3 resumed " + name);
        }
        Console.WriteLine("PASS 8 original v3 snapshots, byte-exact archives and uninterrupted saves through credits");

        var mines = ChapterRoute.Start(data,"boulder_mines");
        for (int n=0; n<600 && (!mines.Known("mine_scale") || mines.S.Stage != Stage.Village); n++)
        {
            if (mines.S.Stage == Stage.Village && mines.S.Level >= 7 && mines.CanGo(mines.Zone("boulder_mines")) &&
                mines.S.Health > mines.MaxHealth / 2) mines.Depart("boulder_mines");
            else ChapterRoute.Step(mines,0);
        }
        check(mines.Known("mine_scale") && mines.HasScale && !mines.Known("scale"), "search the mines after level 7");
        seen.UnionWith(mines.P.Read.Where(data.World.Scenes.ContainsKey));

        for (int route=0; route<4; route++)
        {
            var a = Adventure.Begin(data, 700);
            Story(a);
            if (route == 0)
            {
                while (a.Stat(5)<60)
                {
                    if (a.S.Actions == 0) ChapterRoute.PassWeek(a);
                    a.Train("will");
                }
                check(a.S.Week < 10, "trained will before the first dream");
            }
            for (int step=0; step<1600 && a.S.Stage != Stage.Choice; step++)
            {
                if (a.S.Stage == Stage.Crossroad)
                {
                    a.Save(path);
                    a = Adventure.Load(data,path);
                    var index = a.CurrentScene switch
                    {
                        "way_first" when route == 1 => 1, "way_second" when route == 2 => 1,
                        "way_final" when route == 3 => 1, "way_warning" or "way_village" => 1, _ => 0
                    };
                    a.TakePath(index);
                }
                else if (a.S.Stage == Stage.Village && a.S.Week < 16) a.Do(Errand.NextWeek);
                else ChapterRoute.Step(a,0);
            }
            check(a.S.Stage == Stage.Choice && a.Corrupted == (route is 1 or 3), "corruption state " + route);
            check(a.FateFor("purification").Key == (a.Corrupted ? "mortal" : "purification") &&
                a.FateFor("sacrifice").Key == (a.Corrupted ? "mortal" : "sacrifice") &&
                a.FateFor("corruption").Key == "corruption", "all final choices " + route);
            if (route == 0) check(a.Known("ward_first") && a.Known("ward_second") && a.Known("ward_final"), "all automatic wards");
            if (route == 1) check(a.Known("claimed") && a.Scars == 2, "early pact causes second mark");
            if (route == 2) check(a.Scars == 1 && !a.Corrupted, "one early mark alone does not corrupt");
            if (route == 3) check(a.Scars == 1 && a.Corrupted, "final temptation alone corrupts");
            if (a.Corrupted)
            {
                a.Decide("purification");
                Story(a);
                check(!a.HasMedallion && a.Ending.Key == "mortal","corruption stops epilogue");
                a.ContinueAfterEnding();
                if (!a.HasTear)
                {
                    if (a.S.Fatigue >= 60) { if (a.S.Actions == 0) ChapterRoute.PassWeek(a); a.Do(Errand.Inn); Story(a); }
                    if (a.S.Actions < a.Zone("dragon_shrine").Cost) ChapterRoute.PassWeek(a);
                    a.Depart("dragon_shrine");
                    for (int step=0; step<100 && a.S.Stage != Stage.Village; step++) ChapterRoute.Step(a,0);
                }
                check(a.CleanseReason == "" && a.HasTear, "tear available");
                a.Cleanse();
                a.Save(path);
                a = Adventure.Load(data, path);
                check(!a.HasTear && !a.Corrupted && a.CleanseReason != "", "single-use cleansing persisted");
                a.RevisitEnding();
                a.Decide("purification");
                Story(a);
                check(a.Purified && a.HasMedallion,"purification restored");
            }
            seen.UnionWith(a.P.Read.Where(data.World.Scenes.ContainsKey));
        }
        Console.WriteLine("PASS will training, all six crossings, refusal, pact, shadow marks, cleansing and saved decisions");
    }
}
