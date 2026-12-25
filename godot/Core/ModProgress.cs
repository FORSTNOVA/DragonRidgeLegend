using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    // References can target rows from later files. Keep ordinary name and
    // description bindings, then resolve these fields against the final tables.
    private static JsonNode ScalarFields(Entry entry, JsonNode patch,Row template)
    {
        if (IsSequence(entry)) return new JsonObject(); // Compiled as a complete replacement by CompileArts.
        if (entry.Table=="NpcDialogue" && patch is JsonObject news && news["conditionalDialogues"] is JsonObject conditions)
        {
            var partial=news.DeepClone().AsObject();
            foreach (string flag in conditions.Select(p=>p.Key))
                if (!template.Source["conditionalDialogues"]!.AsObject().ContainsKey(flag))
                    partial["conditionalDialogues"]!.AsObject().Remove(flag);
            return partial;
        }
        string[] names = entry.Table switch
        {
            "QuestConfig" => ["nextQuest"],
            "LevelNarrative" => ["quest"],
            "ActivityConfig" when entry.Id.StartsWith(Plan.TravelPrefix,StringComparison.Ordinal) =>
                ["requirements","name","nameKey","description","descKey","costGold","rewards"],
            "ActivityConfig" => ["requirements"],
            "AchievementConfig" => ["conditionType","conditionParam","hidden"],
            "AchievementReward" => ["achieveKey","rewardType","rewardKey","rewardAmount"],
            "CalendarEvents" => ["trigger","conditionFlag","category","descKey"],
            "LevelCurve" => ["titleKey","skillsUnlocked"],
            "ZoneConfig" => ["enemyPoolKey","unlockDialogueKey"],
            "TownConfig" when entry.Id!="_comment" => ["npcs","services"],
            "NpcConfig" when entry.Id is not ("npc_netharion" or "npc_zeras" or "npc_mystery_voice") =>
                ["age","role","weight","portraitKey"],
            "EnemyTemplateConfig" => ["attackType","spriteKey"],
            "SkillConfig" => ["energyCost","oncePerBattle"],
            "SkillEffects" => ["randomBonusMin","randomBonusMax","sfxKey","vfxKey"],
            "SkillCinematicConfig" when entry.Id!="_comment" => ["file","muted"],
            _ => []
        };
        if (names.Length == 0) return patch;
        if (patch is not JsonObject fields) throw new InvalidDataException($"Expected an object in {entry.Origin}.");
        var rest = fields.DeepClone().AsObject();
        foreach (string field in names) rest.Remove(field);
        return entry.Table=="TownConfig" ? TrimAreas(entry,rest,template) : rest;
    }

    private static Dictionary<string,string> LinkProgress(JsonObject data, Bindings map, Dictionary<string,Entry> entries, Strings strings)
    {
        IEnumerable<Entry> Changes(string table) => entries.Values.Where(e => e.Table == table &&
            (!map.Tables[table].TryGetValue(e.Id,out var row) || !JsonNode.DeepEquals(row.Source,e.Value)));
        JsonNode Text(JsonNode? input, int length, string origin) =>
            ConvertField(input,new Field([],"text",1,length),origin,data);
        JsonNode Local(Entry entry, string field, int limit) =>
            Text(strings.Resolve(Identifier(entry.Value[field],entry.Origin),entry.Origin),limit,entry.Origin+"."+field);
        JsonNode Value(Entry e, string name)
        {
            if (e.Value.AsObject().TryGetPropertyValue(name,out var value))
                return value ?? throw new InvalidDataException($"Empty {name} in {e.Origin}.");
            if (map.Tables[e.Table].TryGetValue(e.Id,out var row) && row.Source[name] is JsonNode original)
                return original;
            throw new InvalidDataException($"Missing {name} in {e.Origin}.");
        }

        var awards = data["Awards"]!.AsArray();
        var ids = map.Tables["AchievementConfig"].ToDictionary(p => p.Key,p => (string)p.Value.Source["key"]!);
        foreach (var entry in Changes("AchievementConfig"))
        {
            JsonNode target;
            if (ids.TryGetValue(entry.Id,out var key))
                target = awards.Single(a => (string)a!["Key"]! == key)!;
            else
            {
                var row = Fields(entry,"key","nameKey","descKey","conditionType","conditionParam","hidden");
                key = Identifier(row["key"],entry.Origin);
                if (ids.ContainsValue(key)) throw new InvalidDataException($"Duplicate achievement {key} in {entry.Origin}.");
                ids.Add(entry.Id,key);
                target = new JsonObject { ["Key"]=key, ["Id"]=entry.Id, ["Name"]=Local(entry,"nameKey",8),
                    ["Description"]=Local(entry,"descKey",22) };
                awards.Add(target);
            }
            target["Condition"] = Identifier(Value(entry,"conditionType"),entry.Origin);
            var param = Value(entry,"conditionParam");
            if (param is not JsonValue token || !(token.TryGetValue<string>(out _) || token.TryGetValue<int>(out _)))
                throw new InvalidDataException($"Expected a string or integer conditionParam in {entry.Origin}.");
            target["Parameter"] = param.ToString();
            var hidden = Value(entry,"hidden");
            bool secret = hidden is JsonValue flag && flag.TryGetValue<bool>(out var bit) ? bit :
                (int)ConvertNumber(hidden,new Field([],"integer",0,1),entry.Origin+".hidden")! == 1;
            if (secret) data["Extra"]!["Hidden"]!.AsArray().Add(key);
        }

        var titles = new Dictionary<string,string>();
        var unused = new HashSet<string>();
        foreach (var row in map.Tables["TitleConfig"].Values)
        {
            string key = (string)row.Source["key"]!;
            var (parent,field) = Target(data,row.Fields["zh-CN"].Paths.First());
            titles.Add(key,(string)parent[field]!);
        }
        foreach (var entry in Changes("TitleConfig").Where(e => !map.Tables[e.Table].ContainsKey(e.Id)))
        {
            var row = Fields(entry,"key","zh-CN","desc");
            string key = Identifier(row["key"],entry.Origin);
            string title = (string)Text(row["zh-CN"],6,entry.Origin)!;
            if (!titles.TryAdd(key,title)) throw new InvalidDataException($"Duplicate title {key} in {entry.Origin}.");
            if (row.ContainsKey("desc")) data["Extra"]!["Terms"]![key+"_desc"] = Text(row["desc"],80,entry.Origin);
            unused.Add(key);
        }
        string Title(string key,string origin)
        {
            if (!titles.TryGetValue(key,out var value)) throw new InvalidDataException($"Unknown title {key} in {origin}.");
            unused.Remove(key);
            return value;
        }
        // Through 0.7 a localized title was hashed at its shared translation
        // paths, even for a reference in a prize. Keep that layout only for
        // save IDs. Runtime grants and levels each use their own reference.
        var slotTitles=new Dictionary<string,string>();
        var aliases=new List<(string Path,string Prior,string[] Paths,string Text)>();
        string NameFor(Entry entry,string field,string prior)
        {
            string key=Identifier(Value(entry,field),entry.Origin);
            string title=titles.ContainsKey(key) ? Title(key,entry.Origin) :
                (string)Text(strings.Resolve(key,entry.Origin),6,entry.Origin)!;
            if (map.Tables[entry.Table].TryGetValue(entry.Id,out var source) &&
                source.Fields.TryGetValue(field,out var rule) && !JsonNode.DeepEquals(key,source.Source[field]) &&
                (map.Tables["LocalText_zh-CN"].ContainsKey(key) || entries.ContainsKey("LocalText_zh-CN/"+key)))
            {
                string original=(string)source.Source[field]!;
                var sharedPaths=map.Tables["LocalText_zh-CN"][original].Fields["zh-CN"].Paths;
                aliases.Add((rule.Paths.Single(),prior,sharedPaths,title));
            }
            return title;
        }
        foreach (var pair in map.Tables["LevelCurve"])
        {
            string id=pair.Key;
            var source=pair.Value.Source;
            int index=int.Parse(id,System.Globalization.CultureInfo.InvariantCulture)-1;
            if (entries.TryGetValue("LevelCurve/"+id,out var lesson) &&
                lesson.Value.AsObject().TryGetPropertyValue("skillsUnlocked",out var gift) &&
                !JsonNode.DeepEquals(gift,source["skillsUnlocked"]) && !JsonNode.DeepEquals(gift,""))
                LearnEarly(data,lesson,Identifier(gift,lesson.Origin),index+1);
            string old=(string)source["titleKey"]!;
            var rank=data["Levels"]![index]!;
            string path=$"Levels.{index}.Title";
            if (entries.TryGetValue("LevelCurve/"+id,out var entry) && entry.Value.AsObject().ContainsKey("titleKey") &&
                !JsonNode.DeepEquals(entry.Value["titleKey"],old))
                rank["Title"]=NameFor(entry,"titleKey",(string)rank["Title"]!);
            else if (old.Length>0 && !JsonNode.DeepEquals(rank["Title"],titles[old]))
            {
                slotTitles.Add(path,(string)rank["Title"]!);
                rank["Title"]=titles[old];
            }
        }

        var prizes=data["Prizes"]!.AsArray();
        var known=map.Tables["AchievementReward"].ToDictionary(p=>p.Key,p=>prizes.Single(
            v => (string)v!["Key"]! == ids[(string)p.Value.Source["achieveKey"]!])!);
        foreach (var entry in Changes("AchievementReward"))
        {
            var row = Fields(entry,"achieveKey","rewardType","rewardKey","rewardAmount");
            string id = Identifier(Value(entry,"achieveKey"),entry.Origin);
            if (!ids.TryGetValue(id,out var key)) throw new InvalidDataException($"Unknown achievement {id} in {entry.Origin}.");
            string kind = Identifier(Value(entry,"rewardType"),entry.Origin);
            var reward = new JsonObject { ["Key"]=key, ["Kind"]=kind, ["Amount"]=0, ["Title"]="" };
            switch (kind)
            {
                case "title":
                    if (known.TryGetValue(entry.Id,out var before) && (string)before["Kind"]! == "title")
                        reward["Title"]=NameFor(entry,"rewardKey",(string)before["Title"]!);
                    else reward["Title"]=Title(Identifier(Value(entry,"rewardKey"),entry.Origin),entry.Origin);
                    break;
                case "gold" or "potion":
                    reward["Amount"] = ConvertNumber(Value(entry,"rewardAmount"),
                        new Field([],"integer",1,kind=="gold"?100000:99),entry.Origin+".rewardAmount");
                    break;
                case "item":
                    string item = Identifier(Value(entry,"rewardKey"),entry.Origin);
                    if (item == "consumable_potion")
                    {
                        reward["Kind"] = "potion";
                        reward["Amount"] = row.ContainsKey("rewardAmount")
                            ? ConvertNumber(row["rewardAmount"],new Field([],"integer",1,99),entry.Origin+".rewardAmount") : 1;
                        break;
                    }
                    if (row.ContainsKey("rewardAmount"))
                        ConvertNumber(row["rewardAmount"],new Field([],"integer",1,1),entry.Origin+".rewardAmount");
                    var matches = (from type in new[]{"Weapons","Armor"}
                        from gear in data["World"]![type]!.AsArray().Select((g,i)=>(Node:g!,Tier:i+1))
                        where (string)gear.Node["Id"]! == item || (string)gear.Node["Key"]! == item
                        select (Kind:type == "Weapons" ? "weapon" : "armor",gear.Tier)).ToArray();
                    if (matches.Length != 1) throw new InvalidDataException($"Unknown or ambiguous reward item {item} in {entry.Origin}.");
                    reward["Kind"]=matches[0].Kind;
                    reward["Amount"]=matches[0].Tier;
                    break;
                default: throw new InvalidDataException($"Unknown reward type {kind} in {entry.Origin}.");
            }
            if (known.TryGetValue(entry.Id,out var original)) prizes[prizes.IndexOf(original)] = reward;
            else prizes.Add(reward);
        }
        if (unused.Count > 0) throw new InvalidDataException($"Unreferenced title {unused.First()} in TitleConfig.");

        var calendar=data["Guild"]!["Calendar"]!.AsArray();
        foreach (var entry in Changes("CalendarEvents"))
        {
            var row = Fields(entry,"key","trigger","nameKey","descKey","conditionFlag","category");
            JsonNode target;
            if (map.Tables[entry.Table].TryGetValue(entry.Id,out var builtin))
                target = calendar.Single(e => JsonNode.DeepEquals(e!["Key"],builtin.Source["key"]))!;
            else
            {
                target = new JsonObject { ["Key"]=Identifier(row["key"],entry.Origin), ["Name"]=Local(entry,"nameKey",12),
                    ["Description"]="",["Gate"]=null,["Season"]=null,["Probability"]=1,["Category"]=null };
                calendar.Add(target);
            }
            if (row.ContainsKey("descKey") && !JsonNode.DeepEquals(row["descKey"],builtin?.Source["descKey"]))
                target["Description"]=Local(entry,"descKey",62);
            if (row.ContainsKey("category"))
                target["Category"]=Identifier(row["category"],entry.Origin);
            if (row.ContainsKey("conditionFlag"))
            {
                target["Gate"]=Identifier(row["conditionFlag"],entry.Origin);
            }
            if (builtin == null || row.ContainsKey("trigger"))
                LinkDate(entry,builtin,target,data);
        }
        // Distinct overrides of one shared label could not coexist in 0.7.
        // In that case hash the individual values instead of merging them.
        foreach (var group in aliases.GroupBy(a=>a.Paths[0]))
        {
            var shared=group.First();
            if (group.All(a=>a.Text==shared.Text))
            {
                foreach (var alias in group) slotTitles[alias.Path]=alias.Prior;
                foreach (string path in shared.Paths) slotTitles[path]=shared.Text;
            }
        }
        return slotTitles;
    }

    private static void LinkDate(Entry entry, Row? builtin, JsonNode target, JsonObject data)
    {
        if (entry.Value["trigger"] is not JsonObject { Count: >0 } trigger)
            throw new InvalidDataException($"Expected a calendar trigger in {entry.Origin}.");
        var date=new JsonObject();
        if (builtin != null && !trigger.ContainsKey("totalWeeks") && !(builtin.Source["trigger"]!["totalWeeks"] != null &&
            trigger.Any(p=>p.Key!="probability")))
            date=builtin.Source["trigger"]!.DeepClone().AsObject();
        if (trigger.ContainsKey("season")) date.Remove("month");
        if (trigger.ContainsKey("month")) date.Remove("season");
        foreach (var (field,value) in trigger)
        {
            if (field is not ("year" or "month" or "week" or "season" or "totalWeeks" or "probability"))
                throw new InvalidDataException($"Unknown date field {field} in {entry.Origin}.");
            date[field]=value is null ? throw new InvalidDataException($"Empty date {field} in {entry.Origin}.") : value.DeepClone();
        }
        JsonNode? Date(string name,int max) => date.ContainsKey(name)
            ? ConvertNumber(date[name],new Field([],"integer",1,max),entry.Origin+"."+name) : null;
        target["Year"]=Date("year",999);
        target["Month"]=Date("month",12);
        target["Week"]=Date("week",4);
        target["Total"]=Date("totalWeeks",47952);
        if (date.ContainsKey("season"))
        {
            var first=ConvertField(date["season"],new Field([],"season",1,12),entry.Origin+".trigger.season",data);
            // A week within a season refers to the season's first month.
            if (!date.ContainsKey("month") && date.ContainsKey("week")) target["Month"]=first;
            else target["Season"]=first;
        }
        if (date.ContainsKey("probability"))
            target["Probability"]=ConvertNumber(date["probability"],new Field([],"number",0,1),entry.Origin+".trigger.probability");
    }
}
