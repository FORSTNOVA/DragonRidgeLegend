using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

public record Fellow(string Key, int Frame, string Name, string Title, int Hp, int Defense, bool Front,
    string Passive, string Skill, int Cooldown, string Effect);
public record ResidentProfile(string Age,string Role,int Weight);
public record Resident(string Key, string Name, string Title, int Town, int Frame);
public record GreetingLine(int Minimum, int Maximum, string[] Flags, string Body);
public record Occasion(string Key, string Name, string Description, int? Year, int? Month, int? Week, int? Total, string? Gate,
    int? Season, double Probability, string? Category);
public record WeekPlan(int Week, string Date, string Events);
public record Passive(string Name, string Description, int Level, double Value);
public record Community(Fellow[] Companions, Resident[] Residents, Dictionary<string, GreetingLine[]> Greetings,
    Dictionary<string, Episode> Scenes, Occasion[] Calendar, Dictionary<string, Passive> Passives,
    Dictionary<string, WeekEvent> Events)
{
    public void Validate(WorldMap world)
    {
        string[] roles = ["elena", "mordred", "adrian", "silverwing", "alwyn", "lina"];
        string[] effects = ["defendExtraDef","dodgeBonus","healOnKill","combatShield","comboCritBoost","deathSave"];
        if (!Companions.Select(m => m.Key).SequenceEqual(roles) ||
            Companions.Where((m, i) => m.Frame != i || m.Hp <= 0 || m.Defense <= 0 || m.Cooldown <= 0 ||
                !Scenes.ContainsKey("invite_" + m.Key)).Any() ||
            Residents.Length is < 34 or > 256 || Residents.Select(n => n.Key).Distinct().Count() != Residents.Length ||
            Residents.Where(n => n.Frame is < -1 or >= 34 || n.Town < 0 || n.Town >= world.Towns.Length ||
                !Scenes.ContainsKey("first_" + n.Key) || !Scenes.ContainsKey("trust_" + n.Key) ||
                !Greetings.ContainsKey(n.Key) || Greetings[n.Key].Length == 0).Any() ||
            Greetings.Values.SelectMany(g => g).Any(line => line.Body.Length is 0 or > 104 ||
                line.Minimum < 1 || line.Minimum > line.Maximum || line.Maximum > 20) ||
            Events.Count != 23 || Events.Any(e => e.Key != e.Value.Key || e.Value.Weight <= 0 ||
                e.Value.Tier is < 1 or > 3 || e.Value.Options.Length is not (0 or 2) || !Scenes.ContainsKey("week_"+e.Key)) ||
            Scenes.Count != 29 + 2*Residents.Length || Scenes.Keys.Intersect(world.Scenes.Keys).Any() ||
            Calendar.Length < 9 || Calendar.Select(e => e.Key).Distinct().Count() != Calendar.Length ||
            Calendar.Any(e => e.Name.Length == 0 ||
                e.Year is <= 0 || e.Total is <= 0 || e.Month is < 1 or > 12 || e.Week is < 1 or > 4 ||
                e.Season is not (null or 3 or 6 or 9 or 12) || e.Probability is < 0 or > 1) ||
            !Passives.Keys.SequenceEqual(effects) ||
            Passives.Values.Any(p => p.Level is < 1 or > 20 || p.Value <= 0))
            throw new InvalidDataException("Chapter.json contains invalid town or companion data.");
    }
}

public sealed class Bond
{
    public int Affection { get; set; }
    public int Closeness { get; set; } // Integer tenths, so 10 outings of 0.2 reach exactly 2.
    public int Weekly { get; set; }
    public bool Talked { get; set; }
    [JsonIgnore] public double Affinity => Closeness / 10d;
    [JsonIgnore] public string Title => Affection switch
    {
        >= 100 => "灵魂伴侣", >= 70 => "亲密无间", >= 40 => "志同道合",
        >= 20 => "相识相知", > 0 => "初识", 0 => "陌生",
        _ => throw new InvalidDataException("Invalid affection.")
    };
}

public sealed class Ally
{
    public required int Hp { get; set; }
    public int Cooldown { get; set; }
    public int Poison { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Burn { get; set; }
    public int Stun { get; set; }
}

public sealed class SquadBattle
{
    public Dictionary<string, Ally> Allies { get; set; } = [];
    public int Switches { get; set; }
    public int Shield { get; set; }
    public int DeathSaves { get; set; }
    public bool FirstHitUsed { get; set; }
    public int ReserveDamage { get; set; }
    public int ReserveBleed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReserveShatter { get; set; }
}

public sealed class GuildState
{
    public static GuildState Start(Community data, uint seed) => new()
    {
        EventSeed = seed,
        Bonds = data.Residents.ToDictionary(n => n.Key, n => new Bond())
    };

