using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public record PlanGate(int Level, int Week, int Season, Dictionary<int,int> Stats, string? Resident, int Affection);
public record StatChange(int Index, double Min, double Max);
public record Plan(string Id, string Name, string Text, int Group, int Action, int Patience, int Fee, string? Open,
    StatChange[] Stats, int Low, int High, double Experience, int Fatigue, int Mood, bool Heal, int Affection,
    int Closeness, int Score)
{
    public const string TravelPrefix="act_explore_";
    [System.Text.Json.Serialization.JsonIgnore] public string Route => Id[TravelPrefix.Length..];
    [System.Text.Json.Serialization.JsonIgnore] public string Course => Id.StartsWith("act_study_",StringComparison.Ordinal) ? Id[10..] : Id;
}

public sealed partial class Adventure
{
    public string GateReason(string id)
    {
        if (!Data.Extra.Requirements.TryGetValue(id,out var rule)) return "";
        if (S.Level < rule.Level) return $"需达到 {rule.Level} 级";
        if (WeekNumber < rule.Week) return $"第 {rule.Week} 周开放";
        if (rule.Season != 0 && (Month - rule.Season + 12) % 12 >= 3)
            return "仅限" + "春夏秋冬"[rule.Season / 3 - 1] + "季";
        foreach (var (index,min) in rule.Stats)
            if (Stat(index) < min) return $"{StatNames[index]}需达到 {min}";
        if (rule.Resident is string key)
        {
            string who = Data.Guild.Residents.Single(n => n.Key == key).Name;
            if (!Nearby(key)) return $"{who}不在本城";
            if (Relation(key).Affection < rule.Affection) return $"{who}好感需达到 {rule.Affection}";
        }
        return "";
    }

    public string PlanReason(Plan plan)
    {
        if (S.Stage != Stage.Village) return "请返回城镇";
        if (plan.Group==0)
        {
            var area=Zone(plan.Route);
            return CanGo(area) ? "" : TravelNote(area);
        }
        string gate = GateReason(plan.Id);
        if (gate != "") return gate;
        if (plan.Affection > 0 && Relation(Data.Extra.Requirements[plan.Id].Resident!).Weekly == 2)
            return "本周已互动两次";
        if (S.Actions < plan.Action) return "行动不足";
        if (Patience < plan.Patience) return "耐心不足";
        if (S.Gold < plan.Fee) return "金币不足";
        if (plan.Open == "buyPotion" && !Can(Errand.Shop)) return S.Potions == Data.PotionLimit ? "药水已满" : "金币不足";
        return "";
    }

    public string PlanCost(Plan plan)
    {
        if (plan.Open == "buyPotion") return $"购买药水 · {PotionPrice} 金";
        var items = new List<string>();
        if (plan.Action > 0) items.Add($"行动 {plan.Action}");
        if (plan.Patience > 0) items.Add($"耐心 {plan.Patience}");
        if (plan.Fee > 0) items.Add($"{plan.Fee} 金");
        if (plan.Group == 4 && plan.Open != null) items.Insert(0,"入店条件");
        if (plan.Score > 0) items.Add($"学分 {Score(plan.Course)}");
        return string.Join("  ·  ",items);
    }

    private int Score(string id) => G.Scores.TryGetValue(id,out int total) ? total : 0;

    public void Perform(Plan plan)
    {
        string reason = PlanReason(plan);
        if (reason != "") throw new InvalidOperationException(reason);
        if (plan.Open != null) throw new InvalidOperationException("Open the indicated activity screen first.");
        S.Actions -= plan.Action;
        G.Patience -= plan.Patience;
        S.Gold -= plan.Fee;
        var changes = new List<string>();
        foreach (var stat in plan.Stats)
        {
            double amount = stat.Min == stat.Max ? stat.Min : stat.Min + Roll() * (stat.Max - stat.Min);
            double gain = AddStat(stat.Index,amount * TrainingFactor);
            changes.Add($"{StatNames[stat.Index]} +{gain:0.##}");
        }
        int earned = plan.Low == plan.High ? plan.Low : plan.Low + Draw(plan.High - plan.Low + 1);
        if (earned != 0)
        {
            S.Gold += earned;
            changes.Add($"金币 +{earned}");
        }
        int xp = (int)Math.Floor(plan.Experience * MoodTier.Rate);
        if (xp > 0) changes.Add($"经验 +{xp}");
        RestAndMood(plan.Fatigue,plan.Mood);
        if (plan.Fatigue != 0) changes.Add($"疲劳 {plan.Fatigue:+0;-0}");
        if (plan.Mood != 0) changes.Add($"心情 {plan.Mood:+0;-0}");
        if (plan.Heal)
        {
            S.Health = MaxHealth;
            changes.Add("生命恢复");
        }
        if (plan.Score != 0)
        {
            G.Scores[plan.Course] = Score(plan.Course) + plan.Score;
            changes.Add($"学分 +{plan.Score}");
        }
        string detail = string.Join("，",changes);
        if (plan.Affection > 0)
        {
            string key = Data.Extra.Requirements[plan.Id].Resident!;
            Relation(key).Weekly++;
            SpendTime(key,plan.Name,plan.Affection,plan.Closeness,detail);
        }
        else Announce($"{plan.Name}　{detail}");
        int promoted = GainExperience(xp);
        ScheduleGrowth(promoted);
        CompleteGrowth(promoted);
    }
}
