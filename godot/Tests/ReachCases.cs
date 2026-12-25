using DragonRidge;

static class ReachCases
{
    public static void Verify(Chapter data,string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".reach");
        mod.Use("EnemyPoolConfig","SkillConfig","SkillEffects","LevelCurve","EnemyTemplateConfig");
        mod.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"echo","weight":100,
                "front":["shadow_slime","shadow_slime"],"back":["shadow_slime","shadow_slime"]}]}}
            """);
        mod.Table("EnemyTemplateConfig","""{"shadow_slime":{"atk":1,"hp":500}}""");
        mod.Table("LevelCurve","""{"3":{"skillsUnlocked":"skill_armor_break"}}""");
        mod.Table("SkillEffects","""{"skill_effect_power_strike":{"randomBonusMin":2,"randomBonusMax":2}}""");
        Chapter Load(string reach)
        {
            mod.Table("SkillConfig",$$$"""
                {"skill_power_strike":{"targetTag":"{{{reach}}}","energyCost":3},
                 "skill_whirlwind":{"targetTag":"magic"},"skill_armor_break":{"targetTag":"ranged"}}
                """);
            return mod.Load().Chapter;
        }
        Adventure Begin(Chapter chapter)
        {
            var a=Adventure.Begin(chapter with { Hero=chapter.Hero with {Level=3} },1499);
            a.ReadPage(true);
            a.Depart();
            a.ReadPage(true);
            return a;
        }
        foreach (var (reach,mult) in new[]{("ranged",.7),("magic",.7),("pierce",.8)})
        {
            var sample=Load(reach);
            var front=Begin(sample);
            var back=Begin(sample);
            check(back.CanAimRear(Move.Skill) && back.FormationTargets(Move.Skill,"hero",true).Length==2 &&
                back.Can(Move.Break) && back.Can(Move.Wheel),"target selectors and granted art");
            int damage=front.Act(Move.Skill).Damage;
            var hit=back.Act(Move.Skill,true,1);
            check(hit.Damage==(int)((damage-2)*mult)+2 && back.FormationViews()[3].Health==500-hit.Damage &&
                back.FormationViews().Take(3).All(u=>u.Health==500) && back.Battle.Energy==front.Battle.Energy,
                reach+" position scaling precedes random bonus");
            back.Act(Move.Wheel,true,0);
            check(back.FormationViews()[2].Bleed==2 && back.FormationViews().Count(u=>u.Bleed!=0)==1,
                "single-target status on selected back row");
            back.Save(path);
            var same=Adventure.Load(back.Data,path);
            check(same.FormationViews().SequenceEqual(back.FormationViews()),"targeted damage persists");
        }
        var area=Begin(Load("aoe"));
        check(!area.CanAimRear(Move.Skill) && area.FormationTargets(Move.Skill,"",false).Length==1 &&
            area.Describe(Move.Skill).Description.StartsWith("全体"),"area move needs no seat");
        area.Act(Move.Skill);
        check(area.FormationViews().All(u=>u.Health<500 && u.Bleed==0),"area attack with no status");
        var ordinary=Begin(Load("melee"));
        check(!ordinary.CanAimRear(Move.Skill) && ordinary.Describe(Move.Break).Level==3,"melee and curve grant");
        mod.Use("SkillConfig");
        foreach (var (patch,needle) in new (string,string)[] {
            ("""{"skill_armor_break":{"targetTag":"aoe"}}""","single target"),
            ("""{"skill_vital_strike":{"targetTag":"unknown"}}""","targetTag"),
            ("""{"skill_battle_cry":{"targetTag":"ranged"}}""","targetTag")})
        {
            mod.Table("SkillConfig",patch);
            mod.Reject(needle,check);
        }
        mod.Use("LevelCurve");
        mod.Table("LevelCurve","""{"1":{"skillsUnlocked":"skill_power_strike_ii"}}""");
        mod.Reject("upgrade",check);
        mod.Table("LevelCurve","""{"10":{"skillsUnlocked":"missing"}}""");
        mod.Reject("active skill",check);

        var pass=CompanionRoute.Start(data);
        pass.Save(path);
        mod.Use("SkillConfig","EnemyTemplateConfig");
        mod.Table("SkillConfig","""{"skill_armor_break":{"targetTag":"ranged"},"skill_whirlwind_ii":{"targetTag":"pierce"}}""");
        mod.Table("EnemyTemplateConfig","""{"mountain_bandit":{"hp":500}}""");
        var adjusted=mod.Load().Chapter;
        var ambush=Adventure.Load(adjusted,path);
        int hp=ambush.Battle.Health;
        ambush.Battle.Energy=ambush.Rules.EnergyMax;
        ambush.Act(Move.Break,true);
        check(ambush.Team.ReserveShatter==3 && ambush.Effects.Shatter==0 && ambush.Battle.Health==hp,
            "rear ambush enemy carries its own broken armor");
        ambush.Save(path);
        ambush=Adventure.Load(adjusted,path);
        ambush.Battle.Health=1;
        ambush.Act(Move.Strike);
        check(!ambush.HasRear && ambush.Effects.Shatter==2 && ambush.Team.ReserveShatter==0,"transfer on advance");
        var boss=ChapterRoute.Showdown(data);
        boss.Act(Move.Skill);
        boss.Save(path);
        var flying=Adventure.Load(adjusted,path);
        flying.Battle.Energy=flying.Rules.EnergyMax;
        int before=flying.Battle.Health;
        flying.Act(Move.Wheel,true);
        check(flying.Battle.Health<before && flying.Effects.Fallen.Count==0,
            "single-target piercing wheel hits flying dragon and spares guardians");
        Console.WriteLine("PASS melee, ranged, magic, piercing, area, promoted reserve and airborne targeting");
    }
}
