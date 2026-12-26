using DragonRidge;

static class DragonCases
{
    public static void Flight(Adventure run, string path, Action<bool,string> check)
    {
        foreach (var key in new[] { "elena", "mordred" })
        {
            run.ChangeParty(key);
            run.ReadPage(true);
        }
        for (int i = 0; i < 400 && !(run.S.Stage == Stage.Battle && run.Foe.Key == "netharion"); i++)
            ChapterRoute.Step(run,0);
        int guardCount = run.Dragon.Guards.Count+2;
        int hp = run.Foe.Hp;
        run.Act(Move.Skill);
        check(run.Airborne && run.Dragon.Guards.Count == guardCount && run.Battle.Health <= hp/2 &&
            run.Dragon.Guards.All(g => g.Health == 35), "two unscaled summons keep the existing escort");
        run.Save(path);
        Adventure Load() => Adventure.Load(run.Data,path);
        int remaining = run.Battle.Health;
        var strike = run.Act(Move.Strike);
        var replay = Load();
        check(replay.Act(Move.Strike) == strike && run.EscortHealth == replay.EscortHealth &&
            run.S.Seed == replay.S.Seed && run.L.Seed == replay.L.Seed &&
            strike.Damage == 0 && strike.Splash > 0 && run.Battle.Health == remaining &&
            strike.Support?.Next != null && run.Dragon.Guards.Count == 2, "intercept, two blows and deterministic reload");

        var piercing = Load();
        var shot = piercing.Assist("elena",true);
        check(shot.Damage > 0 && shot.Splash == 0 && piercing.Battle.Health < remaining &&
            !piercing.Escorted && piercing.Effects.Phase == 3 && piercing.Effects.Fallen.Count == 0,
            "ranged ally forces landing, no rewards for dispelled lizards");
        var sword = Load();
        var slash = sword.Assist("mordred");
        check(slash.Splash > 0 && slash.Damage == 0 && sword.Battle.Health == remaining, "melee partner targets closest lizard");

        var sweep = Load();
        var wheel = sweep.Act(Move.Wheel);
        check(wheel.Damage >= remaining && wheel.Splash >= 35 && sweep.S.Report?.Outcome==Outcome.Victory &&
            sweep.Effects.Fallen.Select(i=>sweep.Data.Foes[i].Key).SequenceEqual(Enumerable.Repeat("fire_lizard",guardCount).Append("netharion")) &&
            sweep.Effects.Phase == 3 && !sweep.Escorted && sweep.Effects.Bleed == 0,
            "wheel kills every guard and carries lethal damage through the landing exactly once");
        // Increase enemy HP in a test pack to stay airborne. The same targets must
        // carry their own bleed and shatter through the next saved turn.
        int id = Array.FindIndex(run.Data.Foes, m => m.Key == "fire_lizard");
        var foes = run.Data.Foes.ToArray();
        foes[id] = foes[id] with { Hp=600 };
        int boss = run.Battle.Monster;
        foes[boss] = foes[boss] with { Hp=1200 };
        var tough = Adventure.Load(run.Data with { Foes=foes },path);
        foreach (var guard in tough.Dragon.Guards) guard.Health = 600;
        tough.Battle.Health = tough.Foe.Hp/2;
        tough.Effects.Excess = 0;
        tough.Save(path);
        Adventure Repeat() => Adventure.Load(tough.Data, path);
        check(tough.ChooseGuard(Move.Break,"hero",false) && tough.ChooseGuard(Move.Assist,"elena",false) &&
            !tough.ChooseGuard(Move.Assist,"elena",true) && !tough.ChooseGuard(Move.Wheel,"hero",false) &&
            !tough.ChooseGuard(Move.Assist,"lina",false), "only single attacks that reach the front need a target");
        var second = Repeat();
        var once = second.Act(Move.Break,guard:1);
        check(once == Repeat().Act(Move.Break,guard:1) &&
            second.Dragon.Guards[0].Health == 600 && second.Dragon.Guards[0].Shatter == 0 &&
            second.Dragon.Guards[1].Health < 600 && second.Dragon.Guards[1].Shatter > 0 &&
            second.GuardDefense(1) < second.GuardDefense(0), "aimed shatter and target defense survive replay");
        var ally = Repeat();
        var aimed = ally.Assist("elena",guard:1);
        check(aimed.Damage == 0 && aimed.Splash > 0 && ally.Dragon.Guards[0].Health == 600 &&
            ally.Dragon.Guards[1].Health == 600 - aimed.Splash, "ally hits the selected lizard only");
        foreach (var (action, index) in new[] { (Move.Strike,-1), (Move.Break,guardCount), (Move.Guard,1) })
        {
            var invalid = Repeat();
            try
            {
                invalid.Act(action,guard:index);
                throw new Exception($"Accepted invalid target {index} for {action}.");
            }
            catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "guard")
            {
                check(invalid.Act(Move.Break,guard:1) == once, "invalid target consumed no resources or random draws");
            }
        }
        tough.Act(Move.Break);
        check(tough.Dragon.Guards[0].Shatter > 0 && tough.Dragon.Guards[1].Shatter==0 && tough.Effects.Shatter==0,
            "front shatter does not affect the dragon");
        tough.Battle.Energy = tough.Rules.EnergyMax;
        tough.Act(Move.Wheel);
        int bleed = (int)tough.Data.Skills[Move.Wheel][1].Values["debuffDuration"]-1;
        check(tough.Airborne && tough.Dragon.Guards.All(g => g.Bleed == bleed) && tough.Effects.Bleed == bleed,
            $"separate bleeds, phase {tough.Effects.Phase}, dragon {tough.Effects.Bleed}, expected {bleed}");
        tough.Save(path);
        var tick = Adventure.Load(tough.Data,path);
        check(tough.Act(Move.Guard) == tick.Act(Move.Guard) && tick.EscortHealth == tough.EscortHealth &&
            tick.Airborne && tick.Dragon.Guards.All(g => g.Bleed == bleed-1), "guard HP, bleed, shatter and independent counters reload");
        Console.WriteLine("PASS airborne targeting, melee, ranged, group, reinforcements, separate bleed, shatter and replay");
    }

    public static void Verify(Chapter data, string path, Action<bool,string> check)
    {
        void Seek(Adventure run,string name)
        {
            for (int i=0;i<650 && !(run.S.Stage == Stage.Battle && run.Foe.Key == name);i++)
                ChapterRoute.Step(run,0);
            check(run.S.Stage == Stage.Battle && run.Foe.Key == name, "reach " + name);
        }
        Adventure Reload(Adventure run)
        {
            run.Save(path);
            var next = Adventure.Load(data,path);
            check(run.Battle.Intent == next.Battle.Intent && run.Battle.Power == next.Battle.Power &&
                run.TargetKey == next.TargetKey && run.Incoming(false) == next.Incoming(false), "boss plan on reload");
            return next;
        }
        var solo = ChapterRoute.Start(data,"peak");
        Seek(solo,"netharion");
        check(solo.Battle.Intent == Intent.Claws,"claws first");
        var marked = Reload(solo);
        marked.Act(Move.Guard);
        check(marked.Battle.Intent == Intent.Breath,"breath follows claws");
        marked.Act(Move.Guard);
        check(marked.MarksOn("hero")==1 && marked.Dragon.Marks["hero"].Remaining==3 &&
            marked.Battle.Intent==Intent.Breath,"erosion applied");
        marked=Reload(marked);
        marked.Act(Move.Guard);
        check(marked.MarksOn("hero")==2 && marked.Battle.Intent==Intent.Claws,"two stacks and cycle restarts");
        marked.Act(Move.Guard);
        check(marked.Dragon.Marks["hero"].Remaining==2,"mark timer");
        while (solo.Foe.Key == "netharion" && solo.Effects.Phase == 1) solo.Act(ChapterRoute.Turn(solo));
        while (solo.Foe.Key == "fire_lizard") solo.Act(ChapterRoute.Turn(solo));
        check(solo.Battle.Intent == Intent.FallingFire && solo.TargetKey=="hero","solo falling fire");
        var fire = solo.Act(Move.Guard);
        check(fire.Events.Burned && solo.Battle.Intent==Intent.Barrage && solo.Dragon.Burn == 3,"burn and barrage");
        var copy = Reload(solo);
        var tick=solo.Act(Move.Guard);
        check(tick.Burn == solo.MaxHealth/20 && tick == copy.Act(Move.Guard) && solo.Dragon.Burn == 2,
            "burn and back-rank barrage after reloading");
        solo.S.Seed = 700; // Land the transition hit instead of rolling a dodge.
        var overkill=Reload(solo);
        var finish=overkill.Act(Move.Strike);
        check(solo.Battle.Health>finish.Damage && solo.Battle.Health<=finish.Damage+solo.Foe.Hp*5/100 &&
            overkill.S.Report?.Outcome==Outcome.Victory,"the 5% landing cost can end the fight");
        // Also exercise a nonlethal landing from the top of phase two.
        solo.Battle.Health=solo.Foe.Hp/2;
        int beforeLanding=solo.Battle.Health;
        var landing = solo.Act(Move.Strike);
        check(landing.Damage>0 && solo.S.Stage==Stage.Battle && solo.Battle.Intent==Intent.Roar &&
            solo.Battle.Health==beforeLanding-landing.Damage-solo.Foe.Hp*5/100,
            $"final roar: hp {beforeLanding}/{data.Foes.Single(e=>e.Key=="netharion").Hp}, damage {landing.Damage}, stage {solo.S.Stage}");
        solo.Act(Move.Guard);
        check(solo.Exhausted && solo.EnemyDefense == solo.Foe.Defense/2 &&
            solo.StrikePreview(0) >= (solo.AttackNow-solo.EnemyDefense)*3/2,"exhaustion vulnerability");
        int hp=solo.S.Health;
        var pause = solo.Act(Move.Guard);
        check(pause.Received==0 && hp==solo.S.Health+pause.Burn && solo.Battle.Intent==Intent.Chaos,
            "exhausted turn has no counterattack");
        // Set a reproducible low will roll, then resume the real counterattack.
        solo.L.Seed=1;
        solo.Act(Move.Guard);
        check(solo.Dragon.Afraid && solo.Can(Move.Recover) && !solo.Can(Move.Strike), "fear disables attacks");
        solo=Reload(solo);
        solo.Act(Move.Recover);
        check(!solo.Dragon.Afraid && solo.Exhausted, "recovery from fear after save");

        var squad = CompanionRoute.Start(data);
        Seek(squad,"netharion");
        var flying = Reload(squad);
        squad.Act(Move.Guard);
        var front=squad.Team.Allies.Where(x=>x.Value.Hp>0 && squad.InFront(x.Key)).Select(x=>x.Key).ToArray();
        int before=squad.Team.Allies["elena"].Hp;
        var wave=squad.Act(Move.Guard);
        check(wave.Response == Intent.Breath && front.Length>0 && wave.Victims==front.Length+1 &&
            front.All(id=>squad.MarksOn(id)==1) && squad.MarksOn("hero")==1 &&
            squad.Team.Allies["elena"].Hp==before, "breath hits living front only");
        var backline = Reload(squad);
        backline.Shift("hero");
        check(backline.TargetKey != "hero" && backline.MarksOn("hero")==1,"switch changes breath target");
        backline.Act(Move.Guard);
        check(backline.MarksOn("hero")==1, "back row escaped second breath");

        var fullForce=Reload(flying);
        fullForce.Assist("silverwing");
        fullForce.Assist("lina");
        check(fullForce.S.Report?.Outcome==Outcome.Victory && fullForce.Effects.Fallen.Count==3,
            "lethal overflow settles once after both solo wave guards");
        // A stronger template leaves time for both rows and the final roar
        // after all six companions' offensive bonuses.
        var tougher=data.Foes.ToArray();
        int flightId=flying.Battle.Monster;
        tougher[flightId]=tougher[flightId] with { Hp=260 };
        flying.Save(path);
        flying=Adventure.Load(data with { Foes=tougher },path);
        flying.Battle.Health=flying.Foe.Hp;
        var opener=flying.Assist("elena");
        check(flying.Foe.Key=="fire_lizard",$"reach second wave damage={opener.Damage}, attack={flying.Attack}");
        flying.Assist("lina");
        check(flying.S.Stage==Stage.Battle && flying.Battle.Intent==Intent.FallingFire,$"squad reached the fire phase hit={opener.Damage}, stage={flying.S.Stage}");
        flying.Act(Move.Guard);
        check(flying.Battle.Intent==Intent.Barrage,"back row under fire");
        flying.Shift("hero");
        int back=flying.Team.Allies.Count(p=>p.Value.Hp>0 && !flying.InFront(p.Key))+1;
        var volley=flying.Act(Move.Guard);
        check(volley.Victims==back && back>1 && volley.Target=="hero","all living rear units targeted after switching");
        int airHp=flying.Battle.Health;
        var hit=flying.Act(Move.Strike);
        check(flying.S.Stage==Stage.Battle && flying.Battle.Intent==Intent.Roar,$"squad final roar hp={airHp}, hit={hit.Damage}, stage={flying.S.Stage}");
        flying.S.Health=10;
        check(flying.TargetKey != "hero" && flying.Team.Allies[flying.TargetKey].Hp == flying.Team.Allies.Values.Max(x=>x.Hp),
            "roar selects highest life");
        var knight=ChapterRoute.Start(data,"capital_road");
        Seek(knight,"shadow_knight");
        check(knight.L.Choices["way_warning"]==0, "trusted warning");
        knight.Battle.Health=knight.Foe.Hp/2+1;
        knight.L.Seed=1;
        knight.Act(Move.Strike);
        check(knight.Battle.Intent==Intent.Hesitate && knight.Incoming(false)==0,"trusted knight hesitates");
        var spared=Reload(knight).Act(Move.Guard);
        check(spared.Received==0 && spared.Summary.Contains("没有出剑"),"hesitation cancels damage");
        Console.WriteLine("PASS six dragon actions, ranks, erosion, burn, fear, exhaustion, threat, reloading, Mordred hesitation");
    }
}
