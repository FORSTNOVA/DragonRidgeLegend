using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragonRidge;

public static partial class Mods
{
    // The complete winning row set is known before resolving cross-file keys.
    private sealed class Strings(Bindings map, Dictionary<string,Entry> entries)
    {
        private const string Table="LocalText_zh-CN";
        private readonly HashSet<string> used = [];

        public string Resolve(string key,string origin)
        {
            if (map.Tables["DialogueConfig"].TryGetValue(key,out var dialogue))
            {
                var row=entries.TryGetValue("DialogueConfig/"+key,out var edit) && edit.Value is JsonObject changed && changed.ContainsKey("textKey")
                    ? edit.Value : dialogue.Source;
                key=ExtensionFiles.Text(row["textKey"],origin);
            }
            if (entries.TryGetValue(Table+"/"+key,out var value))
            {
                var obj=Fields(value,"zh-CN");
                used.Add(key);
                return ExtensionFiles.Text(obj["zh-CN"],value.Origin);
            }
            if (!map.Tables[Table].TryGetValue(key,out var builtin))
                throw new InvalidDataException($"Unknown localization key {key} in {origin}.");
            return (string)builtin.Source["zh-CN"]!;
        }

        public void CheckReferences()
        {
            foreach (var row in entries.Values.Where(e=>e.Table==Table && !used.Contains(e.Id)))
                if (!map.Tables[Table].TryGetValue(row.Id,out var builtin) ||
                    builtin.Fields.Count==0 && !JsonNode.DeepEquals(row.Value,builtin.Source))
                    throw new InvalidDataException($"Unreferenced localization in {row.Origin}.");
        }
    }

    private static JsonObject Fields(Entry entry, params string[] allowed)
    {
        if (entry.Value is not JsonObject obj) throw new InvalidDataException($"Expected an object in {entry.Origin}.");
        foreach (var field in obj.Select(p=>p.Key))
            if (!allowed.Contains(field)) throw new InvalidDataException($"Unknown field {field} in {entry.Origin}.");
        return obj;
    }

    private static string Identifier(JsonNode? node,string origin)
    {
        string key=ExtensionFiles.Text(node,origin);
        if (!Regex.IsMatch(key,@"^[A-Za-z0-9_-]{1,96}$",RegexOptions.NonBacktracking))
            throw new InvalidDataException($"Invalid key {key} in {origin}.");
        return key;
    }

    private static bool IsFormationList(Entry row) =>
        row.Value is JsonObject obj && obj["formations"] is JsonArray groups &&
        groups.Any(item=>item is JsonObject group && (group.ContainsKey("front") || group.ContainsKey("back")));

