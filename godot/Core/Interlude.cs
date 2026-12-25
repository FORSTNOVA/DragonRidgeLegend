using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace DragonRidge;

public record Interlude(string Condition,string TrueScene,string FalseScene)
{
    [JsonIgnore] private Func<Adventure,bool> _test = null!;
    internal void Bind(string trigger,Chapter data) =>
        _test=ScenarioGate.Predicate(Condition,trigger,data,false);

    internal string Select(Adventure game) => _test(game) ? TrueScene : FalseScene;
}

public sealed partial class Adventure
{
    private void TriggerInterlude(string trigger)
    {
        if (Data.Extra.Interludes.ContainsKey(trigger)) P.Queue.Add(trigger);
    }

    // Defer each test until its turn in the queue. An earlier enemy in the
    // same formation can write a flag, and a save may occur between them.
    private void ResolveInterludes()
    {
        while (P.Queue.Count>0 && Data.Extra.Interludes.TryGetValue(CurrentScene,out var part))
        {
            string next=part.Select(this);
            if (next=="") P.Queue.RemoveAt(0);
            else P.Queue[0]=next;
        }
    }
}

public static partial class Mods
{
    private sealed partial class Plot
    {
        private static void ReadNode(JsonObject item,string section,string origin)
        {
            var type=Identifier(item["type"],origin);
            if (item.ContainsKey("triggerType"))
            {
                if (section!="midNodes" || type=="action")
                    throw new InvalidDataException($"Expected a midNodes trigger on a condition, dialogue or cutscene in {origin}.");
                ExtensionFiles.Text(item["triggerType"],origin);
            }
            if (type=="condition")
            {
                Section(item,origin,"type","triggerType","condition","trueNode","falseNode");
                if (!item.ContainsKey("triggerType") || item["condition"] is not JsonValue value ||
                    !value.TryGetValue<string>(out _))
                    throw new InvalidDataException($"Expected a triggered condition at {origin}.");
                Identifier(item["trueNode"],origin);
                Identifier(item["falseNode"],origin);
                return;
            }
            if (type=="action")
            {
                Section(item,origin,"type","action","next");
                ExtensionFiles.Text(item["action"],origin);
            }
            else
            {
                if (type is not ("dialogue" or "cutscene"))
                    throw new InvalidDataException($"Expected dialogue, cutscene or action at {origin}.");
                Section(item,origin,"type","speaker","textKey","next","triggerType");
                Identifier(item["textKey"],origin);
                if (type=="dialogue" || item.ContainsKey("speaker")) Identifier(item["speaker"],origin);
            }
            Identifier(item["next"],origin);
        }

        private static void AttachActions(JsonArray result,string commands,string label)
        {
            if (result.Count==0) throw new InvalidDataException($"A readable page must precede the action at {label}.");
            var previous=result[^1]!.AsObject();
            previous["After"]=previous.ContainsKey("After") ? (string)previous["After"]!+"|"+commands : commands;
        }

