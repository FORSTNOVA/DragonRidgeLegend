using DragonRidge;
using System.Text.Json.Nodes;

static class SiteCases
{
    public static void Verify(Chapter data,string path,Action<bool,string> check)
    {
        var a=Adventure.Begin(data,1499);
        a.ReadPage(true);
        var hill=a.Zone("lamp_hill");
        check(a.CanTravel(4) && a.CanGo(hill) && hill.Secret && hill.Art=="Plains" &&
            a.Map.Towns[4].Art=="Boulder" && a.Zone("mist_road").Town==4,"appended town and hidden area");
        a.Depart(hill.Key);
        a.ReadPage(true);
        check(a.Foe.Key=="shadow_slime","new keyed pool");
        while (a.S.Stage==Stage.Battle) a.Act(a.MustRecover ? Move.Recover : Move.Strike);
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.Cleared(hill) && a.HuntCount(a.Zone("woods"))==0 && a.P.Defeated.Count==1 &&
            a.Defeated("shadow_slime"),"victory applied only to the hill and global compendium");
        var draft=JsonNode.Parse(File.ReadAllText(path))!;
        draft["Path"]!["RegionalWins"]!["mist_road"]=draft["Path"]!["RegionalWins"]![hill.Key]!.DeepClone();
        File.WriteAllText(path+".bogus",draft.ToJsonString());
        bool rejected=false;
        try { Adventure.Load(data,path+".bogus"); }
        catch (InvalidDataException e) when (e.Message.Contains("mist_road")) { rejected=true; }
        check(rejected,"invalid regional kill attribution");
        var source=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!.DeepClone();
        source["currentTown"]="pinepost";
        source["storyState"]!["intro_shown"]=true;
        source["storyState"]!["_zoneClearedEnemies"]=JsonNode.Parse("""
            {"mist_road":["forest_boar"],"woods":["shadow_slime"]}
            """);
        File.WriteAllText(path+".post",new JsonObject {["slot"]=1,["data"]=source}.ToJsonString());
        a=OriginalSave.Open(data,path+".post").Game;
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.P.Town==4 && a.Known("travel_pinepost") && a.Known("visit_mist_road") &&
            a.Cleared(a.Zone("mist_road")) && !a.Cleared(hill) && a.HuntCount(a.Zone("woods"))==1,
            "imported location, shared enemies and restored local kills");

        var m=new TestMod(path+".sites");
        m.Use("TownConfig","ZoneConfig","TownNarrative","NpcConfig");
        const string place="""
            {"vale":{"key":"vale","name":"溪谷","desc":"村外的河谷。","minLevel":1,"order":6,"backgroundKey":"woods",
             "npcs":["npc_hans"],"services":["shop"],
             "zones":[{"key":"river","minLvl":1,"name":"河床","desc":"一条小河。","backgroundKey":"plains"}]}}
            """;
        const string route="""
            {"zone_river":{"key":"river","minLevel":1,"nameKey":"zone_name_woods","descKey":"zone_desc_woods",
             "tipKey":"zone_tip_woods","enemyPoolKey":"woods"},
             "zone_cavern":{"unlockDialogueKey":"dialogue_elder_quote_start"}}
            """;
        m.Table("TownConfig",place);
        m.Table("ZoneConfig",route);
        m.Table("NpcConfig","""{"npc_hans":{"location":"vale"}}""");
        m.Table("TownNarrative","""{"vale":[{"text":"河水涨了。<br>等到明天再出发。"}]}""");
        var shared=m.Load();
        a=Adventure.Begin(shared.Chapter,1499);
        a.ReadPage(true);
        a.Travel(4);
        a.ReadPage(true);
        check(a.Residents.Single().Key=="hans" && a.Notes.Length==1 &&
            a.EpisodeFor(a.Notes[0].Id).Lines.Length==2 && a.Zone("river").Roster().SequenceEqual(a.Zone("woods").Roster()),
            "relocated resident, new town bulletin and reused pool");
        check(a.EpisodeFor("visit_cavern").Lines.Length>data.World.Scenes["visit_cavern"].Lines.Length &&
            a.EpisodeFor("visit_cavern").Lines[^1]==data.World.Scenes["visit_cavern"].Lines[^1],"greeting retained story");
        foreach (var (bad,needle) in new (string,string)[]{
            (place.Replace("river","woods"),"Duplicate or reserved"),
            (place.Replace(",\"backgroundKey\":\"plains\"",""),"assets/images/zones/river.png"),
            (place.Replace("plains","icefields"),"Unknown backgroundKey"),
            (place.Replace("minLvl\":1","minLvl\":2"),"level disagrees"),
            (place.Replace("river","brook"),"Missing TownConfig zone")})
        {
            m.Table("TownConfig",bad);
            m.Reject(needle,check);
        }
        m.Table("TownConfig",place);
        m.Table("ZoneConfig",route.Replace("\"woods\"","\"nowhere\""));
        m.Reject("Unknown pool",check);
        m.Table("ZoneConfig",route.Replace("\"woods\"","\"cavern\""));
        m.Reject("changes required encounters",check);
        m.Table("ZoneConfig",route.Replace("dialogue_elder_quote_start","nonexistent"));
        m.Reject("Unknown localization key",check);
        Console.WriteLine("PASS added town, local NPC, bulletin, hidden and custom routes, shared pools, regional wins and import");
    }
}
