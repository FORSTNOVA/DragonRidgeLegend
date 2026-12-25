using DragonRidge;
using System.Text.Json.Nodes;

static class ActionCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".actions");
        m.Use("Story_Prophecy","TownConfig","TownNarrative","NpcDialogue","CalendarEvents","Scenario_Dream");
        const string scene="""
            {"story_prologue":{"nodes":{
              "node_intro":{"next":"torch"},
              "torch":{"type":"action","action":"set_flag|lit|set_quest|quest_peak_start","next":"recruit"},
              "recruit":{"type":"action","action":"give_item|weapon_iron_sword|achieve|ten_kills","next":"node_intro_2"},
              "node_town_start":{"action":"set_flag|intro_shown|set_quest|quest_prologue|unlock_zone|woods|unlock_zone|eastern_wilds"}
            }}}
            """;
        m.Table("Story_Prophecy",scene);
        m.Table("TownConfig","""
            {"boulder":{"unlockFlag":"lit"},
             "ashford":{"hiddenZones":[{"requireFlag":"zone_eastern_wilds_unlocked"}]}}
            """);
        m.Table("TownNarrative","""
            {"ashford":[{"text":"夜里也能看清路了。","requireFlags":["lit"]},
                {"text":"脚下的石头开始发亮。","requireFlags":["eastern_wilds_entered"]},
                {"text":"路边的足迹消失了。","requireFlags":["eastern_wilds_cleared"]}]}
            """);
        m.Table("NpcDialogue","""{"npc_talk_hans":{"conditionalDialogues":{"lit":"dialogue_elder_default"}}}""");
        m.Table("Scenario_Dream","""{"scenario_dream":{"triggerCondition":"flag|lit|not_flag|met_hans"}}""");
        m.Table("CalendarEvents","""{"event_birthday":{"conditionFlag":"lit"}}""");
        var data=m.Load().Chapter;
        var a=Adventure.Begin(data,700);
        check(!a.Flag("lit") && !a.CanTravel(1) && a.Notes.Length==0,"action not yet reached");
        a.ReadPage();
        a.Save(path);
        a=Adventure.Load(data,path);
        var book=new RecordBook();
        book.Capture(a);
        check(a.S.Page==1 && a.Flag("lit") && a.CanTravel(1) && a.Notes.Length==1 &&
            a.WeaponTier==2 && a.P.Story.Awards.Count==1 && book.Earned.Contains("ten_kills") &&
            !a.Flag("zone_eastern_wilds_unlocked") && data.Extra.Scenarios["dream"].Permits(a),
            "two actions on the same page, chapter gates, item, achievement and reload");
        a.ReadPage(true);
        var skip=Adventure.Begin(data,700);
        skip.ReadPage(true);
        check(a.P.Story.Flags.SetEquals(skip.P.Story.Flags) && a.P.Story.Awards.SetEquals(skip.P.Story.Awards) &&
            a.L.Events.SequenceEqual(skip.L.Events) && a.L.Events.Count==1 && a.WeaponName==skip.WeaponName &&
            a.QuestPages()[a.CurrentQuest].Name==a.Map.Quests.Single(q=>q.Key=="quest_peak_start").Name &&
            a.Flag("zone_eastern_wilds_unlocked") && !a.Unlock(a.Zone("eastern_wilds")),
            "skip and resume each grant once, respect zone level, update journal");
        a.S.Level=4;
        check(a.Unlock(a.Zone("eastern_wilds")),"action flag opens zone above minimum level");
        a.Talk("hans","hans_chat");
        check(a.Flag("met_hans") && !data.Extra.Scenarios["dream"].Permits(a),"custom NPC gate after talk");
        a.Depart("eastern_wilds");
        check(a.Notes.Length==2 && a.Flag("eastern_wilds_entered"),"region flags resolve at runtime");

        var source=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!.DeepClone();
        source["storyState"]!["lit"]=true;
        source["storyState"]!["intro_shown"]=true;
        source["storyState"]!["met_isabel"]=true;
        File.WriteAllText(path+".lit",new JsonObject {["slot"]=1,["data"]=source}.ToJsonString());
        var migrated=OriginalSave.Open(data,path+".lit").Game;
        migrated.Save(path);
        migrated=Adventure.Load(data,path);
        check(migrated.Flag("lit") && migrated.Flag("met_isabel") && migrated.CanTravel(1) &&
            migrated.WeaponTier==0 && !migrated.Flag("zone_eastern_wilds_unlocked"),"import only earned flags without replay");
        var corrupt=JsonNode.Parse(File.ReadAllText(path))!;
        corrupt["Path"]!["Story"]!["Awards"]!.AsArray().Add("first_boss");
        File.WriteAllText(path+".bogus",corrupt.ToJsonString());
        bool rejected=false;
        try { Adventure.Load(data,path+".bogus"); }
        catch (InvalidDataException e) when (e.Message.Contains("story actions")) { rejected=true; }
        check(rejected,"forged story awards");
        m.Use("Story_Prophecy");
        foreach (string bad in new[]{"set_quest|nope","achieve|nope","give_item|nope","unlock_zone|nope",
            "run_script|secret","set_flag|intro_shown","set_flag|bad value","set_flag"})
        {
            m.Table("Story_Prophecy",scene.Replace("set_flag|lit|set_quest|quest_peak_start",bad));
            m.Reject(bad=="set_flag" ? "action pairs" : bad=="set_flag|intro_shown" ? "Reserved" : "story action",check);
        }
        m.Table("Story_Prophecy",scene.Replace("\"nodes\":","\"startNode\":\"torch\",\"nodes\":"));
        m.Reject("readable page",check);
        Console.WriteLine("PASS declarative actions, flags across tables, quest, weapon, award, skip, save, transfer and rejection");
    }
}
