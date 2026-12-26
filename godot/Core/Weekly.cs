using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public record WeekEvent(string Key, int Tier, int Weight, string[] Options);
public record Gazette(int Week, string Headline, string News, string EventKey, string Outcome, int Choice);

public sealed partial class Adventure
{
    public Gazette Bulletin => G.Weekly!;
    public WeekEvent? EventOfWeek => Bulletin.EventKey == "" ? null : Data.Guild.Events[Bulletin.EventKey];
    public Episode WeeklyStory => Data.Guild.Scenes["week_" + Bulletin.EventKey];
    public bool Choosing => S.Stage == Stage.Weekly && EventOfWeek is { Options.Length: 2 } && Bulletin.Choice == -1;
    public bool ThisWeek(string key) => G.Weekly?.EventKey == key;
    public double EventChance => .30 + Stat(4) * .002;
    private static int PoolAt(int week) => week <= 4 ? 1 : week <= 12 ? 2 : 3;
    private int EventTier => PoolAt(WeekNumber);
    private bool Available(WeekEvent item) => item.Tier == EventTier && item.Key switch
    {
        "dark_temptation" => !P.Endings.Contains("corruption"),
        "mordred_dream" => Flag("defeated_mordred"),
        "elena_warning" => MetElena,
        "merlin_scroll" => Flag("met_merlin"),
        "allens_letter" => Flag("allen_sacrificed"),
        "silver_wing_sighting" => Flag("elsa_blessing"),
        _ => true
    };

    private void ValidateWeek(string file)
    {
        if (G.Darkness is < 0 or > 150 || G.Blessings is < 0 or > 99 || G.Scrolls < 0 ||
            S.Stage == Stage.Weekly && G.Weekly == null)
            throw new InvalidDataException($"Invalid weekly state in {file}.");

        if (G.Weekly is { } week)
        {
            if (week.Week != S.Week || S.Week == 0 || week.Headline.Length == 0 || week.News.Length == 0 ||
                week.EventKey != "" && !Data.Guild.Events.ContainsKey(week.EventKey))
                throw new InvalidDataException($"Invalid week report in {file}.");
            var item = EventOfWeek;
            if (item == null ? week.Choice != -1 || week.Outcome != "" :
                // Existing v3/v4 reports at elapsed week 4 or 12 used the preceding pool.
                // Preserve that exact draw until the player leaves the week.
                (item.Tier != EventTier && item.Tier != PoolAt(week.Week)) || week.Choice < -1 || week.Choice >= item.Options.Length ||
                (week.Outcome.Length == 0) != Choosing ||
                item.Options.Length == 2 && week.Choice == -1 && S.Stage != Stage.Weekly ||
                S.Stage != Stage.Weekly && !Known("week_" + item.Key))
                throw new InvalidDataException($"Invalid weekly choice in {file}.");
        }
    }

    // A separate saved stream keeps the week's draw independent of enemy intent and loot.
    private double EventRoll()
    {
        G.EventSeed = NextSeed(G.EventSeed);
        return G.EventSeed / 4294967296d;
    }

    private string PickEvent()
    {
        if (EventRoll() >= EventChance) return "";
        var pool = Data.Guild.Events.Values.Where(Available).ToArray();
        int ticket = (int)(EventRoll() * pool.Sum(e => e.Weight));
        foreach (var e in pool)
        {
            ticket -= e.Weight;
            if (ticket < 0) return e.Key;
        }
        throw new InvalidDataException($"No weekly event for week {WeekNumber}.");
    }

    private void BeginWeek()
    {
        string key = PickEvent();
        string result = key != "" && Data.Guild.Events[key].Options.Length == 0 ? ApplyEvent(key) : "";
        var rules = Data.Schedule;
        RestAndMood(-rules.FatigueDecay, Math.Clamp(rules.Neutral-S.Mood, -rules.MoodRegression, rules.MoodRegression));
        RefreshWeek();
        var dates = Occasions(S.Week);
        string title = dates.Length == 0 ? $"第 {WeekNumber} 周小结" : string.Join(" · ", dates.Select(e => e.Name));
        var notes = dates.Where(e => e.Description != "" && !(e.Key == "birthday" && Flag("allen_sacrificed")))
            .Select(e => e.Description).Append(S.Message);
        G.Weekly = new Gazette(S.Week, title, string.Join("\n", notes), key, result, -1);
        S.Stage = Stage.Weekly;
    }

