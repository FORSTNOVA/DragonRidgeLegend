using DragonRidge;
using System.Text.Json;
using System.Text.Json.Nodes;

static class SaveBoundary
{
    public static void Verify(Chapter data, string file, Action<bool,string> check)
    {
        var run = Adventure.Begin(data, 700);
        run.ReadPage(true);
        run.Depart();
        run.ReadPage(true);
        run.Save(file);
        string baseline = File.ReadAllText(file);
        void Reject(Action<JsonObject> damage, string name)
        {
            var save = JsonNode.Parse(baseline)!.AsObject();
            damage(save);
            string altered = save.ToJsonString();
            File.WriteAllText(file, altered);
            try { Adventure.Load(data,file); }
            catch (Exception error) when (error is InvalidDataException or JsonException)
            {
                check(error.Message.Length > 0 && File.ReadAllText(file) == altered, "explicit failure, retained bytes " + name);
                return;
            }
            throw new Exception("Accepted corrupt save " + name);
        }

        Reject(s => s["Version"] = 5,"unsupported version");
        Reject(s => s["Level"] = 0,"zero level");
        Reject(s => s["Path"]!["Read"] = new JsonArray((JsonNode?)null),"null scene");
        Reject(s => s["Path"]!["Queue"] = new JsonArray("way_unknown"),"unrecognized path");
        Reject(s => s["Path"]!["Defeated"] = new JsonArray(-1),"negative foe");
        Reject(s => s["Path"]!["Effects"]!["Timers"]!["Strike"] = 2,"non-skill timer");
        Reject(s => s["Fight"]!["Intent"] = "Chaos","dragon move in forest");
        Reject(s => s["Fight"]!["Intent"] = "Frenzy","Mordred move in forest");
        Reject(s => s["Fight"]!["Intent"] = "Poison","unavailable poison");
        Reject(s => s["Legacy"]!["Contract"] = true,"orphaned contract");
        Reject(s => s["Legacy"]!["Choices"]!["way_warning"] = 9,"invalid crossroads");
        Reject(s => s["Legacy"]!["Dragon"]!["Marks"]!["hero"] = null,"bad erosion stack");
        Reject(s => s["Legacy"]!["Events"] = new JsonArray(new string('x',601)),"overlong log entry");
        Reject(s => s["Legacy"]!["Turns"] = new JsonArray("extra turn"),"turn count");
        Reject(s => s["Legacy"]!["Collected"] = new JsonArray("first_boss"),"permanent title as a consumable");
        Console.WriteLine("PASS 15 corrupt saves rejected without replacement");

        // Ignore the cave hint until the first visit to the ruins. All progress
        // uses legal player commands, including the trip back to the cave.
        run = Adventure.Begin(data,700);
        void Prepare()
        {
            for (int i=0; i<900; i++)
            {
                if (run.S.Stage == Stage.Village && run.NeedsAwakening && ChapterRoute.Job(run) == "Explore")
                {
                    if (run.S.Level >= 12) return;
                    run.Depart(run.S.Level < 10 ? "boulder_pass" : "luminara_plains");
                }
                else ChapterRoute.Step(run,0);
            }
            throw new InvalidOperationException("Could not prepare for the ruins.");
        }
        Prepare();
        run.Depart("luminara_ruins");
        Prepare();
        check(run.P.Entered.Contains("luminara_ruins") && !run.Contact && !run.Unlock(run.Zone("dragon_shrine")) &&
            run.JoinReason("silverwing") != "" && run.Guide.Contains("洞窟"), "ruins alone do not grant a pact");
        run.Depart("cavern");
        for (int i=0; i<100 && !(run.S.Stage==Stage.Village && ChapterRoute.Job(run)=="Explore"); i++)
            ChapterRoute.Step(run,0);
        check(run.Known("awaken_blade") && !run.Contact,"awakening is not retroactive");
        run.Save(file);
        run = Adventure.Load(data,file);
        run.Depart("luminara_ruins");
        check(run.Contact && run.JoinReason("silverwing") == "请先返回城镇" && run.P.Queue.Contains("contract"),
            "revisit the ruins to sign the pact");
        for (int i=0; i<100 && run.S.Stage != Stage.Village; i++) ChapterRoute.Step(run,0);
        check(run.Known("contract") && run.JoinReason("silverwing") == "", "silverwing after signing the pact");
        Console.WriteLine("PASS ruins before awakening, cave, reload, second visit and Silverwing");
    }
}
