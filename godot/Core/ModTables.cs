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
        private readonly HashSet<string> linked = [];

        public string Resolve(string key,string origin)
        {
            if (map.Tables["DialogueConfig"].TryGetValue(key,out var dialogue))
            {
                var row=entries.TryGetValue("DialogueConfig/"+key,out var edit) && edit.Value is JsonObject changed && changed.ContainsKey("textKey")
                    ? edit.Value : dialogue.Source;
                key=ExtensionFiles.Text(row["textKey"],origin);
            }
            else if (entries.TryGetValue("DialogueConfig/"+key, out var added))
            {
                linked.Add(key);
                key=Identifier(added.Value["textKey"],added.Origin);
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
            foreach (var row in entries.Values.Where(e => e.Table == "DialogueConfig" && !linked.Contains(e.Id)))
                if (!map.Tables[row.Table].ContainsKey(row.Id))
                    throw new InvalidDataException($"Unreferenced dialogue in {row.Origin}.");
            foreach (var row in entries.Values.Where(e=>e.Table==Table && !used.Contains(e.Id)))
                if (!map.Tables[Table].TryGetValue(row.Id,out var builtin) ||
                    builtin.Fields.Count==0 && !JsonNode.DeepEquals(row.Value,builtin.Source))
                    throw new InvalidDataException($"Unreferenced localization in {row.Origin}.");
        }
    }

    private static void ApplyCatalog(JsonObject data, Bindings map, Dictionary<string,Entry> entries)
    {
        var book = data["Catalog"]!;
        var changed = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var row in entries.Values.Where(e => e.Table is "LocalText_zh-CN" or "LocalText_en"))
        {
            bool cn = row.Table == "LocalText_zh-CN";
            string language = cn ? "zh-CN" : "en";
            if (map.Tables[row.Table].TryGetValue(row.Id, out var builtin) && JsonNode.DeepEquals(row.Value,builtin.Source))
                continue;
            if (!cn && !map.Tables["LocalText_zh-CN"].ContainsKey(row.Id) && !entries.ContainsKey("LocalText_zh-CN/" + row.Id))
                throw new InvalidDataException($"English entry without Chinese source in {row.Origin}.");
            var fields = Fields(row, language);
            var value = ConvertField(fields[language], new Field([],"text",1,4096), row.Origin, data);
            book[cn ? "Chinese" : "English"]![row.Id] = value;
            if (cn && !entries.ContainsKey("LocalText_en/"+row.Id)) book["English"]!.AsObject().Remove(row.Id);
            changed.Add(row.Id);
        }
        foreach (string key in changed) book["Changed"]!.AsArray().Add(key);
    }

    private static JsonObject Fields(Entry entry, params string[] allowed) =>
        Section(entry.Value,entry.Origin,allowed);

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
        Strings strings, Dictionary<string,string> art, Dictionary<string,Change> edits, HashSet<string> poolKeys)
    {
        var world=data["World"]!;
        var foes=data["Foes"]!.AsArray();
        var sprites=foes.ToDictionary(f=>(string)f!["Key"]!, f=>(Atlas:(string)f!["Atlas"]!, Frame:(int)f!["Frame"]!));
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
            if (row.Table=="EnemyConfig" && !poolKeys.Contains(row.Id))
                throw new InvalidDataException($"No formation uses {row.Origin}.");
        }
        foreach (string key in poolKeys.Order(StringComparer.Ordinal))
        {
            bool builtin = map.Tables["EnemyConfig"].TryGetValue(key,out var enemy);
            if (!builtin && !entries.ContainsKey("EnemyConfig/" + key)) continue;
            if (foes.Any(foe => (string)foe!["Key"]! == key))
                throw new InvalidDataException($"Duplicate EnemyConfig and EnemyTemplateConfig ID: {key}.");
            AddFoe(AsTemplate(key,enemy,entries,strings,foes));
            data["Extra"]!["ClassicFoes"]!.AsArray().Add(key);
        }
        var indexes=foes.Select((f,i)=>(Id:(string)f!["Key"]!,i)).ToDictionary(x=>x.Id,x=>x.i);
        foreach (var row in entries.Values.Where(e=>e.Table=="EnemyTemplateConfig" && map.Tables[e.Table].ContainsKey(e.Id)))
            ApplyAppearance(row,foes[indexes[row.Id]]!,row.Value.AsObject(),false);
        foreach (var row in entries.Values.Where(e=>e.Table=="EnemyPoolConfig" && map.Tables[e.Table].ContainsKey(e.Id) && IsFormationList(e)))
        {
            var src=map.Tables[row.Table][row.Id].Source;
            if (JsonNode.DeepEquals(row.Value,src)) continue;
            var region=regions.Single(r=>(string)r!["Key"]! == row.Id)!;
            ReplaceGroups(row,region,foes,indexes,(string)data["Extra"]!["MainStory"]! != "");
        }

        LinkPools(map,entries,regions,foes,indexes,data,strings);
        CompileBosses(data,entries,strings);
        var scripted = GraphOpponents(entries,map);
        foreach (var row in extra.Where(r=>r.Table is "EnemyTemplateConfig" or "EnemyConfig"))
            if (!scripted.Contains(row.Id) && !regions.Any(r=>r!["Groups"]!.AsArray().Any(g=>g!["Members"]!.AsArray().Any(m=>(int)m! == indexes[row.Id]))))
                throw new InvalidDataException($"No formation uses {row.Origin}.");

        var tuning=data["Extra"]!;
        tuning["Scaled"]=edits.ContainsKey("Extra.LevelScaling");
        tuning["LimitedLoss"]=edits.ContainsKey("Extra.LossPercent") || edits.ContainsKey("Extra.LossCap");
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
            var source=Fields(row,"name","nameKey","hp","atk","def","xp","gold","special","boss","story","storyKey","dodge","spriteKey","attackType");
            JsonNode Label(string key,int length)
            {
                string at=row.Origin+"."+key;
                if (source.ContainsKey(key)==source.ContainsKey(key+"Key"))
                    throw new InvalidDataException($"Expected exactly one of {key} or {key}Key for {row.Origin}.");
                return Text(source.ContainsKey(key) ? source[key] : strings.Resolve(Identifier(source[key+"Key"],at),at),length,at);
            }
            if (source["gold"] is not JsonArray {Count:2} gold ||
                source["boss"] is not JsonValue flag || !flag.TryGetValue<bool>(out var boss))
                throw new InvalidDataException($"Expected a gold range and boolean boss in {row.Origin}.");
            var monster=new JsonObject {
                ["Key"]=row.Id,["Name"]=Label("name",12),
                ["Hp"]=Number(source["hp"],1,50000,row.Origin+".hp"),
                ["Attack"]=Number(source["atk"],0,5000,row.Origin+".atk"),
                ["Defense"]=Number(source["def"],0,5000,row.Origin+".def"),
                ["Experience"]=Number(source["xp"],0,10000,row.Origin+".xp"),
                ["GoldMin"]=Number(gold[0],0,100000,row.Origin+".gold"),
                ["GoldMax"]=Number(gold[1],0,100000,row.Origin+".gold"),
                ["Special"]=Text(source["special"],32,row.Origin+".special"),
                ["Story"]=Label("story",122),
                ["Boss"]=boss,["Weight"]=0,
                ["Dodge"]=source.ContainsKey("dodge")
                    ? ConvertField(source["dodge"],new Field([],"number",0,.9),row.Origin+".dodge",data) : 0
            };
            ApplyAppearance(row,monster,source,true);
            foes.Add(monster);
        }

        void ApplyAppearance(Entry row,JsonNode monster,JsonObject source,bool added)
        {
            if (source.ContainsKey("attackType"))
            {
                string type=ExtensionFiles.Text(source["attackType"],row.Origin+".attackType");
                if (type is not ("melee" or "ranged" or "magic"))
                    throw new InvalidDataException($"Unknown attackType in {row.Origin}.");
                if (added || !JsonNode.DeepEquals(source["attackType"],map.Tables[row.Table][row.Id].Source["attackType"]))
                    data["Extra"]!["Aim"]![row.Id]=type;
            }
            if (source.ContainsKey("spriteKey"))
            {
                string key=Identifier(source["spriteKey"],row.Origin);
                if (!sprites.TryGetValue(key,out var original))
                    throw new InvalidDataException($"Unknown built-in sprite {key} in {row.Origin}.");
                monster["Atlas"]=original.Atlas;
                monster["Frame"]=original.Frame;
            }
            else if (added)
            {
                if (!art.ContainsKey("enemies/"+row.Id))
                    throw new InvalidDataException($"Supply assets/images/enemies/{row.Id}.png or spriteKey for {row.Origin}.");
                monster["Atlas"]="Portrait";
                monster["Frame"]=0;
            }
        }
    }

    private static void ReplaceGroups(Entry entry,JsonNode region,JsonArray foes,Dictionary<string,int> indexes,bool customMain)
    {
        var table=Fields(entry,"formations","poolKey","nameKey");
        if (table.ContainsKey("poolKey") && Identifier(table["poolKey"],entry.Origin)!=entry.Id)
            throw new InvalidDataException($"Mismatched poolKey in {entry.Origin}.");
        if (table["formations"] is not JsonArray {Count:>0 and <=256} groups)
            throw new InvalidDataException($"Expected 1..256 formations in {entry.Origin}.");
        var names=new HashSet<string>();
        var formations=new JsonArray();
        var mandatory=RequiredBosses;
        var required=region["Groups"]!.AsArray().Select(g=>(string)foes[(int)g!["Members"]![0]!]!["Key"]!)
            .Where(mandatory.Contains).ToHashSet();
        foreach (var node in groups)
        {
            if (node is not JsonObject item || item["front"] is not JsonArray {Count:<=2} front ||
                item["back"] is not JsonArray back || front.Count + back.Count is <1 or >4 ||
                item.Any(p=>p.Key is not ("formationId" or "weight" or "front" or "back")))
                throw new InvalidDataException($"Expected 1 to 4 enemies, at most two in front in {entry.Origin}.");
            string id=Identifier(item["formationId"],entry.Origin);
            if (!names.Add(id)) throw new InvalidDataException($"Duplicate formation {id} in {entry.Origin}.");
            var members=new JsonArray();
            foreach (var member in front.Concat(back))
            {
                string key=Identifier(member,entry.Origin);
                if (!indexes.TryGetValue(key,out int index) || key=="fire_lizard" ||
                    mandatory.Contains(key) && (back.Count>0 || front.Count!=1 || !customMain && !required.Remove(key)))
                    throw new InvalidDataException($"Unknown or misplaced encounter {key} in {entry.Origin}.");
                members.Add(index);
            }
            var weight=ConvertNumber(item["weight"],new Field([],"integer",1,100000),entry.Origin+"."+id);
            formations.Add(new JsonObject { ["Weight"]=weight,["Front"]=front.Count,["Members"]=members });
        }
        if (!customMain && required.Count!=0)
            throw new InvalidDataException($"Missing required encounters {string.Join(", ",required)} in {entry.Origin}.");
        region["Groups"]=formations;
    }
}
