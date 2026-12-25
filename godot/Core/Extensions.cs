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

    // The original synthesizes these two alerts from combat state instead of
    // naming a sample. A pack may provide a single pulse for either one.
    public static readonly string[] AlertKeys = ["heartbeat", "critical_alarm"];
    public static readonly string[] EffectKeys = [
        "sfx_attack_crit", "sfx_attack_hit", "sfx_attack_miss", "sfx_battle_intro",
        "sfx_blessing_fade", "sfx_block", "sfx_boss_death", "sfx_boss_victory",
        "sfx_campfire", "sfx_combo", "sfx_combo_break", "sfx_crit",
        "sfx_death", "sfx_defeat", "sfx_defend", "sfx_dragon_roar",
        "sfx_encounter", "sfx_enemy_attack", "sfx_enemy_crit", "sfx_enemy_death",
        "sfx_equip_get", "sfx_error", "sfx_first_blood", "sfx_flee",
        "sfx_flee_fail", "sfx_heal", "sfx_hero_blade", "sfx_hit",
        "sfx_levelup", "sfx_magic_burst", "sfx_menu", "sfx_party_join",
        "sfx_player_death", "sfx_player_hurt", "sfx_potion_use", "sfx_quest_complete",
        "sfx_rare_drop", "sfx_rift_expand", "sfx_secret_found", "sfx_shield_break",
        "sfx_skill", "sfx_skill_learn", "sfx_slash", "sfx_special_dragon",
        "sfx_special_earth", "sfx_special_fire", "sfx_special_heal", "sfx_special_ice",
        "sfx_special_lightning", "sfx_special_poison", "sfx_special_shadow", "sfx_special_void",
        "sfx_status_bleed", "sfx_status_poison", "sfx_status_stun", "sfx_stone_door",
        "sfx_sword_draw", "sfx_tick_bleed", "sfx_tick_burn", "sfx_tick_poison",
        "sfx_title_start", "sfx_travel_whoosh", "sfx_ui_achievement", "sfx_ui_cancel",
        "sfx_ui_confirm", "sfx_ui_gold_get", "sfx_ui_hover", "sfx_ui_item_get",
        "sfx_ui_load", "sfx_ui_menu_close", "sfx_ui_menu_open", "sfx_ui_save",
        "sfx_ui_tab", "sfx_ui_warning", "sfx_victory", "sfx_zone_discovery"
    ];

    // The special is the combat ability key, independent of localization.
    public static readonly string[] ExtraKeys = [
        "sfx_status_burn", "sfx_status_buff",
        "sfx_skill_power_strike", "sfx_skill_whirlwind_slash", "sfx_skill_battle_cry", "sfx_skill_last_stand",
        "sfx_skill_dragon_qi", "sfx_skill_dragon_breath", "sfx_skill_blade_guard", "sfx_skill_dawn_blade",
        "voice_elder", "voice_male", "voice_female", "voice_young", "voice_girl", "voice_monster", "voice_dragon", "voice_divine"
    ];
    public static bool OneShot(string key) => EffectKeys.Contains(key) || AlertKeys.Contains(key) || ExtraKeys.Contains(key);
    public static readonly IReadOnlyDictionary<string, string> SpecialCues = new Dictionary<string,string>
    {
        ["charge"] = "sfx_special_earth", ["poisonDart"] = "sfx_special_poison",
        ["rage"] = "sfx_crit", ["boneArmor"] = "sfx_block",
        ["darkBolt"] = "sfx_special_shadow", ["shieldBash"] = "sfx_block",
        ["shadowFlame"] = "sfx_special_fire", ["shadowCurse"] = "sfx_special_shadow",
        ["packTactics"] = "sfx_special_earth", ["boulderThrow"] = "sfx_special_earth",
        ["shadowStep"] = "sfx_special_shadow", ["shadowAmbush"] = "sfx_special_shadow",
        ["darkStorm"] = "sfx_special_lightning", ["devourShadow"] = "sfx_special_shadow",
        ["ancientWrath"] = "sfx_special_lightning", ["dragonEcho"] = "sfx_special_dragon",
        ["deathCharge"] = "sfx_special_shadow", ["formationStrike"] = "sfx_special_earth",
        ["shadowBlade"] = "sfx_special_shadow", ["voidBolt"] = "sfx_special_void",
        ["voidSlash"] = "sfx_special_void", ["voidAnnihilate"] = "sfx_special_void",
        ["dragonCataclysm"] = "sfx_special_dragon", ["venomBite"] = "sfx_special_poison",
        ["natureRage"] = "sfx_special_earth", ["earthShatter"] = "sfx_special_earth",
        ["boneLance"] = "sfx_special_shadow", ["riftSlash"] = "sfx_special_void",
        ["bloodFrenzy"] = "sfx_crit", ["dragonJudgment"] = "sfx_special_dragon",
        ["ambush"] = "sfx_special_shadow", ["windGust"] = "sfx_special_ice",
        ["assassinate"] = "sfx_special_shadow", ["profaneLight"] = "sfx_special_fire",
        ["crystalShard"] = "sfx_special_ice", ["voidLash"] = "sfx_special_void",
        ["heroicBlade"] = "sfx_crit", ["fleshMend"] = "sfx_special_heal",
    };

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
            if (!MusicKeys.Contains(key) && !AmbienceKeys.Contains(key) && !OneShot(key))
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
    public bool Night => S.Actions <= 2;
    public bool Raining => ThisWeek("rainy_week");

    public SoundCue SoundFor(string art)
    {
        string Day(string key)
        {
            // The original sound director switches by season. The journey
            // variant follows actual rain weeks and the day's remaining AP.
            bool rain = L.Classic ? Season == "春" : Raining;
            bool night = L.Classic ? Season is "秋" or "冬" : Night;
            if (rain && key is "ashford_village" or "forest" or "plains") return key + "_rain";
            return night ? key + "_night" : key;
        }
        // New image locations keep the web engine's music and seasonal ambient routes.
        if (art.StartsWith("ModTown_",StringComparison.Ordinal)) return new("bgm_town_ashford",Day("ashford_village"));
        if (art.StartsWith("ModZone_",StringComparison.Ordinal)) return new("bgm_zone_forest",Day("ashford_village"));
        return art switch
        {
            "Ashford" => new("bgm_town_ashford", Day("ashford_village")),
            "Boulder" => new("bgm_town_boulder", Day("boulder_town")),
            "Luminara" => new("bgm_town_luminara", Day("luminara_city")),
            "Capital" => new("bgm_town_capital", Day("capital")),
            "Whisper" or "Wilds" => new("bgm_zone_forest", Day("forest")),
            "Mine" => new("bgm_zone_mines", "mines"),
            "Pass" => new("bgm_zone_mines", Day("plains")),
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
