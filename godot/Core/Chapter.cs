using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DragonRidge;

public record Dialogue(string Voice, string Body);
public record Monster(string Key, int Weight, string Name, int Hp, int Attack, int Defense,
    int Experience, int GoldMin, int GoldMax, string Special, string Story, int Frame, string Atlas,
    bool Boss, double Dodge);
public record Formation(int Weight, int[] Members);
public record Region(string Key, int Town, string Name, string Desc, int Level, string Art, int Cost,
    bool Secret, Formation[] Groups)
{
    public int[] Roster() => Groups.SelectMany(group => group.Members).Distinct().ToArray();
}
public record Note(string Id, int Level, string[] Flags);
public record Town(string Key, string Name, int Level, string Art, Note[] Notes);
public record Episode(string Title, string Art, Dialogue[] Lines);
public record Ending(string Key, string Title, string Tag, string Art);
public record Equipment(string Name, int Price, int Bonus);
public record Quest(string Key, string Name, string Brief);
public record WorldMap(Town[] Towns, Region[] Regions, Dictionary<string, Episode> Scenes,
    Ending[] Endings, Quest[] Quests, Equipment[] Armor, Equipment Blade, string[] Replies);
public record Rank(string Title, int Experience, int Health, int Attack, int Defense);
public record Origin(string Name, int Health, int Attack, int Gold, int Potions);

public sealed record Chapter(Dialogue[] Opening, Dialogue[] Forest, Dialogue[] Growth, Monster[] Foes,
    Rank[] Levels, Origin Hero, int ForestCost, int InnCost, int PotionCost, int PotionLimit, int DefenseBonus,
    int EnergyStart, int EnergyCost, int EnergyGain, double DodgeBonus, double SpecialChance, double ChargeChance,
    double PotionChance, double GoldChance, WorldMap World)
{
    public static Chapter Read(string json)
    {
        var data = Documents.Read<Chapter>(json);
        var map = data.World;
        if (data.Opening.Length != 8 || data.Forest.Length != 2 || data.Growth.Length != 3 ||
            data.Levels.Length != 20 || data.Foes.Length != 39 || map.Towns.Length != 4 ||
            map.Regions.Length != 11 || map.Endings.Length != 3 || map.Replies.Length != 2 ||
            map.Armor.Length != 4 || map.Regions.Select(r => r.Key).Distinct().Count() != map.Regions.Length ||
            data.Foes.Select(f => f.Key).Distinct().Count() != data.Foes.Length)
            throw new InvalidDataException("Chapter.json has invalid campaign tables.");
        foreach (var m in data.Foes)
            if (m.Hp <= 0 || m.GoldMin > m.GoldMax || m.Frame < 0 || m.Frame > (m.Atlas == "Fighters" ? 3 : 5) ||
                m.Dodge is < 0 or >= 1 || !Adventure.KnownAbility(m.Special))
                throw new InvalidDataException($"Invalid monster definition for {m.Key}.");
        foreach (var r in map.Regions)
            if (r.Town < 0 || r.Town >= map.Towns.Length || r.Cost <= 0 || r.Groups.Sum(g => g.Weight) != 100 ||
                r.Groups.Any(g => g.Weight <= 0 || g.Members.Length == 0 || g.Members.Any(i => i < 0 || i >= data.Foes.Length)))
                throw new InvalidDataException($"Invalid region or formation: {r.Key}.");
        foreach (var (key, scene) in map.Scenes)
            if (scene.Lines.Length == 0 || scene.Lines.Any(p => p.Body.Length is 0 or > 88))
                throw new InvalidDataException($"Check pagination for {key}.");
        return data;
    }
}

internal static class Documents
{
    private static readonly JsonSerializerOptions Format = new()
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { contract =>
            {
                foreach (var property in contract.Properties)
                    if (property.Set != null) property.IsRequired = true;
            }}
        }
    };
    public static T Read<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, Format) ?? throw new InvalidDataException("Empty JSON document.");

    public static Journey ReadSave(string json, out int number)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("Version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out number))
            throw new InvalidDataException("Missing campaign version.");
        return number switch
        {
            2 => Read<Journey>(json),
            1 => UpgradeFirstRelease(json),
            _ => throw new InvalidDataException($"Unsupported campaign version {number}.")
        };
    }

    private static Journey UpgradeFirstRelease(string json)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        if (node.ContainsKey("Path")) throw new InvalidDataException("Invalid v1 save.");
        node.Add("Path", JsonSerializer.SerializeToNode(new Trail(), Format));
        node["Version"] = 2;
        var old = Read<Journey>(node.ToJsonString());
        var path = old.Path;
        if (old.Visits > 0) path.Entered.Add("woods");
        if (old.Level >= 4) path.HasBlade = true;
        if (old.Fight is { } battle) path.Effects.TotalRounds = battle.Round - 1;
        // In v1 a pending victory is the only evidence of a specific species defeated.
        if (old.Report is { Outcome: Outcome.Victory, Monster: >= 0 and < 3 } report)
            path.Defeated.Add(report.Monster);
        return old;
    }

    public static void Commit(string path, Journey data, bool upgrade)
    {
        var scratch = path + ".tmp";
        File.WriteAllBytes(scratch, JsonSerializer.SerializeToUtf8Bytes(data, Format));
        if (upgrade) File.Replace(scratch, path, $"{path}.v1-{Guid.NewGuid():N}.bak");
        else File.Move(scratch, path, true);
    }
}