    public required Dictionary<string, Bond> Bonds { get; set; }
    public required uint EventSeed { get; set; }
    public Gazette? Weekly { get; set; }
    public int Darkness { get; set; }
    public int Blessings { get; set; }
    public int Scrolls { get; set; }
    public bool ElenaRumor { get; set; }
    public int Patience { get; set; } = 3;
    public bool Bargain { get; set; }
    public bool MordredChallenge { get; set; }
    public bool ShadowTruth { get; set; }
    public int Weapon { get; set; }
    public Dictionary<string, bool> Lineup { get; set; } = [];
    public bool HeroBack { get; set; }
    public SquadBattle Battle { get; set; } = new();
    public double Intellect { get; set; } = 5;
    public double Agility { get; set; } = 5;
    public double Will { get; set; } = 5;
    public double Charm { get; set; } = 5;
    public HashSet<string> Passed { get; set; } = [];
    public HashSet<string> Talents { get; set; } = [];
    public int Boosts { get; set; }
    public bool TrainedThisWeek { get; set; }
    public bool ResetUsed { get; set; }
    public int CombatScore { get; set; }
    public int MagicScore { get; set; }
    public Dictionary<string,int> Scores { get; set; } = [];
}

public sealed partial class Adventure
{
    public GuildState G => S.Guild;
    public SquadBattle Team => G.Battle;
    public Fellow[] Companions => Data.Guild.Companions;
    public Fellow Member(string key) => Companions.Single(m => m.Key == key);
    private double PassiveValue(string key)
    {
        var ability = Data.Guild.Passives[key];
        double value=S.Level>=ability.Level ? ability.Value : 0;
        foreach (var passive in Data.Passives)
            if (passive.Effect==key && Unlocked(passive))
                value=key is "comboCritBoost" or "deathSave" ? Math.Max(value,passive.Value) : value+passive.Value;
        return key is "dodgeBonus" or "healOnKill" or "combatShield" ? Math.Min(1,value) : value;
    }
    public bool Joined(string key) => G.Lineup.ContainsKey(key);

    private void ValidateGuild(string file)
    {
        ValidateWeek(file);
        int front = (G.HeroBack ? 0 : 1) + G.Lineup.Values.Count(x => x);
        bool IsCompanion(string key) => Companions.Any(m => m.Key == key);
        if (G.Patience is < 0 or > 3 || G.Weapon < 0 || G.Weapon >= Map.Weapons.Length ||
            G.Bonds.Count != Data.Guild.Residents.Length ||
            !Data.Guild.Residents.All(n => G.Bonds.ContainsKey(n.Key)) ||
            G.Bonds.Values.Any(b => b is null || b.Affection is < 0 or > 200 ||
                b.Closeness is < 0 or > 50 || b.Weekly is < 0 or > 2) ||
            G.Bonds.Values.Sum(b => b.Weekly) > 3-G.Patience ||
            !G.Lineup.Keys.All(IsCompanion) || front is < 1 or > 2 ||
            G.Lineup.Keys.Any(k => !Known("invite_"+k) && !P.Queue.Contains("invite_"+k)) ||
            G.Boosts is < 0 or > 3 || G.CombatScore < 0 || G.MagicScore < 0 ||
            G.Scores.Any(p => p.Value < 0 || !Data.Extra.Plans.Any(x => x.Score > 0 && x.Course == p.Key)) ||
            new[] {G.Agility, G.Intellect, G.Charm, G.Will}.Any(x => x is < 5 or > 100) ||
            G.Passed.Any(g => !Exams.Any(e => e.Grade == g && e.Week <= WeekNumber && Qualified(e) >= e.Count)) ||
            G.Talents.Any(k => !Tree.Any(t => t.Key == k && Requirement(t) == "")))
            throw new InvalidDataException($"Invalid guild, training or relationships in {file}.");

        if (S.Stage == Stage.Battle)
        {
            if (!G.Lineup.Keys.ToHashSet().SetEquals(Team.Allies.Keys) ||
                Team.Switches is < 0 or > 2 || Team.DeathSaves < 0 || Team.DeathSaves > SecondChances ||
                Team.Shield < 0 || Team.Shield > (Data.HasBarrier ? Math.Max(MaxHealth,ShieldCapacity) : ShieldCapacity) ||
                Team.ReserveDamage < 0 || Team.ReserveDamage > 0 && (!HasRear || RearHealth <= 0) ||
                Team.ReserveShatter < 0 || Team.ReserveShatter > Duration(Move.Break,"defReduceDuration") ||
                Team.ReserveShatter > 0 && (!HasRear || Escorted || InFormation) ||
                Team.ReserveBleed < 0 || Team.ReserveBleed > BleedLimit || Team.ReserveBleed > 0 && Team.ReserveDamage == 0 ||
                Team.Allies.Any(p => p.Value is null || p.Value.Hp < 0 || p.Value.Hp > Member(p.Key).Hp ||
                    p.Value.Poison < 0 || p.Value.Stun is < 0 or > 1 ||
                    p.Value.Burn < 0 || p.Value.Burn > (CustomBoss ? 3 : 0) ||
                    p.Value.Cooldown < 0 || p.Value.Cooldown > Member(p.Key).Cooldown))
                throw new InvalidDataException($"Invalid allied combat state in {file}.");
        }
        else if (Team.Allies.Count != 0 || Team.ReserveShatter != 0 || Team.ReserveDamage != 0 || Team.ReserveBleed != 0 ||
            Team.Switches != 0 || Team.Shield != 0 ||
            Team.FirstHitUsed || Team.DeathSaves != 0)
            throw new InvalidDataException($"Combat state outside a battle in {file}.");
    }
    public bool HeroFront => !G.HeroBack ^ (S.Stage == Stage.Battle && Team.Switches == 1);
    public bool InFront(string key) => key == "hero" ? HeroFront : G.Lineup.TryGetValue(key, out bool front) && front;
    public int FrontCount => (HeroFront ? 1 : 0) + G.Lineup.Count(p => p.Value);
    public string Lineup(bool front)
    {
        var names = G.Lineup.Where(p => p.Value == front).Select(p => Member(p.Key).Name).ToList();
        if (HeroFront == front) names.Insert(0, Data.Hero.Name);
        return names.Count == 0 ? "空" : string.Join("、", names);
    }

