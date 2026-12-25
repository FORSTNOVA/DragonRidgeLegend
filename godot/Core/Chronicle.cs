using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    public WorldMap Map => Data.World;
    public Trail P => S.Path;
    public CombatState Effects => P.Effects;
    public Town Town => Map.Towns[P.Town];
    public Region Area => Zone(P.Region);
    public Region Zone(string id) => Map.Regions.Single(z => z.Key == id);
    public string CurrentScene => P.Queue[0];
    public Episode Scene => EpisodeFor(CurrentScene);
    public Episode EpisodeFor(string key)
    {
        var episode = Map.Scenes.TryGetValue(key, out var story) ? story : Data.Guild.Scenes[key];
        return key is "polite" or "challenge" ? episode with { Art = Meeting.Art } : episode;
    }
    public Ending Ending => Map.Endings.Single(e => e.Key == P.Ending);
    public bool MetElena => Known("elena") || Known("cave_elena");
    public Episode Meeting => Map.Scenes[Known("cave_elena") ? "cave_elena" : "elena"];
    public bool Contact => L.Contract;
    public bool NeedsAwakening => S.Level >= 8 && !Contact && !Known("awaken_blade");
    public bool Purified => P.Endings.Contains("purification");
    public bool HasMedallion => Known("home");
    public bool Cleared(Region zone) => zone.Roster().All(P.Defeated.Contains);
    public bool Defeated(string enemy) => P.Defeated.Any(i => Data.Foes[i].Key == enemy);
    public bool Known(string key) => P.Read.Contains(key);

    // Older forest builds recorded the hero's level but had no later story pages.
    // Offer level-based recaps without marking a meeting or a victory as played.
    public System.Collections.Generic.IEnumerable<Episode> GrowthRecaps()
    {
        for (int level = 3; level <= Math.Min(18, S.Level); level++)
        {
            string id = $"level_{level}";
            if (!Known(id) && (level != 9 || Defeated("shadow_whelp")))
            {
                var entry = Map.Scenes[id];
                yield return entry with { Title = $"成长补读  ·  {entry.Title}" };
            }
        }
        if (P.HasBlade && !Known("blade"))
        {
            var sword = Map.Scenes["blade"];
            yield return sword with { Title = $"成长补读  ·  {sword.Title}" };
        }
    }

    public bool Reached(Quest q) => q.Key switch
    {
        "quest_prologue" => S.Stage != Stage.Opening,
        "quest_forest_start" => P.Entered.Contains("woods"),
        "quest_forest_continue" => S.Level >= 2,
        "quest_forest_cleared" => Cleared(Zone("woods")),
        "quest_cavern_start" => P.Entered.Contains("cavern"),
        "quest_cavern_deeper" => Zone("cavern").Roster().Any(P.Defeated.Contains),
        "quest_cavern_boss" => Defeated("dark_mage"),
        "quest_cavern_cleared" => Known("zeras"),
        "quest_peak_start" => P.Entered.Contains("peak"),
        "quest_peak_final" => Defeated("netharion"),
        "quest_game_completed" => P.Endings.Count > 0,
        _ => throw new InvalidDataException($"Unknown quest {q.Key}.")
    };

    private void ValidateTrail(string file)
    {
        var p = P;
        bool ValidIndex(int n) => n >= 0 && n < Data.Foes.Length;
        bool RegionExists(string id) => Map.Regions.Any(r => r.Key == id);
        bool ValidEnding(string id) => Map.Endings.Any(e => e.Key == id);
        bool StoryExists(string id) => id != null && (Map.Scenes.ContainsKey(id) || Data.Guild.Scenes.ContainsKey(id));
        if (!p.Defeated.All(ValidIndex) || !p.Read.All(StoryExists) || !p.Queue.All(StoryExists))
            throw new InvalidDataException($"Unknown encounter or story reference in {file}.");
        bool earnedScenes = S.Stage == Stage.Report && S.Report is { Outcome: Outcome.Victory, NewLevel: > 0 } &&
            p.Queue.All(id => id == "blade" && p.HasBlade ||
                id == "way_vow" && S.Level > 3 || id == "way_warning" && S.Level > 7 ||
                id == "way_village" && S.Level >= 9 && Defeated("shadow_whelp") || id.StartsWith("level_",StringComparison.Ordinal) &&
                int.TryParse(id.AsSpan(6),out int level) && level < S.Level);
        if (p.Town < 0 || p.Town >= Map.Towns.Length || p.Armor < 0 || p.Armor > Map.Armor.Length ||
            !RegionExists(p.Region) || !p.Entered.All(RegionExists) ||
            p.Read.Count != p.Read.Distinct().Count() || !p.Formation.All(ValidIndex) ||
            !p.Effects.Fallen.All(ValidIndex) || p.Effects.Phase is < 1 or > 3 ||
            p.Attempts.Any(q => !RegionExists(q.Key) || q.Value < 0) ||
            p.Effects.TotalRounds < 0 || p.Effects.Frenzy is < 0 or > 5 ||
            p.Effects.Timers.Any(t => t.Value <= 0 || !Data.Skills.ContainsKey(t.Key) || t.Key == Move.Skill) ||
            !p.Endings.All(ValidEnding) ||
            p.Ending != "" && !ValidEnding(p.Ending) || S.Stage == Stage.Finale && !p.Endings.Contains(p.Ending) ||
            p.Resume is not (Stage.Village or Stage.Battle or Stage.Choice or Stage.Finale) ||
            S.Stage is Stage.Story or Stage.Crossroad && p.Queue.Count == 0 ||
            S.Stage is not (Stage.Story or Stage.Crossroad or Stage.Answer or Stage.Growth) && p.Queue.Count != 0 && !earnedScenes ||
            S.Stage == Stage.Answer && (!MetElena || p.Resume != Stage.Battle) ||
            S.Stage is Stage.Answer or Stage.Story or Stage.Crossroad && p.Resume == Stage.Battle && p.Formation.Count == 0 ||
            S.Stage == Stage.Story && p.Resume == Stage.Finale && !ValidEnding(p.Ending))
            throw new InvalidDataException($"Invalid story progress in {file}.");
    }

    public bool Unlock(Region zone) => S.Level >= zone.Level && zone.Key switch
    {
        "eastern_wilds" => Cleared(Zone("woods")),
        "dragon_shrine" => Contact,
        "dream_realm" => Dreamt,
        _ => true
    };

    public string Risk(Region zone) => (S.Level-zone.Level) switch
    {
        < 1 => "危险", < 3 => "挑战", _ => "轻松"
    };

    public bool CanGo(Region zone) => S.Stage == Stage.Village && Unlock(zone) &&
        S.Actions >= zone.Cost && S.Fatigue < 60;

    public string TravelNote(Region zone)
    {
        if (S.Level < zone.Level) return $"等级 {zone.Level} 开放";
        if (zone.Key == "dream_realm" && !Dreamt) return "先在旅店入梦";
        if (zone.Key == "dragon_shrine" && NeedsAwakening) return "先到暗影洞窟唤醒英雄之刃";
        if (!Unlock(zone)) return zone.Key == "eastern_wilds" ? "击败森林中全部三种敌人" : "先进入古代遗迹缔结龙契";
        if (S.Fatigue >= 60) return "疲劳过高，请先休息";
        if (S.Actions < zone.Cost) return "行动不足，进入下周";
        if (zone.Key == "cavern" && NeedsAwakening) return $"行动 {zone.Cost}    带上英雄之刃唤醒龙纹";
        if (zone.Key == "eastern_wilds" && !HasScale) return $"行动 {zone.Cost}    6 级起可寻找龙鳞碎片";
        if (zone.Key == "dragon_shrine" && !Known("tear")) return $"行动 {zone.Cost}    14 级起可寻找女神之泪";
        return $"行动 {zone.Cost}    讨伐 {zone.Roster().Count(P.Defeated.Contains)} / {zone.Roster().Length}";
    }

    public string Guide
    {
        get
        {
            if (P.Endings.Count != 0) return "主线已完成。可在旅途手记中回看结局。";
            if (S.Level < 3) return $"在低语森林历练至 3 级    击败敌种 {Zone("woods").Roster().Count(P.Defeated.Contains)}/{Zone("woods").Roster().Length}";
            if (!Defeated("dark_mage")) return "进入暗影洞窟，追踪暗法师泽拉斯";
            if (S.Level < 5) return "在洞窟或东部荒野历练至 5 级，前往磐石镇";
            if (!Defeated("shadow_whelp")) return "前往磐石镇的北矿山道，寻找暗影幼龙";
            if (NeedsAwakening) return BladeEquipped ? "带英雄之刃重访暗影洞窟，唤醒剑上的龙纹" : "在武器铺买回英雄之刃，再去暗影洞窟";
            if (S.Level < 10) return S.Level < 7 ? "在北矿山道历练至 7 级" : "沿山麓古道前行，10 级前往辉石城";
            if (S.Level < 12) return "调查辉石平原，12 级前往古代遗迹";
            if (!Contact) return "进入辉石城外的古代遗迹，刻下龙之契印";
            if (S.Level == 14 && !Known("tear")) return "古代龙神殿可寻女神之泪，15 级前往王都";
            if (S.Level < 15) return "守护辉石城，15 级前往王都艾尔德兰";
            if (!Defeated("shadow_knight")) return "前往王都大道，与莫德雷德决斗";
            if (S.Level < 17) return "在王都大道历练至 17 级，潜入王都地下";
            if (!P.Entered.Contains("capital_underground")) return "潜入王都地下，查明暗影议会的阴谋";
            if (S.Level < 18) return "调查王都地下，18 级登上龙脊峰";
            if (!Defeated("void_voice")) return "登上龙脊峰，在封印前击败虚空之声";
            return "重返龙脊峰，直面暗影魔龙奈萨里奥";
        }
    }

    private bool Flag(string key) => S.Original is { } source && source.Meetings.Contains(key) || key switch
    {
        "woods_entered" => P.Entered.Contains("woods"),
        "cavern_entered" => P.Entered.Contains("cavern"),
        "met_elena" => MetElena,
        "elena_joined" => Joined("elena"),
        "met_edmond" => Relation("edmond").Affection > 0,
        "met_silas" => Relation("silas").Affection > 0,
        "wounded" => S.Health * 2 < MaxHealth,
        "defeated_shadow_whelp" => Defeated("shadow_whelp"),
        "defeated_mordred" => Defeated("shadow_knight") || G.MordredChallenge,
        "game_completed" => P.Endings.Count > 0,
        "allen_sacrificed" => Known("level_19"),
        "lilian_herb_quest" => Known("first_lilian"),
        "elsa_blessing" => Known("first_elsa"),
        "cecilia_song_heard" => Known("first_cecilia"),
        "met_mordred" => Known("level_7") || Known("mordred_intro"),
        "obtained_hero_blade" => P.HasBlade,
        "blade_awakened" => Known("awaken_blade"),
        "dragon_contract" => Contact,
        "edmond_sacrificed" => Known("level_14"),
        "met_merlin" => Known("travel_luminara"),
        "met_adrian" => Known("travel_capital"),
        "met_cassandra" => Known("level_16"),
        "shadow_council_exposed" => P.Entered.Contains("capital_underground"),
        "netharion_purified" => Purified,
        _ => throw new InvalidDataException($"Unknown town story condition {key}.")
    };

    public Note[] Notes => Town.Notes.Where(n => S.Level >= n.Level && n.Flags.All(Flag)).ToArray();

    public void ReadTown(string id)
    {
        if (S.Stage != Stage.Village) throw new InvalidOperationException("Not in a town.");
        P.Queue.Add(Notes.Single(n => n.Id == id).Id);
        PlayQueue(Stage.Village);
    }

    private void Schedule(string key)
    {
        if (!Known(key) && !P.Queue.Contains(key)) P.Queue.Add(key);
    }

    private void PlayQueue(Stage resume)
    {
        P.Resume = resume;
        S.Page = 0;
        if (P.Queue.Count > 0) S.Stage = Branch(CurrentScene) ? Stage.Crossroad : Stage.Story;
        else if (resume == Stage.Battle) StartBattle();
        else S.Stage = resume;
    }

    private void EndScene()
    {
        string id = CurrentScene;
        P.Queue.RemoveAt(0);
        if (!Known(id)) P.Read.Add(id);
        if (id is "elena" or "cave_elena") S.Stage = Stage.Answer;
        else PlayQueue(P.Resume);
    }

    public void Reply(int index)
    {
        if (S.Stage != Stage.Answer) throw new InvalidOperationException("No reply is pending.");
        P.Queue.Insert(0, index switch { 0 => "polite", 1 => "challenge", _ => throw new ArgumentOutOfRangeException(nameof(index)) });
        PlayQueue(Stage.Battle);
    }

    public void Decide(string choice)
    {
        if (S.Stage != Stage.Choice) throw new InvalidOperationException("Not at the rift.");
        var outcome = FateFor(choice);
        P.Ending = outcome.Key;
        P.Endings.Add(outcome.Key);
        RecordEvent($"抵达结局「{outcome.Title}」。");
        P.Queue.Add("end_" + outcome.Key);
        if (outcome.Key == "purification")
        {
            P.Queue.AddRange(["afterlight", "home", "evermore"]);
            P.Town = 0;
        }
        PlayQueue(Stage.Finale);
    }

    public void RevisitEnding()
    {
        if (S.Stage is not (Stage.Finale or Stage.Village) || P.Endings.Count == 0)
            throw new InvalidOperationException("Final decision has not been reached.");
        S.Stage = Stage.Choice;
    }

    public void ContinueAfterEnding()
    {
        if (S.Stage != Stage.Finale) throw new InvalidOperationException("Story not complete.");
        P.Town = 0;
        S.Stage = Stage.Village;
        Announce("旅途手记已记下这段传说。你可以继续探索，或重看裂隙前的抉择。");
    }

    private void Arrive(int index)
    {
        P.Town = index;
        if (index != 0) Schedule("travel_" + Town.Key);
    }
    public void Travel(int index)
    {
        if (S.Stage != Stage.Village || S.Level < Map.Towns[index].Level) throw new InvalidOperationException("Town locked.");
        Arrive(index);
        Announce($"你抵达了{Town.Name}。可以在旅途手记中查看当地见闻。");
        PlayQueue(Stage.Village);
    }

    public string WeaponName => BladeEquipped ? Map.Blade.Name : G.Weapon > 0 ? Map.Weapons[G.Weapon - 1].Name : Data.Hero.Unarmed;
    public int WeaponTier => BladeEquipped ? Map.Weapons.Length : G.Weapon;
    public string ArmorName => P.Armor == 0 ? Data.Hero.Unarmored : Map.Armor[P.Armor - 1].Name;
    public int WeaponBonus => WeaponTier == 0 ? 0 : Map.Weapons[WeaponTier - 1].Bonus;
    public int ArmorBonus => P.Armor == 0 ? 0 : Map.Armor[P.Armor - 1].Bonus;
    public int GearPrice(Equipment gear) => G.Bargain ? ShopPrice(gear.Price) * 9 / 10 : ShopPrice(gear.Price);

    public void BuyArmor(int tier)
    {
        if (S.Stage != Stage.Village || !ArmorStock.Contains(tier) ||
            Map.Armor[tier-1].Bonus <= ArmorBonus || S.Gold < GearPrice(Map.Armor[tier-1]))
            throw new InvalidOperationException("Cannot buy armor.");
        var armor = Map.Armor[tier-1];
        P.Armor = tier;
        S.Gold -= GearPrice(armor);
        G.Bargain = false;
        Announce($"换上{armor.Name}，防御 +{armor.Bonus}。");
    }

    public bool WeaponUpgrade(int tier) => Map.Weapons[tier-1].Bonus > WeaponBonus ||
        tier==Map.Weapons.Length && !BladeEquipped;

    public void BuyWeapon(int tier)
    {
        if (S.Stage != Stage.Village || !WeaponStock.Contains(tier) ||
            !WeaponUpgrade(tier) || S.Gold < GearPrice(Map.Weapons[tier-1]))
            throw new InvalidOperationException("Cannot buy weapon.");
        var weapon = Map.Weapons[tier-1];
        S.Gold -= GearPrice(weapon);
        G.Bargain = false;
        if (tier == Map.Weapons.Length)
        {
            P.HasBlade = true;
            L.LostBlade = false;
            G.Weapon = 0;
            Schedule("blade");
        }
        else
        {
            G.Weapon=tier;
            L.LostBlade=P.HasBlade;
        }
        Announce($"换上{weapon.Name}，攻击 +{weapon.Bonus}。");
        PlayQueue(Stage.Village);
    }

    public int[] PatrolRoster => Data.Foes.Select((foe, i) => (foe, i))
        .Where(m => m.foe.Key == "shadow_ranger" && S.Level >= 3 || m.foe.Key == "shadow_wolf_pup" && S.Level >= 4)
        .Select(m => m.i).ToArray();

    public void Depart(string id = "woods", bool patrol = false)
    {
        var zone = Zone(id);
        if (patrol && (id != "woods" || S.Level < 3 || !P.Entered.Contains(id)))
            throw new InvalidOperationException("Return to the woods at level 3 to patrol.");
        if (!CanGo(zone)) throw new InvalidOperationException($"Zone unavailable: {id}.");
        Arrive(zone.Town);
        P.Region = id;
        S.Actions -= zone.Cost;
        S.Visits++;
        RecordEvent($"前往{zone.Name}，消耗 {zone.Cost} 点行动力。");
        RestAndMood(5, -2);
        P.Effects = new CombatState();
        bool first = P.Entered.Add(id);
        if (id == "woods" && first && L.Cycle == 1)
        {
            S.Stage = Stage.Forest;
            return;
        }
        if (!MetElena && id == "woods" && Roll() < Data.ElenaChance) Schedule("elena");
        if (!MetElena && id == "cavern") Schedule("cave_elena");
        if (first && id != "woods" && (L.Cycle == 1 || id is not ("cavern" or "peak"))) Schedule("visit_" + id);
        Discover(id);
        if (patrol)
        {
            var patrolGroup = PatrolRoster;
            int roll = Draw(patrolGroup.Sum(i => Data.Foes[i].Weight));
            P.Formation.Add(roll < Data.Foes[patrolGroup[0]].Weight ? patrolGroup[0] : patrolGroup[1]);
        }
        else ChooseGroup();
        string enemy = Data.Foes[P.Formation[0]].Key;
        if (enemy == "shadow_knight") Schedule("mordred_intro");
        if (enemy == "netharion")
        {
            Temptation("final");
            Schedule("dragon_intro");
        }
        PlayQueue(Stage.Battle);
    }

    private void AfterVictory(Report report)
    {
        var key = Data.Foes[report.Monster].Key;
        if (key == "dark_mage") Schedule("zeras");
        if (key == "shadow_knight") Schedule("mordred_win");
        if (key is "wild_guardian" or "shadow_whelp" or "ancient_dragon_golem" or "memory_of_selvator" or "void_voice")
            Schedule("victory_" + key);
        if (P.Region == "woods" && Cleared(Area)) Schedule("forest_clear");
        ScheduleGrowth(report.NewLevel);
        if (key == "void_voice") Schedule("level_19");
        if (key == "netharion")
        {
            Schedule("dragon_win");
            Schedule("decision");
            PlayQueue(Stage.Choice);
        }
        else if (report.NewLevel == 2) S.Stage = Stage.Growth;
        else PlayQueue(Stage.Village);
    }

    private void ScheduleGrowth(int promoted)
    {
        if (promoted is >= 3 and <= 18 && promoted != 9) Schedule("level_" + promoted);
        if (promoted == 4) Schedule("blade");
        if (promoted == 3) Schedule("way_vow");
        if (promoted == 7) Schedule("way_warning");
        if (S.Level >= 9 && Defeated("shadow_whelp"))
        {
            Schedule("level_9");
            Schedule("way_village");
        }
    }
}
