using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static readonly Dictionary<string,string> Backgrounds = new()
    {
        ["ashford"]="Ashford", ["boulder"]="Boulder", ["luminara"]="Luminara", ["capital"]="Capital",
        ["woods"]="Whisper", ["cavern"]="Cavern", ["peak"]="Peak", ["boss"]="Netharion",
        ["eastern_wilds"]="Wilds", ["boulder_mines"]="Mine", ["boulder_pass"]="Pass",
        ["plains"]="Plains", ["luminara_plains"]="Plains", ["luminara_ruins"]="Ruins",
        ["capital_road"]="Road", ["capital_underground"]="Crypt", ["dream_realm"]="Dream",
        ["dragon_shrine"]="Shrine"
    };

    public static string IconKey(Equipment gear) => gear.Key switch
    {
        "armor_plate" => "plate_armor", "weapon_steel_sword" => "dragon_slayer",
        _ when gear.Key.StartsWith("weapon_",StringComparison.Ordinal) => gear.Key[7..],
        _ when gear.Key.StartsWith("armor_",StringComparison.Ordinal) => gear.Key[6..],
        _ => gear.Key
    };

    private static void ReadAssets(Package pack, Bindings map, Dictionary<string,string> art, Dictionary<string,string> movies,
        Action<string,string> register,List<string> report)
    {
        if (!Path.Exists(Path.Combine(pack.Directory,"assets"))) return;
        string assets=ExtensionFiles.Child(pack.Directory,"assets",true);
        foreach (string sub in Directory.GetDirectories(assets).Order(StringComparer.Ordinal))
        {
            string name=Path.GetFileName(sub);
            string directory=ExtensionFiles.Child(assets,name,true);
            if (name=="Art") ReadFolder(directory,"Art");
            else if (name=="web" && pack.Resources is { } resources)
            {
                foreach (string item in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal))
                {
                    string file=Path.GetFileName(item);
                    if (file.EndsWith(".import",StringComparison.Ordinal)) continue;
                    string image=ExtensionFiles.Child(directory,file);
                    if (!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Expected PNG for window asset: {image}.");
                    var (w,h)=InspectPng(image);
                    resources.AddImage("web/"+file,image);
                    report.Add($"HTML    web/{file}    {w} × {h}");
                }
            }
            else if (name=="skillvfx")
            {
                foreach (string item in Directory.GetFiles(directory).Order(StringComparer.Ordinal))
                {
                    string file=Path.GetFileName(item);
                    if (file.EndsWith(".import",StringComparison.Ordinal)) continue;
                    var path=ExtensionFiles.Child(directory,file);
                    ModMovie.ValidateSource(path);
                    register("skillvfx/"+file,pack.Name);
                    movies[file]=path;
                    report.Add("技能演出    "+file);
                }
            }
            else if (name=="images")
            {
                foreach (string folder in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
                {
                    string kind=Path.GetFileName(folder);
                    if (kind is not ("zones" or "enemies" or "npc" or "weapons" or "story"))
                        throw new InvalidDataException($"Unknown images folder {folder}.");
                    ReadFolder(ExtensionFiles.Child(directory,kind,true),kind);
                }
            }
            else throw new InvalidDataException($"Unsupported asset directory {directory}.");
        }

        void ReadFolder(string directory,string kind)
        {
            foreach (string entry in Directory.GetFiles(directory).Order(StringComparer.Ordinal))
            {
                string file=Path.GetFileName(entry);
                if (file.EndsWith(".import",StringComparison.Ordinal)) continue; // Godot's own sidecars.
                string path=ExtensionFiles.Child(directory,file);
                if (!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Expected PNG: {path}.");
                string id=Path.GetFileNameWithoutExtension(file);
                string target=kind+"/"+id;
                if (kind=="Art") target="res://Art/"+file;
                if (kind=="zones" && Backgrounds.TryGetValue(id,out var scene)) target="res://Art/"+scene+".png";
                var (w,h)=InspectPng(path);
                if (kind=="Art" && (!map.Art.TryGetValue(file,out var size) || w!=size[0] || h!=size[1]))
                    throw new InvalidDataException($"Unknown art resource or atlas size {w} x {h} in {path}.");
                register(target,pack.Name);
                art[target]=path;
                if (pack.Resources is { } pages)
                {
                    string relative=Path.GetRelativePath(assets,path).Replace('\\','/');
                    pages.AddImage(relative,path);
                }
                report.Add($"图像    {kind}/{file}    {w} × {h}");
            }
        }
    }

    private static void CheckImages(Dictionary<string,string> art,JsonNode world,JsonObject data)
    {
        var slots = new HashSet<string>{"npc/npc_rio","npc/npc_rio_t2","npc/npc_rio_t3","npc/npc_rio_t4"};
        foreach (var foe in data["Foes"]!.AsArray()) slots.Add("enemies/"+(string)foe!["Key"]!);
        foreach (var npc in data["Guild"]!["Residents"]!.AsArray()) slots.Add("npc/npc_"+(string)npc!["Key"]!);
        foreach (var town in world["Towns"]!.AsArray()) slots.Add("zones/"+(string)town!["Key"]!+"_card");
        foreach (var item in world["Weapons"]!.AsArray().Concat(world["Armor"]!.AsArray()))
            slots.Add("weapons/"+IconKey(Documents.Read<Equipment>(item!.ToJsonString())));
        foreach (var (key,file) in art)
            if (!key.StartsWith("res://",StringComparison.Ordinal) && !slots.Contains(key))
                throw new InvalidDataException($"Unknown original image target {file}.");
    }
}