        private void CompileInterludes(JsonObject data)
        {
            var hooks=data["Extra"]!["Interludes"]!.AsObject();
            var scenes=data["World"]!["Scenes"]!.AsObject();
            var reserved=Routes.Where(r=>r.Section=="midNodes")
                .Select(r=>map.Tables[r.Table].Single().Value.Source["midNodes"]![r.Start.Split('.')[1]]!)
                .Where(n=>n.AsObject().ContainsKey("triggerType")).Select(n=>(string)n["triggerType"]!).ToHashSet();
            foreach (var (table,graph) in graphs)
            {
                if (!graph.ContainsKey("midNodes")) continue;
                var nodes=graph["midNodes"]!.AsObject();
                var original=map.Tables[table].Single().Value.Source["midNodes"];
                bool Added(string name) => original is not JsonObject source || !source.ContainsKey(name);
                string prefix=table+".midNodes.";
                foreach (var (id,entry) in nodes)
                {
                    if (!entry!.AsObject().ContainsKey("triggerType")) continue;
                    var root=entry.AsObject();
                    string origin=prefix+id;
                    string trigger=(string)root["triggerType"]!;
                    string title,art,yes;
                    bool branch=(string)root["type"]! == "condition";
                    if (!Added(id))
                    {
                        var prior=original![id]!;
                        if (JsonNode.DeepEquals(prior["condition"],root["condition"]) &&
                            JsonNode.DeepEquals(prior["falseNode"],root["falseNode"])) continue;
                        string normal=Routes.Single(r=>r.Table==table && r.Start==$"midNodes.{id}.trueNode").Scene;
                        yes=normal=="Growth" ? "level_2" : normal;
                        trigger="gate|"+yes;
                        title=yes=="level_2" ? "成长 · 第 2 级" : (string)scenes[yes]!["Title"]!;
                        art=yes=="level_2" ? "Ashford" : (string)scenes[yes]!["Art"]!;
                    }
                    else
                    {
                        if (!reserved.Add(trigger))
                            throw new InvalidDataException($"Duplicate triggerType {trigger} in {origin}.");
                        switch (trigger.Split('|'))
                        {
                            case ["level_up",string level] when int.TryParse(level,NumberStyles.None,CultureInfo.InvariantCulture,out int rank) &&
                                rank>=2 && rank<=(int)data["Extra"]!["MaxLevel"]! && level==rank.ToString(CultureInfo.InvariantCulture):
                                title=$"成长 · 第 {rank} 级";
                                art="Oath";
                                break;
                            case ["enemy_encounter" or "enemy_defeated",string key]:
                                var foe=data["Foes"]!.AsArray().SingleOrDefault(e=>JsonNode.DeepEquals(e!["Key"],key));
                                if (foe==null) throw new InvalidDataException($"Unknown enemy {key} in {origin}.");
                                title=(trigger.StartsWith("enemy_encounter|",StringComparison.Ordinal) ? "遭遇 · " : "战胜 · ")+(string)foe["Name"]!;
                                art="Encounter";
                                break;
                            default: throw new InvalidDataException($"Invalid triggerType {trigger} in {origin}.");
                        }
                        inserted.Remove(origin);
                        yes=Pages(branch ? (string)root["trueNode"]! : id,"yes");
                    }
                    string no=branch ? Pages((string)root["falseNode"]!,"no") : "";
                    if (yes=="" && no=="") throw new InvalidDataException($"Empty condition at {origin}.");
                    hooks.Add(trigger,new JsonObject { ["Condition"]=branch ? (string)root["condition"]! : "",
                        ["TrueScene"]=yes,["FalseScene"]=no });

                    string Pages(string cursor,string side)
                    {
                        if (cursor=="node_end") return "";
                        var pages=new JsonArray();
                        var seen=new HashSet<string>();
                        string scene="event_"+table+"_"+id+"_"+side;
                        while (cursor!="node_end")
                        {
                            string label=prefix+cursor;
                            if (!seen.Add(cursor)) throw new InvalidDataException($"Cycle at {label}.");
                            if (!Added(cursor) || nodes[cursor] is not JsonObject node ||
                                node.ContainsKey("triggerType") && (branch || cursor!=id))
                                throw new InvalidDataException($"Missing node or crossed trigger at {label} from {origin}.");
                            inserted.Remove(label);
                            if ((string)node["type"]! == "action") AttachActions(pages,(string)node["action"]!,label);
                            else
                            {
                                string text=(string)node["textKey"]!;
                                string speaker=node.ContainsKey("speaker") ? (string)node["speaker"]! :
                                    voices.TryGetValue(text,out var voice) ? voice : "narrator";
                                string name=Voice(speaker,data,label);
                                foreach (var page in Paginate(strings.Resolve(text,label),new Field([],"passage",1,4096),label))
                                    pages.Add(new JsonObject { ["Voice"]=name, ["Body"]=(string)page! });
                                if (pages.Count>256) throw new InvalidDataException($"More than 256 pages in {origin}.");
                            }
                            cursor=(string)node["next"]!;
                        }
                        scenes.Add(scene,new JsonObject { ["Title"]=title,["Art"]=art,["Lines"]=pages });
                        return scene;
                    }
                }
            }
            if (hooks.Count>0 || NewGraphs(entries,map).Any())
                scenes.Add("level_2",new JsonObject { ["Title"]="成长 · 第 2 级", ["Art"]="Ashford",
                    ["Lines"]=data["Growth"]!.DeepClone() });
        }
    }
}
