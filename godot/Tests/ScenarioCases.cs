using DragonRidge;

static class ScenarioCases
{
    public static void Verify(string path, Action<bool,string> check)
    {
        var m = new TestMod(path+".timing");
        Adventure Village()
        {
            var a = Adventure.Begin(m.Load().Chapter,1499);
            a.ReadPage(true);
            return a;
        }
        void Forest(Adventure run)
        {
            run.Depart();
            check(run.S.Stage==Stage.Forest,"preserve forest intro before a custom meeting");
            run.ReadPage(true);
        }
        m.Use("Scenario_Elena","Scenario_Dream","Scenario_Shop");
        m.Table("Scenario_Elena","""
            {"scenario_elena":{"triggerType":"zone_enter|woods|first",
             "triggerCondition":"flag|intro_shown|not_flag|met_elena|random|1"}}
            """);
        m.Table("Scenario_Dream","""{"scenario_dream":{"triggerCondition":"not_flag|forest_entered|random|1"}}""");
        m.Table("Scenario_Shop","""{"scenario_shop_hero_blade":{"triggerType":"item_purchased|weapon_1","triggerCondition":"flag|intro_shown"}}""");
        var game=Village();
        game.S.Gold=200;
        game.Do(Errand.Inn);
        check(game.S.Stage==Stage.Story && game.CurrentScene=="dream","custom inn dream before woods");
        game.ReadPage(true);
        game.Do(Errand.Inn);
        check(game.S.Stage==Stage.Village,"a triggered dream is not repeated");
        game.BuyWeapon(1);
        check(game.CurrentScene=="blade" && !game.P.HasBlade && game.G.Weapon==1,"redirected dialogue leaves equipment intact");
        game.ReadPage(true);
        Forest(game);
        check(game.S.Stage==Stage.Story && game.CurrentScene=="elena","first-entry condition met");
        int foe=game.P.Formation[0];
        game.Save(path+".meet");
        game=Adventure.Load(game.Data,path+".meet");
        game.ReadPage(true);
        check(game.S.Stage==Stage.Answer,"choice after reload");
        game.Reply(1);
        game.ReadPage(true);
        check(game.MetElena && game.S.Stage==Stage.Battle && game.Battle.Monster==foe && game.Round==1,"meet, choose and resume battle");

        m.Table("Scenario_Shop","""{"scenario_shop_hero_blade":{"triggerType":"item_purchased|weapon_iron_sword"}}""");
        m.Table("Scenario_Dream","""{"scenario_dream":{"triggerType":"inn_rest|0.4","triggerCondition":"flag|intro_shown"}}""");
        game=Village();
        game.S.Gold=200;
        game.BuyWeapon(2);
        check(game.CurrentScene=="blade" && game.G.Weapon==2,"original weapon key event");
        game.ReadPage(true);
        game.Do(Errand.Inn);
        check(game.CurrentScene=="dream","original inn trigger with parameter");
        m.Table("Scenario_Shop","""{"scenario_shop_hero_blade":{"triggerType":"item_purchased|unknown"}}""");
        m.Reject("weapon unknown",check);
        m.Use("Scenario_Dream");
        m.Table("Scenario_Dream","""{"scenario_dream":{"triggerCondition":"flag|cavern_entered|random|1"}}""");
        game=Village();
        uint seed=game.S.Seed;
        game.Do(Errand.Inn);
        check(game.S.Stage==Stage.Village && game.S.Seed==seed,"failed flag short-circuits random");
        m.Use("Scenario_Elena");
        m.Table("Scenario_Elena","""{"scenario_elena":{"triggerType":"zone_enter|woods","triggerCondition":"random|0"}}""");
        game=Village();
        Forest(game);
        check(game.S.Stage==Stage.Battle,"gate can disable an encounter");

        m.Use("NpcSchedule");
        m.Table("NpcSchedule","""{"schedule_elena":{"schedule":"cavern|random|0.5|woods|always"}}""");
        game=Village();
        Forest(game);
        check(game.CurrentScene=="elena","new visit order and always");
        m.Table("NpcSchedule","""{"schedule_elena":{"alwaysPresent":"1"}}""");
        game=Village();
        Forest(game);
        check(game.CurrentScene=="elena","unconditional NPC visit");
        m.Use("NpcSchedule","Scenario_Elena");
        m.Reject("Conflicting Elena",check);
        m.Use("Scenario_Elena");
        m.Table("Scenario_Elena","""{"scenario_elena":{"triggerCondition":"not_flag|oops"}}""");
        m.Reject("oops",check);
        m.Table("Scenario_Elena","""{"scenario_elena":{"triggerType":"zone_enter|sea|first"}}""");
        m.Reject("sea",check);
        m.Table("Scenario_Elena","""{"scenario_elena":{"triggerCondition":"random|NaN"}}""");
        m.Reject("random|NaN",check);
        m.Use("NpcSchedule");
        m.Table("NpcSchedule","""{"schedule_elena":{"schedule":"woods|always|woods|random|0.5"}}""");
        m.Reject("duplicate visit",check);
        Console.WriteLine("PASS scenario event timing, short-circuit, changed visit order, reload, conflicts and trigger validation");
    }
}
