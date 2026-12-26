using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed class Legacy
{
    public required Guid Run { get; init; }
    public required uint Seed { get; set; }
    public bool Classic { get; init; }
    public HashSet<string> Collected { get; set; } = [];
    public DragonState Dragon { get; set; } = new();
    public string Honor { get; set; } = "";
    public List<string> Events { get; set; } = [];
    public List<string> Turns { get; set; } = [];
    public string Forecast { get; set; } = "";
    public int Cycle { get; set; } = 1;
    public int Kills { get; set; }
    public int Criticals { get; set; }
    public int BestStreak { get; set; }
    public bool Survived { get; set; }
    public bool WillSaved { get; set; }
    public int Fragments { get; set; }
    public bool UsedTear { get; set; }
    public bool Contract { get; set; }
    public bool LostBlade { get; set; }
    public Dictionary<string, int> Choices { get; set; } = [];
    public HashSet<string> Cleansed { get; set; } = [];
}

public record RouteOption(string Label, string Note);
public record Relic(string Name, string Status, string Hint, bool Found);

public sealed partial class Adventure
{
    public Legacy L => S.Legacy;
    private static bool Branch(string key) => key.StartsWith("way_", StringComparison.Ordinal);
    private static readonly string[] Temptations = ["way_first", "way_second", "way_final"];

