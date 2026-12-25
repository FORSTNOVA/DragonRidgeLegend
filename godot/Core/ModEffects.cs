using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static void ReadSkillRules(JsonObject data,Bindings map,Dictionary<string,Entry> entries)
    {
        var options=data["Extra"]!;
        var links=options["Effects"]!.AsObject();
        var limited=options["Once"]!.AsArray().Select(n=>(string)n!).ToHashSet();
        foreach (var entry in entries.Values.Where(e=>e.Table=="SkillConfig" && map.Tables[e.Table].ContainsKey(e.Id)))
        {
            var row=entry.Value.AsObject();
            bool cost=row.ContainsKey("energyCost");
            bool once=row.ContainsKey("oncePerBattle");
            if (!cost && !once) continue;
            if (!links.ContainsKey(entry.Id)) throw new InvalidDataException($"Passive skill cannot consume energy in {entry.Origin}.");
            var source=map.Tables[entry.Table][entry.Id].Source;
            if (cost && !JsonNode.DeepEquals(row["energyCost"],source["energyCost"]))
            {
                int max=(int)data["Tuning"]!["EnergyMax"]!;
                options["Costs"]![entry.Id]=ConvertNumber(row["energyCost"],new Field([],"integer",0,max),entry.Origin+".energyCost");
            }
            if (once)
            {
                if (row["oncePerBattle"] is not JsonValue flag || !flag.TryGetValue<bool>(out var set))
                    throw new InvalidDataException($"Expected boolean oncePerBattle in {entry.Origin}.");
                if (set) limited.Add(entry.Id);
                else limited.Remove(entry.Id);
            }
        }
        options["Once"]=new JsonArray(limited.Order(StringComparer.Ordinal).Select(s=>(JsonNode)s).ToArray());

        var added=options["Arts"]!.AsObject().Where(p=>(string)p.Value!["Category"]!!="passive")
            .Select(p=>(string)p.Value!["Effect"]!).ToHashSet();
        foreach (var entry in entries.Values.Where(e=>e.Table=="SkillEffects" && !IsSequence(e) &&
            (!added.Contains(e.Id) || links.Any(p=>JsonNode.DeepEquals(p.Value,e.Id)))))
        {
            if (entry.Value is not JsonObject row) throw new InvalidDataException($"Expected an effect in {entry.Origin}.");
            var known=map.Tables[entry.Table].TryGetValue(entry.Id,out var def);
            bool Changed(string name) => row.ContainsKey(name) && (!known || !JsonNode.DeepEquals(row[name],def!.Source[name]));
            if (Changed("sfxKey") || Changed("vfxKey"))
            {
                if (!links.Any(p=>JsonNode.DeepEquals(p.Value,entry.Id)))
                    throw new InvalidDataException($"No skill uses the presentation in {entry.Origin}.");
                string? sound=Changed("sfxKey") ? Identifier(row["sfxKey"],entry.Origin) : null;
                string? effect=Changed("vfxKey") ? Identifier(row["vfxKey"],entry.Origin) : null;
                var cue=SkillCue.Parse(sound,effect,entry.Origin);
                options["SkillCues"]![entry.Id]=System.Text.Json.JsonSerializer.SerializeToNode(cue);
            }
            if (!Changed("randomBonusMin") && !Changed("randomBonusMax")) continue;
            int Bound(string name)
            {
                var node=row.ContainsKey(name) ? row[name] : def?.Source[name];
                return (int)ConvertNumber(node,new Field([],"integer",0,5000),entry.Origin+"."+name)!;
            }
            int min=Bound("randomBonusMin"), max=Bound("randomBonusMax");
            if (min>max) throw new InvalidDataException($"Reversed random bonus in {entry.Origin}.");
            var targets=links.Where(p=>(string)p.Value! == entry.Id).Select(p=>p.Key).ToArray();
            var rolls=new[]{"Skill","Wheel","Counter"}.SelectMany(name=>data["Skills"]![name]!.AsArray())
                .Select(step=>(string)step!["Key"]!).ToHashSet();
            if (targets.Length==0 || targets.Any(id=>!rolls.Contains(id)))
                throw new InvalidDataException($"Random damage is not used by {entry.Origin}.");
            foreach (string skill in targets) options["Bonuses"]![skill]=new JsonArray(min,max);
        }
    }

    private static void LearnEarly(JsonObject data,Entry lesson,string id,int level)
    {
        // An additional LevelCurve grant cannot postpone a SkillConfig unlock.
        if (data["Extra"]!["Arts"]![id] is JsonObject added)
        {
            if ((bool)added["StoryOnly"]!) throw new InvalidDataException($"Story skill {id} cannot be granted by {lesson.Origin}.");
            added["Level"]=Math.Min(level,(int)added["Level"]!);
            return;
        }
        foreach (var (_,ranks) in data["Skills"]!.AsObject())
        {
            var steps=ranks!.AsArray();
            foreach (var step in steps)
            {
                if ((string)step!["Key"]! != id) continue;
                if (step!=steps[0] && level<=(int)steps[0]!["Level"]!)
                    throw new InvalidDataException($"An upgrade must follow its base skill in {lesson.Origin}.");
                step["Level"]=Math.Min(level,(int)step["Level"]!);
                return;
            }
        }
        throw new InvalidDataException($"Unknown active skill {id} in {lesson.Origin}.");
    }

    // Resolve effectKey after both tables are loaded. A replacement must implement the receiving move's contract.
    private static void LinkEffects(JsonObject data, Bindings map, Dictionary<string,Entry> entries)
    {
        var effects = map.Tables["SkillEffects"];
        ReadSkillRules(data,map,entries);
        foreach (string key in new[]{"skill_armor_break","skill_vital_strike","skill_legend_strike"})
            if (data["Extra"]!["Programs"]![key]==null && (string)data["Extra"]!["Targets"]![key]! == "aoe")
                throw new InvalidDataException($"SkillConfig/{key} requires a single target.");
        var used = data["Extra"]!["Arts"]!.AsObject().Where(p=>(string)p.Value!["Category"]!!="passive")
            .Select(p=>(string)p.Value!["Effect"]!).ToHashSet();
        foreach (var (skill, node) in data["Extra"]!["Effects"]!.AsObject())
        {
            string reference = (string)node!;
            string original = (string)map.Tables["SkillConfig"][skill].Source["effectKey"]!;
            if (data["Extra"]!["Programs"]![skill]!=null)
            {
                used.Add(reference);
                continue;
            }
            if (reference == original) continue;
            var binding = effects[original];
            var link = entries["SkillConfig/" + skill];
            var effective = new JsonObject();
            if (effects.TryGetValue(reference, out var known))
                effective = known.Source.DeepClone().AsObject();
            if (entries.TryGetValue("SkillEffects/" + reference, out var row))
            {
                if (row.Value is not JsonObject patch)
                    throw new InvalidDataException($"Expected an effect object in {row.Origin}.");
                if (known is null)
                {
                    used.Add(reference);
                    foreach (string key in patch.Select(p => p.Key))
                        if (key is not ("type" or "effectKey" or "randomBonusMin" or "randomBonusMax" or "sfxKey" or "vfxKey") && !binding.Fields.ContainsKey(key))
                            throw new InvalidDataException($"Unknown effect field {key} in {row.Origin}.");
                }
                foreach (var (field,value) in patch) effective[field] = value is null
                    ? throw new InvalidDataException($"Empty effect field {field} in {row.Origin}.") : value.DeepClone();
            }
            if (known is null && row is null)
                throw new InvalidDataException($"Unknown effect {reference} in {link.Origin}.");
            if (!JsonNode.DeepEquals(effective["type"], binding.Source["type"]) ||
                effective.ContainsKey("effectKey") && !JsonNode.DeepEquals(effective["effectKey"], reference))
                throw new InvalidDataException($"Incompatible effect {reference} in {link.Origin}, expected {binding.Source["type"]}.");
            foreach (var (field, rule) in binding.Fields)
            {
                string where = (row == null ? link.Origin : row.Origin) + "." + field;
                var (parent, name) = Target(data, rule.Paths.Single());
                parent[name] = ConvertField(effective[field], rule, where, data);
            }
        }
        foreach (var row in entries.Values.Where(e => e.Table == "SkillEffects" && !effects.ContainsKey(e.Id)))
            if (!used.Contains(row.Id)) throw new InvalidDataException($"Unreferenced skill effect in {row.Origin}.");
    }
}
