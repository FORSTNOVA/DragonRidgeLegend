using DragonRidge;
using System.Text.Json.Nodes;

static class Company
{
    private static void Finish(Adventure a)
    {
        while (a.S.Stage is Stage.Story or Stage.Forest or Stage.Growth or Stage.Opening or Stage.Answer or Stage.Crossroad)
            ChapterRoute.Step(a,0);
    }

    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        void Denied(Action command, string label)
        {
            try
            {
                command();
                throw new Exception("Illegal command accepted: " + label);
            }
            catch (InvalidOperationException e) { check(e.Message.Length > 0, label); }
        }
        void Invalid(Action<JsonObject> change, string tag)
        {
            var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            change(node["Guild"]!.AsObject());
            string scratch = path + ".invalid";
            File.WriteAllText(scratch, node.ToJsonString());
            try
            {
                Adventure.Load(data, scratch);
                throw new Exception($"Invalid {tag} save accepted.");
            }
            catch (InvalidDataException e) { check(e.Message.Contains(scratch), tag); }
            File.Delete(scratch);
        }
        Adventure Reload(Adventure a)
        {
            a.Save(path);
            var original = File.ReadAllBytes(path);
            var loaded = Adventure.Load(data,path);
            loaded.Save(path);
            check(original.SequenceEqual(File.ReadAllBytes(path)), "party save round trip");
            return loaded;
        }
        foreach (string id in new[] {"answer","battle","dragon","ending","story","village"})
        {
            var fixture = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fixtures",$"v2-{id}.json"));
            File.WriteAllBytes(path,fixture);
            var imported = Adventure.Load(data,path);
            check(imported.S.Version == Journey.CurrentVersion && imported.G.Lineup.Count == 0 &&
                imported.G.Passed.Count == 0 && imported.G.Bonds.Values.All(b => b.Affection == 0), "v2 clean upgrade");
            imported = Reload(imported);
            string archive = Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".v2-*.bak").Single();
            check(fixture.SequenceEqual(File.ReadAllBytes(archive)), "v2 archive byte parity");
            File.Delete(archive);
            var former = JsonNode.Parse(fixture)!.AsObject();
            var next = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            next.Remove("Guild");
            next.Remove("Legacy");
            next["Version"] = 2;
            check(JsonNode.DeepEquals(former,next), $"v2 original state preserved: {id}");
            for (int n=0; imported.S.Stage is not (Stage.Choice or Stage.Finale) && n<1200; n++)
                ChapterRoute.Step(imported,0);
            if (imported.S.Stage == Stage.Choice) imported.Decide("purification");
            Finish(imported);
            check(imported.S.Stage == Stage.Finale && imported.HasMedallion,"v2 to final " + id);
        }
        Console.WriteLine("PASS 6 v2 saves upgraded and archived exactly, including ongoing boss and finale");

        var starter = Adventure.Begin(data,700);
        Finish(starter);
        Denied(() => starter.ChangeParty("elena"),"early invite");
        Denied(() => starter.Socialize("elena","chat"),"remote interaction");
        Denied(() => starter.Talk("mordred","mordred_challenge"),"remote challenge");
        Denied(() => starter.Socialize("hans","gift"),"gift too early");
        Denied(() => starter.BuyWeapon(1),"insufficient gold");
        starter.Do(Errand.Smith);
        int beforeWeapon = starter.Attack;
        starter.BuyWeapon(1);
        check(starter.S.Gold == 26 && starter.WeaponTier == 1 && starter.Attack == beforeWeapon + 3,"wooden sword");
        Denied(() => starter.BuyWeapon(1),"repurchase");
        starter.Talk("hans","hans_bargain");
        check(!starter.G.Bargain && starter.Relation("hans").Affection == 0,"low charm bargain rejected");
        Denied(() => starter.Talk("hans","hans_chat"),"conversation repeated");
        starter.Socialize("hans","chat");
        starter.Socialize("hans","chat");
        Denied(() => starter.Socialize("hans","chat"),"weekly cap");
        starter.Socialize("martha","chat");
        Denied(() => starter.Socialize("mia","chat"),"patience");
        starter = Reload(starter);
        check(starter.Relation("hans").Weekly == 2 && starter.Patience == 0, "social counters");
        ChapterRoute.PassWeek(starter);
        check(starter.Patience == 3 && starter.Relation("hans").Weekly == 0 && !starter.Relation("hans").Talked, "reset social");
        for (int i=0;i<10;i++) starter.Train("charm");
        starter.Talk("hans","hans_bargain");
        ChapterRoute.PassWeek(starter);
        starter.Do(Errand.Smith);
        int price = starter.GearPrice(data.World.Armor[0]);
        int gold = starter.S.Gold;
        starter.BuyArmor(1);
        check(price == (int)(35*(1-starter.Stat(4)*.003))*9/10 && starter.S.Gold == gold-price && !starter.G.Bargain,"one purchase discount");
        ChapterRoute.PassWeek(starter);
        ChapterRoute.PassWeek(starter);
        check(starter.G.Passed.SetEquals(["D"]) && starter.TrainingBonus == 10, "D automatic exam");
        Denied(() => starter.Resit("D"),"repeat pass");
        Denied(() => starter.Resit("C"),"early re-exam");
        var towns = new HashSet<string>();
        var memories = new HashSet<string>();
        foreach (var (level,town) in new[] {(1,0),(5,1),(10,2),(15,3),(18,3)})
        {
            var trip = Adventure.Begin(data,700);
            for (int n=0; n<1200 && !(trip.S.Stage == Stage.Village && trip.S.Level >= level); n++)
                ChapterRoute.Step(trip,0);
            trip.Travel(town);
            Finish(trip);
            foreach (var npc in trip.Residents.ToArray())
            {
                var key = npc.Key;
                if (!towns.Add(key)) continue;
                check(trip.Greeting(key).Length != 0 && trip.Topics(key).Length >= 2, "town table "+key);
                for (int week=0; week<18 && trip.Relation(key).Affection < 65; week++)
                {
                    ChapterRoute.PassWeek(trip);
                    Finish(trip);
                    trip.Talk(key,trip.Topics(key)[0].Key);
                    Finish(trip);
                    for(int n=0;n<2;n++)
                    {
                        var visits = trip.Outings.Where(o=>trip.SocialReason(key,o)=="").ToArray();
                        if (visits.Length == 0) break;
                        trip.Socialize(key,visits[^1].Key);
                        if (trip.S.Stage == Stage.Story) trip = Reload(trip);
                        Finish(trip);
                    }
                }
                foreach (string scene in new[]{"first_"+key,"trust_"+key})
                {
                    check(trip.P.Read.Count(s=>s==scene)==1 && !trip.P.Queue.Contains(scene), "one-time memory " + scene);
                    memories.Add(scene);
                }
                check(trip.Relation(key).Affinity > 0 && trip.Relation(key).Title.Length>0,"bond "+key);
            }
        }
        check(towns.Count == 34 && memories.Count == 68,"all four town rosters");
        Console.WriteLine($"PASS {towns.Count} residents, {memories.Count} personal scenes, conversation gates, AP, patience, shop and exam");

        var run = CompanionRoute.Prepare(data,CompanionRoute.AmbushSeed);
        int max = run.MaxHealth, attack = run.Attack, defense = run.Defense;
        check(run.G.Passed.SetEquals(["D","C","B","A"]) && run.Relation("elena").Closeness == 30, "natural gates");
        run.Talk("mordred","mordred_challenge");
        check(run.G.MordredChallenge, "local challenge");
        foreach (var fighter in run.Companions)
        {
            run.ChangeParty(fighter.Key);
            check(run.CurrentScene == "invite_"+fighter.Key, "recruitment story");
            run = Reload(run);
            Finish(run);
        }
        check(run.Attack==attack*110/100 && run.MaxHealth==max*125/100 && run.Defense==defense*125/100, "passive stacking");
        for (int initial = 1; initial <= run.MaxHealth; initial++)
        {
            run.S.Health = initial;
            run.ChangeParty("silverwing");
            int without = run.S.Health;
            check(run.MaxHealth == max && without >= 1 && without <= max, "remove health passive");
            run.ChangeParty("silverwing");
            int restored = run.S.Health;
            check(run.S.Stage == Stage.Village && restored <= initial && initial - restored <= 1, "no free heal or duplicate scene");
            run.ChangeParty("silverwing");
            check(run.S.Health == without, "stable health on repeated dismissal");
            run.ChangeParty("silverwing");
            check(run.S.Health == restored, "stable health on repeated recruitment");
        }
        const int missing = 38;
        run.S.Health = run.MaxHealth - missing;
        Denied(() => run.Shift("elena"),"front full");
        run.Shift("hero");
        Denied(() => run.Shift("mordred"),"empty front");
        run.Shift("hero");
        run.Depart("boulder_pass");
        check(run.HasRear && run.S.Health==run.MaxHealth-missing+run.MaxHealth/20, "healing at battle start");
        run = Reload(run);
        Invalid(g => g["Bonds"]!["elena"]!["Affection"]=210, "invalid bond");
        Invalid(g => g["Battle"]!["Allies"]!["alwyn"]!["Hp"]=91, "invalid member");
        Invalid(g => g["Battle"]!["ReserveDamage"]=999, "invalid back row");
        Invalid(g => g["Battle"]!["ReserveBleed"]=1, "undamaged back row bleeding");
        Invalid(g => g["Battle"]!["Allies"]!.AsObject().Remove("lina"), "missing member");
        Invalid(g => g["Talents"]!.AsArray().Add("undefined"), "invalid talent");
        Invalid(g => g["Passed"]!.AsArray().Add("S"), "invented exam");
        Denied(() => run.ChangeParty("elena"), "dismiss in battle");
        Denied(() => run.Assist("mordred",true),"melee cannot cross front line");
        run.Shift("hero");
        run.Shift("hero");
        Denied(() => run.Shift("hero"),"battle switch limit");
        var blocked = Adventure.Load(data,path);
        blocked.Shift("hero");
        blocked.Team.Allies["mordred"].Hp = 1;
        var protect = blocked.Act(Move.Guard);
        check(protect.Target=="mordred" && blocked.Team.Allies["mordred"].Hp==0 &&
            protect.Support is { Target: "elena" } && blocked.Team.Allies["elena"].Hp < 40,
            "no front left, second attack selects lowest living constitution");
        var wheel = Adventure.Load(data, path);
        wheel.Effects.Rally = 3;
        var spin = wheel.Act(Move.Wheel);
        check(spin.Splash >= 65 && spin.Damage >= 75 && spin.Support == null && !spin.Countered &&
            wheel.Effects.Rally == 1 && wheel.S.Report!.Experience == 155, "whirlwind hits both, consumes one rally per target, stops both attacks");
        foreach (string key in run.G.Lineup.Keys)
        {
            var separate = Adventure.Load(data,path);
            var result = separate.Assist(key);
            check(result.Move==Move.Assist && separate.Round == 2 && (result.Damage>0 || result.Splash>0), "one ally turn "+key);
            if (key == "adrian") check(result.Heal > 0, "holy light");
            if (key == "lina") check(result.Splash == result.Damage && result.Support == null && separate.S.Report!.Experience == 155,
                "area attack granted both rewards once");
            if (key != "lina")
            {
                check(separate.S.Stage == Stage.Battle && result.Support != null &&
                    separate.Team.Allies[key].Cooldown==separate.Member(key).Cooldown,
                    "cooldown across wave");
                Denied(()=>separate.Assist(key),"cooldown active");
            }
        }
        run = Adventure.Load(data,path);
        run.Shift("hero");
        int hp = run.S.Health;
        var direct = run.Assist("adrian",true);
        check(direct.Splash>0 && direct.Splash<run.Rear.Hp && direct.Damage==0 && run.Battle.Health==run.Foe.Hp &&
            direct.Support is { Target: "mordred", Damage: > 0 } && direct.Countered &&
            run.Team.Allies["mordred"].Hp == 70 - direct.Received - direct.Support.Damage &&
            run.S.Health>hp, "partial back-row hit, heal and two interceptions");
        run = Reload(run);
        int rear = run.RearHealth;
        run.Assist("elena");
        check(run.Foe.Key=="mountain_bandit" && run.Battle.Health==rear && !run.HasRear,"rear damage promoted");
        run = Reload(run);
        run.Assist("alwyn");
        check(run.S.Report!.Experience == 155 && run.Effects.Fallen.Count==2,"two rewards");
        run.ReturnHome();
        check(run.HeroFront && run.Team.Allies.Count == 0,"temporary positions end with battle");
        Console.WriteLine("PASS six invitations and combat skills, cooldowns, formation, area and rear targets, invalid-save rejection");

        TestAmbush(data, path, check);
        TestSquadEndings(data, path, check);
        TestGrowth(data, path, check);
    }

    private static void TestAmbush(Chapter data, string path, Action<bool,string> check)
    {
        // Reach the pass before the level-nine upgrade so both enemies survive the opening AoE.
        var run = Adventure.Begin(data,699);
        for (int i = 0; i < 600 && !(run.S.Stage == Stage.Battle && run.HasRear); i++)
            ChapterRoute.Step(run,0);
        check(run.S.Stage == Stage.Battle && run.HasRear && run.G.Lineup.Count == 0, "solo ambush");
        int hp = run.S.Health;
        var turn = run.Act(Move.Wheel);
        check(turn.Support is { Damage: > 0 } && turn.Received > 0 &&
            hp - run.S.Health == turn.Received + turn.Support.Damage, "both enemies act against solo hero");
        check(run.Effects.Bleed == 2 && run.Team.ReserveBleed == 2 &&
            run.RearHealth == run.Rear.Hp - turn.Splash && run.Battle.Health == run.Foe.Hp - turn.Damage,
            "whirlwind applies independent damage and bleed");
        run.Save(path);
        var same = Adventure.Load(data,path);
        var first = run.Act(Move.Guard);
        var repeated = same.Act(Move.Guard);
        check(first == repeated && run.S.Seed == same.S.Seed && run.S.Health == same.S.Health,
            "second attack and both bleed ticks deterministic on reload");
        check(repeated.Splash == same.Rear.Hp / 20 && repeated.Damage == same.Foe.Hp / 20 &&
            same.Effects.Bleed == 1 && same.Team.ReserveBleed == 1, "both enemies bleed on guard");
        run = Adventure.Load(data,path);
        int expectedHp = run.RearHealth - run.Rear.Hp / 20;
        var smash = run.Act(Move.Skill);
        check(!smash.Countered && smash.Support != null && run.Foe.Key == "mountain_bandit" &&
            run.Battle.Health == expectedHp && run.Effects.Bleed == 1 && run.Team.ReserveBleed == 0,
            "promotion carries remaining HP and bleed after the rear's attack");
        run.Act(Move.Guard);
        check(run.Battle.Health == expectedHp - run.Foe.Hp / 20 && run.Effects.Bleed == 0, "last promoted tick");
        Console.WriteLine("PASS dual attacks, independent damage and bleeding, retarget and deterministic reload");
    }

    private static void TestSquadEndings(Chapter data, string path, Action<bool,string> check)
    {
        int reloads = 0;
        for (uint seed = 700; seed < 712; seed++)
        {
            var run = CompanionRoute.Prepare(data,seed);
            int rapport = run.Relation("elena").Closeness;
            check(rapport >= 30, $"Elena ready to join for seed {seed}");
            foreach (var member in run.Companions)
            {
                run.ChangeParty(member.Key);
                Finish(run);
            }
            var phases = new HashSet<int>();
            bool summons = false;
            for (int i = 0; i < 300 && run.S.Stage != Stage.Choice; i++)
            {
                if (run.S.Stage != Stage.Battle) ChapterRoute.Step(run,0);
                else
                {
                    run.Save(path);
                    run = Adventure.Load(data,path);
                    reloads++;
                    check(run.Team.Allies.Count == 6, "party preserved");
                    if (run.Foe.Key == "netharion") phases.Add(run.Effects.Phase);
                    if (run.HasRear && run.Foe.Key == "fire_lizard")
                    {
                        summons = true;
                        var area = run.Assist("lina");
                        check(area.Splash > 0 && run.Effects.Fallen.Count == 2 && run.Foe.Key == "netharion" &&
                            run.Team.Allies["elena"].Cooldown > 0, "two summons cleared before descent");
                    }
                    else if (run.Foe.Key == "netharion" && run.Effects.Phase == 1) run.Assist("elena");
                    else ChapterRoute.Step(run,0);
                    if (run.S.Report is { } report && data.Foes[report.Monster].Key=="netharion")
                        phases.Add(run.Effects.Phase);
                }
            }
            check(run.S.Stage == Stage.Choice && phases.SetEquals([1,2,3]) && summons, $"party summit {seed}");
            var economy = (run.S.Wins, run.S.Gold, run.S.Experience);
            foreach (var ending in run.Map.Endings)
            {
                LegacyCases.Select(run, ending);
                Finish(run);
                check(run.S.Stage == Stage.Finale && run.Ending.Key == ending.Key &&
                    (run.S.Wins, run.S.Gold, run.S.Experience) == economy, "no duplicate party rewards " + ending.Key);
            }
            run.ContinueAfterEnding();
            run.Save(path);
            var home = Adventure.Load(data,path);
            check(home.G.Lineup.Count == 6 && home.Team.Allies.Count == 0 && home.HasMedallion &&
                home.P.Endings.Count == 6 && home.Relation("elena").Closeness == rapport, $"all endings and party at home, seed {seed}, rapport {rapport}");
        }
        Console.WriteLine($"PASS 12 full squads at the summit, {reloads} combat reloads, six endings each");
    }

    private static void TestGrowth(Chapter data, string path, Action<bool,string> check)
    {
        var a = CompanionRoute.Prepare(data,700);
        int price = a.Tree.Sum(t => t.Cost);
        int boosts = 0;
        for(int i=0;i<1600 && (!a.G.Passed.Contains("S") || a.S.Gold<price);i++)
        {
            if (a.S.Stage == Stage.Story) Finish(a);
            else if (a.S.Actions < 2) ChapterRoute.PassWeek(a);
            else if (a.S.Fatigue > 46) a.Train("home");
            else if (a.BoostReason == "" && a.BaseStat(2) < 65)
            {
                a.Boost(2);
                boosts++;
                check(a.BoostReason != "", "boost weekly cap");
            }
            else if (a.BaseStat(2)<65) a.Train("combat");
            else if (a.BaseStat(3)<65) a.Train("magic");
            else if (a.BaseStat(1)<65) a.Train("speed");
            else if (a.BaseStat(4)<65) a.Train("speech");
            else if (a.BaseStat(5)<65) a.Train("spirit");
            else if (!a.G.Passed.Contains("S")) a.Resit("S");
            else a.Do(Errand.Smith);
        }
        check(boosts==3 && a.TrainingBonus==50 && a.S.Gold>=price, "S exam and economy");
        int hp=a.MaxHealth, attack=a.Attack, defense=a.Defense, gold=a.S.Gold;
        check(a.LearnReason(a.Tree[1]) != "", "cannot bypass tree");
        foreach (var t in a.Tree)
        {
            check(a.LearnReason(t)=="", "available talent "+t.Key);
            a.Learn(t.Key);
            check(a.LearnReason(t)=="已点亮","no duplicate "+t.Name);
        }
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.G.Talents.Count==19 && a.S.Gold==gold-price && a.MaxHealth>=hp+100 && a.Defense>defense &&
            a.Attack>attack && a.SecondChances==3 && a.CritChance>.2 && a.SpellBonus>.4 && a.Resistance>.5,
            "full tree benefits");
        if (!a.CanGo(a.Zone("peak"))) ChapterRoute.PassWeek(a);
        a.Depart("peak");
        Finish(a);
        check(a.Team.Shield == a.MaxHealth / 10 && a.Team.Shield > 0, "dragon shield");
        a.S.Health=1;
        a.Battle.Power=500;
        a.Battle.Intent=Intent.Heavy;
        int targetHp=a.Battle.Health;
        a.Act(Move.Guard);
        check(a.S.Health==1 && a.Team.DeathSaves==1 && a.Battle.Health<targetHp && a.Team.Shield==0, "thorns and first death save");
        a.Save(path);
        a=Adventure.Load(data,path);
        a.Battle.Power=500;
        a.Battle.Intent=Intent.Heavy;
        a.Act(Move.Guard);
        check(a.S.Health==1 && a.Team.DeathSaves==2, "second death save after reload");
        a.Battle.Power=500;
        a.Battle.Intent=Intent.Heavy;
        a.Act(Move.Guard);
        check(a.S.Health==1 && a.Team.DeathSaves==3, "indomitable will and two talents stack");
        a.Battle.Power=500;
        a.Battle.Intent=Intent.Heavy;
        a.Act(Move.Guard);
        check(a.S.Stage==Stage.Battle && a.S.Health==1 && a.L.WillSaved, "will saved once after the three passive charges");
        a.Save(path);
        a=Adventure.Load(data,path);
        a.Battle.Power=500;
        a.Battle.Intent=Intent.Heavy;
        a.Act(Move.Guard);
        check(a.S.Report is { Outcome: Outcome.Defeat } && a.WeaponTier==0 && a.P.Armor==0 &&
            a.G.Blessings==0 && a.S.Gold==0 && a.Contact && a.P.HasBlade && a.L.LostBlade, "death clears gear but not story");
        a.ReturnHome();
        Finish(a);
        int balance=a.S.Gold;
        a.ResetTalents();
        check(!a.CanReset && a.G.Talents.Count==0 && a.S.Gold==balance+price/2 &&
            a.MaxHealth==hp && a.Defense==defense-a.Map.Armor[^1].Bonus && a.Attack==attack-a.Map.Blade.Bonus,
            "respec and exact refund, without equipment");
        Console.WriteLine("PASS 5 exams, 19 talents, three boosts, thorns, three passive saves, will, gear loss, reset and refund");
    }
}
