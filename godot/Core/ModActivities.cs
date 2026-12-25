using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static JsonObject Section(JsonNode? value,string origin,params string[] allowed)
    {
        if (value is not JsonObject fields) throw new InvalidDataException($"Expected an object in {origin}.");
        foreach (string field in fields.Select(p => p.Key))
            if (!allowed.Contains(field)) throw new InvalidDataException($"Unknown field {field} in {origin}.");
        return fields;
    }

    private static int Amount(JsonObject row,string key,string origin,int min,int max,int initial=0) =>
        row.ContainsKey(key) ? (int)ConvertNumber(row[key],new Field([],"integer",min,max),origin+"."+key)! : initial;

    private static PlanGate ReadGate(JsonObject row,string origin,JsonObject data)
    {
        var gate = row.ContainsKey("requirements")
            ? Section(row["requirements"],origin,"minLevel","minTotalWeeks","season","minStats","npcKey","minAffection")
            : new JsonObject();
        var stats = new Dictionary<int,int>();
        if (gate.ContainsKey("minStats"))
        {
            if (gate["minStats"] is not JsonObject minimum) throw new InvalidDataException($"Invalid minStats in {origin}.");
            foreach (var (name,value) in minimum)
                stats.Add(Schedule.Attribute(name),(int)ConvertNumber(value,new Field([],"integer",0,100),origin+".minStats."+name)!);
        }
        string? npc = null;
        if (gate.ContainsKey("npcKey"))
        {
            string id = Identifier(gate["npcKey"],origin);
            if (!id.StartsWith("npc_",StringComparison.Ordinal) || !data["Extra"]!["Profiles"]!.AsObject().ContainsKey(id[4..]))
                throw new InvalidDataException($"Unknown resident {id} in {origin}.");
            npc = id[4..];
        }
        if (gate.ContainsKey("minAffection") && npc == null)
            throw new InvalidDataException($"minAffection requires npcKey in {origin}.");
        int season = gate.ContainsKey("season")
            ? (int)ConvertField(gate["season"],new Field([],"season",1,12),origin+".season",data)! : 0;
        return new(Amount(gate,"minLevel",origin,1,9999,1),Amount(gate,"minTotalWeeks",origin,1,47952,1),
            season,stats,npc,Amount(gate,"minAffection",origin,0,200));
    }

    private static (double Low,double High) RewardRange(JsonNode? value,string origin,Field rule)
    {
        double Parse(JsonNode? node)
        {
            var n=ConvertNumber(node,rule,origin);
            return rule.Kind=="integer" ? (int)n! : (double)n!;
        }
        if (value is JsonArray pair)
        {
            if (pair.Count!=2) throw new InvalidDataException($"Expected a pair in {origin}.");
            double min=Parse(pair[0]),max=Parse(pair[1]);
            if (max<min) throw new InvalidDataException($"Reversed range in {origin}.");
            return (min,max);
        }
        double fixedValue=Parse(value);
        return (fixedValue,fixedValue);
    }

    private static Plan ReadPlan(Entry entry,JsonObject row,PlanGate gate,Strings strings,JsonObject data)
    {
        string origin = entry.Origin;
        if (row.ContainsKey("key") && Identifier(row["key"],origin)!=entry.Id)
            throw new InvalidDataException($"Activity key mismatch in {origin}.");
        string Label(string name,string reference,int limit)
        {
            JsonNode? text = row.ContainsKey(reference) ? strings.Resolve(Identifier(row[reference],origin),origin) : row[name];
            return (string)ConvertField(text,new Field([],"text",1,limit),origin+"."+name,data)!;
        }
        int group = Identifier(row["category"],origin) switch
        {
            "combat"=>0, "study"=>1, "work"=>2, "social"=>3, "shop"=>4, "rest"=>5, "special"=>6,
            _=>throw new InvalidDataException($"Unsupported activity category in {origin}.")
        };
        int cost=Amount(row,"costAP",origin,0,12,1),patience=Amount(row,"costPatience",origin,0,3),
            fee=Amount(row,"costGold",origin,0,99999);
        if (group==0)
        {
            if (!entry.Id.StartsWith(Plan.TravelPrefix,StringComparison.Ordinal) || cost==0 ||
                row.ContainsKey("uiAction") || row.ContainsKey("shopCategory"))
                throw new InvalidDataException($"Expected act_explore_<zone> and a positive costAP in {origin}.");
            string area=entry.Id[Plan.TravelPrefix.Length..];
            var region=data["World"]!["Regions"]!.AsArray().SingleOrDefault(z => (string)z!["Key"]! == area)
                ?? throw new InvalidDataException($"Unknown exploration zone {area} in {origin}.");
            var effort=row.ContainsKey("rewards") ? Section(row["rewards"],origin+".rewards","fatigue","mood") : new JsonObject();
            region["Cost"]=cost;
            data["Extra"]!["Patience"]![entry.Id]=patience;
            return new Plan(entry.Id,Label("name","nameKey",10),Label("description","descKey",46),0,cost,patience,fee,
                "travel",[],0,0,0,Amount(effort,"fatigue",origin,-100,100,5),Amount(effort,"mood",origin,-100,100,-2),
                false,0,0,0);
        }
        string? open=null;
        if (row.ContainsKey("uiAction"))
        {
            string action=Identifier(row["uiAction"],origin);
            if (group!=4 || action!="showShop" && row.ContainsKey("shopCategory"))
                throw new InvalidDataException($"Invalid shop action in {origin}.");
            open=action switch
            {
                "buyPotion" or "showEquipment"=>action,
                "showShop"=>row.ContainsKey("shopCategory") ? Identifier(row["shopCategory"],origin) switch
                {
                    "all"=>"AllGoods","weapon"=>"Weapons","armor"=>"Armors","potion"=>"Remedies",
                    _=>throw new InvalidDataException($"Invalid shopCategory in {origin}.")
                } : "AllGoods",
                _=>throw new InvalidDataException($"Unknown uiAction in {origin}.")
            };
        }
        else if (row.ContainsKey("shopCategory") || cost+patience+fee==0)
            throw new InvalidDataException($"Expected an action cost or uiAction in {origin}.");
        var rewards = row.ContainsKey("rewards")
            ? Section(row["rewards"],origin+".rewards","gold","goldMin","goldMax","xp","stats","fatigue","mood",
                "hp","affection","affinity","courseScore") : new JsonObject();
        if ((open==null) != (rewards.Count>0))
            throw new InvalidDataException($"Provide rewards or uiAction exclusively in {origin}.");
        int low=0,high=0;
        if (rewards.ContainsKey("gold"))
        {
            if (rewards.ContainsKey("goldMin") || rewards.ContainsKey("goldMax"))
                throw new InvalidDataException($"Conflicting gold rewards in {origin}.");
            var range=RewardRange(rewards["gold"],origin+".gold",new Field([],"integer",0,99999));
            (low,high)=((int)range.Low,(int)range.High);
        }
        else if (rewards.ContainsKey("goldMin") || rewards.ContainsKey("goldMax"))
        {
            if (!rewards.ContainsKey("goldMin")) throw new InvalidDataException($"Missing goldMin in {origin}.");
            low=Amount(rewards,"goldMin",origin,0,99999);
            high=Amount(rewards,"goldMax",origin,low,99999,low);
        }
        var stats=new List<StatChange>();
        if (rewards.ContainsKey("stats"))
        {
            if (rewards["stats"] is not JsonObject changes || changes.Count == 0)
                throw new InvalidDataException($"Invalid stats in {origin}.");
            foreach (var (name,value) in changes)
            {
                var range=RewardRange(value,origin+".stats."+name,new Field([],"number",0,100));
                stats.Add(new(Schedule.Attribute(name),range.Low,range.High));
            }
        }
        bool heal=rewards.ContainsKey("hp");
        if (heal && Identifier(rewards["hp"],origin)!="full") throw new InvalidDataException($"Expected hp=full in {origin}.");
        double xp=rewards.ContainsKey("xp") ? (double)ConvertNumber(rewards["xp"],new Field([],"number",0,99999),origin+".xp")! : 0;
        double affinity=rewards.ContainsKey("affinity")
            ? (double)ConvertNumber(rewards["affinity"],new Field([],"number",0,5),origin+".affinity")! : 0;
        int affection=Amount(rewards,"affection",origin,0,200);
        if (affinity*10 != Math.Truncate(affinity*10))
            throw new InvalidDataException($"Expected affinity in tenths in {origin}.");
        if ((affection!=0 || affinity!=0) && (group!=3 || gate.Resident==null || patience==0 || affection==0))
            throw new InvalidDataException($"Social rewards require social, npcKey, costPatience and affection in {origin}.");
        int score=Amount(rewards,"courseScore",origin,1,1000);
        if (score!=0 && (group!=1 || !entry.Id.StartsWith("act_study_",StringComparison.Ordinal) || entry.Id.Length==10))
            throw new InvalidDataException($"courseScore requires act_study_ and study in {origin}.");
        return new Plan(entry.Id,Label("name","nameKey",10),Label("description","descKey",46),group,cost,patience,
            fee,open,stats.ToArray(),low,high,xp,Amount(rewards,"fatigue",origin,-100,100),Amount(rewards,"mood",origin,-100,100),
            heal,affection,(int)(affinity*10),score);
    }

    private static void LinkActivities(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings)
    {
        var plans=data["Extra"]!["Plans"]!.AsArray();
        var gates=data["Extra"]!["Requirements"]!;
        foreach (var entry in entries.Values.Where(e=>e.Table=="ActivityConfig"))
        {
            if (map.Tables[entry.Table].TryGetValue(entry.Id,out var original))
            {
                var patch=entry.Value.AsObject();
                var gate=ReadGate(patch,entry.Origin,data);
                if (patch.ContainsKey("requirements") && !JsonNode.DeepEquals(patch["requirements"],original.Source["requirements"]))
                    gates[entry.Id]=JsonSerializer.SerializeToNode(gate);
                if (entry.Id.StartsWith(Plan.TravelPrefix,StringComparison.Ordinal) &&
                    patch.Any(p=>p.Key is "name" or "nameKey" or "description" or "descKey" or "costGold" or "rewards" &&
                        !JsonNode.DeepEquals(p.Value,original.Source[p.Key])))
                {
                    // Rewards for combat come from the defeated enemies. Only travel effort belongs to the route.
                    var row=original.Source.DeepClone().AsObject();
                    row.Remove("rewards");
                    foreach (var (key,value) in patch)
                        row[key]=value is null ? throw new InvalidDataException($"Empty {key} in {entry.Origin}.") : value.DeepClone();
                    if (patch.ContainsKey("rewards"))
                    {
                        var rewards=Section(row["rewards"],entry.Origin+".rewards","fatigue","mood","xp","goldMin","goldMax");
                        foreach (string key in new[]{"xp","goldMin","goldMax"})
                            if (rewards.Remove(key,out var value) && !JsonNode.DeepEquals(value,original.Source["rewards"]![key]))
                                throw new InvalidDataException($"Use enemy rewards to adjust {key} in {entry.Origin}.");
                        foreach (string key in new[]{"fatigue","mood"})
                            if (JsonNode.DeepEquals(rewards[key],original.Source["rewards"]![key])) rewards.Remove(key);
                    }
                    plans.Add(JsonSerializer.SerializeToNode(ReadPlan(entry,row,gate,strings,data)));
                }
            }
            else
            {
                var row=Fields(entry,"key","category","costAP","costPatience","costGold","name","description","nameKey","descKey",
                    "requirements","rewards","uiAction","shopCategory");
                var gate=ReadGate(row,entry.Origin,data);
                var plan=ReadPlan(entry,row,gate,strings,data);
                plans.Add(JsonSerializer.SerializeToNode(plan));
                gates[entry.Id]=JsonSerializer.SerializeToNode(gate);
            }
        }
    }
}
