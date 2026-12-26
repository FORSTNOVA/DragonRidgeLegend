using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DragonRidge;

public record Dialogue(string Voice, string Body)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? After { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Literal { get; init; }
}
public record Monster(string Key, int Weight, string Name, int Hp, int Attack, int Defense,
    int Experience, int GoldMin, int GoldMax, string Special, string Story, int Frame, string Atlas,
    bool Boss, double Dodge);
public record Formation(int Weight, int Front, int[] Members);
public record Region(string Key, int Town, string Name, string Desc, int Level, string Art, int Cost,
    bool Secret, double Scale, Formation[] Groups)
{
    public int[] Roster() => Groups.SelectMany(group => group.Members).Distinct().ToArray();
}
public record Note(string Id, int Level, string[] Flags);
public record Town(string Key, string Name, int Level, string Art, Note[] Notes);
public record Episode(string Title, string Art, Dialogue[] Lines);
public record Ending(string Key, string Title, string Tag, string Art, string Hint);
public record Equipment(string Id, string Key, string Name, string Description, int Price, int Bonus);
public record Quest(string Key, string Name, string Brief);
public record WorldMap(Town[] Towns, Region[] Regions, Dictionary<string, Episode> Scenes,
    Ending[] Endings, Quest[] Quests, Equipment[] Armor, Equipment[] Weapons, string[] Replies)
{
    [JsonIgnore] public Equipment Blade => Weapons[^1];
}
public record SkillStep(string Key, string Name, int Level, int Cooldown, Dictionary<string,double> Values);
public record Balance(int EnergyMax, double EnergyGainOnHitRatio, int EnergyGainOnHitMax, double CritChanceBase,
    double CritMultiplier, double DodgeBaseChance, double FleeBaseChance, double FleePerLevelBonus,
    double DropGoldMultiplier, double ComboCritBonusPerCombo, int ComboMaxLevel, double EnemyCritMultiplier,
    double EnemyCritChanceBase, double PlayerPoisonDmgPercent, double EnemyBleedDmgPercent);
public record Rank(string Title, int Experience, int Health, int Attack, int Defense);
public record Cover(string Title, string English, string Subtitle);
public record Origin(string Name, int Health, int Attack, int Gold, int Potions,
    int Level, int Experience, string Unarmed, string Unarmored, int BaseXp, int XpStep);

public record MarketAction(string Id, string Name, string Text, int Action, string Shelf);
public record TownDetail(string Description, int Order, string Flag, string[] Services)
{
    public static string Label(string key) => key switch
    {
        "shop" => "商店", "inn" => "旅店", "goddess" => "女神殿", "save" => "存档",
        "academy" => "学院", "guild" => "公会", "palace" => "王宫",
        _ => throw new InvalidDataException($"Unknown town service {key}.")
    };
}
public record HiddenDoor(string Flag, string Message);
public record CampaignOptions(string Shopkeeper, string Innkeeper, string PotionSound, Dictionary<string,SkillCue> SkillCues,
    MarketAction[] Store, string[] Hidden,
    Dictionary<string,TownDetail> TownDetails, Dictionary<string,HiddenDoor> Doors, string LastVisit,
    Dictionary<int,string> Leads, Dictionary<string,string> Links, Quest[] Requests,
    Plan[] Plans, Dictionary<string,PlanGate> Requirements,
    Dictionary<string,ScenarioGate> Scenarios, Dictionary<string,Interlude> Interludes,
    Dictionary<string,GraphStep> Graphs, Dictionary<string,GraphHook> Hooks, ScriptSource[] Scripts,
    string MainStory, Ending[] Conclusions, Dictionary<string,BossProfile> Bosses, Dictionary<string,BossMechanic> Mechanics,
    Dictionary<string,ModArt> Arts, Dictionary<string,ArtProgram> Programs,
    Dictionary<string,double> Visits, int ElenaAlways, string[] OpeningArt, string[] ClassicFoes,
    Dictionary<string,string> Aim, Dictionary<string,int> Costs, string[] Once, Dictionary<string,int[]> Bonuses,
    Dictionary<string,int> Patience, Dictionary<string,int> Residents,
    Dictionary<string,ResidentProfile> Profiles, Dictionary<string,string[]> Orders,
    Dictionary<string,string> Terms, int Defense, int MaxLevel, int Health, int Attack, int Armor, double LevelScaling,
    bool Scaled, double LossPercent, int LossCap, bool LimitedLoss, double EnemyPoison, int SaveMs,
    Dictionary<string,string> Targets, Dictionary<string,string> Ailments, Dictionary<string,string> Effects)
{
    internal Dictionary<string,Plan> Expeditions { get; } = Plans.Where(p=>p.Group==0).ToDictionary(p=>p.Route);
}

