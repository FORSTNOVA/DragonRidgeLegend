using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static string SiteArt(Entry location,JsonObject fields,string key,bool town,Dictionary<string,string> art)
    {
        string path="zones/"+key;
        if (fields.ContainsKey("backgroundKey"))
        {
            string theme=Identifier(fields["backgroundKey"],location.Origin);
            if (!Backgrounds.TryGetValue(theme,out var picture))
                throw new InvalidDataException($"Unknown backgroundKey {theme} in {location.Origin}.");
            if (art.ContainsKey(path)) throw new InvalidDataException($"Both backgroundKey and {path}.png supplied for {key}.");
            return picture;
        }
        if (!art.Remove(path,out var png))
            throw new InvalidDataException($"Supply backgroundKey or assets/images/{path}.png for {location.Origin}.");
        string title=(town ? "ModTown_" : "ModZone_")+key;
        art.Add("res://Art/"+title+".png",png);
        return title;
    }

    private static JsonObject TrimAreas(Entry entry,JsonObject fields,Row source)
    {
        foreach (string group in new[]{"zones","hiddenZones"})
        {
            if (!fields.ContainsKey(group)) continue;
            int keep=source.Source[group]!.AsArray().Count;
            if (fields[group] is not JsonArray rows || rows.Count<keep)
                throw new InvalidDataException($"Retain the {keep} existing {group} before appending zones in {entry.Origin}.");
            while (rows.Count>keep) rows.RemoveAt(rows.Count-1);
        }
        return fields;
    }

    // Index new destinations before resolving NPC locations or encounter schedules.
    // Original indices are used by native saves and can never move.
    private static void AddSites(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings,
        Dictionary<string,string> art)
    {
        var world=data["World"]!;
        var towns=world["Towns"]!.AsArray();
        var regions=world["Regions"]!.AsArray();
        var details=data["Extra"]!["TownDetails"]!;
        var doors=data["Extra"]!["Doors"]!;
        var ids=new HashSet<string>(Backgrounds.Keys,StringComparer.OrdinalIgnoreCase);
        foreach (var t in towns) ids.Add((string)t!["Key"]!);
        foreach (var area in regions) ids.Add((string)area!["Key"]!);
        var parents=entries.Values.Where(e=>e.Table=="TownConfig" && e.Id!="_comment").OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        var extraZones=entries.Values.Where(e=>e.Table=="ZoneConfig" && !map.Tables[e.Table].ContainsKey(e.Id)).ToDictionary(e=>e.Id);
        string Label(JsonNode? field,int length,string origin) =>
            (string)ConvertField(field,new Field([],"text",1,length),origin,data)!;
        int Positive(JsonNode? node,int max,string origin) => (int)ConvertNumber(node,new Field([],"integer",1,max),origin)!;
        string Flag(JsonObject row,string field,string origin) => row.ContainsKey(field)
            ? (string)ConvertField(row[field],new Field([],"travelFlag",0,0),origin+"."+field,data)! : "";

        void Reserve(string id,string origin)
        {
            if (!ids.Add(id) || id.EndsWith("_card",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Duplicate or reserved location {id} in {origin}.");
        }

        foreach (var entry in parents.Where(e=>!map.Tables[e.Table].ContainsKey(e.Id)))
        {
            var row=Fields(entry,"key","name","desc","icon","order","minLevel","unlockFlag","npcs","services","zones",
                "hiddenZones","backgroundKey");
            string key=Identifier(row["key"],entry.Origin);
            Reserve(key,entry.Origin);
            if (entry.Id!=key || row["zones"] is not JsonArray || row["npcs"] is not JsonArray || row["services"] is not JsonArray)
                throw new InvalidDataException($"Expected matching town key, zones, npcs and services in {entry.Origin}.");
            string name=Label(row["name"],9,entry.Origin);
            string description=Label(row["desc"],36,entry.Origin);
            string scene=SiteArt(entry,row,key,true,art);
            var town=new Town(key,name,Positive(row["minLevel"],99,entry.Origin),scene,[]);
            towns.Add(JsonSerializer.SerializeToNode(town));
            details[key]=JsonSerializer.SerializeToNode(new TownDetail(description,Positive(row["order"],999,entry.Origin),
                Flag(row,"unlockFlag",entry.Origin),[]));
            world["Scenes"]!["travel_"+key]=JsonSerializer.SerializeToNode(new Episode("抵达"+name,scene,
                Narration(description,entry.Origin)));
        }
        foreach (var entry in parents)
        {
            if (entry.Value is not JsonObject fields) throw new InvalidDataException($"Expected an object in {entry.Origin}.");
            var place=towns.Single(t=>(string)t!["Key"]! == entry.Id);
            int index=towns.IndexOf(place);
            bool original=map.Tables[entry.Table].TryGetValue(entry.Id,out var template);
            foreach (string group in new[]{"zones","hiddenZones"})
            {
                if (!fields.ContainsKey(group)) continue;
                if (fields[group] is not JsonArray list) throw new InvalidDataException($"Expected {group} array in {entry.Origin}.");
                bool secret=group=="hiddenZones";
                for (int i=original ? template!.Source[group]!.AsArray().Count : 0;i<list.Count;i++)
                {
                    string origin=entry.Origin+"."+group+"["+i+"]";
                    var area=Section(list[i],origin,"key","name","desc","icon","minLvl","requireFlag","requireMsg","backgroundKey");
                    string key=Identifier(area["key"],origin);
                    Reserve(key,origin);
                    string name=Label(area["name"],8,origin);
                    string desc=Label(area["desc"],48,origin);
                    int level=Positive(area["minLvl"],99,origin+".minLvl");
                    string scene=SiteArt(entry,area,key,false,art);
                    if (secret)
                    {
                        string gate=Flag(area,"requireFlag",origin);
                        string message=gate.Length>0 || area.ContainsKey("requireMsg") ? Label(area["requireMsg"],36,origin) : "";
                        doors[key]=JsonSerializer.SerializeToNode(new HiddenDoor(gate,message));
                    }
                    else if (area.ContainsKey("requireFlag") || area.ContainsKey("requireMsg"))
                        throw new InvalidDataException($"Flags require a hiddenZones entry in {origin}.");
                    var terms=data["Extra"]!["Terms"]!;
                    if (extraZones.Remove("zone_"+key,out var zone))
                    {
                        var config=Fields(zone,"key","nameKey","descKey","minLevel","tipKey","enemyPoolKey","unlockDialogueKey");
                        if (Identifier(config["key"],zone.Origin)!=key || Positive(config["minLevel"],99,zone.Origin)!=level)
                            throw new InvalidDataException($"Zone key or level disagrees with {origin} in {zone.Origin}.");
                        string Local(string field,int length) => Label(strings.Resolve(Identifier(config[field],zone.Origin),zone.Origin),length,zone.Origin);
                        name=Local("nameKey",8);
                        desc=Local("descKey",48);
                        terms["zone_tip_"+key]=Local("tipKey",36);
                        Identifier(config["enemyPoolKey"],zone.Origin);
                    }
                    else terms["zone_tip_"+key]=desc;
                    regions.Add(JsonSerializer.SerializeToNode(new Region(key,index,name,desc,level,scene,2,secret,1,[])));
                    world["Scenes"]!["visit_"+key]=JsonSerializer.SerializeToNode(new Episode("初探"+name,scene,Narration(desc,origin)));
                }
            }
        }
        foreach (var unused in extraZones.Values) throw new InvalidDataException($"Missing TownConfig zone for {unused.Origin}.");
    }

    private static void LinkAreaGreetings(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings)
    {
        foreach (var entry in entries.Values.Where(e=>e.Table=="ZoneConfig" && e.Value.AsObject().ContainsKey("unlockDialogueKey")))
        {
            bool original=map.Tables[entry.Table].TryGetValue(entry.Id,out var template);
            var link=entry.Value["unlockDialogueKey"];
            if (original && JsonNode.DeepEquals(link,template!.Source["unlockDialogueKey"])) continue;
            if (JsonNode.DeepEquals(link,"")) continue;
            string id=Identifier(link,entry.Origin+".unlockDialogueKey");
            string key=entry.Id[5..];
            string text=strings.Resolve(id,entry.Origin);
            string speaker="旁白";
            if (entries.TryGetValue("DialogueConfig/"+id,out var patch) && patch.Value.AsObject().ContainsKey("speakerKey"))
                speaker=Plot.Voice(Identifier(patch.Value["speakerKey"],patch.Origin),data,patch.Origin);
            else if (map.Tables["DialogueConfig"].TryGetValue(id,out var published))
                speaker=Plot.Voice(Identifier(published.Source["speakerKey"],entry.Origin),data,entry.Origin);
            var pages=Narration(text,entry.Origin).Select(p=>p with {Voice=speaker}).ToArray();
            // A custom greeting precedes the published story, including any inserted graph nodes.
            // New routes have only their description until a dialogue is provided.
            var lines=(key=="woods" ? data["Forest"] : data["World"]!["Scenes"]!["visit_"+key]!["Lines"])!.AsArray();
            if (!original) lines.Clear();
            for (int i=0;i<pages.Length;i++) lines.Insert(i,JsonSerializer.SerializeToNode(pages[i]));
        }
    }
}
