using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static void LinkResidents(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings,
        Dictionary<string,string> art)
    {
        var guild=data["Guild"]!;
        var people=guild["Residents"]!.AsArray();
        var towns=data["World"]!["Towns"]!.AsArray();
        var profiles=data["Extra"]!["Profiles"]!;
        var orders=data["Extra"]!["Orders"]!;
        var sprites=people.ToDictionary(n=>"portrait_"+(string)n!["Key"]!,n=>(int)n!["Frame"]!);
        var added=new Dictionary<string,Entry>();
        var weighted=new HashSet<int>();
        IEnumerable<Entry> Changes(string table) => entries.Values.Where(e=>e.Table==table &&
            (!map.Tables[table].TryGetValue(e.Id,out var original) || !JsonNode.DeepEquals(e.Value,original.Source)));
        string Label(JsonNode? field,int max,string origin) =>
            (string)ConvertField(strings.Resolve(Identifier(field,origin),origin),new Field([],"text",1,max),origin,data)!;
        string Person(JsonNode? field,string origin)
        {
            string npc=Identifier(field,origin);
            if (!npc.StartsWith("npc_",StringComparison.Ordinal) || !profiles.AsObject().ContainsKey(npc[4..]))
                throw new InvalidDataException($"Unknown resident {npc} in {origin}.");
            return npc[4..];
        }

        foreach (var entry in Changes("NpcConfig"))
        {
            var fields=entry.Value.AsObject();
            bool fresh=!map.Tables[entry.Table].TryGetValue(entry.Id,out var original);
            string key=fresh ? Identifier(fields["key"],entry.Origin) : (string)original!.Source["key"]!;
            JsonNode person;
            if (fresh)
            {
                Fields(entry,"key","nameKey","titleKey","age","role","weight","location","portraitKey");
                if (entry.Id!="npc_"+key || profiles.AsObject().ContainsKey(key) || key is "rio" or "alwyn" or "lina" or "silverwing")
                    throw new InvalidDataException($"Invalid or duplicate resident {key} in {entry.Origin}.");
                var location=ConvertField(fields["location"],new Field([],"town",0,3),entry.Origin,data);
                person=new JsonObject {["Key"]=key,["Town"]=location,["Name"]=Label(fields["nameKey"],9,entry.Origin),
                    ["Title"]=Label(fields["titleKey"],10,entry.Origin)};
                people.Add(person);
                profiles[key]=new JsonObject();
                added.Add(key,entry);
            }
            else
            {
                if (!profiles.AsObject().ContainsKey(key)) continue; // Non-resident story speakers.
                person=people.Single(n=>(string)n!["Key"]! == key)!;
            }
            bool Changed(string field) => fresh || fields.ContainsKey(field) && !JsonNode.DeepEquals(fields[field],original!.Source[field]);
            var profile=profiles[key]!;
            if (Changed("age"))
            {
                string age=ExtensionFiles.Text(fields["age"],entry.Origin+".age");
                if (age!="unknown" && !(int.TryParse(age,NumberStyles.None,CultureInfo.InvariantCulture,out int years) && years is >=0 and <=9999))
                    throw new InvalidDataException($"Invalid age in {entry.Origin}.");
                profile["Age"]=age;
            }
            if (Changed("role")) profile["Role"]=Identifier(fields["role"],entry.Origin+".role");
            if (Changed("weight"))
            {
                profile["Weight"]=ConvertNumber(fields["weight"],new Field([],"integer",0,100000),entry.Origin+".weight");
                weighted.Add((int)person["Town"]!);
            }
            if (Changed("portraitKey"))
            {
                if (art.ContainsKey("npc/"+entry.Id) && (JsonNode.DeepEquals(fields["portraitKey"],"") ||
                    JsonNode.DeepEquals(fields["portraitKey"],"portrait_"+key))) person["Frame"]=-1;
                else
                {
                    string portrait=Identifier(fields["portraitKey"],entry.Origin+".portraitKey");
                    if (!sprites.TryGetValue(portrait,out int frame))
                        throw new InvalidDataException($"Unknown portrait {portrait} in {entry.Origin}. Supply assets/images/npc/{entry.Id}.png.");
                    person["Frame"]=frame;
                }
            }
        }

        var chats=data["Conversations"]!.AsArray();
        foreach (var entry in Changes("NpcDialogue"))
        {
            var fields=Fields(entry,"npcKey","defaultTextKey","conditionalDialogues");
            JsonObject lines;
            if (map.Tables[entry.Table].TryGetValue(entry.Id,out var original))
            {
                string owner=Person(original.Source["npcKey"],entry.Origin);
                lines=chats.Single(c=>(string)c!["Key"]! == owner)!["Lines"]!.AsObject();
            }
            else
            {
                string owner=Person(fields["npcKey"],entry.Origin);
                if (chats.Any(c=>(string)c!["Key"]! == owner)) throw new InvalidDataException($"Duplicate dialogue for {owner} in {entry.Origin}.");
                lines=new JsonObject { ["default"]=Label(fields["defaultTextKey"],84,entry.Origin) };
                chats.Add(new JsonObject { ["Key"]=owner,["Lines"]=lines });
            }
            if (fields.ContainsKey("conditionalDialogues"))
            {
                if (fields["conditionalDialogues"] is not JsonObject extra)
                    throw new InvalidDataException($"Expected conditions in {entry.Origin}.");
                foreach (var (flag,reference) in extra)
                {
                    if (flag=="default") throw new InvalidDataException($"Use defaultTextKey in {entry.Origin}.");
                    if (!lines.ContainsKey(flag)) lines[flag]=Label(reference,84,entry.Origin+"."+flag);
                }
            }
        }
        foreach (var (key,entry) in added)
        {
            var person=people.Single(p=>(string)p!["Key"]! == key)!;
            var chat=chats.SingleOrDefault(c=>(string)c!["Key"]! == key);
            if (chat==null) throw new InvalidDataException($"Missing NpcDialogue for {entry.Origin}.");
            var lines=chat["Lines"]!.AsObject();
            guild["Greetings"]![key]=new JsonArray(new JsonObject{["Minimum"]=1,["Maximum"]=20,
                ["Flags"]=new JsonArray(),["Body"]=lines["default"]!.DeepClone()});
            // NPCRelationSystem supplies the same two bond events for every
            // resident. Mods can add personal lines to their narration.
            void Memory(string prefix,string flag,string title,string narration)
            {
                string name=(string)person["Name"]!;
                var pages=new JsonArray(new JsonObject { ["Voice"]="旁白",["Body"]=narration });
                if (lines.ContainsKey(flag)) pages.Add(new JsonObject {["Voice"]=name,["Body"]=lines[flag]!.DeepClone()});
                guild["Scenes"]![prefix+key]=new JsonObject { ["Title"]=name+"  ·  "+title, ["Lines"]=pages,
                    ["Art"]=towns[(int)person["Town"]!]!["Art"]!.DeepClone() };
            }
            Memory("first_","event_first_memory","初遇","你们共同回忆起了第一次相遇的场景……");
            Memory("trust_","event_confession","心声","对方似乎有什么话想对你说……");
        }
        foreach (var entry in Changes("NpcSchedule").Where(e=>!map.Tables[e.Table].ContainsKey(e.Id)))
        {
            var row=Fields(entry,"npcKey","alwaysPresent","schedule");
            string id=Person(row["npcKey"],entry.Origin);
            var present=data["Extra"]!["Residents"]!.AsObject();
            if (id=="elena" || present.ContainsKey(id) || !JsonNode.DeepEquals(row["schedule"],""))
                throw new InvalidDataException($"Duplicate or unsupported schedule in {entry.Origin}.");
            present[id]=ConvertNumber(row["alwaysPresent"],new Field([],"integer",0,1),entry.Origin);
        }
        foreach (int town in weighted)
        {
            var residents=people.Where(n=>(int)n!["Town"]! == town).Select(n=>(string)n!["Key"]!)
                .OrderByDescending(k=>(int)profiles[k]!["Weight"]!);
            orders[(string)towns[town]!["Key"]!]=new JsonArray(residents.Select(s=>(JsonNode)s).ToArray());
        }
        foreach (var entry in Changes("TownConfig").Where(e=>e.Id!="_comment" && e.Value.AsObject().ContainsKey("services")))
        {
            if (entry.Value["services"] is not JsonArray list)
                throw new InvalidDataException($"Expected a list of services in {entry.Origin}.");
            var unique=new HashSet<string>();
            foreach (var item in list)
            {
                string key=Identifier(item,entry.Origin);
                TownDetail.Label(key);
                if (!unique.Add(key)) throw new InvalidDataException($"Duplicate service {key} in {entry.Origin}.");
            }
            data["Extra"]!["TownDetails"]![entry.Id]!["Services"]=list.DeepClone();
        }
        foreach (var entry in Changes("TownConfig").Where(e=>e.Id!="_comment" && e.Value.AsObject().ContainsKey("npcs") &&
            (!map.Tables[e.Table].TryGetValue(e.Id,out var townDef) || !JsonNode.DeepEquals(e.Value["npcs"],townDef.Source["npcs"]))))
        {
            if (entry.Value["npcs"] is not JsonArray list) throw new InvalidDataException($"Expected an NPC list in {entry.Origin}.");
            var keys=list.Select(n=>Person(n,entry.Origin)).ToArray();
            int town=towns.IndexOf(towns.Single(t=>(string)t!["Key"]! == entry.Id));
            if (keys.Distinct().Count()!=keys.Length ||
                keys.Except(people.Where(n=>(int)n!["Town"]! == town).Select(n=>(string)n!["Key"]!)).Any())
                throw new InvalidDataException($"Duplicate or misplaced NPC in {entry.Origin}.");
            orders[entry.Id]=new JsonArray(keys.Select(s=>(JsonNode)s).ToArray());
        }
    }
}
