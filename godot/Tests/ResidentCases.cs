using DragonRidge;
using System.Text.Json.Nodes;

static class ResidentCases
{
    public static void Verify(Chapter data,string path,Action<bool,string> check)
    {
        var a=Adventure.Begin(data,1499);
        a.ReadPage(true);
        check(a.Residents.Length==11 && a.Residents[^2].Key=="iris" && a.ResidentAge("iris")=="29 岁" &&
            a.ResidentRole("iris")=="scout","admitted both new villagers");
        var chat=data.Conversations.Single(c=>c.Key=="iris");
        check(a.Greeting("iris").Contains("脚印") && a.NewsFrom(chat).Contains("出师"),"villager greeting and level");
        a.P.Entered.Add("woods");
        check(a.NewsFrom(chat).Contains("暗影"),"new NPC dialogue follows forest flag");
        foreach (var (points,scene,text) in new[]{(18,"first_iris","地图"),(48,"trust_iris","足迹")})
        {
            a.Relation("iris").Affection=points;
            a.Relation("iris").Talked=false;
            a.Talk("iris","gen_chat");
            check(a.CurrentScene==scene && a.Pages.Length==2 && a.Pages[1].Body.Contains(text) && a.NewsFrom(chat).Contains(text),
                "mod resident relationship cutscene "+scene);
            a.Save(path);
            a=Adventure.Load(data,path);
            a.ReadPage(true);
            check(a.Known(scene) && a.Relation("iris").Talked,"completed relationship event after reload");
        }
        var baseSave=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!;
        baseSave["npcRelations"]!["npc_iris"]=JsonNode.Parse("""
            {"affection":50,"affinity":1.5,"unlockedEvents":["event_first_memory","event_confession"],
             "romanceUnlocked":false,"lastInteractWeek":0,"meetCount":2}
            """);
        var source=new JsonObject { ["slot"]=2,["data"]=baseSave.DeepClone(),
            ["achievements"]=JsonNode.Parse("""{"achieve_rank_patrol":{"earned":true}}""") };
        File.WriteAllText(path+".visitors",source.ToJsonString());
        var imported=OriginalSave.Open(data,path+".visitors").Game;
        imported.Save(path);
        imported=Adventure.Load(data,path);
        var book=new RecordBook();
        book.Capture(imported);
        check(imported.Relation("iris") is { Affection:50,Closeness:15 } && imported.Known("first_iris") &&
            imported.Known("trust_iris") && book.Earned.Contains("rank_patrol"),"original mod NPC history and achievement account imported");
        var m=new TestMod(path+".roster");
        m.Use("NpcDialogue","TownConfig","NpcConfig");
        m.Table("TownConfig","""{"ashford":{"npcs":["npc_old_tom","npc_hans"]}}""");
        m.Table("NpcConfig","""{"npc_hans":{"weight":"100","portraitKey":"portrait_mia","age":"unknown"}}""");
        m.Table("NpcDialogue","""{"npc_talk_hans":{"conditionalDialogues":{"intro_shown":"dialogue_elder_default"}}}""");
        var sample=Adventure.Begin(m.Load().Chapter,1499);
        sample.ReadPage(true);
        check(sample.Residents.Select(n=>n.Key).SequenceEqual(["old_tom","hans"]) && sample.ResidentAge("hans")=="年龄不详" &&
            sample.Residents[1].Frame==3 && sample.NewsFrom(sample.Data.Conversations.Single(c=>c.Key=="hans"))==
            sample.Data.Conversations.Single(c=>c.Key=="elder_allen").Lines["default"],"new condition, resident order, portrait and age");
        m.Table("TownConfig","""{"ashford":{"npcs":["npc_elena"]}}""");
        m.Reject("misplaced",check);
        m.Use("NpcDialogue");
        m.Table("NpcDialogue","""{"talk":{"npcKey":"npc_stranger","defaultTextKey":"dialogue_elder_default"}}""");
        m.Reject("Unknown resident",check);
        m.Table("NpcDialogue","""{"npc_talk_hans":{"conditionalDialogues":{"ghost_key":"dialogue_elder_default"}}}""");
        m.Reject("ghost_key",check);
        m.Use("NpcConfig");
        m.Table("NpcConfig","""{"npc_jane":{"key":"jane","nameKey":"npc_name_hans","titleKey":"npc_title_hans","age":"30","role":"guide","weight":50,"location":"ashford","portraitKey":"portrait_hans"}}""");
        m.Reject("Missing NpcDialogue",check);
        m.Table("NpcConfig","""{"npc_hans":{"portraitKey":"portrait_absent"}}""");
        m.Reject("portrait_absent",check);
        m.Table("NpcConfig","""{"npc_hans":{"age":"abc"}}""");
        m.Reject("age",check);
        Console.WriteLine("PASS mod residents, dialogue gates, relationship scenes, NPC lists and original modded save import");
    }
}