    private static void ApplyAdditions(JsonObject data,Bindings map,Dictionary<string,Entry> entries,
        Strings strings, Dictionary<string,string> art, Dictionary<string,Change> edits)
    {
        var world=data["World"]!;
        var foes=data["Foes"]!.AsArray();
        var weapons=world["Weapons"]!.AsArray();
        var armor=world["Armor"]!.AsArray();
        var regions=world["Regions"]!.AsArray();
        // Godot stock tiers are indices. Sort user IDs so manifest enumeration
        // order never alters them. The plot weapon stays at the end.
        var extra=entries.Values.Where(e=>!map.Tables[e.Table].ContainsKey(e.Id))
            .OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        foreach (var row in extra)
        {
            if (row.Table is "WeaponConfig" or "ArmorConfig") AddGear(row);
            if (row.Table=="EnemyTemplateConfig") AddFoe(row);
        }
        var indexes=foes.Select((f,i)=>(Id:(string)f!["Key"]!,i)).ToDictionary(x=>x.Id,x=>x.i);
        foreach (var row in entries.Values.Where(e=>e.Table=="EnemyPoolConfig" && IsFormationList(e)))
        {
            var src=map.Tables[row.Table][row.Id].Source;
            if (JsonNode.DeepEquals(row.Value,src)) continue;
            var region=regions.Single(r=>(string)r!["Key"]! == row.Id)!;
            ReplaceGroups(row,src,region,foes,indexes);
        }

        foreach (var row in extra.Where(r=>r.Table=="EnemyTemplateConfig"))
            if (!regions.Any(r=>r!["Groups"]!.AsArray().Any(g=>g!["Members"]!.AsArray().Any(m=>(int)m! == indexes[row.Id]))))
                throw new InvalidDataException($"No formation uses {row.Origin}.");

        var hero=data["Hero"]!;
        if (edits.ContainsKey("Hero.BaseXp") || edits.ContainsKey("Hero.XpStep"))
        {
            var levels=data["Levels"]!.AsArray();
            for (int i=0;i<levels.Count;i++)
            {
                int xp=(int)hero["BaseXp"]!+i*(int)hero["XpStep"]!;
                if (edits.TryGetValue($"Levels.{i}.Experience",out var level) && xp!=(int)level.Value)
                    throw new InvalidDataException($"Conflicting experience in GameParams and {level.Source}.");
                levels[i]!["Experience"]=xp;
            }
        }
        CheckImages(art,world,data);

        JsonNode Number(JsonNode? value,int min,int max,string field) =>
            ConvertField(value,new Field([],"integer",min,max),field,data);
        JsonNode Text(JsonNode? value,int limit,string field) =>
            ConvertField(value,new Field([],"text",1,limit),field,data);

        void AddGear(Entry row)
        {
            bool weapon=row.Table=="WeaponConfig";
            var list=weapon?weapons:armor;
            var source=Fields(row,"key","nameKey","descKey","cost","tier","atkBonus","defBonus");
            string key=Identifier(source["key"],row.Origin);
            if (list.Any(other=>(string)other!["Key"]! == key || (string)other["Id"]! == key || (string)other["Key"]! == row.Id))
                throw new InvalidDataException($"Ambiguous equipment key {key} in {row.Origin}.");
            var otherBonus=weapon?"defBonus":"atkBonus";
            if (source.ContainsKey(otherBonus)) Number(source[otherBonus],0,0,row.Origin+"."+otherBonus);
            Number(source["tier"],1,999,row.Origin+".tier");
            string Local(string field)=>strings.Resolve(ExtensionFiles.Text(source[field],row.Origin+"."+field),row.Origin);
            var item=new JsonObject {
                ["Id"]=row.Id,["Key"]=key,["Name"]=Text(Local("nameKey"),8,row.Origin),
                ["Description"]=Text(Local("descKey"),38,row.Origin),
                ["Price"]=Number(source["cost"],1,99999,row.Origin+".cost"),
                ["Bonus"]=Number(source[weapon?"atkBonus":"defBonus"],0,2000,row.Origin+".bonus")
            };
            list.Insert(weapon?list.Count-1:list.Count,item);
        }

        void AddFoe(Entry row)
        {
            var source=Fields(row,"name","hp","atk","def","xp","gold","special","boss","story","dodge","spriteKey");
            if (source["gold"] is not JsonArray {Count:2} gold ||
                source["boss"] is not JsonValue flag || !flag.TryGetValue<bool>(out var boss))
                throw new InvalidDataException($"Expected a gold range and boolean boss in {row.Origin}.");
            var monster=new JsonObject {
                ["Key"]=row.Id,["Name"]=Text(source["name"],8,row.Origin+".name"),
                ["Hp"]=Number(source["hp"],1,50000,row.Origin+".hp"),
                ["Attack"]=Number(source["atk"],0,5000,row.Origin+".atk"),
                ["Defense"]=Number(source["def"],0,5000,row.Origin+".def"),
                ["Experience"]=Number(source["xp"],0,10000,row.Origin+".xp"),
                ["GoldMin"]=Number(gold[0],0,100000,row.Origin+".gold"),
                ["GoldMax"]=Number(gold[1],0,100000,row.Origin+".gold"),
                ["Special"]=Text(source["special"],32,row.Origin+".special"),
                ["Story"]=Text(source["story"],122,row.Origin+".story"),
                ["Boss"]=boss,["Weight"]=0,
                ["Dodge"]=source.ContainsKey("dodge")
                    ? ConvertField(source["dodge"],new Field([],"number",0,.9),row.Origin+".dodge",data) : 0
            };
            if (source.ContainsKey("spriteKey"))
            {
                string key=Identifier(source["spriteKey"],row.Origin);
                var original=foes.SingleOrDefault(f=>(string)f!["Key"]! == key);
                if (!map.Tables["EnemyTemplateConfig"].ContainsKey(key) || original is null)
                    throw new InvalidDataException($"Unknown built-in sprite {key} in {row.Origin}.");
                monster["Atlas"]=(string)original["Atlas"]!;
                monster["Frame"]=(int)original["Frame"]!;
            }
            else
            {
                if (!art.ContainsKey("enemies/"+row.Id))
                    throw new InvalidDataException($"Supply assets/images/enemies/{row.Id}.png or spriteKey for {row.Origin}.");
                monster["Atlas"]="Portrait";
                monster["Frame"]=0;
            }
            foes.Add(monster);
        }
    }

    private static void ReplaceGroups(Entry entry,JsonNode source,JsonNode region,JsonArray foes,Dictionary<string,int> indexes)
    {
        var table=Fields(entry,"formations","poolKey","nameKey");
        foreach (string field in new[]{"poolKey","nameKey"})
            if (table.ContainsKey(field) && !JsonNode.DeepEquals(source[field],table[field]))
                throw new InvalidDataException($"Structural field {field} in {entry.Origin}.");
        if (table["formations"] is not JsonArray {Count:>0 and <=256} groups)
            throw new InvalidDataException($"Expected 1..256 formations in {entry.Origin}.");
        var names=new HashSet<string>();
        var formations=new JsonArray();
        var mandatory=new HashSet<string>{"dark_mage","wild_guardian","shadow_whelp","ancient_dragon_golem",
            "memory_of_selvator","shadow_knight","void_voice","netharion"};
        var required=region["Groups"]!.AsArray().Select(g=>(string)foes[(int)g!["Members"]![0]!]!["Key"]!)
            .Where(mandatory.Contains).ToHashSet();
        foreach (var node in groups)
        {
            if (node is not JsonObject item || item["front"] is not JsonArray {Count:1} front ||
                item["back"] is not JsonArray {Count:<=1} back ||
                item.Any(p=>p.Key is not ("formationId" or "weight" or "front" or "back")))
                throw new InvalidDataException($"Expected one front and up to one rear enemy in {entry.Origin}.");
            string id=Identifier(item["formationId"],entry.Origin);
            if (!names.Add(id)) throw new InvalidDataException($"Duplicate formation {id} in {entry.Origin}.");
            var members=new JsonArray();
            foreach (var member in front.Concat(back))
            {
                string key=Identifier(member,entry.Origin);
                if (!indexes.TryGetValue(key,out int index) || key=="fire_lizard" ||
                    mandatory.Contains(key) && (back.Count>0 || !required.Remove(key)))
                    throw new InvalidDataException($"Unknown or misplaced encounter {key} in {entry.Origin}.");
                members.Add(index);
            }
            var weight=ConvertNumber(item["weight"],new Field([],"integer",1,100000),entry.Origin+"."+id);
            formations.Add(new JsonObject { ["Weight"]=weight,["Members"]=members });
        }
        if (required.Count!=0)
            throw new InvalidDataException($"Missing required encounters {string.Join(", ",required)} in {entry.Origin}.");
        region["Groups"]=formations;
    }
}
