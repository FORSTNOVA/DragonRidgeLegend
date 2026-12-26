using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static void CompileBosses(JsonObject data,Dictionary<string,Entry> entries,Strings strings)
    {
        var foes=data["Foes"]!.AsArray();
        var index=foes.Select((foe,i)=>((string)foe!["Key"]!,i)).ToDictionary(p=>p.Item1,p=>p.i);
        var profiles=data["Extra"]!["Bosses"]!.AsObject();
        var groups=data["World"]!["Regions"]!.AsArray().SelectMany(r=>r!["Groups"]!.AsArray())
            .Select(g=>g!["Members"]!.AsArray()).Where(m=>m.Count>1).SelectMany(m=>m).Select(i=>(int)i!).ToHashSet();

        foreach (var row in entries.Values.Where(e=>e.Table=="BossConfig"))
        {
            string origin=row.Origin;
            var config=Fields(row,"phases","guardKey","moves","mechanic","trustFlag");
            if (!index.TryGetValue(row.Id,out int enemy) || !(bool)foes[enemy]!["Boss"]! || groups.Contains(enemy))
                throw new InvalidDataException($"Expected a solo boss in {origin}.");
            int hp=(int)foes[enemy]!["Hp"]!;
            int Guard(string key)
            {
                if (!index.TryGetValue(key,out int guard) || (bool)foes[guard]!["Boss"]!)
                    throw new InvalidDataException($"Expected a non-boss guardKey {key} in {origin}.");
                return guard;
            }
            if (config.ContainsKey("mechanic"))
            {
                string kind=Identifier(config["mechanic"],origin+".mechanic");
                if (config.ContainsKey("moves") || config.ContainsKey("phases"))
                    throw new InvalidDataException($"Use either mechanic or authored moves and phases in {origin}.");
                BossMechanic ai=kind switch
                {
                    "netharion" when !config.ContainsKey("trustFlag") && hp>=4 =>
                        new(kind,Guard(config.ContainsKey("guardKey") ? Identifier(config["guardKey"],origin+".guardKey") : "fire_lizard"),""),
                    "mordred" when !config.ContainsKey("guardKey") && hp>=2 =>
                        new(kind,-1,config.ContainsKey("trustFlag") ? Identifier(config["trustFlag"],origin+".trustFlag") : "trusted_mordred"),
                    _ => throw new InvalidDataException($"Invalid mechanic, HP or options for {kind} in {origin}.")
                };
                data["Extra"]!["Mechanics"]![row.Id]=JsonSerializer.SerializeToNode(ai);
                continue;
            }
            if (config.ContainsKey("trustFlag"))
                throw new InvalidDataException($"trustFlag requires the mordred mechanic in {origin}.");
            if (config["moves"] is not JsonObject { Count: >=1 and <=16 } moves ||
                config["phases"] is not JsonArray { Count: >=1 and <=6 } phases)
                throw new InvalidDataException($"Expected 1..16 moves and 1..6 phases in {origin}.");
            var skills=new Dictionary<string,BossMove>();
            var sequence=new List<BossPhase>();
            var used=new HashSet<string>();
            string Label(JsonObject obj,string key,string at,int limit)=>
                (string)ConvertField(strings.Resolve(Identifier(obj[key],at+"."+key),at),new Field([],"text",1,limit),at+"."+key,data)!;
            int Required(JsonObject obj,string key,string at,int min,int max)=>
                (int)ConvertNumber(obj[key],new Field([],"integer",min,max),at+"."+key);
            string Action(JsonObject obj,string at)=>obj.ContainsKey("action") ? ExtensionFiles.Text(obj["action"],at+".action") : "";

            foreach (var (id,definition) in moves)
            {
                string at=origin+".moves."+id;
                Identifier(id,at);
                var move=Section(definition,at,"nameKey","hintKey","powerPercent","target","piercePercent","poison","burn",
                    "stun","erosion","fear","exhaust","drainPercent","barrier","healPercent","summon","action");
                string target=Identifier(move["target"],at+".target");
                if (target is not ("hero" or "melee" or "ranged" or "front" or "back" or "all" or "highestHp" or "falling"))
                    throw new InvalidDataException($"Unknown target {target} in {at}.");
                int power=Required(move,"powerPercent",at,0,600);
                var skill=new BossMove(Label(move,"nameKey",at,12),Label(move,"hintKey",at,64),target,power,
                    Amount(move,"piercePercent",at,0,100),Amount(move,"poison",at,0,3),Amount(move,"burn",at,0,3),
                    Amount(move,"stun",at,0,1),Amount(move,"erosion",at,0,3),Amount(move,"fear",at,0,1),
                    Amount(move,"exhaust",at,0,1),Amount(move,"drainPercent",at,0,100),Amount(move,"barrier",at,0,50000),
                    Amount(move,"healPercent",at,0,100),Amount(move,"summon",at,0,3),Action(move,at));
                if (power==0 && (skill.PiercePercent!=0 || skill.DrainPercent!=0))
                    throw new InvalidDataException($"A non-damaging move cannot pierce or drain in {at}.");
                if (skill.Exhaust!=0 && (power!=0 || skill.Poison+skill.Burn+skill.Stun+skill.Erosion+skill.Fear>0))
                    throw new InvalidDataException($"An exhausted move cannot attack or inflict status effects in {at}.");
                skills.Add(id,skill);
            }

            int lastHp=hp+1, previous=101;
            for (int i=0;i<phases.Count;i++)
            {
                string at=$"{origin}.phases[{i}]";
                var phase=Section(phases[i],at,"nameKey","hintKey","hpPercent","order","barrier","guards","reinforcements",
                    "attackPercent","armor","action","rules");
                int percent=Required(phase,"hpPercent",at,1,100);
                int threshold=hp*percent/100;
                if (i==0 && percent!=100 || percent>=previous || threshold<1 || threshold>=lastHp)
                    throw new InvalidDataException($"HP thresholds must start at 100% and decrease to distinct positive HP in {at}.");
                previous=percent;
                lastHp=threshold;
                if (phase["order"] is not JsonArray {Count:>=1 and <=16} order)
                    throw new InvalidDataException($"Expected 1..16 moves in {at}.order.");
                string[] keys=order.Select(n=>Identifier(n,at+".order")).ToArray();
                foreach (string key in keys)
                {
                    if (!skills.ContainsKey(key)) throw new InvalidDataException($"Unknown move {key} in {at}.");
                    used.Add(key);
                }
                int reinforcements=Amount(phase,"reinforcements",at,0,6);
                if (keys.Any(k=>skills[k].Summon>0)!=(reinforcements>0))
                    throw new InvalidDataException($"A summon move and its reinforcements budget must both be present in {at}.");
                PhaseRules? rules=null;
                if (phase.ContainsKey("rules"))
                {
                    string name=at+".rules";
                    var spec=Section(phase["rules"],name,"carryDamage","cleanse","entryCostPercent","attackStepPercent","armorStep","collapseTurn");
                    bool Option(string key) => spec.ContainsKey(key) && spec[key] switch
                    {
                        JsonValue value when value.TryGetValue<bool>(out var flag) => flag,
                        _ => throw new InvalidDataException($"Expected a boolean at {name}.{key}.")
                    };
                    rules=new(Option("carryDamage"),Option("cleanse"),Amount(spec,"entryCostPercent",name,0,99),
                        Amount(spec,"attackStepPercent",name,0,100),Amount(spec,"armorStep",name,-5000,5000),Amount(spec,"collapseTurn",name,0,99));
                    if (i==0 && rules.CarryDamage)
                        throw new InvalidDataException($"Only later phases can carryDamage at {name}.");
                    if (rules.CollapseTurn!=0 && i!=phases.Count-1)
                        throw new InvalidDataException($"Only the last phase can have a collapseTurn at {name}.");
                }
                sequence.Add(new BossPhase(Label(phase,"nameKey",at,12),Label(phase,"hintKey",at,38),percent,
                    Amount(phase,"barrier",at,0,50000),Amount(phase,"guards",at,0,3),reinforcements,
                    Amount(phase,"attackPercent",at,1,300,100),Amount(phase,"armor",at,-5000,5000),keys,Action(phase,at),rules));
            }
            if (used.Count!=skills.Count)
                throw new InvalidDataException($"Unused moves in {origin}: {string.Join(", ",skills.Keys.Except(used))}.");
            bool escorts=sequence.Any(p=>p.Guards+p.Reinforcements>0);
            if (escorts!=config.ContainsKey("guardKey"))
                throw new InvalidDataException($"Supply guardKey exactly when a phase has guards or reinforcements in {origin}.");
            int guard=escorts ? Guard(Identifier(config["guardKey"],origin+".guardKey")) : -1;
            for (int i=0;i<sequence.Count;i++)
            {
                var phase=sequence[i];
                int floor=i+1<sequence.Count ? sequence[i+1].HpPercent : 0;
                if (phase.Rules is { } rules && hp*phase.HpPercent/100-hp*rules.EntryCostPercent/100<=hp*floor/100)
                    throw new InvalidDataException($"entryCostPercent must leave HP above the next threshold in {origin}.phases[{i}].");
            }
            profiles.Add(row.Id,JsonSerializer.SerializeToNode(new BossProfile(guard,sequence.ToArray(),skills)));
        }
    }
}