    private void ValidateLegacy(string file)
    {
        ValidateDragon(file);
        if (L.Collected.Any(k => !Data.Prizes.Any(p => p.Key == k && p.Kind != "title")) ||
            L.Honor != "" && !Data.Prizes.Any(p => p.Key == L.Honor && p.Kind == "title") ||
            L.Events.Count > EventLimit || L.Events.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 600) ||
            S.Stage == Stage.Battle && L.Turns.Count > Effects.TotalRounds ||
            L.Turns.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 512) || L.Forecast.Length > 96 ||
            L.Run == Guid.Empty || L.Cycle < 1 || L.Kills < S.Wins || L.Criticals < 0 || L.BestStreak < L.Criticals ||
            S.Stage != Stage.Battle && (L.Criticals != 0 || L.WillSaved) || L.Fragments is < 0 or > 5 ||
            L.Contract && (!P.Entered.Contains("luminara_ruins") || !P.HasBlade || S.Level < 11) ||
            L.LostBlade && !P.HasBlade || L.UsedTear && !Known("tear") || !L.UsedTear && L.Cleansed.Count > 0 ||
            L.Cleansed.Any(k => !Temptations.Contains(k) || !Accepted(k)) ||
            L.Choices.Any(x => !Branch(x.Key) || !Known(x.Key) || x.Value < 0 || x.Value >= OptionsFor(x.Key).Length) ||
            P.Read.Any(k => Branch(k) && !L.Choices.ContainsKey(k)) ||
            S.Stage is Stage.Story or Stage.Crossroad && Branch(CurrentScene) != (S.Stage == Stage.Crossroad) ||
            P.Queue.Any(k => Branch(k) && Known(k) && k != "way_vow"))
            throw new InvalidDataException($"Invalid decisions or battle history in {file}.");
    }

    private double DiscoveryRoll()
    {
        L.Seed = NextSeed(L.Seed);
        return L.Seed / 4294967296d;
    }

    public Adventure NewPlus(uint seed)
    {
        if (S.Stage != Stage.Finale) throw new InvalidOperationException("Finish this journey before starting another cycle.");
        var next = NewRun(Data, seed, L.Classic,checked(L.Cycle+1));
        if (Data.CustomMain) return next;
        next.Schedule("new_plus");
        next.PlayQueue(Stage.Village);
        return next;
    }

    private void InnDream()
    {
        TriggerGraph("inn_rest");
        if (Data.CustomMain) { PlayQueue(Stage.Village); return; }
        if (ShouldTrigger("dream","inn_rest")) Schedule("dream");
        else if (Contact && !Known("dream_dragon")) Schedule("dream_dragon");
        else if (HasTear && !Known("dream_goddess")) Schedule("dream_goddess");
        else if (S.Level >= 4 && !Known("dream_call") && DiscoveryRoll() < .35) Schedule("dream_call");
        else if (P.Entered.Count > 0) Schedule("dream_rest");
        PlayQueue(Stage.Village);
    }

    private bool Dreamt => Known("dream") || Known("dream_call") || Known("dream_dragon") || Known("dream_goddess");
    public string DreamReason
    {
        get
        {
            var zone = Zone("dream_realm");
            return CanGo(zone) ? "" : TravelNote(zone);
        }
    }
    public bool HasScale => Known("scale") || Known("mine_scale");
    public bool HasTear => Known("tear") && !L.UsedTear;
    public bool BladeEquipped => P.HasBlade && !L.LostBlade;

    private void Discover(string area)
    {
        if (!HasScale && (area == "eastern_wilds" && S.Level >= 6 ||
            area == "boulder_mines" && S.Level >= 7 && DiscoveryRoll() < .30))
            Schedule(area == "eastern_wilds" ? "scale" : "mine_scale");
        if (area == "dragon_shrine" && S.Level >= 14) Schedule("tear");
        if (area == "cavern" && S.Level >= 8 && BladeEquipped) Schedule("awaken_blade");
        if (area == "luminara_ruins" && Known("awaken_blade") && !Contact && S.Level >= 11)
        {
            L.Contract = true;
            Schedule("contract");
        }
        if (area == "capital_underground") Temptation("final");
        bool found = area switch
        {
            "cavern" => S.Level >= 5 && L.Fragments < 2 && DiscoveryRoll() < .4,
            "luminara_ruins" => S.Level >= 10 && L.Fragments < 4 && DiscoveryRoll() < .5,
            "capital_underground" => S.Level >= 16 && L.Fragments < 5 && DiscoveryRoll() < .5,
            "eastern_wilds" => Defeated("wild_guardian") && L.Fragments < 5,
            _ => false
        };
        if (found)
        {
            L.Fragments++;
            Announce($"发现一片龙语铭文。已收集 {L.Fragments} / 5 片。");
            if (L.Fragments == 5) Schedule("inscriptions");
        }
    }

    public Relic[] Treasures => [
        new("英雄之刃", BladeEquipped ? "已佩戴" : P.HasBlade ? "已遗失" : "未取得",
            L.LostBlade ? "可在武器铺重新购买。" : "升至 4 级，或在武器铺购入。", BladeEquipped),
        new("剑中的微光", Known("awaken_blade") ? "已觉醒" : "沉睡中", "8 级后带着英雄之刃重访暗影洞窟。", Known("awaken_blade")),
        new("龙鳞碎片", HasScale ? "已收集" : "未发现", "6 级探索东部荒野，或 7 级搜查北矿山道。", HasScale),
        new("龙语铭文", $"{L.Fragments} / 5", "洞窟、遗迹、王都地下与守护者身后的荒野。", L.Fragments > 0),
        new("龙之契印", Contact ? "已缔结" : "未缔结", "唤醒英雄之刃后，进入辉石城的古代遗迹。", Contact),
        new("女神之泪", HasTear ? "可净化" : Known("tear") ? "已消耗" : "未发现", "14 级起，前往古代龙神殿。只能净化一次。", HasTear),
        new("梅林的卷轴", $"{G.Scrolls} 卷", "结识梅林后，留意每周的城中传闻。", G.Scrolls > 0),
        new("英雄徽章", HasMedallion ? "已收下" : "未取得", "净化暗影魔龙，回到阿什福德。", HasMedallion)
    ];

    public bool CanPray => S.Stage == Stage.Village && S.Gold >= 10 && G.Blessings < 99;
    public void Pray()
    {
        if (!CanPray) throw new InvalidOperationException("Prayer unavailable.");
        S.Gold -= 10;
        G.Blessings++;
        Announce($"金光落在剑锋上。接下来 {G.Blessings} 场胜利之前，攻击力提高 10%。");
    }

    public string CleanseReason => L.UsedTear ? "女神之泪已用尽" :
        !HasTear ? "需在古代龙神殿取得女神之泪" : Scars == 0 && G.Darkness == 0 ? "尚未沾染暗影" : "";
    public void Cleanse()
    {
        if (S.Stage != Stage.Village || CleanseReason != "") throw new InvalidOperationException("Cleansing unavailable.");
        L.Cleansed.UnionWith(Temptations.Where(Accepted));
        L.UsedTear = true;
        G.Darkness = 0;
        Announce("泪水融入掌心，暗纹渐渐褪去。今后的路，仍由你自己决定。");
    }

    public bool CanReviseVow => !Data.CustomMain && S.Stage == Stage.Village && S.Level >= 3 && (!Known("way_vow") || P.Endings.Count > 0);
    public void ReviseVow()
    {
        if (!CanReviseVow) throw new InvalidOperationException("The vow cannot be changed yet.");
        P.Queue.Add("way_vow");
        PlayQueue(Stage.Village);
    }

    private bool Accepted(string key) => L.Choices.TryGetValue(key, out int v) && v == 1;
    private bool Tainted(string key) => Accepted(key) && !L.Cleansed.Contains(key);
    public int Scars => Temptations.Count(Tainted);
    public bool Corrupted => Tainted("way_final") || Tainted("way_first") && Tainted("way_second");
    public string CorruptionText => Corrupted ? "暗蚀已成 · 净化与毁灭将失效" :
        Scars > 0 ? "一道暗纹 · 尚能抗衡" : "心志澄明";
    public string VowName => Known("way_vow") ? ChoiceText("way_vow") : "尚未立誓";
    public string ChoiceText(string key) => OptionsFor(key)[L.Choices[key]].Label;
    public RouteOption[] Paths => OptionsFor(CurrentScene);

    private static RouteOption[] OptionsFor(string key) => key switch
    {
        "way_vow" => [new("剑之誓", "归隐时传承剑道"), new("书之誓", "归隐时撰写贤者之书"), new("归乡之誓", "归隐时重返平凡生活")],
        "way_warning" => [new("相信他的警告", "好感 +5，狂化时可能迟疑"), new("独自前去查探", "从敌营带回一页龙语铭文")],
        "way_village" => [new("留下救火", "长老好感 +5"), new("追逐幼龙", "未取得龙鳞时可找到一片")],
        "way_first" => [new("收起剑，推开窗", "拒绝第一道低语"), new("交出恐惧", "第十六周会再添一道暗纹")],
        "way_second" => [new("自己握紧剑", "拒绝第二道低语"), new("借来片刻安宁", "手中添一道暗纹")],
        "way_final" => [new("守住自己的名字", "抵住深渊的最后一次引诱"), new("接受暗影", "立刻暗蚀，影响终局")],
        _ => throw new InvalidDataException($"Unknown choice: {key}.")
    };

    private void Temptation(string step)
    {
        var key = "way_" + step;
        var ward = "ward_" + step;
        if (Known(key) || Known(ward)) return;
        if (step == "second" && Tainted("way_first"))
        {
            L.Choices.Add(key, 1);
            P.Read.Add(key);
            Schedule("claimed");
        }
        else Schedule(Stat(5) >= 60 ? ward : key);
    }

    public void TakePath(int index)
    {
        if (S.Stage != Stage.Crossroad) throw new InvalidOperationException("No choice is pending.");
        if (index < 0 || index >= Paths.Length) throw new ArgumentOutOfRangeException(nameof(index));
        var key = CurrentScene;
        L.Choices[key] = index;
        Announce($"{Scene.Title} · {Paths[index].Label}。{Paths[index].Note}。");
        switch (key, index)
        {
            case ("way_warning", 0): SpendTime("mordred", "信守警告", 5, 0, ""); break;
            case ("way_warning", 1):
                L.Fragments = Math.Min(5, L.Fragments + 1);
                if (L.Fragments == 5) Schedule("inscriptions");
                break;
            case ("way_village", 0): SpendTime("elder_allen", "守护村庄", 5, 0, ""); break;
            case ("way_village", 1) when !HasScale: Schedule("scale"); break;
        }
        EndScene();
    }

    public Ending FateFor(string choice)
    {
        string id = choice switch
        {
            "purification" or "sacrifice" => Corrupted ? "mortal" : choice,
            "corruption" => choice,
            "retire" when Known("way_vow") && L.Choices["way_vow"] == 0 => "hermit_sword",
            "retire" when Known("way_vow") && L.Choices["way_vow"] == 1 => "hermit_wisdom",
            "retire" => "mortal",
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, "Unknown final decision.")
        };
        return Map.Endings.Single(e => e.Key == id);
    }
}
