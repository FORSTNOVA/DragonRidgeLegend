using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    internal static Dialogue[] Narration(JsonNode? text,string origin) =>
        Paginate(text,new Field([],"passage",1,4096),origin).Select(page => new Dialogue("旁白",(string)page!)).ToArray();

    // A full town bulletin replaces the ordered list. Sparse edits preserve the indices
    // and the conditions of any fields the author did not change.
    private static void ReadNotices(JsonObject data,Entry entry,Row baseline,bool effective)
    {
        if (entry.Value is not JsonArray rows || rows.Count > 100)
            throw new InvalidDataException($"Expected 1–100 notices in {entry.Origin}.");
        var world=data["World"]!;
        var town=world["Towns"]!.AsArray().Single(t=>(string)t!["Key"]! == entry.Id)!;
        var notes=town["Notes"]!.AsArray();
        var scenes=world["Scenes"]!.AsObject();
        bool full=rows.All(row=>row is JsonObject fields && fields.ContainsKey("text"));
        if (!full && rows.Count!=notes.Count)
            throw new InvalidDataException($"Provide every text when replacing the notice list in {entry.Origin}.");
        var result=new JsonArray();
        for (int i=0;i<rows.Count;i++)
        {
            string origin=entry.Origin+"["+i+"]";
            var row=Section(rows[i],origin,"text","minLevel","requireFlags");
            string key=$"{entry.Id}_rumor_{i}";
            int level=Amount(row,"minLevel",origin,1,9999,full ? 1 : (int)notes[i]!["Level"]!);
            string[] flags;
            if (row.ContainsKey("requireFlags"))
            {
                if (row["requireFlags"] is not JsonArray list) throw new InvalidDataException($"Invalid requireFlags at {origin}.");
                flags=list.Select(f=>Identifier(f,origin)).ToArray();
                if (flags.Distinct().Count()!=flags.Length) throw new InvalidDataException($"Duplicate flag at {origin}.");
            }
            else flags=full ? [] : notes[i]!["Flags"]!.AsArray().Select(f=>(string)f!).ToArray();
            result.Add(JsonSerializer.SerializeToNode(new Note(key,level,flags)));
            if (row.ContainsKey("text") && (i>=baseline.Source.AsArray().Count ||
                !JsonNode.DeepEquals(row["text"],baseline.Source[i]!["text"])))
            {
                var lines=Narration(row["text"],origin);
                if (effective) scenes[key]=JsonSerializer.SerializeToNode(new Episode((string)town["Name"]!+"  ·  见闻",
                    (string)town["Art"]!,lines));
            }
        }
        if (effective)
        {
            for (int i=rows.Count;i<notes.Count;i++) scenes.Remove((string)notes[i]!["Id"]!);
            town["Notes"]=result;
        }
    }

    private static void LinkQuests(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings)
    {
        var options=data["Extra"]!;
        if (entries.TryGetValue("TownNarrative/_global_completed",out var last))
            options["LastVisit"]=last.Value.DeepClone();
        var quests=map.Tables["QuestConfig"].Keys.ToHashSet();
        var links=options["Links"]!.AsObject();
        var leads=options["Leads"]!.AsObject();
        var requests=options["Requests"]!.AsArray();
        foreach (var entry in entries.Values.Where(e=>e.Table=="QuestConfig"))
        {
            var row=entry.Value.AsObject();
            if (quests.Add(entry.Id))
            {
                Fields(entry,"questKey","nameKey","descKey","nextQuest");
                if (Identifier(row["questKey"],entry.Origin)!=entry.Id)
                    throw new InvalidDataException($"Mismatched quest ID in {entry.Origin}.");
                string Label(string name,int length) => (string)ConvertField(strings.Resolve(
                    Identifier(row[name],entry.Origin),entry.Origin),new Field([],"text",1,length),entry.Origin,data)!;
                requests.Add(JsonSerializer.SerializeToNode(new Quest(entry.Id,Label("nameKey",18),Label("descKey",112))));
            }
            if (row.ContainsKey("nextQuest"))
            {
                if (JsonNode.DeepEquals(row["nextQuest"],"")) links.Remove(entry.Id);
                else links[entry.Id]=Identifier(row["nextQuest"],entry.Origin);
            }
        }
        // A forward link may reference a quest provided in another package.
        var checkedLinks=new HashSet<string>();
        var chain=new HashSet<string>();
        foreach (string key in quests)
        {
            string id=key;
            while (!checkedLinks.Contains(id) && links.TryGetPropertyValue(id,out var next))
            {
                if (!chain.Add(id)) throw new InvalidDataException($"Quest cycle at QuestConfig/{id}.nextQuest.");
                string target=(string)next!;
                if (!quests.Contains(target)) throw new InvalidDataException($"Unknown quest {target} at QuestConfig/{id}.nextQuest.");
                id=target;
            }
            checkedLinks.UnionWith(chain);
            chain.Clear();
        }

        var levels=map.Tables["LevelNarrative"];
        foreach (var item in levels)
        {
            // Several original levels name quests with no QuestConfig row. They only
            // become objectives if a pack supplies the missing definition.
            string id=(string)item.Value.Source["quest"]!;
            if (quests.Contains(id)) leads[item.Key=="_completed" ? "0" : item.Key]=id;
        }
        foreach (var entry in entries.Values.Where(e=>e.Table=="LevelNarrative"))
        {
            var row=entry.Value.AsObject();
            bool added=!levels.TryGetValue(entry.Id,out var template);
            if (added)
            {
                Fields(entry,"text","quest");
                if (!int.TryParse(entry.Id,NumberStyles.None,CultureInfo.InvariantCulture,out int level) ||
                    level is <20 or >99 || entry.Id!=level.ToString(CultureInfo.InvariantCulture) || level>(int)options["MaxLevel"]!)
                    throw new InvalidDataException($"Level outside the configured range in {entry.Origin}.");
                data["World"]!["Scenes"]!["level_"+entry.Id]=JsonSerializer.SerializeToNode(new Episode(
                    $"成长 · 第 {level} 级","Oath",Narration(row["text"],entry.Origin)));
            }
            if (!row.ContainsKey("quest") || !added && JsonNode.DeepEquals(row["quest"],template!.Source["quest"])) continue;
            string key=entry.Id=="_completed" ? "0" : entry.Id;
            if (JsonNode.DeepEquals(row["quest"],"")) leads.Remove(key);
            else
            {
                string id=Identifier(row["quest"],entry.Origin);
                if (!quests.Contains(id)) throw new InvalidDataException($"Unknown quest {id} in {entry.Origin}.");
                leads[key]=id;
            }
        }
    }
}
