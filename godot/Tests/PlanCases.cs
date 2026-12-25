using DragonRidge;
using System.Text.Json.Nodes;

static class PlanCases
{
    public static void Verify(Chapter data,string path,Action<bool,string> check)
    {
        Plan Get(string name) => data.Extra.Plans.Single(p=>p.Id=="act_"+name);
        var a=Adventure.Begin(data,1499);
        a.ReadPage(true);
        var watch=Get("work_watch");
        var stars=Get("social_stars");
        check(a.PlanReason(watch).Contains("第 2 周") && a.PlanReason(Get("work_lantern")).Contains("敏捷") &&
            a.PlanReason(Get("work_ferry")).Contains("夏季") && a.PlanReason(Get("work_courier")).Contains("4 级") &&
            a.PlanReason(stars).Contains("好感"),"week, stat, season, resident and level gates");
        bool locked=false;
        try { a.Perform(watch); }
        catch (InvalidOperationException e) when (e.Message == "第 2 周开放") { locked=true; }
        check(locked && a.S.Gold==30 && a.S.Actions==10 && a.Patience==3,"rejected plan consumed resources");
        a.S.Mood=50;
        a.S.Actions=5;
        a.Perform(Get("work_tracks"));
        check(a.S.Gold==46 && a.Stat(4)==5.6 && a.S.Actions==4 && a.Patience==3,"original job costs and gains");
        a.Perform(Get("study_trails"));
        check(a.S.Gold==41 && a.Stat(3)==6.2 && a.G.Scores["trails"]==5 && a.S.Fatigue==1,"original course and score");
        a.Relation("iris").Affection=50;
        a.Perform(stars);
        check(a.Relation("iris") is {Affection:54,Closeness:2,Weekly:1} && a.Patience==2,"original outing");
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.G.Scores["trails"]==5 && a.Patience==2 && a.Relation("iris").Weekly==1,"plan gains survived save");
        while (a.S.Stage==Stage.Story) a.ReadPage(true);
        a.Perform(stars);
        while (a.S.Stage==Stage.Story) a.ReadPage(true);
        check(a.PlanReason(stars).Contains("两次"),"weekly interaction limit");
        a.Do(Errand.NextWeek);
        if (a.Choosing) a.ChooseWeek(0);
        a.LeaveWeek();
        while (a.S.Stage==Stage.Story) a.ReadPage(true);
        check(a.PlanReason(watch)=="" && a.PlanReason(stars)=="" && a.Patience==3,"weekly reset and unlock");
        a.Save(path);
        var copy=Adventure.Load(data,path);
        int gold=a.S.Gold;
        a.Perform(watch);
        copy.Perform(watch);
        check(a.S.Gold-gold is >=16 and <=32 && a.S.Gold==copy.S.Gold && a.Stat(5)>5 && a.Stat(5)==copy.Stat(5)
            && a.S.Seed==copy.S.Seed,"range rewards deterministic across reload");
        var payload=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!.DeepClone();
        payload["scheduleState"]!["courseScores"]!["trails"]=35;
        File.WriteAllText(path+".trainee",new JsonObject {["slot"]=2,["data"]=payload}.ToJsonString());
        check(OriginalSave.Open(data,path+".trainee").Game.G.Scores["trails"]==35,"imported course scores");