public record Cinematic(string Key, string Color, float Opacity, int Flash, int Shake, int Freeze);
public sealed partial record Chapter(Cover Cover, double ElenaChance, Dialogue[] Opening, Dialogue[] Forest, Dialogue[] Growth, Monster[] Foes,
    Rank[] Levels, Origin Hero, int ForestCost, int InnCost, int InnStep, int InnCap, int PotionCost, int PotionLimit, int DefenseBonus,
    int EnergyStart, int EnergyCost, int EnergyGain, double DodgeBonus, double SpecialChance, double ChargeChance,
    double PotionChance, double GoldChance, WorldMap World, Community Guild, Award[] Awards, double PotionRatio,
    Dictionary<Move,SkillStep[]> Skills, Balance Tuning, Prize[] Prizes, Conversation[] Conversations, string[] Frenzy,
    Schedule Schedule, Dictionary<Move,Cinematic> Cinematics, Catalog Catalog, CampaignOptions Extra)
{
    [JsonIgnore] public bool CustomMain => Extra.MainStory!="";
    [JsonIgnore] public string CampaignTitle => Extra.Hooks["@"+Extra.MainStory].Title;
    [JsonIgnore] public Ending[] Endings => CustomMain ? Extra.Conclusions : World.Endings;

    internal HashSet<int> SharedFoes { get; } = World.Regions.SelectMany(r => r.Roster())
        .Concat(Enumerable.Range(0,Foes.Length).Where(i => Foes[i].Key is "shadow_ranger" or "shadow_wolf_pup"))
        .GroupBy(index => index).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();

    public static Chapter Read(string json) => Read(json,[]);

    internal static Chapter Read(string json,Dictionary<string,NativePlugin> plugins)
    {
        var data = Documents.Read<Chapter>(json);
        var map = data.World;
        if (data.ElenaChance is < 0 or > 1 || data.Opening.Length != data.Extra.OpeningArt.Length ||
            data.Opening.Length == 0 || data.Forest.Length == 0 || data.Growth.Length == 0 ||
            data.InnCost < 1 || data.InnStep < 1 || data.InnCap < data.InnCost ||
            data.Levels.Length != 20 || data.Foes.Length < 42 || map.Towns.Length < 4 || map.Towns.Select(t=>t.Key).Distinct().Count()!=map.Towns.Length ||
            map.Regions.Length < 12 || map.Endings.Length != 6 || map.Replies.Length != 2 ||
            data.Awards.Length is < 13 or > 999 || data.PotionRatio is <= 0 or > 1 ||
            data.Awards.Select(a => a.Key).Distinct().Count() != data.Awards.Length ||
            map.Armor.Length < 4 || map.Weapons.Length < 4 || map.Blade.Id != "weapon_4" ||
            data.Hero.Level < 1 || data.Hero.Level > Math.Min(data.Extra.MaxLevel, data.Levels.Length) || data.Hero.Experience < 0 ||
            data.Hero.Experience >= data.Levels[data.Hero.Level-1].Experience ||
            map.Regions.Select(r => r.Key).Distinct().Count() != map.Regions.Length ||
            data.Foes.Select(f => f.Key).Distinct().Count() != data.Foes.Length)
            throw new InvalidDataException("Chapter.json has invalid campaign tables.");
        foreach (var m in data.Foes)
            if (m.Hp <= 0 || m.GoldMin > m.GoldMax || m.Frame < 0 || m.Frame > (m.Atlas switch { "Fighters" => 3, "Patrol" => 1, "Voidling" => 0, _ => 5 }) ||
                m.Dodge is < 0 or >= 1 || !Adventure.KnownAbility(m.Special))
                throw new InvalidDataException($"Invalid monster definition for {m.Key}.");
        foreach (var r in map.Regions)
            if (r.Town < 0 || r.Town >= map.Towns.Length || r.Cost <= 0 || r.Scale is < 1 or > 2 || r.Groups.Length == 0 ||
                r.Groups.Any(g => g.Weight <= 0 || g.Members.Length is < 1 or > 4 || g.Front is < 0 or > 2 ||
                g.Front > g.Members.Length || g.Members.Any(i => i < 0 || i >= data.Foes.Length)))
                throw new InvalidDataException($"Invalid region or formation: {r.Key}.");
        if (data.Tuning.EnergyMax <= 0 || data.EnergyStart > data.Tuning.EnergyMax ||
            data.EnergyCost > data.Tuning.EnergyMax || data.Hero.Potions > data.PotionLimit ||
            data.Levels.Any(r => r.Experience <= 0) || data.Skills.Count != 9 ||
            data.Skills.Any(p => p.Value.Length is < 1 or > 2 ||
                p.Value.Length == 2 && p.Value[1].Level <= p.Value[0].Level ||
                p.Value.Any(s => s.Name.Length == 0 || s.Level is < 1 or > 20 || s.Cooldown is < 0 or > 10 ||
                    s.Values.Count == 0 || s.Values.Values.Any(v => !double.IsFinite(v) || v < 0))))
            throw new InvalidDataException("Invalid combat rules, inventory capacity or skill levels.");
        if (data.Frenzy.Length != 4 || data.Prizes.Length < 7 || data.Prizes.Select(p => p.Key).Distinct().Count() != data.Prizes.Length ||
            data.Prizes.Any(p => !data.Awards.Any(x => x.Key == p.Key) || p.Kind switch
            {
                "gold" => p.Amount <= 0,
                "potion" => p.Amount <= 0 || p.Amount > data.PotionLimit,
                "title" => p.Title.Length == 0,
                "weapon" => p.Amount < 1 || p.Amount > map.Weapons.Length,
                "armor" => p.Amount < 1 || p.Amount > map.Armor.Length,
                _ => true
            }) || data.Conversations.Length < 4 || data.Conversations.Select(c=>c.Key).Distinct().Count()!=data.Conversations.Length ||
            data.Conversations.Any(c =>
                !data.Guild.Residents.Any(n => n.Key == c.Key) || !c.Lines.ContainsKey("default")))
            throw new InvalidDataException("Invalid reward amount, title or resident dialogue.");
        if (!data.Cinematics.Keys.ToHashSet().SetEquals([Move.Awaken, Move.Counter, Move.Legend]) ||
            data.Cinematics.Any(p => p.Value.Key != data.Skills[p.Key][0].Key || p.Value.Color.Length != 6 ||
                !p.Value.Color.All(Uri.IsHexDigit) || p.Value.Opacity is < 0 or > 1 || p.Value.Flash is < 0 or > 1500 ||
                p.Value.Shake is < 0 or > 12 || p.Value.Freeze is < 0 or > 800))
            throw new InvalidDataException("Invalid skill cinematic or flash limits in Chapter.json.");
        foreach (var (table,key) in new[]{("ShopConfig",data.Extra.Shopkeeper),("InnConfig",data.Extra.Innkeeper)})
            if (!data.Guild.Residents.Any(n => "npc_"+n.Key==key))
                throw new InvalidDataException($"Unknown npcKey {key} in {table}.");
        if (!SoundCue.OneShot(data.Extra.PotionSound))
            throw new InvalidDataException($"Unknown sfxKey {data.Extra.PotionSound} in ConsumableConfig.");
        // The three starting monsters also expose their solo weights. Rebuild
        // those from the effective forest pool after full formation replacements.
        // Patrol-only monsters have a separate draw and retain their own weights.
        var woods=Array.Find(map.Regions,r=>r.Key=="woods")
            ?? throw new InvalidDataException("Chapter.json has no woods region.");
        for (int i=0; i<data.Foes.Length; i++)
            if (data.Foes[i].Key is "shadow_slime" or "forest_boar" or "goblin_scout")
            {
                int weight=woods.Groups.Where(g=>g.Members.Length==1 && g.Members[0]==i).Sum(g=>g.Weight);
                data.Foes[i]=data.Foes[i] with { Weight=weight };
            }
        data.BindStory(plugins);
        foreach (var chat in data.Conversations) chat.Bind(data);
        foreach (var award in data.Awards) award.Bind(data);
        foreach (var (key,gate) in data.Extra.Scenarios) gate.Bind(key,data);
        data.Schedule.Validate(map);
        data.Guild.Validate(map);
        foreach (var town in map.Towns)
        {
            var closing = data.Extra.LastVisit.Replace("{townName}",town.Name,StringComparison.Ordinal);
            var pages = Mods.Narration(closing,"TownNarrative/_global_completed");
            map.Scenes.Add("outro_"+town.Key,new(town.Name+" · 归来",town.Art,pages));
        }
        foreach (var (key, scene) in map.Scenes.Concat(data.Guild.Scenes))
            if (scene.Lines.Length == 0 || scene.Lines.Any(p => p.Body.Length is 0 or > 88))
                throw new InvalidDataException($"Check pagination for {key}.");
        return data;
    }
}

