using DragonRidge;

static class BattleModCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".battle-rules");
        m.Use("ZoneConfig","EnemyPoolConfig","LocalText_zh-CN","EnemyTemplateConfig","SkillConfig","SkillEffects");
        m.Table("ZoneConfig","""{"zone_woods":{"enemyPoolKey":"east"}}""");
        m.Table("EnemyPoolConfig","""
            {"east":{"poolKey":"east","nameKey":"pool_name_east","formations":[
                {"formationId":"patrol","weight":1,"front":["shadow_slime"],"back":["forest_boar"]}]}}
            """);
        m.Table("LocalText_zh-CN","""{"pool_name_east":{"zh-CN":"东坡巡逻队"}}""");
        m.Table("EnemyTemplateConfig","""
            {"shadow_slime":{"hp":3000,"atk":0,"attackType":"magic","spriteKey":"forest_boar","boss":true},
             "forest_boar":{"hp":200,"atk":0,"attackType":"melee","spriteKey":"shadow_slime"}}
            """);
        m.Table("SkillConfig","""
            {"skill_power_strike":{"energyCost":"7","oncePerBattle":true,"cooldown":0},
             "skill_legend_strike":{"oncePerBattle":false,"energyCost":3}}
            """);
        m.Table("SkillEffects","""{"skill_effect_power_strike":{"randomBonusMin":"24","randomBonusMax":"24"}}""");
        Adventure Start(Chapter data,int level)
        {
            var a=Adventure.Begin(data with {Hero=data.Hero with {Level=level}},777);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            return a;
        }
        var chapter=m.Load().Chapter;
        var a=Start(chapter,2);
        check(a.Foe is { Key:"shadow_slime",Frame:1, Boss:true } && a.FormationViews()[1].Foe.Frame==3 &&
            a.EscapePercent==0 && chapter.Extra.Aim["shadow_slime"]=="magic" &&
            chapter.Extra.Terms["pool_name_woods"]=="东坡巡逻队","new named pool, independent sprite swap and boss");
        int energy=a.Battle.Energy;
        var blow=a.Act(Move.Skill);
        check(blow.Damage>=24 && a.Cost(Move.Skill)==7 && blow.EnergyAfterMove==energy-7 &&
            !a.Can(Move.Skill) && a.SkillState(a.Describe(Move.Skill))=="已施放","single-use skill, fixed bonus and cost");
        a.Save(path);
        a=Adventure.Load(chapter,path);
        a.Act(Move.Guard);
        check(!a.Can(Move.Skill) && a.Battle.Cooldown==0 && a.Effects.SpentArts!=0,"spent skill stays disabled past cooldown and reload");
        a=Start(chapter,12);
        check(a.Cost(Move.Legend)==3 && a.Can(Move.Legend),"ultimate energy override");
        a.Act(Move.Legend);
        check(!a.Effects.UltimateUsed && a.Can(Move.Legend),"repeatable ultimate");
        a.Act(Move.Legend);
        m.Table("SkillEffects","""{"skill_effect_power_strike":{"randomBonusMin":4,"randomBonusMax":3}}""");
        m.Reject("Reversed",check);
        m.Use("SkillConfig");
        m.Table("SkillConfig","""{"skill_power_strike":{"energyCost":250}}""");
        m.Reject("energyCost",check);
        m.Table("SkillConfig","""{"skill_battle_cry":{"oncePerBattle":"true"}}""");
        m.Reject("oncePerBattle",check);
        m.Use("ZoneConfig");
        m.Table("ZoneConfig","""{"zone_woods":{"enemyPoolKey":"unknown"}}""");
        m.Reject("Unknown pool",check);
        m.Table("ZoneConfig","""{"zone_cavern":{"enemyPoolKey":"woods"}}""");
        m.Reject("required encounters",check);
        m.Table("ZoneConfig","""{"zone_woods":{"enemyPoolKey":"boulder_pass"},"zone_boulder_pass":{"enemyPoolKey":"woods"}}""");
        a=Start(m.Load().Chapter,1);
        check(a.Area.Roster().Any(i=>a.Data.Foes[i].Key=="mountain_bandit") &&
            a.Zone("boulder_pass").Roster().Any(i=>a.Data.Foes[i].Key=="shadow_slime"),"simultaneous built-in pool swap");
        m.Use("EnemyPoolConfig");
        m.Reject("Unreferenced enemy pool",check);
        m.Use("EnemyTemplateConfig");
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"attackType":"typo"}}""");
        m.Reject("attackType",check);
        Console.WriteLine("PASS linked pools, sprite swaps, skill costs, limited casts, random bonus range and combat reload");
    }
}
