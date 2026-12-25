using DragonRidge;
using System.Text.Json;
using System.Text.Json.Nodes;

static class ArtCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        static void Blocked(Action action,string reason)
        {
            try { action(); }
            catch (InvalidOperationException e) when (e.Message.Contains(reason,StringComparison.Ordinal)) { return; }
            throw new Exception("Action should be locked: "+reason);
        }
        Adventure Reload(Adventure a)
        {
            a.Save(path);
            return Adventure.Load(a.Data,path);
        }
        var m=new TestMod(path+".beacon");
        string directory=Path.Combine(AppContext.BaseDirectory,"BeaconMod");
        foreach (string file in Directory.EnumerateFiles(directory,"*.json",SearchOption.AllDirectories))
            m.Write(Path.GetRelativePath(directory,file),File.ReadAllText(file));
        var pack=m.Load();
        var data=pack.Chapter;
        check(pack.Variant!="" && data.Extra.Arts.Count==5 && data.Extra.Programs.Count==4,"load bilingual story and skill pack");
        VerifyImportedArts(data,path,check,Reload);
        foreach (bool song in new[]{false,true})
        {
            var a=Adventure.Begin(data,1499);
            a.ReadPage(true);
            check(a.S.Level==3 && a.ModArts.Length==4 && a.ArtState(a.ModArts[0])=="剧情传授","unlearned story skill");
            a.StartStory("@story_beacon");
            a.ReadPage(true);
            a.ReadPage(true);
            check(a.StoryBranch && !a.StoryChoices[1].Enabled,"branch gated by real exploration");
            if (song)
            {
                a.PickStoryChoice(2);
                a.Depart();
                a.ReadPage(true);
                check(a.S.Stage==Stage.Battle,"first woods visit");
                for (int turn=0;turn<8 && a.S.Stage==Stage.Battle;turn++) a.Act(Move.Strike);
                a.ReturnHome();
                while (a.S.Stage==Stage.Story) a.ReadPage(true);
                a.StartStory("@story_beacon");
                a.ReadPage(true);
                a.ReadPage(true);
                check(a.StoryBranch && a.StoryChoices[1].Enabled,"branch opens after woods");
            }
            a.PickStoryChoice(song ? 1 : 0);
            a=Reload(a);
            check(a.P.Story.Learned.SetEquals(["skill_lantern"]) && a.P.Story.Quest=="quest_lantern" &&
                a.Flag(song?"beacon_song":"beacon_lit"),"branch rewards committed before battle");
            a.ReadPage(true);
            a=Reload(a);
            check(a.Foe.Key=="river_wisp" && a.Battle.Energy==80 && a.ArtState(a.ModArts[0])=="","custom battle-only enemy and lesson");
            Blocked(()=>a.Cast("skill_lantern_ii"),"Unavailable");
            Blocked(()=>a.Cast("passive_rivermist"),"Unavailable");
            Blocked(()=>a.Cast("skill_lantern",true),"out of reach");
            a.S.Health=a.MaxHealth-16;
            var snapshot=Reload(a);
            var first=a.Cast("skill_lantern");
            check(first==snapshot.Cast("skill_lantern") && first.EnergyAfterMove==60 && first.Damage>=2 &&
                a.EnemyDefense==3 && a.Effects.Wounds.Marks["shatter"].Left==2,"multi-hit, exact replay, cost and armor");
            check((first.Heal>0)==song && a.Effects.Wounds.Marks.ContainsKey("burn")!=song &&
                first.Events.BleedTick!=song,"same art uses story choice");
            a=Reload(a);
            check(a.ArtState(a.ModArts[0])=="冷却 1" && a.P.Story.Learned.Count==1,"cooldown and lesson persist");
            Blocked(()=>a.Cast("skill_lantern"),"Unavailable");
            a.Battle.Poison=2;
            var anchor=a.Cast("skill_anchor");
            check(anchor.Heal>0 && a.Battle.Poison==0 && a.Team.Shield>0 && a.ArtState(a.ModArts[0])=="","cleanse, heal, barrier, cooldown");
            a=Reload(a);
            Blocked(()=>a.Cast("skill_anchor"),"Unavailable");
            check(a.ArtState(a.ModArts[1])=="已施放","once per fight persisted");
            for (int i=0;i<14 && a.S.Stage==Stage.Battle;i++)
            {
                if (a.ArtState(a.ModArts[0])=="") a.Cast("skill_lantern");
                else a.Act(Move.Strike);
            }
            a=Reload(a);
            check(a.S.Report is {Outcome:Outcome.Victory},"win custom duel");
            a.ReturnHome();
            check(a.CurrentScene=="graph/scenario_wake/"+(song?"song":"flame") && a.Flag("beacon_done"),
                "outcome selects a linked branch");
            a.ReadPage(true);
            a=Reload(a);
            a.ReadPage();
            check(a.HasTraveled==song && a.Flag("woods_entered")==song,"the ferry alone is not a forest visit");
            check(a.P.Story.Quest==(song ? "" : "quest_forest_start") &&
                a.QuestPages()[a.CurrentQuest].Name==a.Map.Quests.Single(q=>q.Key==(song ? "quest_cavern_start" : "quest_forest_start")).Name,
                "epilogue tracks the first expedition or releases the quest after travel");
            check(a.S.Stage==Stage.Village && a.ShieldCapacity>0 && !a.ManualStories[0].Enabled &&
                a.P.Story.Learned.Contains("passive_rivermist"),"passive lesson and epilogue");
            a.S.Level=5;
            a=Reload(a);
            check(a.ModArts[0].Key=="skill_lantern_ii","automatic upgrade with condition");
            if (!song)
            {
                a.Depart();
                a.ReadPage(true);
                check(a.CurrentScene=="graph/story_beacon/arrival","conditional midNodes after main quest");
                a.ReadPage(true);
                check(a.HasTraveled && a.P.Story.Quest=="" && a.P.Story.AssignedAt==0,"first expedition restores level guidance");
                check(a.Team.Shield==a.ShieldCapacity && a.ArtState(a.ModArts[1])=="","new fight with shield and refreshed limit");
            }
        }
        Console.WriteLine("PASS Beacon pack, story branches, party journal, battle effects, rewards and reload");
        Programs(path,check,Reload);
        NativeArtCases.Verify(path,check);
        Escorts(path,check,Reload);
    }

    private static void VerifyImportedArts(Chapter data,string path,Action<bool,string> check,Func<Adventure,Adventure> reload)
    {
        var samples=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))!;
        var source=samples[1]!;
        var active=source["hero"]!["skills"]!.AsArray();
        var passive=source["hero"]!["passives"]!.AsArray();
        active.Add("skill_lantern");
        active.Add("skill_tide");
        passive.Add("passive_rivermist");
        source["storyState"]!["beacon_done"]=true;
        string file=path+".beacon-import";
        File.WriteAllText(file,source.ToJsonString());
        var transfer=OriginalSave.Open(data,file);
        var game=reload(transfer.Game);
        check(game.P.Story.Learned.SetEquals(["skill_lantern","skill_tide","passive_rivermist"]) &&
            game.ModArts[0].Key=="skill_lantern" && game.ShieldCapacity>0 && game.Flag("beacon_done") &&
            !game.ManualStories.Single().Enabled && transfer.Notes.Any(n=>n.Contains("3 项模组")),
            "imported mod lessons, passive and gate across Godot reload");
        check(File.ReadAllText(file)==source.ToJsonString(),"original modded save was modified");
        foreach (string bad in new[]{"missing_skill","skill_lantern","passive_rivermist"})
        {
            active.Add(bad);
            File.WriteAllText(file,source.ToJsonString());
            bool rejected=false;
            try { OriginalSave.Open(data,file); }
            catch (InvalidDataException e) when (e.Message.Contains(bad)) { rejected=true; }
            check(rejected,"reject unknown, repeated or misclassified skill "+bad);
            active.RemoveAt(active.Count-1);
        }
    }

    private static void Escorts(string path,Action<bool,string> check,Func<Adventure,Adventure> reload)
    {
        var mod=new TestMod(path+".escorts");
        mod.Use("SkillConfig","SkillEffects");
        // A skill ID is not an ally. Sharing a name with Mordred or Lina
        // must not suppress the enemy response or redirect a single shot.
        mod.Table("SkillConfig","""
            {"mordred":{"nameKey":"skill_name_power_strike","descKey":"skill_desc_power_strike",
                "category":"active","targetTag":"magic","unlockLevel":1,"cooldown":0,"energyCost":0,"effectKey":"mark"},
             "lina":{"nameKey":"skill_name_power_strike","descKey":"skill_desc_power_strike",
                "category":"active","targetTag":"magic","unlockLevel":1,"cooldown":0,"energyCost":0,"effectKey":"mark"},
             "storm":{"nameKey":"skill_name_whirlwind","descKey":"skill_desc_whirlwind",
                "category":"active","targetTag":"aoe","unlockLevel":1,"cooldown":0,"energyCost":0,"effectKey":"mark"}}
            """);
        mod.Table("SkillEffects","""
            {"mark":{"type":"sequence","steps":[
                {"op":"shatter","percent":0.5,"duration":3},
                {"op":"burn","percent":0.01,"duration":4,"chance":1},
                {"op":"bleed","percent":0.2,"duration":2,"chance":0},
                {"op":"hit","multiplier":0.01,"when":"target_front"},
                {"op":"hit","multiplier":0.02,"when":"target_back"}]}}
            """);
        var data=mod.Load().Chapter;
        var ambush=CompanionRoute.Start(data);
        int hp=ambush.Battle.Health;
        var turn=ambush.Cast("mordred",true);
        check(turn.Countered && turn.Damage==0 && ambush.Battle.Health==hp && turn.Splash>=2 &&
            ambush.Effects.Reserve.Marks.Keys.Order().SequenceEqual(["burn","shatter"]),"rear mark without ally side effects");
        ambush=reload(ambush);
        ambush.Battle.Health=1;
        ambush.Act(Move.Strike);
        ambush=reload(ambush);
        check(!ambush.HasRear && ambush.Effects.Wounds.Marks["burn"].Left==2 && ambush.Effects.Reserve.Marks.Count==0,
            "marks move with surviving bandit");
        var boss=ChapterRoute.Showdown(data);
        boss.Act(Move.Skill);
        check(boss.Airborne && boss.ChooseGuard(Move.Custom,"lina",false) && boss.CanAimRear(Move.Custom,"lina"),
            "three guards or airborne rear target");
        boss.Save(path);
        var rear=Adventure.Load(data,path);
        var all=Adventure.Load(data,path);
        int start=boss.Battle.Health;
        int[] health=boss.Dragon.Guards.Select(g=>g.Health).ToArray();
        boss.Cast("lina",false,1);
        boss=reload(boss);
        check(boss.Battle.Health==start && boss.Dragon.Guards[0].Health==health[0] &&
            boss.Dragon.Guards[1].Wounds.Marks["burn"].Left==3 && boss.Dragon.Guards[2].Health==health[2],
            "custom art hits only selected guard");
        rear.Cast("lina",true);
        rear=reload(rear);
        check(rear.Dragon.Guards.All(g=>g.Wounds.Marks.Count==0) && rear.Battle.Health<start &&
            rear.Effects.Wounds.Marks["burn"].Left==3,"rear art hits only dragon");
        all.Cast("storm");
        all=reload(all);
        check(all.Battle.Health<start && all.Dragon.Guards.Count==3 &&
            all.Dragon.Guards.All(g=>g.Wounds.Marks["burn"].Left==3 && g.Health<health[0]),
            "custom area effect reaches airborne dragon and guards");
        Console.WriteLine("PASS custom skills against ambush, flying dragon, three guards, target status and ally names");
    }

    private static void Programs(string path,Action<bool,string> check,Func<Adventure,Adventure> reload)
    {
        var mod=new TestMod(path+".skills");
        mod.Use("SkillConfig","SkillEffects","LevelCurve","EnemyTemplateConfig","EnemyPoolConfig");
        mod.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"pack","front":["shadow_slime","shadow_slime"],
               "back":["shadow_slime","shadow_slime"],"weight":1}]}}
            """);
        mod.Table("LevelCurve","""{"3":{"skillsUnlocked":"bolt"}}""");
        mod.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":500,"atk":1,"def":2}}""");
        const string skills="""
            {"bolt":{"key":"bolt","nameKey":"skill_name_power_strike","descKey":"skill_desc_power_strike",
                "unlockLevel":"5","category":"active","targetTag":"ranged","energyCost":2,"cooldown":3,"effectKey":"spark"},
             "focus":{"nameKey":"skill_name_battle_cry","descKey":"skill_desc_battle_cry","unlockLevel":"1",
                "category":"active","targetTag":"self","energyCost":0,"cooldown":0,"effectKey":"mind"},
             "rain":{"nameKey":"skill_name_whirlwind","descKey":"skill_desc_whirlwind","unlockLevel":1,
                "category":"ultimate","targetTag":"aoe","energyCost":1,"cooldown":"0","effectKey":"weather"},
             "skill_power_strike":{"effectKey":"spark","targetTag":"pierce","energyCost":0}}
            """;
        const string effects="""
            {"spark":{"type":"sequence","steps":[
              {"op":"poison","percent":0.01,"duration":3},{"op":"shatter","percent":0.5,"duration":3},
              {"op":"hit","when":"target_has|poison","multiplier":1.5,"hits":2,"randomBonusMin":1,"randomBonusMax":4}]},
             "mind":{"type":"sequence","steps":[
              {"op":"atk","duration":2,"percent":0.5},{"op":"def","duration":2,"percent":1},
              {"op":"rally","multiplier":2,"stacks":2},{"op":"haste","amount":2,"duration":1},{"op":"energy","amount":15}]},
             "weather":{"type":"sequence","steps":[
              {"op":"bleed","percent":0.02,"duration":2},{"op":"hit","when":"target_back","multiplier":1.5},
              {"op":"hit","when":"target_front","multiplier":1,"ignoreDefPercent":1}]}}
            """;
        mod.Table("SkillConfig",skills);
        mod.Table("SkillEffects",effects);
        var data=mod.Load().Chapter;
        Adventure Fight(Chapter chapter)
        {
            var game=Adventure.Begin(chapter,1499);
            game.ReadPage(true);
            game.S.Level=3;
            game.Depart();
            game.ReadPage(true);
            return game;
        }
        var a=Fight(data);
        check(a.Art("bolt").Level==3 && a.ModArts.Length==3 && a.FormationTargets(Move.Custom,"bolt",true).Length==2,
            "LevelCurve grants new skill, rear selection");
        var breach=Fight(data);
        breach.Battle.Health=1;
        var row=breach.Effects.Line!.Others;
        int front=row.FindIndex(unit=>unit.Slot==1);
        row[front]=row[front] with {Health=1};
        breach.Cast("rain");
        breach=reload(breach);
        check(!breach.CanAimRear(Move.Custom,"bolt") && breach.FormationViews().All(e=>!e.Front),
            "the last frontliner has fallen");
        int each=(int)(breach.AttackNow*1.5)-breach.EnemyDefense/2;
        var exposed=breach.Cast("bolt");
        check(exposed.Damage>=2*(each+1)+15,"no protection penalty after breaking the front rank");

        int before=a.Battle.Energy;
        var turn=a.Cast("bolt",true,1);
        a=reload(a);
        check(turn.Damage>5 && turn.EnergyAfterMove==before-2 && a.FormationViews().Take(3).All(u=>u.Health==500) &&
            a.FormationViews()[3].Defense==1 && a.FormationViews()[3].Health==500-turn.Damage,
            "new skill hits only selected rear seat, persistent wounds");
        var repeat=Adventure.Load(data,path);
        var focus=a.Cast("focus");
        check(focus==repeat.Cast("focus") && a.AttackNow>a.Attack && a.DefenseNow>a.Defense &&
            a.FormationViews()[3].Health==495-turn.Damage && focus.Heal==0,"repeatable buffs and status tick");
        a=reload(a);
        int primary=a.Battle.Health;
        var rain=a.Cast("rain");
        a=reload(a);
        check(a.Battle.Health<primary && rain.Events.Hits is {Next.Next:not null} && a.ArtState(a.Art("rain"))=="已施放" &&
            a.ArtState(a.Art("bolt"))=="" && !a.Effects.Arts.Buffs.ContainsKey("rally"),"multi-seat sweep, rally stacks, haste and cooldown");
        var redirected=a.Act(Move.Skill,true,0);
        a=reload(a);
        check(redirected.Damage>5 && a.AttackNow==a.Attack && a.EnemyDefense==2 && a.FormationViews()[2].Defense==1 &&
            a.FormationViews()[3].Defense==2,"redirect default move and expire original target effects");

        a.Effects.Arts.Cooldown.Add("bolt",99);
        a.Save(path);
        bool rejected=false;
        try { Adventure.Load(data,path); }
        catch (InvalidDataException e) when (e.Message.Contains("custom skill state")) { rejected=true; }
        check(rejected,"reject forged cooldown");
        void Invalid(string before,string after,string reason)
        {
            mod.Table("SkillEffects",effects.Replace(before,after));
            mod.Reject(reason,check);
        }
        Invalid("target_has|poison","target_has|oops","when");
        Invalid("\"op\":\"poison\"","\"op\":\"shell\"","operation");
        Invalid("\"hits\":2","\"hits\":9","hits");
        Invalid("\"percent\":0.01","\"percent\":-1","percent");
        Invalid("\"amount\":15","\"amount\":15,\"when\":\"target_boss\"","hero effect");
        Invalid("\"amount\":15","\"amount\":15,\"script\":\"x\"","script");
        Invalid("\"randomBonusMin\":1","\"randomBonusMin\":10","reversed");
        Invalid("\"mind\":{","\"mind\":{\"sfxKey\":\"missing\",","sfxKey");
        mod.Table("SkillEffects",effects);
        mod.Table("SkillConfig",skills.Replace("\"self\"","\"melee\""));
        mod.Reject("targetTag",check);
        mod.Table("SkillConfig",skills.Replace("\"ranged\"","\"unknown\""));
        mod.Reject("targetTag",check);
        mod.Table("SkillConfig",skills.Replace("\"category\":\"ultimate\"","\"category\":\"upgrade\",\"replaces\":\"bad\""));
        mod.Reject("upgrade",check);
        mod.Table("SkillConfig",skills.Replace("\"category\":\"ultimate\"","\"category\":\"active\",\"learnBy\":\"story\""));
        mod.Reject("learn_skill",check);
        mod.Table("SkillConfig",skills.Replace("\"effectKey\":\"spark\"},","\"effectKey\":\"skill_effect_power_strike\"},"));
        mod.Table("SkillEffects",effects.Replace("\"spark\":{","\"skill_effect_power_strike\":{\"sfxKey\":null},\"spark\":{"));
        mod.Reject("sfxKey",check);
        Console.WriteLine("PASS custom effects, hero/target conditions, ranks, cooldowns, save rejection and invalid programs");
    }
}