internal static class Documents
{
    private static readonly JsonSerializerOptions Format = new()
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { contract =>
            {
                foreach (var property in contract.Properties)
                {
                    // New optional fields must also be omitted in campaigns that never used them.
                    if (property.PropertyType==typeof(Wounds))
                        property.ShouldSerialize = (_,value) => ((Wounds)value!).Marks.Count>0;
                    else if (contract.Type==typeof(CombatState) && property.Name==nameof(CombatState.ShownClips))
                        property.ShouldSerialize = (owner,_) => ((CombatState)owner).ShownClips.Count>0;
                    else if (property.PropertyType==typeof(ArtTimers))
                        property.ShouldSerialize = (_,value) => ((ArtTimers)value!).Used;
                    else if (contract.Type==typeof(Trail) && property.Name==nameof(Trail.Story))
                        property.ShouldSerialize = (owner,_) => ((Trail)owner).Story.Used;
                    else if (contract.Type==typeof(Trail) && property.Name==nameof(Trail.RegionalWins))
                        property.ShouldSerialize = (owner,_) => ((Trail)owner).RegionalWins.Count > 0;
                    else if (contract.Type==typeof(GuildState) && property.Name==nameof(GuildState.Scores))
                        property.ShouldSerialize = (owner,_) => ((GuildState)owner).Scores.Count > 0;
                    else if (contract.Type==typeof(StoryProgress) && property.Name==nameof(StoryProgress.Learned))
                        property.ShouldSerialize = (owner,_) => ((StoryProgress)owner).Learned.Count>0;
                    else if (property.Set != null && property.PropertyType != typeof(OriginalRecord) &&
                        property.PropertyType != typeof(EnemyLine) && property.PropertyType != typeof(GraphState) &&
                        property.PropertyType != typeof(ScriptFight) && property.PropertyType != typeof(BossClock) &&
                        property.PropertyType != typeof(PhaseRules) &&
                        !(contract.Type==typeof(StoryProgress) && property.Name is nameof(StoryProgress.Variables) or nameof(StoryProgress.LuaSeed)) &&
                        !(contract.Type==typeof(GraphState) && property.Name is nameof(GraphState.Waiting) or nameof(GraphState.Towns)) &&
                        !(contract.Type==typeof(Dialogue) && property.Name is nameof(Dialogue.After) or nameof(Dialogue.Literal)) &&
                        !(contract.Type==typeof(OriginalRecord) && property.Name==nameof(OriginalRecord.Task)) &&
                        !(contract.Type==typeof(SquadBattle) && property.Name==nameof(SquadBattle.ReserveShatter)) &&
                        !(contract.Type==typeof(CombatState) && property.Name is nameof(CombatState.SpentArts) or nameof(CombatState.SpecialTurn)) &&
                        !(contract.Type==typeof(Ally) && property.Name==nameof(Ally.Burn)) &&
                        !(contract.Type==typeof(RecordBook) && property.Name==nameof(RecordBook.ImportedKills)))
                        property.IsRequired = true;
                }
            }}
        }
    };
    public static T Read<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, Format) ?? throw new InvalidDataException("Empty JSON document.");

    public static Journey Copy(Journey game) =>
        Read<Journey>(JsonSerializer.Serialize(game, Format));

    public static Journey ReadSave(string json, Community guild, out int number)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("Version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out number))
            throw new InvalidDataException("Missing campaign version.");
        return number switch
        {
            Journey.CurrentVersion => Read<Journey>(json),
            1 or 2 or 3 => Upgrade(json, number, guild),
            _ => throw new InvalidDataException($"Unsupported campaign version {number}.")
        };
    }

    private static Journey Upgrade(string json, int version, Community guild)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        if (node.ContainsKey("Legacy") || version < 3 && node.ContainsKey("Guild") || version == 1 && node.ContainsKey("Path"))
            throw new InvalidDataException($"Invalid v{version} save.");
        if (version == 1) node.Add("Path", JsonSerializer.SerializeToNode(new Trail(), Format));
        if (node["Seed"] is not JsonValue value || !value.TryGetValue<uint>(out var seed))
            throw new JsonException($"Invalid v{version} save, unsigned Seed required.");
        if (version < 3) node.Add("Guild", JsonSerializer.SerializeToNode(GuildState.Start(guild, seed), Format));
        // Importing the same file again must not add its historical wins twice.
        var fingerprint = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json));
        var legacy = new Legacy { Run = new Guid(fingerprint.AsSpan(0, 16)), Seed = seed };
        node.Add("Legacy", JsonSerializer.SerializeToNode(legacy, Format));
        node["Version"] = Journey.CurrentVersion;
        var old = Read<Journey>(node.ToJsonString());
        old.Legacy.Kills = old.Wins;
        // v2 and v3 derived the dragon pact from three existing fields.
        old.Legacy.Contract = old.Path.Entered.Contains("luminara_ruins") && old.Path.HasBlade && old.Level >= 11;
        if (version >= 2) return old;
        var path = old.Path;
        if (old.Visits > 0) path.Entered.Add("woods");
        if (old.Level >= 4) path.HasBlade = true;
        if (old.Fight is { } battle) path.Effects.TotalRounds = battle.Round - 1;
        // In v1 a pending victory is the only evidence of a specific species defeated.
        if (old.Report is { Outcome: Outcome.Victory, Monster: >= 0 and < 3 } report)
            path.Defeated.Add(report.Monster);
        return old;
    }

    public static void Commit<T>(string path, T data, string? archive = null)
    {
        var scratch = path + ".tmp";
        File.WriteAllBytes(scratch, JsonSerializer.SerializeToUtf8Bytes(data, Format));
        if (archive != null)
            File.Replace(scratch, path, archive);
        else File.Move(scratch, path, true);
    }
}
