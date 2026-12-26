using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static void ReadVisits(Entry entry,JsonObject data,List<Change> edits)
    {
        var fields=ExtensionFiles.Text(entry.Value["schedule"],entry.Origin).Split('|');
        var visits=new JsonObject();
        for (int i=0; i<fields.Length;)
        {
            string place=fields[i++];
            if (!data["World"]!["Regions"]!.AsArray().Any(r=>(string)r!["Key"]! == place) ||
                visits.ContainsKey(place) || i == fields.Length)
                throw new InvalidDataException($"Invalid or duplicate visit {place} in {entry.Origin}.");
            visits[place]=fields[i++] switch
            {
                "always" => -1,
                "random" when i<fields.Length => ConvertNumber(fields[i++],new Field([],"number",0,1),entry.Origin+".schedule"),
                _ => throw new InvalidDataException($"Expected always or random|chance after {place} in {entry.Origin}.")
            };
        }
        // Preserve the existing tutorial timing and save namespace for the
        // original three-stop schedule when a pack edits only its probability.
        if (fields is ["woods","random",_,"cavern","always","peak","always"])
        {
            if (!JsonNode.DeepEquals(data["ElenaChance"],visits["woods"]))
                edits.Add(new(entry.File,entry.Key,"ElenaChance",visits["woods"]!));
        }
        else edits.Add(new(entry.File,entry.Key,"Extra.Visits",visits));
    }

    private static void LinkScenarios(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Dictionary<string,Change> edits)
    {
        foreach (var (id,key) in new[]{("Scenario_Elena","elena"),("Scenario_Shop","blade"),("Scenario_Dream","dream")})
        {
            foreach (var row in entries.Values.Where(e=>!e.Replacement && e.Table==id && map.Tables[id].ContainsKey(e.Id)))
            {
                var scene=data["Extra"]!["Scenarios"]![key]!;
                var source=map.Tables[id][row.Id].Source;
                bool custom=false;
                foreach (var (field,name) in new[]{("triggerCondition","Condition"),("triggerType","When")})
                {
                    if (!row.Value.AsObject().TryGetPropertyValue(field,out var value) || JsonNode.DeepEquals(value,source[field])) continue;
                    if (value is not JsonValue token || !token.TryGetValue<string>(out var text))
                        throw new InvalidDataException($"Expected {field} text in {row.Origin}.");
                    // The shop emits the inner weapon key, whereas stock tables store row IDs.
                    if (key=="blade" && name=="When" && text.Split('|') is ["item_purchased",string item])
                    {
                        var matches=data["World"]!["Weapons"]!.AsArray()
                            .Where(w=>JsonNode.DeepEquals(w!["Id"],item) || JsonNode.DeepEquals(w["Key"],item)).ToArray();
                        if (matches.Length!=1) throw new InvalidDataException($"Unknown or ambiguous weapon {item} in {row.Origin}.");
                        text="item_purchased|"+(string)matches[0]!["Id"]!;
                    }
                    if (key=="dream" && name=="When" && text=="inn_rest|0.4") text="inn_rest";
                    scene[name]=text;
                    custom=true;
                }
                scene["Custom"]=custom;
            }
        }
        bool forced=(int)data["Extra"]!["ElenaAlways"]! == 1;
        bool timetable=edits.ContainsKey("Extra.Visits") || edits.ContainsKey("ElenaChance");
        if ((bool)data["Extra"]!["Scenarios"]!["elena"]!["Custom"]! && (timetable || forced) || forced && timetable)
            throw new InvalidDataException("Conflicting Elena encounter rules in NpcSchedule and Scenario_Elena.");
    }
}
