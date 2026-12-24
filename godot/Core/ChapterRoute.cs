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
        var a = Adventure.Begin(data, 700);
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

    public static Move Turn(Adventure a)
    {
        if (a.Can(Move.Recover)) return Move.Recover;
        if (a.Can(Move.Legend)) return Move.Legend;
        if (a.Can(Move.Counter)) return Move.Counter;
        if (a.Can(Move.Vital) && a.Battle.Health * 10 <= a.Foe.Hp * 3) return Move.Vital;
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
        if (level < 10) return "boulder_pass";
        if (level < 12) return "luminara_plains";
        if (level < 13 || !a.Contact) return "luminara_ruins";
        if (!a.P.Entered.Contains("dragon_shrine")) return "dragon_shrine";
        if (level < 15) return "luminara_ruins";
        if (level < 17 || !a.Defeated("shadow_knight")) return "capital_road";
        if (level < 18 || !a.P.Entered.Contains("capital_underground")) return "capital_underground";
        return "peak";
    }

    public static string Job(Adventure a)
    {
        if (a.P.Armor < a.Map.Armor.Length && a.GearPrice(a.Map.Armor[a.P.Armor]) + a.InnPrice <= a.S.Gold)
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
            case Stage.Weekly: ReadWeek(a); break;
            case Stage.Village:
                switch (Job(a))
                {
                    case "Armor": a.BuyArmor(a.P.Armor + 1); break;
                    case "Week": a.Do(Errand.NextWeek); break;
                    case "Inn": a.Do(Errand.Inn); break;
                    case "Smith": a.Do(Errand.Smith); break;
                    case "Explore": a.Depart(Route(a)); break;
                    default: throw new InvalidOperationException("Unknown activity.");
                }
                break;
            case Stage.Battle: a.Act(Turn(a)); break;
            case Stage.Report: a.ReturnHome(); break;
            default: throw new InvalidOperationException($"Route has reached {a.S.Stage}.");
        }
    }
}
