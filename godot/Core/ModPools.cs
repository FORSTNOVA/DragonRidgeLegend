using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    // ConfigLoader.getFormationsForZone also accepts id|weight pairs from
    // EnemyConfig. Those IDs have their own stats, even next to a newer template.
    private static Entry ExpandPool(Entry row)
    {
        if (row.Value is not JsonObject original || !original.ContainsKey("enemies")) return row;
        if (original.ContainsKey("formations"))
            throw new InvalidDataException($"Use either enemies or formations in {row.Origin}.");
        var pool = original.DeepClone().AsObject();
        string[] tokens = ExtensionFiles.Text(pool["enemies"],row.Origin).Split('|');
        pool.Remove("enemies");
        var groups = new JsonArray();
        for (int n = 0; n < tokens.Length; n += 2)
        {
            string id = Identifier(tokens[n], row.Origin);
            decimal weight = 1; // An omitted final weight means one in resolveWithWeights.
            if (n + 1 < tokens.Length && (!decimal.TryParse(tokens[n+1],NumberStyles.Float,CultureInfo.InvariantCulture,out weight)
                || weight is < .005m or > 1000))
                throw new InvalidDataException($"Invalid weight for {id} in {row.Origin}.");
            groups.Add(new JsonObject {
                ["formationId"] = row.Id + "_legacy_" + n/2,
                ["front"] = new JsonArray(JsonValue.Create(id)), ["back"] = new JsonArray(),
                ["weight"] = (int)Math.Round(weight * 100, MidpointRounding.AwayFromZero)
            });
        }
        pool["formations"] = groups;
        return row with { Value = pool };
    }

    private static readonly HashSet<string> RequiredBosses = ["dark_mage","wild_guardian","shadow_whelp",
        "ancient_dragon_golem","memory_of_selvator","shadow_knight","void_voice","netharion"];

    // Read from a snapshot so swapping two zone pools does not copy the first edit twice.
    private static void LinkPools(Bindings map,Dictionary<string,Entry> entries,JsonArray regions,JsonArray foes,
        Dictionary<string,int> indexes,JsonObject data,Strings strings)
    {
        var terms=data["Extra"]!["Terms"]!;
        bool customMain=(string)data["Extra"]!["MainStory"]! != "";
        var byKey=regions.ToDictionary(r=>(string)r!["Key"]!, r=>r!);
        var pools=byKey.Where(p=>map.Tables["EnemyPoolConfig"].ContainsKey(p.Key)).ToDictionary(p=>p.Key, p=>(Groups:p.Value["Groups"]!,Name:terms["pool_name_"+p.Key]!));
        var added=entries.Values.Where(e=>e.Table=="EnemyPoolConfig" && !pools.ContainsKey(e.Id)).ToDictionary(e=>e.Id);
        var linked=new HashSet<string>();
        HashSet<string> Bosses(JsonNode groups) => groups.AsArray().SelectMany(g=>g!["Members"]!.AsArray())
            .Select(i=>(string)foes[(int)i!]!["Key"]!).Where(RequiredBosses.Contains).ToHashSet();
        foreach (var (region,destination) in byKey)
        {
            string pool=region;
            string origin="TownConfig / "+region;
            if (entries.TryGetValue("ZoneConfig/zone_"+region,out var zone) && zone.Value.AsObject().ContainsKey("enemyPoolKey"))
            {
                pool=Identifier(zone.Value["enemyPoolKey"],zone.Origin);
                origin=zone.Origin;
            }
            if (region==pool && pools.ContainsKey(region)) continue;
            if (pools.TryGetValue(pool,out var builtin))
            {
                if (!customMain && !Bosses(destination["Groups"]!).SetEquals(Bosses(builtin.Groups)))
                    throw new InvalidDataException($"Pool {pool} changes required encounters in {origin}.");
                destination["Groups"]=builtin.Groups.DeepClone();
                terms["pool_name_"+region]=builtin.Name.DeepClone();
            }
            else
            {
                if (!added.TryGetValue(pool,out var entry))
                    throw new InvalidDataException($"Unknown pool {pool} in {origin}.");
                ReplaceGroups(entry,destination,foes,indexes,customMain);
                var name=Identifier(entry.Value["nameKey"],entry.Origin+".nameKey");
                terms["pool_name_"+region]=ConvertField(strings.Resolve(name,entry.Origin),new Field([],"text",1,12),entry.Origin,data);
                linked.Add(pool);
            }
        }
        foreach (var entry in added.Values)
            if (!linked.Contains(entry.Id)) throw new InvalidDataException($"Unreferenced enemy pool in {entry.Origin}.");
    }

    private static HashSet<string> PoolKeys(Dictionary<string,Entry> entries)
    {
        var keys = new HashSet<string>();
        foreach (var row in entries.Values.Where(e => e.Table == "EnemyPoolConfig" && IsFormationList(e)))
        foreach (var group in row.Value["formations"]!.AsArray())
        {
            if (group is not JsonObject item || item["front"] is not JsonArray front || item["back"] is not JsonArray back)
                throw new InvalidDataException($"Expected front and back arrays in {row.Origin}.");
            foreach (var unit in front.Concat(back)) keys.Add(Identifier(unit, row.Origin));
        }
        return keys;
    }

    private static Entry AsTemplate(string key, Row? original, Dictionary<string,Entry> entries,
        Strings strings, JsonArray foes)
    {
        var source = original == null ? new JsonObject() : original.Source.DeepClone().AsObject();
        string file;
        if (entries.TryGetValue("EnemyConfig/" + key, out var row))
        {
            file = row.File;
            var patch = Fields(row,"nameKey","baseHp","baseAtk","baseDef","xpReward","goldMin","goldMax",
                "special","boss","storyKey","dodgeBonus","spriteKey","attackType");
            foreach (var (field,value) in patch)
                source[field] = value is null ? throw new InvalidDataException($"Empty {field} in {row.Origin}.") : value.DeepClone();
        }
        else file = "EnemyConfig";
        var combined = new Entry(file,"EnemyConfig",key,source);
        string Text(string name) => ExtensionFiles.Text(source[name],combined.Origin + "." + name);
        string Local(string name) => strings.Resolve(Text(name),combined.Origin);
        JsonNode Value(string name) => source[name]?.DeepClone() ??
            throw new InvalidDataException($"Missing {name} in {combined.Origin}.");
        bool boss = Text("boss") switch
        {
            "0" => false, "1" => true,
            _ => throw new InvalidDataException($"Expected boss 0 or 1 in {combined.Origin}.")
        };
        var data = new JsonObject {
            ["name"] = Local("nameKey"), ["story"] = Local("storyKey"), ["boss"] = boss,
            ["hp"] = Value("baseHp"), ["atk"] = Value("baseAtk"),
            ["def"] = Value("baseDef"), ["xp"] = Value("xpReward"),
            ["gold"] = new JsonArray(Value("goldMin"),Value("goldMax")),
            ["special"] = Text("special")
        };
        if (source.ContainsKey("attackType")) data["attackType"]=Text("attackType");
        if (source.ContainsKey("dodgeBonus")) data["dodge"] = source["dodgeBonus"]!.DeepClone();
        if (source.ContainsKey("spriteKey")) data["spriteKey"] = Text("spriteKey");
        else if (original != null)
        {
            // The generated mapping ties each classic ID to an exact atlas slot.
            int index = int.Parse(original.Fields["baseHp"].Paths.Single().Split('.')[1], CultureInfo.InvariantCulture);
            data["spriteKey"] = (string)foes[index]!["Key"]!;
        }
        return combined with { Value = data };
    }
}
