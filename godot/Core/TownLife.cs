using System;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    private const int EventLimit = 60;

    private void RecordEvent(string text)
    {
        L.Events.Insert(0, $"{Year} 年 {Month} 月第 {S.Week % 4 + 1} 周   ·   {text}");
        if (L.Events.Count > EventLimit) L.Events.RemoveAt(EventLimit);
    }

    private void Announce(string message)
    {
        S.Message = message;
        RecordEvent(message);
    }

    public string GuildRank => S.Level switch
    {
        >= 15 => "A级冒险者",
        >= 10 => "B级冒险者",
        >= 8 => "C级冒险者",
        >= 5 => "D级冒险者",
        _ => "见习冒险者"
    };

    private string PlaceId(bool palace) => (Town.Key, palace) switch
    {
        ("capital", true) => "palace",
        ("capital" or "luminara" or "boulder", false) => "guild_" + Town.Key,
        _ => throw new InvalidOperationException($"Facility unavailable in {Town.Name}.")
    };

    public Episode Place(bool palace) => Map.Scenes[PlaceId(palace)];

    public Resident Host(bool palace)
    {
        string name = PlaceId(palace) switch
        {
            "guild_boulder" => "isabel",
            "guild_luminara" => "merlin",
            "guild_capital" => "reynard",
            "palace" => "king_ordwin",
            _ => throw new InvalidOperationException("Unknown facility.")
        };
        return Data.Guild.Residents.Single(r => r.Key == name);
    }

    public void VisitPlace(bool palace)
    {
        if (S.Stage != Stage.Village) throw new InvalidOperationException("Return to town before visiting a facility.");
        string id = PlaceId(palace);
        if (!Known(id)) P.Read.Add(id);
        RecordEvent("到访" + Map.Scenes[id].Title + "。");
    }
}
