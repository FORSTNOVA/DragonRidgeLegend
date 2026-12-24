using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

// The data-only extension boundary. Every component must be a real child, never
// a drive, junction, alternate stream, symlink, or a path outside the package.
public static class ExtensionFiles
{
    public static string Child(string root, string relative, bool folder = false)
    {
        string path = root;
        foreach (string part in relative.Replace('\\','/').Split('/'))
        {
            if (part is "" or "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(':'))
                throw new InvalidDataException($"Invalid path in {root}: {relative}.");
            path = Path.Combine(path, part);
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException($"Linked paths are not supported: {path}.");
        }
        if (folder != Directory.Exists(path))
            throw new InvalidDataException($"Expected a {(folder ? "directory" : "file")} at {path}.");
        return path;
    }

    public static JsonObject ObjectFile(string path)
    {
        if (new FileInfo(path).Length > 8 * 1024 * 1024)
            throw new InvalidDataException($"Data file exceeds 8 MiB: {path}.");
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false });
            return node as JsonObject ?? throw new InvalidDataException($"Expected a JSON object in {path}.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid JSON in {path}: {error.Message}", error);
        }
    }

    public static string Text(JsonNode? value, string field)
    {
        if (value is not JsonValue token || !token.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException($"Expected a string for {field}.");
        return text;
    }
}

public sealed record SoundCue(string Music, string Ambience)
{
    public static readonly string[] MusicKeys = [
        "bgm_title", "bgm_town_ashford", "bgm_town_boulder", "bgm_town_luminara", "bgm_town_capital",
        "bgm_zone_forest", "bgm_zone_cavern", "bgm_zone_mines", "bgm_zone_plains", "bgm_zone_ruins",
        "bgm_zone_underground", "bgm_zone_peak", "bgm_battle_normal", "bgm_battle_boss",
        "bgm_battle_final", "bgm_story_sacrifice", "bgm_story_revelation"
    ];
    public static readonly string[] AmbienceKeys = [
        "ashford_village", "ashford_village_rain", "ashford_village_night", "boulder_town", "boulder_town_night",
        "luminara_city", "luminara_city_night", "capital", "capital_night", "forest", "forest_rain", "forest_night",
        "city", "cavern", "mines", "plains", "plains_rain", "plains_night", "ruins", "underground", "peak", "goddess_sanctum"
    ];

    // A pack declares exactly the cues it provides. Unassigned scenes are silent.
    public static Dictionary<string,string> ReadPack(string root)
    {
        string dir = ExtensionFiles.Child(root, "Soundtrack", true);
        string manifest = ExtensionFiles.Child(dir, "manifest.json");
        var rows = ExtensionFiles.ObjectFile(manifest);
        if (rows.Count == 0) throw new InvalidDataException($"Empty audio pack: {manifest}.");
        var tracks = new Dictionary<string,string>();
        foreach (var (key, value) in rows)
        {
            if (!MusicKeys.Contains(key) && !AmbienceKeys.Contains(key))
                throw new InvalidDataException($"Unknown cue {key} in {manifest}.");
            string path = ExtensionFiles.Child(dir, ExtensionFiles.Text(value, manifest + "/" + key));
            if (Path.GetExtension(path).ToLowerInvariant() is not (".ogg" or ".mp3" or ".wav") ||
                new FileInfo(path).Length is <= 0 or > 67108864)
                throw new InvalidDataException($"Expected a nonempty OGG, MP3 or WAV of at most 64 MiB: {path}.");
            tracks.Add(key, path);
        }
        return tracks;
    }
}

public sealed partial class Adventure
{
    public SoundCue SoundFor(string art)
    {
        string Day(string key)
        {
            if (ThisWeek("rainy_week") && key is "ashford_village" or "forest" or "plains") return key + "_rain";
            return S.Actions <= 2 ? key + "_night" : key;
        }
        return art switch
        {
            "Ashford" => new("bgm_town_ashford", Day("ashford_village")),
            "Boulder" => new("bgm_town_boulder", Day("boulder_town")),
            "Luminara" => new("bgm_town_luminara", Day("luminara_city")),
            "Capital" => new("bgm_town_capital", Day("capital")),
            "Whisper" or "Wilds" => new("bgm_zone_forest", Day("forest")),
            "Mine" or "Pass" => new("bgm_zone_mines", "mines"),
            "Plains" or "Road" => new("bgm_zone_plains", Day("plains")),
            "Ruins" or "Shrine" => new("bgm_zone_ruins", "ruins"),
            "Crypt" => new("bgm_zone_underground", "underground"),
            "Peak" or "Netharion" => new("bgm_zone_peak", "peak"),
            "Cavern" => new("bgm_zone_cavern", "cavern"),
            "Sanctuary" => new("bgm_story_revelation", "goddess_sanctum"),
            "Dream" or "Silver" => new("bgm_story_revelation", "ruins"),
            _ => throw new ArgumentOutOfRangeException(nameof(art), art, "Missing sound location.")
        };
    }
}
