using DragonRidge;
using System.Text.Json.Nodes;

static class TransferCases
{
    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        var samples=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))!.AsArray();
        var dir=Directory.CreateDirectory(path+".transfer").FullName;
        string saves=Directory.CreateDirectory(Path.Combine(dir,"Saves","Slot_2")).FullName;
        string global=Directory.CreateDirectory(Path.Combine(dir,"Global")).FullName;
        string file=Path.Combine(saves,"save.json"), manual=Path.Combine(dir,"journey.slot1.json");
        string awards=Path.Combine(global,"achievements.json"), web=Path.Combine(dir,"export.json");
        const string account="""{"achieve_rich":{"earned":true},"achieve_survivor":{"earned":false}}""";
        File.WriteAllText(awards,account);
        var book = new RecordBook();
        void Reject(string source, string field)
        {
            string original = File.ReadAllText(manual);
            File.WriteAllText(web,source);
            try { OriginalSave.Open(data,web); }
            catch (InvalidDataException e)
            {
                check(e.Message.Contains(field,StringComparison.OrdinalIgnoreCase),$"no {field} in {e.Message}");
                check(original==File.ReadAllText(manual),"failed preview cannot affect current slot");
                return;
            }
            throw new Exception("Expected invalid original save "+field);
        }

        for (int i=0;i<samples.Count;i++)
        {
            string json=samples[i]!.ToJsonString();
            File.WriteAllText(file,json);
            var transfer=OriginalSave.Open(data,file);
            check(transfer.Source=="Electron" && transfer.Notes.Length>5,"desktop preview and notes");
            var before=transfer.Game;
            check(before.L.Classic && before.S.Original!.Awards.SequenceEqual(["rich"]),"imported difficulty and account");
            check(before.S.Fight==null && before.P.Effects.Timers.Count==0 && before.S.Visits==0,"no fabricated encounter or timers");
            check(before.L.Events.All(e=>!e.Contains("<span")),"display text only");
            before.Save(manual,true);
            var a=Adventure.Load(data,manual);
            check(a.S.Original!.Minutes==samples[i]!["playTime"]!.GetValue<int>() && a.L.Run==before.L.Run,"import metadata");
            check(Directory.GetFiles(dir,"*.bak").Length==i,"one backup per overwrite");
            switch(i)
            {
                case 0:
                    check(a.S.Stage==Stage.Opening && a.S.Level==1 && a.S.Health==50 && !a.HasTraveled,"opening save");
                    break;
                case 1:
                    check(a.S.Level==4 && a.S.Experience==27 && a.S.Health==32 && a.S.Gold==375 &&
                        a.S.Potions==4 && a.P.Armor==2 && a.BladeEquipped && a.S.Strength==24.5 &&
                        a.WeekNumber==4 && a.G.Passed.SetEquals(["D"]) && a.G.Blessings==2 &&
                        a.Cleared(a.Zone("woods")) && a.HasTraveled && a.L.Kills==14,"forest, equipment, training");
                    check(book.Capture(a) && book.Kills==14,"first imported checkpoint");
                    break;
                case 2:
                    check(a.Town.Key=="luminara" && a.Contact && a.L.Fragments==3 && a.HasScale &&
                        a.S.Actions==4 && a.G.Patience==2 && a.G.CombatScore==6 && a.G.MagicScore==9 &&
                        a.G.Passed.SetEquals(["D","C"]) && a.G.Bonds["elena"] is { Affection:53,Closeness:23,Weekly:1 } &&
                        a.G.Lineup.ContainsKey("elena") && a.G.Talents.SetEquals(["str_t1_sword_mastery"]) &&
                        a.Defeated("dark_mage") && a.Defeated("shadow_whelp") && a.L.Choices["way_vow"]==0,
                        "contract, party, talent, weekly counters and decisions");
                    check(book.Capture(a) && book.Earned.Contains("rich") && book.Kills==47,"merge on load without adding overlapping kills");
                    foreach (string store in new[]{"IndexedDB","localStorage"})
                    {
                        var record = new JsonObject {["data"]=samples[i]!.DeepClone(),["timestamp"]=123,
                            ["achievements"]=JsonNode.Parse(account)};
                        if (store=="IndexedDB") record.Add("slot",2);
                        File.WriteAllText(web,record.ToJsonString());
                        var again=OriginalSave.Open(data,web);
                        check(again.Source==store && !book.Capture(again.Game) && book.Kills==47,"no repeated kills "+store);
                    }
                    a.L.Kills+=2;
                    check(book.Capture(a) && book.Kills==49 && book.ImportedKills==47,"continue after import");
                    book.Save(path);
                    book=RecordBook.Load(path,data);
                    check(!book.Capture(a) && book.Kills==49,"imported collection persisted");
                    break;
                case 3 or 4:
                    check(a.S.Stage==Stage.Finale && a.Purified && !a.Joined("elena") &&
                        a.L.Kills==100 && a.Defeated("netharion") && a.Town.Key=="capital","ending and latest dismissal");
                    check(a.S.Level==(i==3?20:22) && a.MaxHealth==samples[i]!["hero"]!["maxHp"]!.GetValue<int>() &&
                        a.S.Health==a.MaxHealth && a.Greeting("hans").Length>0 && a.NewPlus(5).L.Cycle==2,"post-story growth and new game plus");
                    break;
            }
            for (int step=0; step<2000 && a.S.Stage!=Stage.Finale;step++)
            {
                if (a.S.Stage==Stage.Choice) a.Decide("purification");
                else ChapterRoute.Step(a,0);
                if (step%23==0)
                {
                    a.Save(path);
                    a=Adventure.Load(data,path);
                }
            }
            check(a.S.Stage==Stage.Finale,$"continue imported slot {i} to finale");
            check(File.ReadAllText(file)==json && File.ReadAllText(awards)==account,"source and global file intact");
        }

        var draft = samples[2]!.DeepClone();
        draft["party"]=JsonNode.Parse("""[{"key":"lina","row":"back"}]""");
        draft["storyState"]!["forest_cleared"]=JsonNode.Parse("""["暗影野猪"]""");
        draft["storyState"]!.AsObject().Remove("_zoneClearedEnemies");
        string backup=Path.Combine(dir,"save.json.bak");
        File.WriteAllText(backup,draft.ToJsonString());
        var partial=OriginalSave.Open(data,backup).Game;
        check(partial.Joined("lina") && !partial.Joined("elena") && partial.S.Original!.Awards.Length==0 &&
            !partial.Cleared(partial.Zone("woods")) && partial.Defeated("forest_boar"),"explicit party, list flags and portable backup");
        var pending=samples[3]!.DeepClone();
        pending["storyState"]!["final_purify"]=false;
        File.WriteAllText(web,pending.ToJsonString());
        check(OriginalSave.Open(data,web).Game.S.Stage==Stage.Choice,"pending ending decision");

        Reject("""{"data":null}""","data");
        Reject("""{"hero":{},"hero":{}}""","Invalid JSON");
        Reject(File.ReadAllText(manual),"hero");
        foreach (var (field,value) in new (string,JsonNode?)[]{("level",-1),("hp",0),("xp",1000000),
            ("potions",-5),("weaponKey","weapon_missing"),("armorKey",true),("row","middle"),("stats",null)})
        {
            var bad=samples[1]!.DeepClone();
            bad["hero"]![field]=value;
            Reject(bad.ToJsonString(),field);
        }
        draft["currentTown"]="lost";
        Reject(draft.ToJsonString(),"currentTown");
        var flags=samples[3]!.DeepClone();
        flags["storyState"]!["final_absorb"]=true;
        Reject(flags.ToJsonString(),"final");
        File.Delete(file);
        Directory.Delete(saves);
        Directory.Delete(Path.Combine(dir,"Saves"));
        File.Delete(awards);
        Directory.Delete(global);
        foreach (string output in Directory.EnumerateFiles(dir)) File.Delete(output);
        Directory.Delete(dir);
        Console.WriteLine("PASS 5 Electron saves to finale, web stores, account, native backups, post-curve, damaged inputs");
    }
}
