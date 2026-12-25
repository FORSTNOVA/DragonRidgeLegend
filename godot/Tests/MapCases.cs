using DragonRidge;
using System.Text.Json.Nodes;

static class MapCases
{
    public static void Verify(Chapter data,string path,Action<bool,string> check)
    {
        var a=Adventure.Begin(data,1499);
        check(a.TownOrder.SequenceEqual([1,0,2,3,4]) && !a.CanTravel(1) && a.TownInfo(1).Description.Contains("前哨") &&
            a.TownInfo(1).Services.Contains("guild"),"order, location, facilities and locked town");
        a.ReadPage(true);
        check(a.CanTravel(1) && !a.Unlock(a.Zone("boulder_mines")),"story unlock kept zone conditions");
        a.Travel(1);
        a.Save(path);
        a=Adventure.Load(data,path);
        a.ReadPage(true);
        check(a.P.Town==1 && a.Town.Key=="boulder" && a.Flag("boulder_town_unlocked"),"non-original order, saved original index");
        a.S.Level=4;
        var hidden=a.Zone("eastern_wilds");
        check(!a.CanGo(hidden) && a.TravelNote(hidden).Contains("艾琳娜"),"special area blocked with mod message");
        a.P.Read.Add("elena");
        check(a.CanGo(hidden),"alternate area flag");
        var m=new TestMod(path+".map");
        m.Use("TownConfig");
        m.Table("TownConfig","""
            {"boulder":{"minLevel":10,"unlockFlag":""},
            "capital":{"order":1,"services":[]},
            "ashford":{"hiddenZones":[{"requireFlag":""}]}}
            """);
        var c=Adventure.Begin(m.Load().Chapter,1499);
        c.ReadPage(true);
        c.S.Level=6;
        check(!c.CanTravel(1) && !c.CanGo(c.Zone("boulder_mines")) && c.CanGo(c.Zone("eastern_wilds")) &&
            c.TownInfo(3).Services.Length==0 && c.TownOrder.SequenceEqual([0,3,1,2]),"disabled flag, locked parent and stable order");
        var source=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!.DeepClone();
        source["storyState"]!["capital_unlocked"]=true;
        File.WriteAllText(path+".passport",new JsonObject {["slot"]=1,["data"]=source}.ToJsonString());
        var imported=OriginalSave.Open(data,path+".passport").Game;
        check(imported.CanTravel(3) && imported.S.Level<15,"pre-unlocked town in original save");
        foreach (var (bad,needle) in new (string,string)[]{
            ("""{"boulder":{"order":0}}""","order"),
            ("""{"ashford":{"services":["inn","inn"]}}""","Duplicate service"),
            ("""{"capital":{"services":["arena"]}}""","Unknown town service"),
            ("""{"capital":{"unlockFlag":"fake_flag"}}""","Unknown story flag"),
            ("""{"ashford":{"hiddenZones":[{"requireFlag":"fake_flag"}]}}""","Unknown story flag")})
        {
            m.Table("TownConfig",bad);
            m.Reject(needle,check);
        }
        Console.WriteLine("PASS alternate travel order, early story flags, hidden areas, imported town unlock and data validation");
    }
}
