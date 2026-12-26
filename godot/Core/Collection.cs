using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

public record Award(string Key, string Name, string Description, string Condition, string Parameter, string Id)
{
    [JsonIgnore] internal Func<Adventure, int, bool> Reached { get; private set; } = null!;

    // Parse the original condition grammar once at the data boundary. During play
    // a malformed rule can never be mistaken for an unearned achievement.
    internal void Bind(Chapter chapter)
    {
        string param = Parameter;
        InvalidDataException Invalid() => new($"Invalid achievement condition {Key}/{Condition}/{param}.");
        int Threshold(string text) => int.TryParse(text,System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,out int n) && n is >= 1 and <= 1000000 ? n : throw Invalid();

        switch (Condition)
        {
            case "survive_at_one_hp" when param == "1":
                Reached = (a,_) => a.L.Survived || a.S.Health == 1;
                break;
            case "own_item":
                int tier = Array.FindIndex(chapter.World.Weapons,w => w.Id == param || w.Key == param ||
                    w.Id == "weapon_" + param || w.Key == "weapon_" + param) + 1;
                if (tier == 0) throw Invalid();
                Reached = (a,_) => a.WeaponTier == tier;
                break;
            case "zone_cleared" when chapter.World.Regions.Any(r=>r.Key == param):
                Reached = (a,_) => a.Cleared(a.Zone(param));
                break;
            case "boss_defeated":
                string boss = param switch
                {
                    "enemy_dragon_boss" => "netharion", "enemy_dark_mage" => "dark_mage",
                    "enemy_dark_knight" => "shadow_knight", _ => param
                };
                if (!chapter.Foes.Any(f => f.Key == boss)) throw Invalid();
                Reached = (a,_) => a.Defeated(boss) || boss != param && a.Defeated(param);
                break;
            case "story_flag" when chapter.Conditions.ContainsKey(param):
                Reached = (a,_) => a.Flag(param);
                break;
            case "ending_achieved" when chapter.World.Endings.Concat(chapter.Extra.Conclusions).Any(e=>e.Key == param):
                Reached = (a,_) => a.P.Endings.Contains(param);
                break;
            case "exam_passed" when param is "D" or "C" or "B" or "A" or "S":
                Reached = (a,_) => a.G.Passed.Contains(param);
                break;
            case "attr_threshold" or "npc_affinity":
                if (param.Split('|') is not [string part,string amount]) throw Invalid();
                int threshold = Threshold(amount);
                if (Condition == "attr_threshold")
                {
                    int index = Schedule.Attribute(part);
                    Reached = (a,_) => a.Stat(index) >= threshold;
                }
                else
                {
                    var npc = chapter.Guild.Residents.SingleOrDefault(n=>n.Key==part || "npc_"+n.Key==part);
                    if (npc == null) throw Invalid();
                    Reached = (a,_) => a.Relation(npc.Key).Affinity >= threshold;
                }
                break;
            default:
                int need = Threshold(param);
                Reached = Condition switch
                {
                    "kill_count" => (_,kills) => kills >= need,
                    "hero_level" => (a,_) => a.S.Level >= need,
                    "gold_amount" => (a,_) => a.S.Gold >= need,
                    "skills_learned" => (a,_) => a.Arts.Count(s => a.S.Level >= s.Level) >= need,
                    "combo_streak" => (a,_) => a.L.BestStreak >= need,
                    "attr_all_threshold" => (a,_) => Enumerable.Range(0,6).All(i=>a.Stat(i)>=need),
                    "attr_max_threshold" => (a,_) => Enumerable.Range(0,6).Any(i=>a.Stat(i)>=need),
                    _ => throw Invalid()
                };
                break;
        }
    }
}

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
            !book.Endings.IsSubsetOf(data.Endings.Select(x => x.Key)) ||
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
        Earned.UnionWith(a.P.Story.Awards);
        foreach (var award in a.Data.Awards)
            if (!Earned.Contains(award.Key) && award.Reached(a,Kills)) Earned.Add(award.Key);
        return pages != Earned.Count + Endings.Count || Kills != before;
    }

}
