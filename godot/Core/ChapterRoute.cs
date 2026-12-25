using System;
using System.Linq;

namespace DragonRidge;

// Chapter starts play through earlier events using the same commands as a player.
// They never depend on a saved game or inject equipment, levels or rewards.
public static class ChapterRoute
{
    public static readonly string[] Stops = ["cavern", "boulder_mines", "luminara_plains",
        "dragon_shrine", "capital_road", "peak"];

    public static Adventure Start(Chapter data, string region)
    {
        if (!Stops.Contains(region)) throw new ArgumentOutOfRangeException(nameof(region), region, "Unknown chapter.");
        // Seed 707 reaches the seal guardian on the summit chapter’s first encounter.
        var a = Adventure.Begin(data, region == "peak" ? 707u : 700u);
        for (int i = 0; i < 1200; i++)
        {
            if (a.S.Stage == Stage.Village && Job(a) == "Explore" && Route(a) == region)
            {
                a.Depart(region);
                return a;
            }
            Step(a, 0);
        }
        throw new InvalidOperationException($"Route to {region} stalled at {a.Area.Key}, level {a.S.Level}.");
    }

    // Build a playable final battle using ordinary actions. The mage and the
    // dragon give the player two ranged options during the flight phase.
    public static Adventure Showdown(Chapter data)
    {
        // This route opens a three-guard flight phase and includes a dodge on the second guard.
        var game = Adventure.Begin(data, 732, true);
        for (int n = 0; n < 3200; n++)
        {
            if (game.S.Stage == Stage.Battle && game.Foe.Key == "netharion") return game;
            if (game.S.Stage == Stage.Village && game.S.Level >= 4 && (game.Stat(0) < 40 || game.Stat(3) < 60))
            {
                string subject = game.S.Fatigue >= 28 ? "home" : game.Stat(0) < 40 ? "strength" : "books";
                if (game.S.Actions < data.Schedule.Jobs[subject].Cost) PassWeek(game);
                else game.Train(subject);
            }
            else if (game.S.Stage == Stage.Village && Route(game) == "peak" && !game.Joined("silverwing"))
                game.ChangeParty(game.Joined("elena") ? "silverwing" : "elena");
            else Step(game, 0);
        }
        throw new InvalidOperationException($"Route to the dragon stalled at {game.Area.Key}, level {game.S.Level}.");
    }

    public static Move Turn(Adventure a)
    {
        if (a.Can(Move.Recover)) return Move.Recover;
        if (a.Can(Move.Legend)) return Move.Legend;
        if (a.Airborne && a.Can(Move.Wheel)) return Move.Wheel;
        if (a.Can(Move.Counter)) return Move.Counter;
        if (a.Can(Move.Vital) && a.CanExecute) return Move.Vital;
        if (a.Can(Move.Cry) && a.Effects.Cry == 0 && a.Foe.Hp >= a.MaxHealth && a.Incoming(false) < a.MaxHealth / 3)
            return Move.Cry;
        if (a.Can(Move.Skill)) return Move.Skill;
        if (a.Can(Move.Wheel)) return Move.Wheel;
        if (a.Can(Move.Potion) && a.S.Health <= a.Incoming(false) && a.Incoming(false) < a.PotionHeal)
            return Move.Potion;
        return Move.Strike;
    }

    public static string Route(Adventure a)
    {
        int level = a.S.Level;
        if (level < 3 || !a.Cleared(a.Zone("woods"))) return "woods";
        if (!a.Defeated("dark_mage") || level < 4) return "cavern";
        if (!a.P.Entered.Contains("eastern_wilds")) return "eastern_wilds";
        if (level < 5) return "cavern";
        if (level < 7 || !a.Defeated("shadow_whelp")) return "boulder_mines";
        if (a.NeedsAwakening) return "cavern";
        if (level < 10) return "boulder_pass";
        if (level < 12) return "luminara_plains";
        if (level < 13 || !a.Contact) return "luminara_ruins";
        if (!a.P.Entered.Contains("dragon_shrine")) return "dragon_shrine";
        if (level < 15) return "luminara_ruins";
        if (level < 17 || !a.Defeated("shadow_knight")) return "capital_road";
        if (level < 18 || !a.P.Entered.Contains("capital_underground")) return "capital_underground";
        return "peak";
    }

    public static int ArmorUpgrade(Adventure a) => a.ArmorStock
        .Where(i => a.Map.Armor[i-1].Bonus > a.ArmorBonus)
        .OrderBy(i => a.Map.Armor[i-1].Bonus)
        .FirstOrDefault();

    public static string Job(Adventure a)
    {
        if (a.NeedsAwakening && !a.BladeEquipped)
        {
            if (a.S.Gold >= a.GearPrice(a.Map.Blade)) return "Blade";
            return a.Can(Errand.Smith) ? "Smith" : "Week";
        }
        int upgrade = ArmorUpgrade(a);
        if (upgrade > 0 && a.GearPrice(a.Map.Armor[upgrade-1]) + a.InnRest.Gold <= a.S.Gold)
            return "Armor";
        var area = a.Zone(Route(a));
        if (a.S.Actions < area.Cost) return "Week";
        if (a.S.Fatigue >= 60 || a.S.Health < a.MaxHealth * .65 || area.Key == "peak" && a.S.Health < a.MaxHealth)
        {
            if (a.Can(Errand.Inn)) return "Inn";
            if (a.Can(Errand.Smith)) return "Smith";
            return "Week";
        }
        return "Explore";
    }

    public static void PassWeek(Adventure a)
    {
        a.Do(Errand.NextWeek);
        ReadWeek(a);
        while (a.S.Stage is Stage.Crossroad or Stage.Story) Step(a, 0);
    }

    private static void ReadWeek(Adventure a)
    {
        if (a.Choosing) a.ChooseWeek(a.ChoiceReason(0) == "" ? 0 : 1);
        a.LeaveWeek();
    }

    public static void Step(Adventure a, int reply)
    {
        switch (a.S.Stage)
        {
            case Stage.Opening or Stage.Story or Stage.Forest or Stage.Growth:
                a.ReadPage(true);
                break;
            case Stage.Answer: a.Reply(reply); break;
            case Stage.Crossroad: a.TakePath(0); break;
            case Stage.Weekly: ReadWeek(a); break;
            case Stage.Village:
                switch (Job(a))
                {
                    case "Blade": a.BuyWeapon(a.Map.Weapons.Length); break;
                    case "Armor": a.BuyArmor(ArmorUpgrade(a)); break;
                    case "Week": a.Do(Errand.NextWeek); break;
                    case "Inn": a.Do(Errand.Inn); break;
                    case "Smith": a.Do(Errand.Smith); break;
                    case "Explore": a.Depart(Route(a)); break;
                    default: throw new InvalidOperationException("Unknown activity.");
                }
                break;
            case Stage.Battle:
                var turn = Turn(a);
                a.Act(turn, a.Airborne && turn == Move.Legend && a.CanAimRear(turn));
                break;
            case Stage.Report: a.ReturnHome(); break;
            default: throw new InvalidOperationException($"Route has reached {a.S.Stage}.");
        }
    }
}
