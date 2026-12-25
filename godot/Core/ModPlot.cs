using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    // Keep the published quest and battle transitions intact. Extra declarative
    // actions are attached to the last readable page before their outgoing edge.
    private sealed record Route(string Table, string Scene, string Start, string End, int Offset, params int[] Sizes)
    {
        public string Section => Start.StartsWith("midNodes.",StringComparison.Ordinal) ? "midNodes" : "nodes";
    }

    private static readonly Route[] Routes = [
        new("Story_Prophecy","Opening","startNode","node_town_start",0,1,1,1,1,1,1,1,1),
        new("Story_Forest","Forest","startNode","node_action_unlock",0,1,1),
        new("Story_Forest","Growth","midNodes.node_level_2.trueNode","node_level2_quest",0,1,1,1),
        new("Story_Forest","forest_clear","midNodes.node_clear_forest.trueNode","node_unlock_cavern",0,1,1),
        new("Story_Cavern","visit_cavern","startNode","node_action_cavern",0,1,1),
        new("Story_Cavern","level_3","midNodes.node_level_3.trueNode","node_level3_quest",0,2),
        new("Story_Cavern","level_4","midNodes.node_level_4.trueNode","node_level4_quest",0,2,1),
        new("Story_Cavern","zeras","midNodes.node_defeat_zeras.trueNode","node_cavern_clear",0,1,1,1),
        new("Story_Peak","visit_peak","startNode","node_action_peak",1,1,1),
        new("Story_Peak","level_5","midNodes.node_level_5.trueNode","node_level5_quest",0,2),
        new("Story_Peak","mordred_intro","midNodes.node_mordred_encounter.trueNode","node_battle_mordred",0,1),
        new("Story_Peak","mordred_win","midNodes.node_battle_mordred.next","node_mordred_reward",0,1),
        new("Story_Peak","dragon_intro","midNodes.node_dragon_encounter.trueNode","node_battle_dragon",0,1),
        new("Story_Peak","dragon_win","midNodes.node_battle_dragon.next","node_victory_action",0,2),
        new("Story_Epilogue","home","startNode","node_hero_medallion",0,1,1,1,1),
        new("Story_Epilogue","home","nodes.node_hero_medallion.next","node_end",4,1),
        new("Scenario_Dream","dream","startNode","node_end",0,1,1,1),
        new("Scenario_Shop","blade","startNode","node_blade_action",0,1,1),
        new("Scenario_Elena","elena","startNode","node_leo_response",0,1),
        new("Scenario_Elena","polite","nodes.node_leo_response.choices.0.next","node_elena_join",0,1),
        new("Scenario_Elena","challenge","nodes.node_leo_response.choices.1.next","node_elena_join",0,1)
    ];

    private sealed partial class Plot(Bindings map, Dictionary<string,Entry> entries, Strings strings)
    {
        private readonly Dictionary<string,JsonObject> graphs = [];
        private readonly HashSet<string> inserted = [];
        private readonly Dictionary<string,string> voices = [];
        private readonly Dictionary<string,string> tails = [];
        private readonly Dictionary<string,List<string>> continuations = [];

        // Consume only the graph fields handled here. The regular binding reader
        // still checks names, choices, conditions and any unknown properties.
        public JsonNode Read(Entry row, Row template)
        {
            if (row.Table == "DialogueConfig" && row.Value is JsonObject dialogue && dialogue.ContainsKey("speakerKey"))
            {
                var text = dialogue.DeepClone().AsObject();
                if (!JsonNode.DeepEquals(text["speakerKey"], template.Source["speakerKey"]))
                    voices.Add(row.Id,Identifier(text["speakerKey"],row.Origin));
                text.Remove("speakerKey");
                return text;
            }
            var routes = Routes.Where(r => r.Table == row.Table).ToArray();
            if (routes.Length == 0) return row.Value;
            if (row.Value is not JsonObject provided) throw new InvalidDataException($"Expected story graph in {row.Origin}.");
            var patch = provided.DeepClone().AsObject();
            var graph = template.Source.DeepClone().AsObject();
            graphs.Add(row.Table,graph);
            if (row.Table.StartsWith("Scenario_",StringComparison.Ordinal))
            {
                patch.Remove("triggerCondition");
                patch.Remove("triggerType");
            }
            foreach (var route in routes)
            {
                JsonNode? current = patch;
                foreach (var name in route.Start.Split('.')[..^1])
                {
                    if (current is JsonArray array && int.TryParse(name,out int index) && index < array.Count) current = array[index];
                    else if (current is JsonObject part) current = part[name];
                    else current = null;
                }
                string field = route.Start.Split('.')[^1];
                if (current is JsonObject obj && obj.ContainsKey(field))
                {
                    var (target,member) = Target(graph,route.Start);
                    target[member] = Identifier(obj[field],row.Origin+"."+route.Start);
                    obj.Remove(field);
                }
            }
            foreach (string section in new[]{"nodes","midNodes"})
            {
                if (!patch.ContainsKey(section)) continue;
                if (patch[section] is not JsonObject nodes) throw new InvalidDataException($"Invalid {section} in {row.Origin}.");
                if (!graph.ContainsKey(section))
                {
                    graph[section]=new JsonObject();
                    patch.Remove(section);
                }
                var dest = graph[section]!.AsObject();
                foreach (var (key,node) in nodes.ToArray())
                {
                    string origin = row.Origin + "." + section + "." + key;
                    if (node is not JsonObject item) throw new InvalidDataException($"Expected node at {origin}.");
                    if (!dest.TryGetPropertyValue(key,out var existing))
                    {
                        if (section=="midNodes" && key=="node_end") throw new InvalidDataException($"Reserved node name at {origin}.");
                        Identifier(key,origin);
                        ReadNode(item,section,origin);
                        dest.Add(key,item.DeepClone());
                        inserted.Add(row.Table+"."+section+"."+key);
                        nodes.Remove(key);
                    }
                    else if (section=="nodes" && key=="node_end" && item.ContainsKey("nextStory") &&
                        !JsonNode.DeepEquals(item["nextStory"],existing!["nextStory"]))
                    {
                        string target=Identifier(item["nextStory"],origin+".nextStory");
                        if (!NewGraphs(entries,map).Any(e=>e.Id==target))
                            throw new InvalidDataException($"Unknown nextStory {target} in {origin}.");
                        if (!continuations.TryGetValue(target,out var scenes))
                            continuations.Add(target,scenes=[]);
                        // Elena's end is shared by the two responses, not the question.
                        if (row.Table=="Scenario_Elena") scenes.AddRange(["polite","challenge"]);
                        else scenes.Add(routes[0].Scene);
                        item.Remove("nextStory");
                    }
                    else if (section=="midNodes" && (string)existing!["type"]! == "condition")
                    {
                        if (item.Remove("condition",out var test))
                        {
                            if (test is not JsonValue value || !value.TryGetValue<string>(out _))
                                throw new InvalidDataException($"Invalid condition in {origin}.");
                            existing["condition"]=test;
                        }
                        if (item.Remove("falseNode",out var onFalse))
                            existing["falseNode"]=Identifier(onFalse,origin);
                    }
                    else if ((string)existing!["type"]! == "action" && item.ContainsKey("action") &&
                        !JsonNode.DeepEquals(item["action"],existing["action"]))
                    {
                        string prefix=(string)existing["action"]!+"|";
                        string action=ExtensionFiles.Text(item["action"],origin);
                        if (!routes.Any(r=>r.Section==section && r.End==key) || !action.StartsWith(prefix,StringComparison.Ordinal))
                            throw new InvalidDataException($"Preserve structural actions at {origin} before appending commands.");
                        tails.Add(row.Table+"."+section+"."+key,action[prefix.Length..]);
                        item.Remove("action");
                    }
                    else if ((string)existing["type"]! is "dialogue" or "cutscene")
                    {
                        foreach (string prop in new[] {"speaker","textKey","next"})
                            if (item.ContainsKey(prop))
                            {
                                existing[prop] = Identifier(item[prop],origin+"."+prop);
                                // Shared short lines also feed resident and guild greetings through ReadFields.
                                if (prop != "textKey" || !template.Fields.TryGetValue($"{section}.{key}.{prop}",out var link) ||
                                    link.Kind != "ref/text" || link.Paths.Length == 1)
                                    item.Remove(prop);
                            }
                    }
                }
            }
            return patch;
        }

        private static string EntryPoint(JsonNode graph, string field)
        {
            var (node,member) = Target(graph,field);
            return (string)node[member]!;
        }

        public static string Voice(string id, JsonObject data, string origin)
        {
            if (id == "narrator") return "旁白";
            if (id is "npc_rio" or "hero") return (string)data["Hero"]!["Name"]!;
            if (id is "npc_zeras" or "npc_mystery_voice" or "npc_netharion")
                return (string)data["Extra"]!["Terms"]!["npc_name_"+id[4..]]!;
            foreach (var npc in data["Guild"]!["Residents"]!.AsArray())
                if ("npc_"+(string)npc!["Key"]! == id) return (string)npc["Name"]!;
            throw new InvalidDataException($"Unknown speaker {id} in {origin}.");
        }

        public void Compile(JsonObject data, List<(JsonArray Lines,int Start,Change Edit)> passages)
        {
            foreach (var dialogue in entries.Values.Where(e => e.Table == "DialogueConfig" && !map.Tables[e.Table].ContainsKey(e.Id)))
            {
                var fields = Fields(dialogue,"dialogueKey","speakerKey","textKey","responses");
                if (fields.ContainsKey("dialogueKey") && !JsonNode.DeepEquals(fields["dialogueKey"],dialogue.Id) ||
                    fields.ContainsKey("responses") && !JsonNode.DeepEquals(fields["responses"],""))
                    throw new InvalidDataException($"Invalid dialogue key or responses in {dialogue.Origin}.");
                voices.Add(dialogue.Id,Identifier(fields["speakerKey"],dialogue.Origin));
                Identifier(fields["textKey"],dialogue.Origin);
            }
            // Keep the old page spans until both Elena replies and both halves
            // of the epilogue have read their sources.
            var replacements = new List<(JsonArray Lines,int Start,int Count,JsonArray Result)>();
            foreach (var route in Routes)
            {
                var source = map.Tables[route.Table].Single();
                var original = source.Value.Source;
                var nodes = original[route.Section]!;
                var outcome = graphs.TryGetValue(route.Table,out var graph) ? graph : original;
                var actual = outcome[route.Section]!;
                string origin = route.Table + "/" + source.Key + "." + route.Section;
                var lines = (route.Scene is "Opening" or "Forest" or "Growth" ? data[route.Scene] :
                    data["World"]!["Scenes"]![route.Scene]!["Lines"])!.AsArray();
                int Position(int page) => page + passages.Where(p => p.Lines == lines && p.Start < page)
                    .Sum(p => p.Edit.Value.AsArray().Count - p.Edit.Replaced);
                int start = Position(route.Offset);
                var spans = new Dictionary<string,(int First,int End,int Art)>();
                int offset = route.Offset;
                string cursor = EntryPoint(original,route.Start);
                foreach (int size in route.Sizes)
                {
                    spans.Add(cursor,(Position(offset),Position(offset+size),offset));
                    offset += size;
                    cursor = (string)nodes[cursor]!["next"]!;
                }
                if (cursor != route.End) throw new InvalidDataException($"Mismatched route boundary in {origin}.");
                bool level = route.Scene is "level_3" or "level_4" or "level_5";
                string title = (string)original["nameKey"]!;
                if (route.Start=="startNode" && route.Section=="nodes" && route.Scene is not ("Opening" or "Forest"))
                    SetSceneTitle(route.Scene,title);

                var result = new JsonArray();
                var art = new JsonArray();
                void Attach(string commands,string label) => AttachActions(result,commands,label);
                var visited = new HashSet<string>();
                cursor = EntryPoint(outcome,route.Start);
                while (cursor != route.End)
                {
                    if (!visited.Add(cursor)) throw new InvalidDataException($"Cycle at {origin}.{cursor}.");
                    string label = origin+"."+cursor;
                    string nodeKey = route.Table+"."+route.Section+"."+cursor;
                    bool added = !nodes.AsObject().ContainsKey(cursor);
                    bool branch = route.Table == "Scenario_Elena" && route.End == "node_elena_join" &&
                        cursor is "node_elena_challenge" or "node_elena_friendly";
                    if (actual[cursor] is not JsonObject node || !added && !branch && !spans.ContainsKey(cursor))
                        throw new InvalidDataException($"Structural field crosses an action or points to a missing node at {label}.");
                    if (added && node.ContainsKey("triggerType")) throw new InvalidDataException($"Structural field crosses a trigger at {label}.");
                    inserted.Remove(nodeKey);
                    if ((string)node["type"]! == "action")
                    {
                        Attach((string)node["action"]!,label);
                        cursor=(string)node["next"]!;
                        continue;
                    }
                    string text = (string)node["textKey"]!;
                    bool replace = added || !JsonNode.DeepEquals(nodes[cursor]!["textKey"],node["textKey"]) ||
                        level && text.StartsWith("narrative_",StringComparison.Ordinal) && entries.ContainsKey("LocalText_zh-CN/"+text) &&
                        data["Catalog"]!["Changed"]!.AsArray().Any(id => (string)id! == text);
                    bool voiceEdit = voices.TryGetValue(text, out var speaker);
                    if (node.ContainsKey("speaker") && (added || !JsonNode.DeepEquals(node["speaker"],nodes[cursor]!["speaker"])))
                    {
                        speaker = (string)node["speaker"]!;
                        voiceEdit = true;
                    }
                    string voice = voiceEdit ? Voice(speaker!,data,label) : "旁白";
                    string picture = "Ashford";
                    if (route.Scene == "Opening" && !added)
                        picture = (string)data["Extra"]!["OpeningArt"]![spans[cursor].Art]!;
                    var sourceLines=lines;
                    int first=0,end=0;
                    if (!added)
                    {
                        if (branch)
                        {
                            string scene=cursor=="node_elena_challenge" ? "challenge" : "polite";
                            sourceLines=data["World"]!["Scenes"]![scene]!["Lines"]!.AsArray();
                            end=sourceLines.Count;
                        }
                        else (first,end,_)=spans[cursor];
                    }
                    if (replace)
                    {
                        // A text-only redirect keeps the published speaker, including
                        // the short form of names already used in the story.
                        if (!voiceEdit && !added) voice=(string)sourceLines[first]!["Voice"]!;
                        var pages = Paginate(strings.Resolve(text,label),new Field([],"passage",1,4096),label);
                        foreach (var page in pages)
                        {
                            result.Add(new JsonObject { ["Voice"]=voice, ["Body"]=(string)page! });
                            art.Add(picture);
                        }
                    }
                    else
                    {
                        for (int i = first; i < end; i++)
                        {
                            var line = sourceLines[i]!.DeepClone();
                            if (voiceEdit) line["Voice"] = voice;
                            result.Add(line);
                            art.Add(picture);
                        }
                    }
                    if (result.Count > 256) throw new InvalidDataException($"More than 256 pages in {origin}.");
                    cursor = (string)node["next"]!;
                }
                if (result.Count == 0) throw new InvalidDataException($"Empty dialogue route in {origin}.");
                if (tails.TryGetValue(route.Table+"."+route.Section+"."+route.End,out var extra)) Attach(extra,origin+"."+route.End);
                if (route.Scene == "Opening") data["Extra"]!["OpeningArt"] = art;
                replacements.Add((lines,start,Position(offset)-start,result));
            }
            foreach (var block in replacements.OrderByDescending(b => b.Start))
            {
                for (int i=0; i<block.Count; i++) block.Lines.RemoveAt(block.Start);
                int at = block.Start;
                foreach (var line in block.Result) block.Lines.Insert(at++,line!.DeepClone());
            }

            CompileInterludes(data);
            if (inserted.Count != 0)
                throw new InvalidDataException($"Unreachable inserted node: {inserted.Order(StringComparer.Ordinal).First()}.");

            void SetSceneTitle(string scene, string key)
            {
                var title = data["Extra"]!["Terms"]![key]!;
                if (!JsonNode.DeepEquals(title,map.Tables["LocalText_zh-CN"][key].Source["zh-CN"]))
                    data["World"]!["Scenes"]![scene]!["Title"] = title.DeepClone();
            }
        }
    }
}
