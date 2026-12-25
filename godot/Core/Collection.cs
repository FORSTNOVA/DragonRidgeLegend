using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

// Keep a per-run high-water mark. Restoring the same manual save cannot farm
// lifetime kills, and starting a new cycle never resets the gallery.
public sealed class RecordBook
{
    public HashSet<string> Earned { get; init; } = [];
    public HashSet<string> Endings { get; init; } = [];
    public Dictionary<Guid, int> Victories { get; init; } = [];
    // Electron records a cumulative count across NG+ but no run ID. Importing
    // several checkpoints must not add their shared history more than once.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ImportedKills { get; set; }
    [JsonIgnore] public int Kills => checked(ImportedKills + Victories.Values.Sum());

    public static RecordBook Load(string path, Chapter data)
    {
        var book = Documents.Read<RecordBook>(File.ReadAllText(path));
        if (!book.Earned.IsSubsetOf(data.Awards.Select(x => x.Key)) ||
            !book.Endings.IsSubsetOf(data.World.Endings.Select(x => x.Key)) ||
            book.Victories.Any(row => row.Key == Guid.Empty || row.Value < 1) ||
            book.ImportedKills < 0 || book.ImportedKills + book.Victories.Values.Sum(n => (long)n) > int.MaxValue)
            throw new InvalidDataException($"Invalid collection in {path}.");
        return book;
    }

    public void Save(string path) => Documents.Commit(path, this);

    public bool Capture(Adventure a)
    {
        int before = Kills;
        int pages = Earned.Count + Endings.Count;
        int local=a.L.Kills;
        if (a.S.Original is { } original)
        {
            ImportedKills=Math.Max(ImportedKills,original.Kills);
            local-=original.Kills;
            Earned.UnionWith(original.Awards);
        }
        if (local > 0 && (!Victories.TryGetValue(a.L.Run, out int saved) || local > saved))
            Victories[a.L.Run] = local;
        Endings.UnionWith(a.P.Endings);
        foreach (var award in a.Data.Awards)
            if (!Earned.Contains(award.Key) && Reached(a, award)) Earned.Add(award.Key);
        return pages != Earned.Count + Endings.Count || Kills != before;
    }

    private bool Reached(Adventure a, Award award)
    {
        string param = award.Parameter;
        return award.Condition switch
        {
            "kill_count" => Kills >= int.Parse(param),
            "hero_level" => a.S.Level >= int.Parse(param),
            "gold_amount" => a.S.Gold >= int.Parse(param),
            "skills_learned" => a.Arts.Count(skill => a.S.Level >= skill.Level) >= int.Parse(param),
            "combo_streak" => a.L.BestStreak >= int.Parse(param),
            "survive_at_one_hp" => a.L.Survived || a.S.Health == 1,
            "own_item" when param == "weapon_4" => a.BladeEquipped,
            "zone_cleared" => a.Cleared(a.Zone(param)),
            "boss_defeated" when param == "enemy_dragon_boss" => a.Defeated("netharion"),
            _ => throw new InvalidDataException($"Unknown achievement condition: {award.Key}/{award.Condition}/{param}.")
        };
    }
}
