using DragonRidge;
using System.Text.Json.Nodes;

static class QuestCases
{
    public static void Verify(Chapter sample,string path,Action<bool,string> check)
    {
        var patrol=Adventure.Begin(sample,1499);
        patrol.ReadPage(true);
        var pages=patrol.QuestPages();
        var first=pages[patrol.CurrentQuest];
        check(first.Name=="林中追迹" && first.Active && pages[first.Next].Name=="森林的试炼" &&
            patrol.Notes.Length==5 && patrol.Notes[0].Id=="ashford_rumor_1","conditional order and mod quest");
        patrol.Travel(1);
        patrol.ReadPage(true);
        patrol.Travel(0);
        check(patrol.Notes.Length==6 && patrol.Notes[0].Id=="ashford_rumor_0","travel unlock reveals leading notice");
        var source=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!.DeepClone();
        source["currentQuest"]=JsonNode.Parse("""{"name":"原来的信","desc":"去<b>北边</b>取信。"}""");
        File.WriteAllText(path+".letter",new JsonObject {["slot"]=1,["data"]=source}.ToJsonString());
        var imported=OriginalSave.Open(sample,path+".letter").Game;
        imported.Save(path);
        var prior=Adventure.Load(sample,path).QuestPages()[^1];
        check(prior.Name=="原来的信" && prior.Brief=="去北边取信。" && !prior.Active,"historic objective kept apart from live goal");
        var task=sample.Extra.Requests.Single(q=>q.Key=="quest_post");
        source["currentQuest"]=new JsonObject { ["name"]=task.Name,["desc"]=task.Brief };
        File.WriteAllText(path+".task",new JsonObject {["slot"]=1,["data"]=source.DeepClone()}.ToJsonString());
        var transfer=OriginalSave.Open(sample,path+".task").Game;
        transfer.Save(path);
        transfer=Adventure.Load(sample,path);
        check(transfer.P.Story.Quest=="quest_post" && transfer.QuestPages()[transfer.CurrentQuest].Name==task.Name &&
            !transfer.Flag("post_lit"),"exact mod quest imported without replaying actions");
        var m=new TestMod(path+".quest-cases");
        m.Use("LevelNarrative","QuestConfig","LocalText_zh-CN","TownNarrative");
        m.Table("LocalText_zh-CN","""{"q_last":{"zh-CN":"最后一课"},"tip_last":{"zh-CN":"返回村庄。"}}""");
        m.Table("QuestConfig","""
            {"quest_last":{"questKey":"quest_last","nameKey":"q_last","descKey":"tip_last","nextQuest":"quest_game_completed"},
             "quest_forest_start":{"nextQuest":"quest_last"}}
            """);
        m.Table("TownNarrative","""
            {"ashford":[{},{"minLevel":2,"requireFlags":["intro_shown"]},{},{},{}],
             "capital":[{"minLevel":2,"text":"谁看见了月亮？"}],"_global_completed":"我回到{townName}。"}
            """);
        m.Table("LevelNarrative","""{"20":{"text":"风起。<br>天亮。","quest":"quest_last"}}""");
        var data=m.Load().Chapter;
        var a=Adventure.Begin(data with {Hero=data.Hero with { Level=19 }},40);
        a.ReadPage(true);
        check(a.Notes.Any(n=>n.Id=="ashford_rumor_1") && data.World.Towns[3].Notes.Length==1 &&
            !a.Map.Scenes.ContainsKey("capital_rumor_2") &&
            a.Map.Scenes["outro_boulder"].Lines.Single().Body=="我回到磐石镇。","notice replacements, flags and per-town template");
        a.DeveloperCommand("level 20");
        check(a.CurrentScene=="level_20" && a.Pages.Length==2 &&
            a.QuestPages()[a.CurrentQuest].Name=="最后一课","extra level and objective");
        a.ReadPage();
        a.Save(path);
        var restored=Adventure.Load(a.Data,path);
        check(restored.Pages[restored.S.Page].Body=="天亮。","new level save");
        m.Use("TownNarrative");
        foreach (var (patch,needle) in new (string,string)[]{
            ("""{"ashford":[{"text":"新讯","requireFlags":["nonexistent"]}]}""","Unknown story flag"),
            ("""{"ashford":[{"text":"新讯","requireFlags":["met_elena","met_elena"]}]}""","Duplicate flag"),
            ("""{"boulder":[{"text":"传闻","minLevel":"-1"}]}""","minLevel"),
            ("""{"luminara":[{"text":"<br>"}]}""","Empty narrative")})
        {
            m.Table("TownNarrative",patch);
            m.Reject(needle,check);
        }
        m.Use("QuestConfig");
        m.Table("QuestConfig","""{"quest_forest_start":{"nextQuest":"quest_prologue"}}""");
        m.Reject("Quest cycle",check);
        m.Table("QuestConfig","""{"quest_forest_start":{"nextQuest":"no_such_quest"}}""");
        m.Reject("Unknown quest",check);
        m.Use("LevelNarrative");
        m.Table("LevelNarrative","""{"21":{"text":"新章"}}""");
        m.Reject("configured range",check);
        Console.WriteLine("PASS quest ledger, imported objective, custom level and per-town closing notices");
    }
}