        var m=new TestMod(path+".tasks");
        m.Use("ActivityConfig","LocalText_zh-CN");
        m.Table("LocalText_zh-CN","""{"act_watch":{"zh-CN":"观星"},"tip_watch":{"zh-CN":"仰望星空。"}}""");
        m.Table("ActivityConfig","""
            {"act_work_blacksmith":{"requirements":{"minStats":{"STR":9}}},
             "act_study_combat":{"requirements":{"season":"autumn"}},
             "act_rest_inn":{"requirements":{"minTotalWeeks":5}},
             "act_explore_woods":{"requirements":{"minLevel":2}},
             "act_shop_potion":{"requirements":{"minStats":{"INT":10}}},
             "watch":{"category":"rest","nameKey":"act_watch","descKey":"tip_watch","costAP":2,"costGold":3,
                "rewards":{"xp":"44","hp":"full","mood":"-25","fatigue":-10}},
             "gear":{"category":"shop","name":"武具","description":"选择护甲。","costAP":0,"uiAction":"showShop","shopCategory":"armor"},
             "bag":{"category":"shop","name":"背包","description":"查看装备。","uiAction":"showEquipment"},
             "medicine":{"category":"shop","name":"买药","description":"购买药水。","uiAction":"buyPotion"}}
            """);
        var b=Adventure.Begin(m.Load().Chapter,140);
        b.ReadPage(true);
        check(!b.Can(Errand.Smith) && !b.Can(Errand.Study) && !b.Can(Errand.Inn) && !b.CanGo(b.Area) &&
            b.TravelNote(b.Area).Contains("2 级") && !b.CanVisit(b.Data.Extra.Store.Single(p=>p.Shelf=="potion")),
            "existing task gates used in every entry point");
        var rest=b.Data.Extra.Plans.Single(p=>p.Id=="watch");
        check(rest.Name=="观星" && rest.Text=="仰望星空。" && b.Data.Extra.Plans.Where(p=>p.Group==4).Select(p=>p.Open)
            .SequenceEqual(["Armors","showEquipment","buyPotion"]),"localized activity, shop and equipment");
        b.S.Health=1;
        b.S.Fatigue=15;
        b.Perform(rest);
        check(b.S.Level==2 && b.S.Experience==2 && b.S.Health==b.MaxHealth && b.S.Stage==Stage.Growth &&
            b.S.Gold==27 && b.S.Fatigue==5 && b.S.Mood==75,"mood applied before activity changes, promotion and healing");
        b.Save(path);
        check(Adventure.Load(b.Data,path).S.Stage==Stage.Growth,"rest promotion saved");
        m.Use("ActivityConfig");
        m.Table("ActivityConfig","""
            {"act_explore_woods":{"name":"巡访林道","costAP":1,"costPatience":1,"costGold":15,
                "rewards":{"fatigue":8,"mood":-4}},
             "act_train_cha":{"category":"social","name":"社交练习","description":"聊聊天。",
                "rewards":{"stats":{"CHA":[2,4]},"mood":3,"fatigue":2}}}
            """);
        var trip=Adventure.Begin(m.Load().Chapter,1499);
        trip.ReadPage(true);
        var woods=trip.Data.Extra.Plans.Single(p=>p.Group==0);
        trip.Perform(trip.Data.Extra.Plans.Single(p=>p.Group==3));
        check(trip.Stat(4)>5 && trip.Patience==3 && trip.S.Actions==9,"independent social practice");
        trip.S.Gold=14;
        check(trip.PlanReason(woods).Contains("路费") && !trip.CanGo(trip.Area),"direct map uses the same fee as the schedule");
        trip.S.Gold=15;
        check(trip.PlanReason(woods)=="" && trip.TravelNote(trip.Area).Contains("15 金"),"affordable forest patrol");
        trip.Depart();
        check(trip.S.Gold==0 && trip.Patience==2 && trip.S.Actions==8 && trip.S.Mood==96 && trip.S.Fatigue==10,
            "single payment including fatigue and mood");
        foreach (var (invalid,reason) in new (string,string)[]{
            ("""{"act_explore_woods":{"rewards":{"xp":999}}}""","enemy rewards"),
            ("""{"act_explore_impossible":{"category":"combat"}}""","Unknown exploration zone"),
            ("""{"expedition":{"category":"combat"}}""","act_explore_")})
        {
            m.Table("ActivityConfig",invalid);
            m.Reject(reason,check);
        }
        foreach (var (fault,needle) in new (string,string)[]{
            ("""{"rewards":{"gold":[2,1]}}""","Reversed"),
            ("""{"rewards":{"stats":{"SPD":1}}}""","attribute"),
            ("""{"rewards":{"goldMin":4,"goldMax":2}}""","goldMax"),
            ("""{"rewards":{"xp":"NaN"}}""","xp"),
            ("""{"rewards":{"hp":"some"}}""","hp"),
            ("""{"requirements":{"npcKey":"npc_missing"}}""","resident"),
            ("""{"requirements":{"minAffection":10}}""","npcKey"),
            ("""{"requirements":{"season":"fall"}}""","season"),
            ("""{"rewards":{"affection":2}}""","Social"),
            ("""{"rewards":{"courseScore":5}}""","courseScore"),
            ("""{"uiAction":"runScript","category":"shop"}""","uiAction"),
            ("""{"costAP":0}""","action cost"),
            ("""{"rewards":{"event":"free"}}""","Unknown field")})
        {
            var row=JsonNode.Parse("""{"name":"学习","category":"study","description":"进修。","rewards":{"xp":1}}""")!.AsObject();
            foreach (var (field,value) in JsonNode.Parse(fault)!.AsObject()) row[field]=value!.DeepClone();
            m.Table("ActivityConfig",new JsonObject {["lesson"]=row}.ToJsonString());
            m.Reject(needle,check);
        }
    }
}
