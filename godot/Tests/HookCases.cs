using DragonRidge;

static class HookCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".hooks");
        m.Use("Story_Road","EnemyPoolConfig","EnemyTemplateConfig");
        m.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"wave","front":["shadow_slime"],"back":[],"weight":1}]}}
            """);
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":1,"xp":58}}""");
        const string road="""
            {"road":{"nameKey":"skill_name_power_strike","triggerType":"enemy_encounter|enemy_slime",
             "startNode":"before","nodes":{
               "before":{"type":"cutscene","duration":"0","textKey":"skill_desc_power_strike","next":"finish"},
               "finish":{"type":"end","nextStory":"after"}
             },"midNodes":{
               "start":{"type":"action","triggerType":"game_start","action":"set_flag|ready","next":"done"},
               "enter":{"type":"action","triggerType":"zone_enter|woods","action":"set_flag|present","next":"done"},
               "kill":{"type":"action","triggerType":"enemy_defeated|shadow_slime","action":"set_flag|kill","next":"done"},
               "flag":{"type":"action","triggerType":"flag_set|kill","action":"set_flag|seen|clear_flag|kill","next":"done"},
               "town":{"type":"action","triggerType":"town_enter|ashford","action":"set_flag|travel","next":"done"},
               "shop":{"type":"action","triggerType":"item_purchased|health_potion","action":"set_flag|bought","next":"done"},
               "inn":{"type":"action","triggerType":"inn_rest","action":"set_flag|rest","next":"done"},
               "award":{"type":"action","triggerType":"achievement|achieve_first_kill","action":"set_flag|badge","next":"done"},
               "up":{"type":"action","triggerType":"level_up|2","action":"set_flag|ranked","next":"done"},
               "done":{"type":"end"}
             }},
             "after":{"nameKey":"skill_name_power_strike","triggerType":"linked","triggerCondition":"flag|ready",
              "startNode":"second","nodes":{
               "second":{"type":"dialogue","speaker":"npc_hans","textKey":"skill_desc_power_strike","next":"slime"},
               "slime":{"type":"battle","enemyKey":"enemy_slime","next":"plus"},
               "plus":{"type":"action","action":"set_flag|plus|give_gold|100","next":"done"},"done":{"type":"end"}
             }}}
            """;
        m.Table("Story_Road",road);
        var data=m.Load().Chapter;
        Adventure Reload(Adventure game)
        {
            game.Save(path);
            return Adventure.Load(game.Data,path);
        }
        Adventure Begin(Chapter chapter,uint seed=700)
        {
            var journey=Adventure.Begin(chapter,seed);
            journey.ReadPage(true);
            return journey;
        }
        Adventure Meet(uint seed)
        {
            var journey=Begin(data,seed);
            journey.Depart();
            journey.ReadPage(true);
            for (int i=0;i<8 && journey.S.Stage!=Stage.Battle;i++)
            {
                if (journey.S.Stage==Stage.Answer) journey.Reply(0);
                else journey.ReadPage(true);
            }
            return journey;
        }
        var a=Meet(700);
        check(a.Flag("ready") && a.Flag("present") && a.S.Stage==Stage.Battle && a.Foe.Hp==1 &&
            !a.P.Story.Graph!.Started.Contains("@road"),"encounter story must wait for settlement");
        for (int i=0;i<5 && a.S.Stage==Stage.Battle;i++) a.Act(Move.Strike);
        a=Reload(a);
        check(a.S.Report is {Outcome:Outcome.Victory,NewLevel:2},"level-up before encounter story");
        a.ReturnHome();
        a=Reload(a);
        check(a.CurrentScene=="graph/road/before" && !a.Flag("plus"),"encounter hook at victory");
        a.ReadPage(true);
        a=Reload(a);
        check(a.CurrentScene=="graph/after/second" && !a.Flag("plus"),"pending credit follows nextStory");
        a.ReadPage(true);
        for (int i=0;i<12 && a.S.Stage==Stage.Story;i++)
        {
            a=Reload(a);
            a.ReadPage(true);
        }
        a=Reload(a);
        check(a.S is {Stage:Stage.Village,Wins:1,Visits:1} && a.Flag("plus") && a.Flag("ranked") &&
            a.Flag("seen") && !a.Flag("kill") && a.Flag("badge") && a.Known("level_2"),
            "no rematch, double rewards or missing signals");
        check(a.S.Gold>=a.InnPrice+a.PotionPrice,"story gold pays for potion and inn");
        a.Travel(0);
        a.Do(Errand.Shop);
        a.S.Health--;
        a.Do(Errand.Lodge);
        check(a.Flag("travel") && a.Flag("bought") && a.Flag("rest"),"town, potion and inn events");
        bool fled=false;
        for (uint seed=1;seed<=12 && !fled;seed++)
        {
            a=Meet(seed);
            for (int i=0;i<3 && a.S.Stage==Stage.Battle;i++) a.Act(Move.Escape);
            if (a.S.Report is {Outcome:Outcome.Escape})
            {
                a.ReturnHome();
                a=Reload(a);
                fled=a.S.Stage==Stage.Village && !a.Flag("plus") && !a.Flag("badge") && !a.Flag("seen");
            }
        }
        check(fled,"discard encounter and reward hooks on escape");
        m.Table("Story_Road",road.Replace("enemy_encounter|enemy_slime","manual"));
        a=Begin(m.Load().Chapter);
        a.StartStory("@road");
        a.ReadPage(true);
        a.ReadPage(true);
        a=Reload(a);
        check(a.Foe.Key=="enemy_slime" && a.Foe.Hp==47 && a.S.Visits==1,"EnemyConfig uses native stats independent of template");
        var state=a.P.Story.Graph!;
        var saved=state.Fight!;
        foreach (var forged in new[]{saved with {Queue=["@missing"]}, saved with {Resume=Stage.Choice},
            saved with {Formation=[0]}, saved with {Node="graph/road/start"}})
        {
            state.Fight=forged;
            bool rejected=false;
            try { Reload(a); }
            catch (InvalidDataException e) when (e.Message.Contains("custom story progress")) { rejected=true; }
            check(rejected,"reject forged script queue, resume, formation or node");
        }
        void Bad(string before,string after,string expected)
        {
            m.Table("Story_Road",road.Replace(before,after));
            m.Reject(expected,check);
        }
        Bad("clear_flag|kill","clear_flag|missing","clear_flag");
        Bad("clear_flag|kill","clear_flag|game_completed","clear_flag");
        Bad("achievement|achieve_first_kill","achievement|missing","triggerType");
        Bad("item_purchased|health_potion","item_purchased|missing","triggerType");
        Bad("enemy_encounter|enemy_slime","enemy_encounter|enemy_shadow_slime","Unknown enemy");
        Bad("\"duration\":\"0\"","\"duration\":\"0\",\"art\":\"story/river\"","assets/images/story/river.png");
        const string first="""
            {"story_prologue":{"nodes":{"node_end":{"nextStory":"dawn"}}},
             "dawn":{"storyKey":"dawn","nameKey":"skill_name_power_strike","triggerType":"linked","art":"Ashford",
                 "startNode":"new","nodes":{"new":{"type":"cutscene","duration":"1200","textKey":"skill_desc_power_strike","next":"done"},
                 "done":{"type":"end"}}}}
            """;
        m.Use("Story_Prophecy","Story_Forest","ScenarioGraph");
        m.Table("Story_Prophecy",first);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"node_end":{"nextStory":"evening"}}}}""");
        m.Table("ScenarioGraph","""
            {"evening":{"nameKey":"skill_name_power_strike","triggerType":"linked","startNode":"hans","nodes":{
                "hans":{"type":"dialogue","textKey":"dialogue_hans_level4","next":"end"},"end":{"type":"end"}}},
             "noon":{"nameKey":"skill_name_power_strike","triggerType":"scene_end|Opening","startNode":"sun","nodes":{
                "sun":{"type":"action","action":"set_flag|noon_passed","next":"end"},"end":{"type":"end"}}}}
            """);
        a=Reload(Begin(m.Load().Chapter));
        check(a.CurrentScene=="graph/dawn/new" && a.Scene.Art=="Ashford" && a.Data.Extra.Graphs[a.CurrentScene].Duration==1200,
            "new timed scene in the stock prologue table");
        a.ReadPage(true);
        check(a.S.Stage==Stage.Village && a.Flag("noon_passed"),"parallel scene end trigger");
        a.Depart();
        a.ReadPage(true);
        a=Reload(a);
        check(a.CurrentScene=="graph/evening/hans" && a.P.Resume==Stage.Battle && a.P.Formation.Count>0 &&
            a.Scene.Lines[0].Voice==a.Data.Guild.Residents.Single(n=>n.Key=="hans").Name,
            "forest nextStory preserves native speaker and pending opponent");
        m.Table("Story_Prophecy",first.Replace("\"nextStory\":\"dawn\"","\"nextStory\":\"nowhere\""));
        m.Reject("nextStory",check);
        m.Table("Story_Prophecy",first.Replace("1200","-1"));
        m.Reject("duration",check);
        Console.WriteLine("PASS encounter credit, legacy EnemyConfig, linked hooks, earnings, signals, escape and save validation");
    }
}
