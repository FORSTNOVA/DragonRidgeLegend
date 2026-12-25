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
    private static bool IsGraphTable(string table) => table is "StoryGraph" or "ScenarioGraph" ||
        table.StartsWith("Story_",StringComparison.Ordinal) || table.StartsWith("Scenario_",StringComparison.Ordinal);

    private static IEnumerable<Entry> NewGraphs(Dictionary<string,Entry> entries,Bindings map) =>
        entries.Values.Where(e=>IsGraphTable(e.Table) && !map.Tables[e.Table].ContainsKey(e.Id));

    private static HashSet<string> GraphOpponents(Dictionary<string,Entry> entries,Bindings map) =>
        NewGraphs(entries,map).SelectMany(e=>new[]{"nodes","midNodes"}.Select(key=>e.Value[key]))
            .OfType<JsonObject>().SelectMany(nodes=>nodes.Select(n=>n.Value)).OfType<JsonObject>()
            .Where(n=>JsonNode.DeepEquals(n["type"],"battle"))
            .Select(n=>Identifier(n["enemyKey"],"battle.enemyKey")).ToHashSet();

    private sealed partial class Plot
    {
        private static string Condition(JsonObject item,string field,string origin)
        {
            if (!item.ContainsKey(field)) return "";
            if (item[field] is JsonValue value && value.TryGetValue<string>(out string? text)) return text;
            throw new InvalidDataException($"Expected {field} as a string at {origin}.");
        }

        private static bool Repeats(JsonObject item,string origin)
        {
            if (!item.ContainsKey("repeat")) return false;
            if (item["repeat"] is JsonValue value && value.TryGetValue<bool>(out var repeat)) return repeat;
            throw new InvalidDataException($"Expected a boolean repeat at {origin}.");
        }

        public void CompileGraphs(JsonObject data,Dictionary<string,string> images)
        {
            var graphsById = new Dictionary<string,Entry>();
            var starts = new Dictionary<string,string>();
            var hooks = data["Extra"]!["Hooks"]!.AsObject();
            var steps = data["Extra"]!["Graphs"]!.AsObject();
            var scenes = data["World"]!["Scenes"]!.AsObject();
            var reserved = map.Tables.Where(t=>IsGraphTable(t.Key)).SelectMany(t=>t.Value.Keys).ToHashSet();
            var artNames = data["World"]!["Regions"]!.AsArray().Concat(data["World"]!["Towns"]!.AsArray())
                .Select(n=>(string)n!["Art"]!).Concat(scenes.Select(s=>(string)s.Value!["Art"]!))
                .Concat(data["Extra"]!["OpeningArt"]!.AsArray().Select(n=>(string)n!)).Append("Encounter").ToHashSet();
            foreach (var row in NewGraphs(entries,map))
            {
                string kind=row.Table.StartsWith("Story",StringComparison.Ordinal) ? "storyKey" : "scenarioKey";
                var fields=Fields(row,kind,"chapter","nameKey","startNode","nodes","midNodes","triggerType","triggerCondition","repeat","art");
                if (reserved.Contains(row.Id) || !graphsById.TryAdd(row.Id,row) ||
                    fields.ContainsKey(kind) && !JsonNode.DeepEquals(row.Id,fields[kind]))
                    throw new InvalidDataException($"Duplicate, mismatched or reserved story key in {row.Origin}.");
                if (fields.ContainsKey("chapter")) Amount(fields,"chapter",row.Origin,0,9999);
                starts.Add(row.Id,$"graph/{row.Id}/{Identifier(fields["startNode"],row.Origin+".startNode")}");
            }
            foreach (var (id,row) in graphsById)
            {
                var root = row.Value.AsObject();
                string origin=row.Origin;
                string Text(JsonObject obj,string key,int max,string at)
                {
                    string token=Identifier(obj[key],at+"."+key);
                    return (string)ConvertField(strings.Resolve(token,at),new Field([],"text",1,max),at,data)!;
                }
                string Art(JsonObject obj,string at)
                {
                    string token=ExtensionFiles.Text(obj["art"],at+".art");
                    if (token.StartsWith("story/",StringComparison.Ordinal))
                    {
                        string imageId=Identifier(token[6..],at+".art");
                        string asset="ModStory_"+imageId;
                        string path="res://Art/"+asset+".png";
                        if (!images.ContainsKey(path))
                        {
                            if (!images.Remove(token,out var file))
                                throw new InvalidDataException($"Missing assets/images/{token}.png in {at}.");
                            images.Add(path,file);
                        }
                        return asset;
                    }
                    string art=Identifier(token,at+".art");
                    if (!artNames.Contains(art)) throw new InvalidDataException($"Unknown story background {art} in {at}.");
                    return art;
                }
                string title=Text(root,"nameKey",32,origin);
                string backdrop=root.ContainsKey("art") ? Art(root,origin) : "Encounter";
                string Address(string key)=>"graph/"+id+"/"+key;
                void Hook(JsonObject node,string at,string start,string name)
                {
                    string when=ExtensionFiles.Text(node["triggerType"],at+".triggerType");
                    string key="@"+name;
                    if (hooks.ContainsKey(key)) throw new InvalidDataException($"Duplicate trigger for {key} in {at}.");
                    hooks.Add(key,JsonSerializer.SerializeToNode(new GraphHook(title,start,when,
                        Condition(node,"triggerCondition",at),Repeats(node,at),
                        continuations.TryGetValue(name,out var after) ? after.ToArray() : [])));
                }
                Hook(root,origin,starts[id],id);
                if (root["nodes"] is not JsonObject { Count:>0 } nodes || !nodes.ContainsKey((string)root["startNode"]!))
                    throw new InvalidDataException($"Invalid startNode in {origin}.");
                ReadSection(nodes,false);
                if (root.ContainsKey("midNodes"))
                {
                    if (root["midNodes"] is not JsonObject mid) throw new InvalidDataException($"Expected midNodes in {origin}.");
                    ReadSection(mid,true);
                }

                void ReadSection(JsonObject section,bool mid)
                {
                    foreach (var (key,value) in section)
                    {
                        string at=origin+"."+(mid?"midNodes.":"nodes.")+key;
                        string address=Address(Identifier(key,at));
                        if (steps.ContainsKey(address) || steps.Count>=4096)
                            throw new InvalidDataException($"Duplicate story node or more than 4096 nodes at {at}.");
                        if (value is not JsonObject n) throw new InvalidDataException($"Expected a node at {at}.");
                        string type=Identifier(n["type"],at);
                        string[] fields=type switch
                        {
                            "dialogue"=>["speaker","textKey","text","art","next"],
                            "cutscene"=>["speaker","textKey","text","duration","art","next"],
                            "branch" when !n.ContainsKey("choices") || n["choices"] is JsonArray {Count:0} => ["choices","next"],
                            "branch" => ["speaker","textKey","text","art","choices"],
                            "action" => ["action","next"],
                            "condition" => ["condition","trueNode","falseNode"],
                            "battle" => ["enemyKey","next","defeatNode","escapeNode","art"],
                            "end" => ["nextStory"],
                            _ => throw new InvalidDataException($"Unknown graph node type {type} in {at}.")
                        };
                        bool entry=mid && n.ContainsKey("triggerType");
                        Section(n,at,entry ? ["type","triggerType","triggerCondition","repeat",..fields] : ["type",..fields]);
                        if (entry) Hook(n,at,address,id+"/"+key);
                        string Link(string field)=>Address(Identifier(n[field],at+"."+field));
                        string next="",other="",escape="",arg="",battleArt="";
                        int duration=0;
                        var choices=new List<GraphChoice>();
                        switch (type)
                        {
                            case "branch" when n.ContainsKey("next"):
                                // StoryUI advances directly over branches with no choices.
                                type="advance";
                                next=Link("next");
                                break;
                            case "dialogue" or "cutscene" or "branch":
                                duration=Amount(n,"duration",at,0,600000);
                                string art=n.ContainsKey("art") ? Art(n,at) : backdrop;
                                bool literal=n.ContainsKey("text");
                                if (literal && n.ContainsKey("textKey"))
                                    throw new InvalidDataException($"Choose text or textKey at {at}.");
                                string line=n.ContainsKey("textKey") ? Identifier(n["textKey"],at+".textKey") : "";
                                string speaker=n.ContainsKey("speaker") ? Identifier(n["speaker"],at+".speaker") : line;
                                string author;
                                if (voices.TryGetValue(speaker,out var voice)) author=Voice(voice,data,at);
                                else if (map.Tables["DialogueConfig"].TryGetValue(speaker,out var speech))
                                    author=Voice(Identifier(speech.Source["speakerKey"],at),data,at);
                                else author=Voice(n.ContainsKey("speaker") ? speaker : "narrator",data,at);
                                JsonArray pages;
                                if (literal) pages=Paginate(n["text"],new Field([],"passage",1,4096),at+".text");
                                else if (line.Length>0) pages=Paginate(strings.Resolve(line,at),new Field([],"passage",1,4096),at);
                                else if (type=="branch") pages=new JsonArray(title);
                                else throw new InvalidDataException($"Missing text or textKey at {at}.");
                                var episode=new Episode(title,art,pages.Select(p=>new Dialogue(author,(string)p!){Literal=literal}).ToArray());
                                scenes.Add(address,JsonSerializer.SerializeToNode(episode));
                                if (type!="branch")
                                {
                                    if (n.ContainsKey("next")) next=Link("next");
                                }
                                else
                                {
                                    if (n["choices"] is not JsonArray {Count:>=1 and <=6} list)
                                        throw new InvalidDataException($"Expected 1 to 6 choices in {at}.");
                                    foreach (var item in list)
                                    {
                                        var route=Section(item,at,"textKey","next","condition");
                                        choices.Add(new(Text(route,"textKey",48,at),Address(Identifier(route["next"],at)),
                                            Condition(route,"condition",at)));
                                    }
                                    if (choices.All(c=>c.Condition.Length>0))
                                        throw new InvalidDataException($"A branch needs an unconditional choice at {at}.");
                                }
                                break;
                            case "action":
                                arg=ExtensionFiles.Text(n["action"],at+".action");
                                next=Link("next");
                                break;
                            case "condition":
                                arg=ExtensionFiles.Text(n["condition"],at+".condition");
                                next=Link("trueNode");
                                other=Link("falseNode");
                                break;
                            case "battle":
                                arg=Identifier(n["enemyKey"],at);
                                battleArt=n.ContainsKey("art") ? Art(n,at) : backdrop;
                                next=Link("next");
                                if (n.ContainsKey("defeatNode")) other=Link("defeatNode");
                                if (n.ContainsKey("escapeNode")) escape=Link("escapeNode");
                                break;
                            case "end" when n.ContainsKey("nextStory") && !JsonNode.DeepEquals(n["nextStory"],""):
                                string target=Identifier(n["nextStory"],at);
                                if (!starts.TryGetValue(target,out var start))
                                    throw new InvalidDataException($"Unknown nextStory {target} in {at}.");
                                next=start;
                                arg="@"+target;
                                break;
                        }
                        steps.Add(address,JsonSerializer.SerializeToNode(new GraphStep(type,next,other,escape,arg,
                            choices.ToArray(),duration,battleArt)));
                    }
                }
            }
        }
    }
}