    private string ApplyEvent(string key)
    {
        string StatGain(int index, int amount) => $"{StatNames[index]} +{AddStat(index,amount):0.##}";
        switch (key)
        {
            case "elder_training": return StatGain(0,3);
            case "hidden_chest":
                S.Gold += 30;
                return "金币 +30";
            case "boar_ambush":
                RestAndMood(5,-10);
                return "心情 -10，疲劳 +5";
            case "villager_gift":
                int bottles = Math.Min(Data.PotionLimit - S.Potions, 2);
                S.Potions += bottles;
                return bottles > 0 ? $"获得 {bottles} 瓶{Data.Schedule.PotionName}" : "药水已满，无法再携带。";
            case "strange_dream": return StatGain(1,2);
            case "forest_song": return StatGain(5,2);
            case "mysterious_traveler": return "东部荒野的线索已收入手记。击败低语森林全部三种敌人后，4 级可以前往。";
            case "shadow_surge": return "本周敌人攻击提高 20%，胜利经验与金币增加 50%。";
            case "rainy_week": return "本周战斗课、力量和敏捷训练的属性收益降低 30%。";
            case "oldethan_story": return $"{StatGain(5,1)}，{StatGain(3,1)}";
            case "cecilia_song":
                RestAndMood(0,15);
                return "心情 +15，上限 100";
            case "market_discount": return "本周装备、药水和住宿八折。可与魅力、议价折扣叠加。";
            case "forest_clearing":
                RestAndMood(-8,0);
                return $"疲劳 -8，生命恢复 {Heal(5)} 点";
            case "dark_temptation":
                G.Darkness = Math.Min(150, G.Darkness + 8);
                return $"黑暗值增至 {G.Darkness}。";
            case "volcano_eruption": return "本周龙脊峰敌人攻击提高 50%，胜利经验与金币翻倍。";
            case "mordred_dream": return $"{StatGain(5,2)}。到磐石镇，意志达到 40 可询问莫德雷德的暗影纹路。";
            case "elena_warning": return $"{StatGain(3,1)}，艾琳娜的预感已收入手记。";
            case "merlin_scroll":
                G.Scrolls++;
                return $"{StatGain(3,3)}，古卷 +1";
            case "allens_letter":
                RestAndMood(0,5);
                return $"{StatGain(5,3)}，心情 +5";
            case "silver_wing_sighting":
                G.Blessings = Math.Min(99, G.Blessings + 5);
                return $"女神祝福增至 {G.Blessings} 层。有祝福时主角攻击提高 10%。";
            default: throw new InvalidDataException($"No effect for event {key}.");
        }
    }

    public string ChoiceReason(int index)
    {
        if (!Choosing || index is < 0 or > 1) return "当前没有可选的回应";
        return ThisWeek("villager_panic") && index == 0 && Stat(4) < 35 ? "安抚村民需要魅力 35" : "";
    }

    public void ChooseWeek(int index)
    {
        string reason = ChoiceReason(index);
        if (reason != "") throw new InvalidOperationException(reason);
        string result;
        switch (Bulletin.EventKey, index)
        {
            case ("hans_ore",0):
                var bond = Relation("hans");
                int gain = Math.Min(3, 200 - bond.Affection);
                bond.Affection += gain;
                result = $"力量 +{AddStat(0,2):0.##}，{Data.Guild.Residents.Single(n=>n.Key=="hans").Name}好感 +{gain}";
                break;
            case ("wandering_knight",0):
                G.ElenaRumor = true;
                result = $"魅力 +{AddStat(4,2):0.##}，得知艾琳娜的传闻。";
                break;
            case ("villager_panic",0):
                RestAndMood(0,10);
                result = $"魅力 +{AddStat(4,2):0.##}，心情 +10。村民们渐渐平静下来。";
                break;
            case ("villager_panic",1):
                RestAndMood(0,-5);
                result = "心情 -5";
                break;
            case ("hans_ore" or "wandering_knight",1):
                result = "你没有介入。";
                break;
            default: throw new InvalidDataException($"Unknown choice {Bulletin.EventKey}/{index}.");
        }
        G.Weekly = Bulletin with { Choice = index, Outcome = result };
    }

    public void LeaveWeek()
    {
        if (S.Stage != Stage.Weekly || Choosing) throw new InvalidOperationException("The week has not been resolved.");
        if (EventOfWeek is { } item)
        {
            string key = "week_" + item.Key;
            if (!Known(key)) P.Read.Add(key);
            Announce($"{WeeklyStory.Title} · {Bulletin.Outcome}");
            if (item.Key == "hans_ore" && Bulletin.Choice == 0) ScheduleBond("hans");
        }
        if (!Data.CustomMain && WeekNumber == 10) Temptation("first");
        if (!Data.CustomMain && WeekNumber == 16) Temptation("second");
        PlayQueue(Stage.Village);
    }

    public double CourseFactor(string key) => TrainingFactor *
        (ThisWeek("rainy_week") && key is "combat" or "strength" or "agility" or "power" or "speed" ? .7 : 1);

    public double CharmDiscount => Math.Min(.30, Stat(4) * .003);
    private int ShopPrice(int price)
    {
        int cost = (int)(price * (1 - CharmDiscount));
        return ThisWeek("market_discount") ? cost * 8 / 10 : cost;
    }
    public int PotionPrice => ShopPrice(Data.PotionCost);
    public int InnPrice => ShopPrice(Math.Min(Data.InnCost + S.Level * Data.InnStep, Data.InnCap));
    private bool Volcano => ThisWeek("volcano_eruption") && Area.Key == "peak";
    private int FoePower(int attack) => attack * (Volcano ? 150 : ThisWeek("shadow_surge") ? 120 : 100) / 100;
    private int Spoils(int reward) => reward * (Volcano ? 200 : ThisWeek("shadow_surge") ? 150 : 100) / 100;
}
