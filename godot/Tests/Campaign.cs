using DragonRidge;
using System.Text.Json;

static class Campaign
{
    private static void Revisit(Adventure a, string id, string scene)
    {
        var area = a.Zone(id);
        for (int visit = 0; visit < 14; visit++)
        {
            for (int rest = 0; !a.CanGo(area) && rest < 10; rest++) ChapterRoute.PassWeek(a);
            a.Depart(id);
            if (visit == 0 && !a.Known(scene) && !a.P.Queue.Contains(scene))
                throw new Exception($"Missing {scene} on level {a.S.Level} revisit to {id}.");
            for (int step = 0; a.S.Stage != Stage.Village && step < 100; step++) ChapterRoute.Step(a, 0);
            if (a.S.Stage == Stage.Village && a.Hunt(area) == "" && a.Known(scene)) return;
        }
        throw new Exception($"Hidden encounters unresolved in {id} after 14 visits.");
    }

    public static void Execute(Chapter data, string path, Action<bool, string> check)
    {
        void Check(bool ok, string message) => check(ok, message);
        var fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var initial = new[] { Stage.Opening, Stage.Forest, Stage.Battle, Stage.Report, Stage.Growth, Stage.Village };
        foreach (var stage in initial)
        {
            var filename = Path.Combine(fixtures, "v1-" + stage.ToString().ToLowerInvariant() + ".json");
            var a = Adventure.Load(data, filename);
            Check(a.S.Stage == stage && a.S.Version == Journey.CurrentVersion, $"upgrade v1 {stage}");
            using var old = JsonDocument.Parse(File.ReadAllText(filename));
            Check(!old.RootElement.TryGetProperty("Path", out _) && old.RootElement.GetProperty("Version").GetInt32() == 1, "fixture preservation");
            Check(a.P.Defeated.Count == (stage == Stage.Report ? 1 : 0), "no invented kills in v1");
            if (stage == Stage.Village)
            {
                Check(a.S.Level == 6 && a.P.HasBlade && a.Unlock(a.Zone("boulder_mines")), "v1 level unlocks");
                Check(a.GrowthRecaps().Count() == 5 && a.P.Read.Count == 0, "recaps available without forging progress");
            }
            File.Copy(filename, path, true);
            a = Adventure.Load(data, path);
            ChapterRoute.Step(a, 0);
            a.Save(path);
            var saved = Adventure.Load(data, path);
            a.Save(path);
            var archive = Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".v1-*.bak").Single();
            Check(File.ReadAllBytes(archive).SequenceEqual(File.ReadAllBytes(filename)), "one original v1 preserved byte for byte");
            File.Delete(archive);
            Check(a.S.Seed == saved.S.Seed && a.S.Stage == saved.S.Stage, "v1 to current roundtrip");
            for (int step = 0; saved.S.Stage != Stage.Choice && step < 1200; step++)
                ChapterRoute.Step(saved, 0);
            Check(saved.S.Stage == Stage.Choice && saved.Known("zeras") && saved.Known("dragon_win"),
                $"v1 {stage} through the final decision");
            saved.Decide("purification");
            while (saved.S.Stage == Stage.Story) saved.ReadPage(true);
            Check(saved.S.Stage == Stage.Finale && saved.HasMedallion, $"v1 {stage} reaches the homecoming");
        }
        Console.WriteLine("PASS 6 v1 saves, exact backups, reload, final decision and homecoming");
        var seen = new HashSet<string>();
        var foes = new HashSet<int>();
        var phases = new HashSet<int>();
        int fights = 0, defeats = 0, low = 1000, high = 0;
        for(uint n = 0; n < 100; n++)
        {
            uint seed = 700 + n * 24593;
            var a = Adventure.Begin(data, seed);
            for(int step = 0; a.S.Stage != Stage.Choice; step++)
            {
                Check(step < 1200, $"campaign stalled {seed} at {a.S.Stage}, level {a.S.Level}, {a.Area.Key}");
                if (a.S.Stage == Stage.Village)
                {
                    if (a.P.Town > 0 && !a.Known("guild_" + a.Town.Key))
                    {
                        int actions = a.S.Actions;
                        a.VisitPlace(false);
                        Check(a.Host(false).Town == a.P.Town && a.GuildRank.Length > 0 && a.S.Actions == actions, "local guild");
                        if (a.Town.Key == "capital")
                        {
                            a.VisitPlace(true);
                            Check(a.Host(true).Key == "king_ordwin" && a.Place(true).Lines.Length == 2 && a.Known("palace"),
                                "king and prince at the palace");
                        }
                    }
                    foreach (var line in a.Notes.Where(note => !a.Known(note.Id)))
                    {
                        a.ReadTown(line.Id);
                        Check(a.CurrentScene == line.Id && a.Scene.Lines.Length > 0, "local news");
                        a.ReadPage(true);
                    }
                }
                if (a.S.Stage == Stage.Battle)
                {
                    foes.Add(a.Battle.Monster);
                    if (a.Foe.Key == "netharion") phases.Add(a.Effects.Phase);
                    Check(a.Can(ChapterRoute.Turn(a)), $"valid move @{step}");
                }
                if (a.S.Stage == Stage.Report)
                {
                    fights++;
                    if (a.S.Report!.Outcome == Outcome.Defeat) defeats++;
                    if (n == 0)
                        Console.WriteLine($"{a.S.Visits:00} Lv{a.S.Level} {a.Area.Key} {data.Foes[a.S.Report.Monster].Key} {a.S.Report.Outcome} rounds={a.S.Report.Rounds}");
                }
                if (n < 3)
                {
                    a.Save(path);
                    var before = File.ReadAllText(path);
                    a = Adventure.Load(data, path);
                    a.Save(path);
                    Check(File.ReadAllText(path) == before, $"{seed} state {step} reload");
                }
                ChapterRoute.Step(a, (int)n % 2);
            }
            low = Math.Min(low, a.S.Visits);
            high = Math.Max(high, a.S.Visits);
            Check(a.P.Entered.Count == 11 && a.Known("level_19") && a.Known("dragon_win") && a.Known("mordred_win"), "full route");
            Check(a.P.Armor == 4 && a.P.HasBlade && a.Contact && a.Known("awaken_blade") && a.Known("contract") &&
                  a.P.Read.IndexOf("awaken_blade") < a.P.Read.IndexOf("contract"), "awakened blade before contract");
            Check(!a.GrowthRecaps().Any(), "no duplicate readings on normal route");
            for(int level = 3; level <= 19; level++) Check(a.Known("level_" + level), $"level {level} missing in {seed}");
            var final = (a.S.Gold, a.S.Wins, a.S.Experience, a.S.Seed);
            foreach (var end in data.World.Endings)
            {
                LegacyCases.Select(a, end);
                while (a.S.Stage == Stage.Story)
                {
                    if(n == 0) { a.Save(path); a = Adventure.Load(data, path); }
                    a.ReadPage();
                }
                Check(a.S.Stage == Stage.Finale && a.Ending.Key == end.Key && a.Known("end_" + end.Key), "ending " + end.Key);
                if (end.Key == "purification") Check(a.HasMedallion && a.Purified && a.Known("evermore"), "epilogue");
                a.ContinueAfterEnding();
                Check(final == (a.S.Gold, a.S.Wins, a.S.Experience, a.S.Seed), "no new rewards on ending review");
                if (a.P.Endings.Count < 3) a.RevisitEnding();
            }
            Check(a.P.Endings.Count == 6 && a.S.Stage == Stage.Village, "continue after finale");
            if (n == 0)
            {
                Revisit(a, "eastern_wilds", "scale");
                Revisit(a, "dragon_shrine", "tear");
                Check(a.Defeated("wild_guardian") && a.Defeated("ancient_dragon_golem") && a.Defeated("memory_of_selvator"),
                    "hidden boss guarantees");
                Check(a.Known("tear") && a.Known("scale"), "level-gated discoveries on revisit");
                LegacyCases.Secrets(a, path, foes, seen, check);
                Console.WriteLine("PASS secret areas revisited, 3 hidden bosses and 2 discoveries");
            }
            foreach (int town in a.TownOrder)
            {
                a.Travel(town);
                foreach (var note in a.Notes)
                {
                    a.ReadTown(note.Id);
                    if (note.Id == "outro_"+a.Town.Key)
                    {
                        Check(a.Pages[0].Body.Contains(a.Town.Name),"homecoming placeholder did not match town");
                        if (n==0)
                        {
                            a.Save(path);
                            a=Adventure.Load(data,path);
                            Check(a.CurrentScene==note.Id && a.Pages[0].Body.Contains(a.Town.Name),"reopen homecoming");
                        }
                    }
                    a.ReadPage(true);
                    Check(a.Known(note.Id),"missing bulletin history");
                }
            }
            Check(a.L.Events.Count == 60 && a.L.Events.First().Contains(a.Town.Name) && a.L.Events.Any(s => s.Contains("结局")),
                "recent dispatches and 60 entry cap");
            seen.UnionWith(a.P.Read.Where(data.World.Scenes.ContainsKey));
        }
        LegacyCases.Paths(data, path, seen, check);
        Check(phases.SetEquals([1,2,3]), "three dragon phases");
        Check(foes.Count == data.Foes.Length, "encounter coverage " + string.Join(",", Enumerable.Range(0, data.Foes.Length).Except(foes)));
        Check(seen.Count == data.World.Scenes.Count, "unseen story " + string.Join(",", data.World.Scenes.Keys.Except(seen)));
        Console.WriteLine($"PASS 100 full campaigns, {fights} fights, {defeats} losses, {low}-{high} trips, {foes.Count} enemies, {seen.Count} scenes, all endings");
    }
}
