using DragonRidge;
using System.Text.Json.Nodes;

static class InterludeCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".interludes");
        m.Use("Story_Prophecy","QuestConfig","LocalText_zh-CN","EnemyPoolConfig","EnemyTemplateConfig");
        const string story="""
            {"story_prologue":{"midNodes":{
              "watch":{"type":"dialogue","triggerType":"enemy_encounter|shadow_slime","speaker":"hero","textKey":"watch","next":"node_end"},
              "pair":{"type":"condition","triggerType":"enemy_defeated|shadow_slime","condition":"not_flag|split","trueNode":"left","falseNode":"right"},
              "left":{"type":"dialogue","speaker":"npc_hans","textKey":"first_one","next":"split_action"},
              "split_action":{"type":"action","action":"set_flag|split|set_dialogue|first_one|set_quest|quest_split","next":"node_end"},
              "right":{"type":"cutscene","textKey":"last_one","next":"node_end"},
              "promote":{"type":"condition","triggerType":"level_up|6","condition":"flag|split|random|1","trueNode":"celebrate","falseNode":"node_end"},
              "celebrate":{"type":"cutscene","textKey":"promoted","next":"node_end"}
            }}}
            """;
        m.Table("Story_Prophecy",story);
        m.Table("QuestConfig","""{"quest_split":{"questKey":"quest_split","nameKey":"task","descKey":"note","nextQuest":""}}""");
        m.Table("LocalText_zh-CN","""
            {"watch":{"zh-CN":"有两只。"},"first_one":{"zh-CN":"第一只倒下了。<br>还有一只。"},
             "last_one":{"zh-CN":"第二只也倒下了。"},"task":{"zh-CN":"交差"},"note":{"zh-CN":"把消息告诉汉斯。"},
             "promoted":{"zh-CN":"你已经六级了。"}}
            """);
        m.Table("EnemyPoolConfig","""{"woods":{"formations":[{"formationId":"pair","front":["shadow_slime","shadow_slime"],"back":[],"weight":1}]}}""");
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":1,"xp":1}}""");
        Chapter data=m.Load().Chapter;
        Adventure Begin(Chapter rules)
        {
            var game=Adventure.Begin(rules,1499);
            game.ReadPage(true);
            game.Depart();
            game.ReadPage(true);
            check(game.S.Stage==Stage.Story && game.Scene.Art==game.Area.Art && game.Pages[0].Body=="有两只。" &&
                game.Pages[0].Voice==rules.Hero.Name,"encounter for first seat only");
            game.Save(path);
            game=Adventure.Load(rules,path);
            game.ReadPage(true);
            check(game.S.Stage==Stage.Battle && game.FormationViews().Length==2,"encounter reload and transition");
            for(int i=0;i<8 && game.S.Stage==Stage.Battle;i++) game.Act(Move.Strike);
            check(game.S.Report is {Outcome:Outcome.Victory},"win against identical enemies");
            game.Save(path);
            return Adventure.Load(rules,path);
        }
        var a=Begin(data);
        a.ReturnHome();
        check(a.S.Stage==Stage.Story && a.P.Queue[1]=="enemy_defeated|shadow_slime" && a.Pages.Length==2,"pending second test");
        a.ReadPage();
        a.Save(path);
        a=Adventure.Load(data,path);
        check(!a.Flag("split") && a.S.Page==1 && a.Pages[1].Body=="还有一只。","branch decision frozen while reading");
        a.ReadPage(true);
        check(a.Flag("split") && a.Pages[0].Body=="第二只也倒下了。" && a.QuestPages()[a.CurrentQuest].Name=="交差",
            "second enemy sees first action and command-only quest");
        a.ReadPage(true);
        check(a.CurrentScene=="forest_clear","ordinary clear event still queued");
        a.ReadPage(true);
        check(a.S.Stage==Stage.Village,"return after queued events");
        var high=Begin(data with {Hero=data.Hero with { Level=5 },
            Foes=data.Foes.Select(f=>f.Key=="shadow_slime" ? f with { Experience=250 } : f).ToArray()});
        check(high.S.Level==7 && high.P.Queue.Contains("level_up|6"),"queued intermediate level persisted in report");
        high.ReturnHome();
        check(high.Pages[0].Body=="第一只倒下了。","kill event precedes intermediate growth");
        high.ReadPage(true);
        high.ReadPage(true);
        check(high.Pages[0].Body=="你已经六级了。","level condition sees the preceding victory actions");
        var fresh=Adventure.Begin(data with {Hero=data.Hero with {Level=5}},1499);
        fresh.ReadPage(true);
        uint seed=fresh.S.Seed;
        fresh.DeveloperCommand("level 6");
        check(fresh.CurrentScene=="level_6" && fresh.S.Seed==seed,"failed condition ends without replay or random draw");
        var ordinary=Begin(data);
        ordinary.ReturnHome();
        while (ordinary.S.Stage==Stage.Story) ordinary.ReadPage(true);
        ordinary.S.Level=5;
        ordinary.DeveloperCommand("level 6");
        check(ordinary.S.Stage==Stage.Story && ordinary.Pages[0].Body=="你已经六级了。","conditional growth trigger");

        foreach (var (old,value,reason) in new[]{
            ("level_up|6","level_up|2","Duplicate trigger"),
            ("level_up|6","level_up|77","Invalid trigger"),
            ("level_up|6","on_click|sea","Invalid trigger"),
            ("enemy_encounter|shadow_slime","enemy_encounter|missing","Unknown enemy"),
            ("not_flag|split","flag|bad","triggerCondition"),
            ("not_flag|split","random|2","triggerCondition"),
            ("\"falseNode\":\"right\"","\"falseNode\":\"oops\"","Missing node"),
            ("\"next\":\"split_action\"","\"next\":\"left\"","Cycle"),
            ("\"trueNode\":\"left\"","\"trueNode\":\"split_action\"","readable page"),
            ("\"trueNode\":\"left\"","\"trueNode\":\"watch\"","crossed trigger")})
        {
            m.Table("Story_Prophecy",story.Replace(old,value));
            m.Reject(reason,check);
        }
        m.Use("Story_Forest","LocalText_zh-CN");
        m.Table("LocalText_zh-CN","""{"home_training":{"zh-CN":"在院子里练剑。"}}""");
        const string forest="""
            {"story_forest":{"midNodes":{
              "node_level_2":{"condition":"flag|woods_entered","falseNode":"at_home"},
              "at_home":{"type":"dialogue","speaker":"hero","textKey":"home_training","next":"node_end"}
            }}}
            """;
        m.Table("Story_Forest",forest);
        var gated=m.Load().Chapter;
        var novice=Adventure.Begin(gated,1499);
        novice.ReadPage(true);
        novice.DeveloperCommand("level 2");
        check(novice.S.Stage==Stage.Story && novice.Pages[0].Body=="在院子里练剑。","false branch of an existing mid-node");
        novice.Save(path);
        novice=Adventure.Load(gated,path);
        novice.ReadPage(true);
        check(novice.S.Stage==Stage.Village && !novice.Known("level_2"),"alternative ends without running default actions");
        var hunter=Adventure.Begin(gated,1499);
        hunter.ReadPage(true);
        hunter.P.Entered.Add("woods");
        hunter.DeveloperCommand("level 2");
        check(hunter.CurrentScene=="level_2" && hunter.Pages.SequenceEqual(gated.Growth),"true branch retains original pages");
        m.Table("Story_Forest",forest.Replace("flag|woods_entered","flag|inexistent"));
        m.Reject("triggerCondition",check);
        Console.WriteLine("PASS conditional interludes, enemy events, growth, action-only quest, branch saves and invalid references");
    }
}
