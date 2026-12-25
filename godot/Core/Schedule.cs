using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

public record Routine(string Id, string Name, int Cost, int Gold, int Fatigue, int Mood, int Income, int Score,
    Dictionary<string,double> Stats);
public record ConditionTier(int Min, int Max, string Label, double Rate);
public record Schedule(Dictionary<string,Routine> Jobs, ConditionTier[] Fatigue, ConditionTier[] Mood,
    int FatigueDecay, int MoodRegression, int Neutral, string Merchant, string Greeting,
    string InnName, string PotionName, string PotionDescription, string WeaponPool, string ArmorPool)
{
    public static int Attribute(string code) => code switch
    {
        "STR" => 0, "AGI" => 1, "CON" => 2, "INT" => 3, "CHA" => 4, "WIL" => 5,
        _ => throw new InvalidDataException($"Unknown attribute in ActivityConfig: {code}.")
    };

    [JsonIgnore] public int[] WeaponStock { get; private set; } = null!;
    [JsonIgnore] public int[] ArmorStock { get; private set; } = null!;

    private static int[] ParseStock(string list, Equipment[] items)
    {
        string[] ids = list.Split('|');
        var stock = ids.Select(id => Array.FindIndex(items, item => item.Id == id) + 1).ToArray();
        if (stock.Contains(0) || stock.Distinct().Count() != ids.Length)
            throw new InvalidDataException($"Unknown or duplicate item in ShopConfig pool '{list}'.");
        return stock;
    }

    public void Validate(WorldMap map)
    {
        WeaponStock = ParseStock(WeaponPool, map.Weapons);
        ArmorStock = ParseStock(ArmorPool, map.Armor);
        // Losing the story weapon before awakening must leave a way to buy it back.
        if (!WeaponStock.Contains(map.Weapons.Length) || map.Weapons[..^1].Any(w => w.Bonus >= map.Blade.Bonus))
            throw new InvalidDataException("ShopConfig must stock the hero blade as the strongest weapon.");
        static bool Complete(ConditionTier[] bands) => bands.Length == 5 && bands[0].Min == 0 && bands[^1].Max == 100 &&
            bands.All(t => t.Min <= t.Max && t.Rate > 0 && t.Label.Length > 0) &&
            bands.Zip(bands.Skip(1)).All(p => p.First.Max+1 == p.Second.Min);
        if (!Complete(Fatigue) || !Complete(Mood) || FatigueDecay < 1 || MoodRegression < 0 || Neutral is < 0 or > 100 ||
            !Jobs.Keys.ToHashSet().SetEquals(["combat","magic","smith","work","inn","home","books","strength","meditate"]) ||
            Jobs["inn"].Gold < 1 || Jobs.Values.Any(r => r.Cost is < 1 or > 5 || r.Name.Length == 0 || r.Stats.Values.Any(v => v <= 0)))
            throw new InvalidDataException("Invalid schedule or fatigue and mood tiers.");
        foreach (var code in Jobs.Values.SelectMany(r => r.Stats.Keys)) Attribute(code);
    }
}

public sealed partial class Adventure
{
    public int[] WeaponStock => Data.Schedule.WeaponStock;
    public int[] ArmorStock => Data.Schedule.ArmorStock;
    public Routine SmithJob => Data.Schedule.Jobs["smith"];
    public Routine InnRest => Data.Schedule.Jobs["inn"];
    public ConditionTier FatigueTier => Data.Schedule.Fatigue.Single(t => S.Fatigue >= t.Min && S.Fatigue <= t.Max);
    public ConditionTier MoodTier => Data.Schedule.Mood.Single(t => S.Mood >= t.Min && S.Mood <= t.Max);

    private Course Lesson(string key)
    {
        Routine task = Data.Schedule.Jobs[key];
        var text = new List<string>();
        if (task.Income > 0) text.Add($"金币 +{task.Income}");
        foreach (var (code, value) in task.Stats) text.Add($"{StatNames[DragonRidge.Schedule.Attribute(code)]} {value:0.##}");
        if (text.Count < 2) text.Add($"疲劳 {task.Fatigue:+0;-0;0}");
        if (text.Count < 2) text.Add($"心情 {task.Mood:+0;-0;0}");
        return new(key,task.Name,string.Join(" · ", text),task.Cost,0);
    }
}