    public string JoinReason(string key)
    {
        if (S.Stage != Stage.Village) return "请先返回城镇";
        if (Joined(key)) return "同行中";
        if (P.Story.Flags.Contains("companion_"+key+"_unlocked")) return "";
        var elena = Relation("elena");
        return key switch
        {
            "elena" => MetElena && S.Level >= 6 ? "" : G.ElenaRumor && !MetElena ?
                "骑士提到的法师在暗影洞窟。认识她后，达到 6 级即可邀请" : "达到 6 级，在森林或洞窟结识艾琳娜",
            "mordred" => S.Level >= 10 && Flag("defeated_mordred") ? "" : "达到 10 级，赢得磐石镇挑战或在王都大道击败他",
            "adrian" => S.Level >= 15 && Flag("met_adrian") ? "" : "达到 15 级，前往王都与王太子会面",
            "silverwing" => S.Level >= 11 && Contact ? "" : "在暗影洞窟唤醒英雄之刃，再到古代遗迹缔结龙契",
            "alwyn" => S.Level >= 7 && G.Passed.Contains("C") && elena.Closeness >= 20 ? "" :
                $"7 级、C 级考核、艾琳娜羁绊 2.0（现 {elena.Affinity:0.0}）",
            "lina" => S.Level >= 10 && G.Passed.Contains("A") && elena.Closeness >= 30 ? "" :
                $"10 级、A 级考核、艾琳娜羁绊 3.0（现 {elena.Affinity:0.0}）",
            _ => throw new ArgumentException($"Unknown companion {key}.")
        };
    }

    public void ChangeParty(string key)
    {
        if (S.Stage != Stage.Village) throw new InvalidOperationException("Only in town.");
        var member = Member(key);
        int hp = MaxHealth;
        if (G.Lineup.Remove(key))
        {
            if (FrontCount == 0) G.HeroBack = false;
            Announce($"{member.Name}暂别队伍。可随时在营地重新邀请。");
        }
        else
        {
            string reason = JoinReason(key);
            if (reason != "") throw new InvalidOperationException(reason);
            bool front = member.Front && FrontCount < 2;
            G.Lineup.Add(key, front);
            Announce($"{member.Name}加入了{(front ? "前" : "后")}排。{member.Passive}。");
            Schedule("invite_" + key);
            PlayQueue(Stage.Village);
        }
        // Match both endpoints (1 HP and full). Round down on dismissal and up
        // on return, so switching can never produce health, even at 1 HP.
        if (hp != MaxHealth)
        {
            double scaled = (double)(S.Health - 1) * (MaxHealth - 1) / (hp - 1);
            S.Health = 1 + (int)(MaxHealth > hp ? Math.Ceiling(scaled) : Math.Floor(scaled));
        }
    }

    public bool CanShift(string key)
    {
        if (S.Stage == Stage.Battle)
        {
            if (key != "hero" || Team.Switches >= 2) return false;
            int front = Team.Allies.Count(p => p.Value.Hp > 0 && InFront(p.Key));
            return HeroFront ? front > 0 : front < 2;
        }
        return S.Stage == Stage.Village && (key == "hero" || Joined(key)) &&
            (InFront(key) ? FrontCount > 1 : FrontCount < 2);
    }

    public void Shift(string key)
    {
        if (!CanShift(key)) throw new InvalidOperationException($"Illegal formation change: {key}.");
        if (S.Stage == Stage.Battle) Team.Switches++;
        else if (key == "hero") G.HeroBack = !G.HeroBack;
        else G.Lineup[key] = !G.Lineup[key];
        string who = key == "hero" ? Data.Hero.Name : Member(key).Name;
        Announce($"{who}移动到{(InFront(key) ? "前" : "后")}排。");
        if (S.Stage == Stage.Battle)
        {
            Battle.Log = S.Message + $"本场还可换位 {2 - Team.Switches} 次。";
        }
    }
}
