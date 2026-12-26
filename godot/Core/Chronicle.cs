using System;
using System.Collections.Generic;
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
        if (episode.Art=="Encounter") return episode with { Art=Area.Art };
        return key is "polite" or "challenge" ? episode with { Art = Meeting.Art } : episode;
    }
    public Ending Ending => Data.Endings.Single(e => e.Key == P.Ending);
    public bool MetElena => Known("elena") || Known("cave_elena") || P.Story.Flags.Contains("met_elena");
    public Episode Meeting => Map.Scenes[Known("cave_elena") ? "cave_elena" : "elena"];
    public bool Contact => L.Contract;
    public bool NeedsAwakening => !Data.CustomMain && S.Level >= 8 && !Contact && !Known("awaken_blade");
    public bool Purified => P.Endings.Contains("purification");
    public bool HasMedallion => Known("home") || P.Story.Flags.Contains("item_hero_medallion");
    public bool DefeatedHere(Region zone,int index) => Data.SharedFoes.Contains(index)
        ? P.RegionalWins.TryGetValue(zone.Key,out var wins) && wins.Contains(index)
        : P.Defeated.Contains(index);

    internal void RecordVictory(Region zone,int index)
    {
        P.Defeated.Add(index);
        if (Data.SharedFoes.Contains(index) && P.Entered.Contains(zone.Key) && zone.Roster().Contains(index))
        {
            if (!P.RegionalWins.TryGetValue(zone.Key,out var wins)) P.RegionalWins.Add(zone.Key,wins=[]);
            wins.Add(index);
        }
    }

    public int HuntCount(Region zone) => zone.Roster().Count(index => DefeatedHere(zone,index));
    public bool Cleared(Region zone) => zone.Roster().All(index => DefeatedHere(zone,index));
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
        foreach (int level in Enumerable.Range(20,Math.Max(0, Math.Min(99,S.Level)-19)))
        {
            string id = "level_"+level;
            if (!Known(id) && Map.Scenes.TryGetValue(id,out var entry)) yield return entry;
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
        "quest_cavern_deeper" => HuntCount(Zone("cavern")) != 0,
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
        bool ValidEnding(string id) => Data.Endings.Any(e => e.Key == id);
        bool StoryExists(string id) => id != null && (Map.Scenes.ContainsKey(id) || Data.Guild.Scenes.ContainsKey(id));
        foreach (var (region,kills) in p.RegionalWins)
            if (!RegionExists(region) || !p.Entered.Contains(region) || kills is not { Count:>0 } ||
                !kills.IsSubsetOf(Data.SharedFoes) || !kills.IsSubsetOf(p.Defeated) || !kills.IsSubsetOf(Zone(region).Roster()))
                throw new InvalidDataException($"Invalid wins for {region} in {file}.");
        if (!p.Defeated.All(ValidIndex) || !p.Read.All(StoryExists) || !p.Queue.All(Queued) ||
            p.Queue.Skip(S.Stage==Stage.Story ? 1 : 0).Any(Data.Extra.Graphs.ContainsKey) ||
            S.Stage is Stage.Story or Stage.Crossroad && p.Queue.Count>0 && !StoryExists(p.Queue[0]))
            throw new InvalidDataException($"Unknown encounter or story reference in {file}.");
        bool EarnedScene(string id)
        {
            if (Data.Extra.Hooks.TryGetValue(id,out var hook))
                return hook.Trigger.StartsWith("level_up|",StringComparison.Ordinal) &&
                    int.Parse(hook.Trigger.AsSpan(9),System.Globalization.CultureInfo.InvariantCulture)<S.Level;
            if (id.StartsWith("gate|",StringComparison.Ordinal)) id=Data.Extra.Interludes[id].TrueScene;
            return id == "blade" && p.HasBlade ||
                id == "way_vow" && S.Level > 3 || id == "way_warning" && S.Level > 7 ||
                id == "way_village" && S.Level >= 9 && Defeated("shadow_whelp") ||
                id.StartsWith("level_",StringComparison.Ordinal) && int.TryParse(id.AsSpan(6),out int level) && level<S.Level ||
                id.StartsWith("level_up|",StringComparison.Ordinal) && int.TryParse(id.AsSpan(9),out int raised) && raised<S.Level;
        }
        bool earnedScenes = S.Stage == Stage.Report && S.Report is { Outcome: Outcome.Victory, NewLevel: > 0 } &&
            p.Queue.All(EarnedScene);
        if (p.Town < 0 || p.Town >= Map.Towns.Length || p.Armor < 0 || p.Armor > Map.Armor.Length ||
            !RegionExists(p.Region) || !p.Entered.All(RegionExists) ||
            p.Read.Count != p.Read.Distinct().Count() || !p.Formation.All(ValidIndex) ||
            !p.Effects.Fallen.All(ValidIndex) || p.Effects.Phase < 1 || p.Effects.Phase > (p.Effects.Boss==null ? 3 : 6) ||
            p.Attempts.Any(q => !RegionExists(q.Key) || q.Value < 0) ||
            p.Effects.TotalRounds < 0 || p.Effects.Frenzy is < 0 or > 5 ||
            (p.Effects.SpentArts & ~LimitedArts) != 0 ||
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

    // Keep the saved town and region indices stable when a mod reorders the map.
    public int[] TownOrder => Enumerable.Range(0,Map.Towns.Length).OrderBy(i => TownInfo(i).Order).ToArray();
    public TownDetail TownInfo(int index) => Data.Extra.TownDetails[Map.Towns[index].Key];
    public bool CanTravel(int index)
    {
        string flag = TownInfo(index).Flag;
        return S.Level >= Map.Towns[index].Level || flag != "" && Flag(flag);
    }

    public bool Unlock(Region zone) => CanTravel(zone.Town) && S.Level >= zone.Level &&
        (Data.CustomMain || zone.Key != "dream_realm" || Dreamt) && (!Data.Extra.Doors.TryGetValue(zone.Key,out var door) ||
        door.Flag == "" || Flag(door.Flag));

    public string Risk(Region zone) => (S.Level-zone.Level) switch
    {
        < 1 => "危险", < 3 => "挑战", _ => "轻松"
    };

    public bool CanGo(Region zone) => S.Stage == Stage.Village && Unlock(zone) &&
        S.Actions >= zone.Cost && Patience >= TravelPatience(zone) && S.Gold >= TravelFee(zone) && S.Fatigue < 60 &&
        GateReason("act_explore_" + zone.Key) == "";

    public string TravelNote(Region zone)
    {
        if (!CanTravel(zone.Town)) return $"{Map.Towns[zone.Town].Name}尚未开放";
        if (S.Level < zone.Level) return $"等级 {zone.Level} 开放";
        if (!Data.CustomMain && zone.Key == "dream_realm" && !Dreamt) return "先在旅店入梦";
        if (zone.Key == "dragon_shrine" && NeedsAwakening) return "先到暗影洞窟唤醒英雄之刃";
        if (!Unlock(zone)) return Data.Extra.Doors[zone.Key].Message;
        if (S.Fatigue >= 60) return "疲劳过高，请先休息";
        string gate = GateReason("act_explore_" + zone.Key);
        if (gate != "") return gate;
        if (S.Gold < TravelFee(zone)) return $"需 {TravelFee(zone)} 金路费";
        if (Patience < TravelPatience(zone)) return $"耐心需 {TravelPatience(zone)} 点";
        if (S.Actions < zone.Cost) return "行动不足，进入下周";
        if (Data.Extra.Expeditions.ContainsKey(zone.Key)) return JourneyCost(zone);
        if (zone.Key == "cavern" && NeedsAwakening) return $"行动 {zone.Cost}    带上英雄之刃唤醒龙纹";
        if (!Data.CustomMain && zone.Key == "eastern_wilds" && !HasScale) return $"行动 {zone.Cost}    6 级起可寻找龙鳞碎片";
        if (!Data.CustomMain && zone.Key == "dragon_shrine" && !Known("tear")) return $"行动 {zone.Cost}    14 级起可寻找女神之泪";
        return $"行动 {zone.Cost}    讨伐 {HuntCount(zone)} / {zone.Roster().Length}";
    }

    public string Guide
    {
        get
        {
            if (P.Endings.Count != 0) return "主线已完成。可在旅途手记中回看结局。";
            if (TrackingStoryQuest(LatestLead))
                return Map.Quests.Concat(Data.Extra.Requests).Single(q=>q.Key==P.Story.Quest).Brief;
            if (Data.CustomMain) return Data.CampaignTitle;
            if (S.Level < 3) return $"在低语森林历练至 3 级    击败敌种 {HuntCount(Zone("woods"))}/{Zone("woods").Roster().Length}";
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

    private bool Visited(string key) => Data.CustomMain
        ? P.Story.Graph is { Towns: { } visited } && visited.Contains(key) : Known("travel_"+key);

    private static readonly System.Collections.Generic.Dictionary<string, Func<Adventure,bool>> FlagRules = new()
    {
        ["boulder_town_unlocked"] = a => a.Visited("boulder"),
        ["luminara_city_unlocked"] = a => a.Visited("luminara"),
        ["capital_unlocked"] = a => a.Visited("capital"),
        ["met_elena"] = a => a.MetElena,
        ["met_edmond"] = a => a.Relation("edmond").Affection > 0,
        ["met_silas"] = a => a.Relation("silas").Affection > 0,
        ["wounded"] = a => a.S.Health * 2 < a.MaxHealth,
        ["defeated_shadow_whelp"] = a => a.Defeated("shadow_whelp"),
        ["defeated_mordred"] = a => a.Defeated("shadow_knight") || a.G.MordredChallenge,
        ["game_completed"] = a => a.P.Endings.Count > 0,
        ["allen_sacrificed"] = a => a.Known("level_19"),
        ["lilian_herb_quest"] = a => a.Known("first_lilian"),
        ["elsa_blessing"] = a => a.Known("first_elsa"),
        ["cecilia_song_heard"] = a => a.Known("first_cecilia"),
        ["met_mordred"] = a => a.Known("level_7") || a.Known("mordred_intro"),
        ["obtained_hero_blade"] = a => a.P.HasBlade,
        ["blade_awakened"] = a => a.Known("awaken_blade"),
        ["dragon_contract"] = a => a.Contact,
        ["edmond_sacrificed"] = a => a.Known("level_14"),
        ["met_merlin"] = a => a.Visited("luminara"),
        ["met_adrian"] = a => a.Visited("capital"),
        ["met_cassandra"] = a => a.Known("level_16"),
        ["shadow_council_exposed"] = a => a.P.Entered.Contains("capital_underground"),
        ["netharion_purified"] = a => a.Purified,
        ["forest_entered"] = a => a.P.Entered.Contains("woods"),
        ["forest_clear"] = a => a.Cleared(a.Zone("woods")),
        ["forest_cleared"] = a => a.Cleared(a.Zone("woods")),
        ["forest_cleared_narrative"] = a => a.Known("forest_clear"),
        ["intro_shown"] = a => a.S.Stage != Stage.Opening,
        ["reached_level_2"] = a => a.S.Level >= 2,
        ["reached_level_3"] = a => a.S.Level >= 3,
        ["reached_level_4"] = a => a.S.Level >= 4,
        ["reached_level_5"] = a => a.S.Level >= 5,
        ["learned_origin"] = a => a.HasMedallion,
        ["defeated_zeras"] = a => a.Defeated("dark_mage"),
        ["dragon_defeated"] = a => a.Defeated("netharion"),
        ["boss_defeated"] = a => a.Defeated("netharion"),
        ["dream_of_dragon"] = a => a.Known("dream_dragon"),
        ["dream_of_goddess"] = a => a.Known("dream_goddess"),
        ["oldethan_prophecy"] = a => a.Known("first_oldethan"),
        ["shadow_memory_witnessed"] = a => a.Defeated("memory_of_selvator"),
        ["dragon_scale_collected"] = a => a.HasScale,
        ["goddess_tear_obtained"] = a => a.Known("tear"),
        ["ancient_text_read"] = a => a.L.Fragments>0,
        ["focus_sword"] = a => a.L.Choices.TryGetValue("way_vow",out int v) && v==0,
        ["focus_scholar"] = a => a.Accepted("way_vow"),
        ["trusted_mordred"] = a => a.L.Choices.TryGetValue("way_warning",out int v) && v==0,
        ["saved_village"] = a => a.L.Choices.TryGetValue("way_village",out int v) && v==0,
        ["pursued_dragon"] = a => a.Accepted("way_village"),
        ["corruption_1"] = a => a.Tainted("way_first"),
        ["corruption_2"] = a => a.Tainted("way_second"),
        ["corruption_final"] = a => a.Tainted("way_final"),
        ["final_purify"] = a => a.P.Ending=="purification",
        ["final_destroy"] = a => a.P.Ending=="sacrifice",
        ["final_absorb"] = a => a.P.Ending=="corruption"
    };

    internal bool Flag(string key) => S.Original is { } source && source.Meetings.Contains(key) || Data.Conditions[key](this);

    public Note[] Notes
    {
        get
        {
            var eligible = Town.Notes.Where(n => S.Level >= n.Level && n.Flags.All(Flag));
            if (!Data.CustomMain && Flag("game_completed")) eligible = eligible.Prepend(new Note("outro_"+Town.Key,1,[]));
            return eligible.ToArray();
        }
    }

    public void ReadTown(string id)
    {
        if (S.Stage != Stage.Village) throw new InvalidOperationException("Not in a town.");
        P.Queue.Add(Notes.Single(n => n.Id == id).Id);
        PlayQueue(Stage.Village);
    }

    private void Schedule(string key)
    {
        string gate="gate|"+key;
        string next=Data.Extra.Interludes.ContainsKey(gate) ? gate : key;
        if (!Known(key) && !P.Queue.Contains(next)) P.Queue.Add(next);
    }

    private void PlayQueue(Stage resume)
    {
        P.Resume = resume;
        S.Page = 0;
        if (AdvanceGraph()) return;
        if (P.Queue.Count > 0)
        {
            S.Stage = Branch(CurrentScene) ? Stage.Crossroad : Stage.Story;
            if (!Data.Extra.Graphs.ContainsKey(CurrentScene))
                Dispatch("onStoryNode",CurrentScene,S.Stage==Stage.Crossroad ? "branch" : "dialogue");
        }
        else if (resume == Stage.Battle) StartBattle();
        else S.Stage = resume;
    }

    private void EndScene(string choice="")
    {
        string id = CurrentScene;
        P.Queue.RemoveAt(0);
        if (!Known(id)) P.Read.Add(id);
        if (Data.Extra.Graphs.TryGetValue(id,out var step))
        {
            string next=step.Type=="branch" ? choice : step.Next;
            if (next.Length>0) P.Queue.Insert(0,next);
            else Script.DefeatedEnemy="";
        }
        else if (Data.CustomMain && id=="end_"+P.Ending)
        {
            // Replaying the last page is read-only: no story hook, reward or signal.
            S.Stage=Stage.Finale;
            return;
        }
        else AfterScene(id);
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

    private void ShowConclusion()
    {
        P.Queue.Add("end_"+P.Ending);
        P.Resume=Stage.Finale;
        S.Page=0;
        S.Stage=Stage.Story;
    }

    public void RevisitEnding()
    {
        if (S.Stage is not (Stage.Finale or Stage.Village) || P.Endings.Count == 0)
            throw new InvalidOperationException("Final decision has not been reached.");
        if (Data.CustomMain) ShowConclusion();
        else S.Stage = Stage.Choice;
    }

    public void ContinueAfterEnding()
    {
        if (S.Stage != Stage.Finale) throw new InvalidOperationException("Story not complete.");
        P.Town = 0;
        S.Stage = Stage.Village;
        Announce(Data.CustomMain ? "旅途手记已记下这段传说。你可以继续探索，或重温结局。" :
            "旅途手记已记下这段传说。你可以继续探索，或重看裂隙前的抉择。");
    }

    private void Arrive(int index)
    {
        P.Town = index;
        if (Data.CustomMain && index is >0 and <4)
            (Script.Towns ??= []).Add(Town.Key);
        else if (index != 0) Schedule("travel_" + Town.Key);
    }
    public void Travel(int index)
    {
        if (S.Stage != Stage.Village || !CanTravel(index)) throw new InvalidOperationException("Town locked.");
        Arrive(index);
        TriggerGraph("town_enter|"+Town.Key);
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
        int price=GearPrice(armor);
        S.Gold -= price;
        G.Bargain = false;
        Announce($"换上{armor.Name}，防御 +{armor.Bonus}。");
        Dispatch("onItemBuy",item:armor.Id,price:price);
        TriggerGraph("item_purchased|"+armor.Id);
        PlayQueue(Stage.Village);
    }

    public bool WeaponUpgrade(int tier) => Map.Weapons[tier-1].Bonus > WeaponBonus ||
        tier==Map.Weapons.Length && !BladeEquipped;

    public void BuyWeapon(int tier)
    {
        if (S.Stage != Stage.Village || !WeaponStock.Contains(tier) ||
            !WeaponUpgrade(tier) || S.Gold < GearPrice(Map.Weapons[tier-1]))
            throw new InvalidOperationException("Cannot buy weapon.");
        var weapon = Map.Weapons[tier-1];
        int price=GearPrice(weapon);
        S.Gold -= price;
        G.Bargain = false;
        EquipWeapon(tier);
        Dispatch("onItemBuy",item:weapon.Id,price:price);
        TriggerGraph("item_purchased|"+weapon.Id);
        Announce($"换上{weapon.Name}，攻击 +{weapon.Bonus}。");
        PlayQueue(Stage.Village);
    }

    private void EquipWeapon(int tier)
    {
        WearWeapon(tier);
        if (!Data.CustomMain && ShouldTrigger("blade","item_purchased|" + Map.Weapons[tier-1].Id)) Schedule("blade");
    }

    private void WearWeapon(int tier)
    {
        if (tier == Map.Weapons.Length)
        {
            P.HasBlade = true;
            L.LostBlade = false;
            G.Weapon = 0;
        }
        else
        {
            G.Weapon=tier;
            L.LostBlade=P.HasBlade;
        }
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
        G.Patience -= TravelPatience(zone);
        S.Visits++;
        if (Data.Extra.Expeditions.TryGetValue(id,out var plan))
        {
            S.Gold -= plan.Fee;
            RecordEvent($"{plan.Name}，消耗{JourneyCost(zone)}。");
            RestAndMood(plan.Fatigue,plan.Mood);
        }
        else
        {
            RecordEvent($"前往{zone.Name}，消耗 {zone.Cost} 点行动力。");
            RestAndMood(5, -2);
        }
        P.Effects = new CombatState();
        bool first = P.Entered.Add(id);
        if (!Data.CustomMain && id == "woods" && first && L.Cycle == 1)
        {
            S.Stage = Stage.Forest;
            Dispatch("onStoryNode","Forest","cutscene");
            return;
        }
        ZoneStories(id,first);
        if (!Data.CustomMain)
        {
            MeetElena(id, first);
            if (first && id != "woods" && (L.Cycle == 1 || id is not ("cavern" or "peak"))) Schedule("visit_" + id);
            Discover(id);
        }
        if (patrol)
        {
            var patrolGroup = PatrolRoster;
            int roll = Draw(patrolGroup.Sum(i => Data.Foes[i].Weight));
            P.Formation.Add(roll < Data.Foes[patrolGroup[0]].Weight ? patrolGroup[0] : patrolGroup[1]);
        }
        else ChooseGroup();
        string enemy = Data.Foes[P.Formation[0]].Key;
        EncounterStories();
        if (!Data.CustomMain && enemy == "shadow_knight") Schedule("mordred_intro");
        if (!Data.CustomMain && enemy == "netharion")
        {
            Temptation("final");
            Schedule("dragon_intro");
        }
        PlayQueue(Stage.Battle);
    }

    private void ZoneStories(string zone,bool first)
    {
        string when="zone_enter|"+zone;
        TriggerGraph(when);
        TriggerGraph(when+(first ? "|first" : "|repeat"));
    }

    private void EncounterStories()
    {
        TriggerInterlude("enemy_encounter|"+Data.Foes[P.Formation[0]].Key);
    }

    private void QueueVictories()
    {
        // Multiple promotions can already be waiting in the saved battle report.
        // Resolve kill events first, as in battle_settlement.js.
        var queue=new List<string>();
        // A scripted duel does not itself generate a map encounter.
        if (P.Story.Graph?.Fight is null)
            foreach (int index in Effects.Fallen.Distinct())
                if (Data.Triggers.TryGetValue("enemy_encounter|"+Chapter.EncounterKey(Data.Foes[index].Key),out var stories))
                    queue.AddRange(stories.Where(Armed));
        foreach (int index in Effects.Fallen)
        {
            string when="enemy_defeated|"+Data.Foes[index].Key;
            if (Data.Extra.Interludes.ContainsKey(when)) queue.Add(when);
            if (Data.Triggers.TryGetValue("enemy_defeated|"+Chapter.EncounterKey(Data.Foes[index].Key),out var hooks)) queue.AddRange(hooks.Where(Armed));
        }
        P.Queue.InsertRange(0,queue);
    }

    private void AfterVictory(Report report)
    {
        QueueVictories();
        if (Data.CustomMain)
        {
            ScheduleGrowth(report.NewLevel);
            PlayQueue(Stage.Village);
            return;
        }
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
        else CompleteGrowth(report.NewLevel);
    }

    private void CompleteGrowth(int promoted)
    {
        if (promoted==2 && !Map.Scenes.ContainsKey("level_2"))
        {
            S.Stage=Stage.Growth;
            Dispatch("onStoryNode","Growth","dialogue");
        }
        else PlayQueue(Stage.Village);
    }

    private void ScheduleGrowth(int promoted)
    {
        if (Data.CustomMain)
        {
            if (promoted>0) TriggerGraph("level_up|"+promoted);
            return;
        }
        if (promoted==2 && Map.Scenes.ContainsKey("level_2")) Schedule("level_2");
        if (promoted>0) TriggerGraph("level_up|"+promoted);
        if (promoted>=6) TriggerInterlude("level_up|"+promoted);
        if (promoted is >= 3 and <= 18 && promoted != 9) Schedule("level_" + promoted);
        if (promoted >= 20 && Map.Scenes.ContainsKey("level_"+promoted)) Schedule("level_"+promoted);
        if (promoted == 4 && !Data.Extra.Scenarios["blade"].Custom) Schedule("blade");
        if (promoted == 3) Schedule("way_vow");
        if (promoted == 7) Schedule("way_warning");
        if (S.Level >= 9 && Defeated("shadow_whelp"))
        {
            Schedule("level_9");
            Schedule("way_village");
        }
    }
}
