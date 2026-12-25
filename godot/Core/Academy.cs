using System;
using System.Linq;

namespace DragonRidge;

public record Course(string Key, string Name, string Benefit, int Cost, int Gold);
public record Exam(string Grade, int Week, int Threshold, int Count, string Reward);

public sealed partial class Adventure
{
    public string[] StatNames { get; } = ["力量", "敏捷", "体魄", "智力", "魅力", "意志"];
    public double Stat(int index) => BaseStat(index) + TalentStat(index);
    public double BaseStat(int index) => index switch
    {
        0 => S.Strength, 1 => G.Agility, 2 => S.Constitution, 3 => G.Intellect, 4 => G.Charm, 5 => G.Will,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public string StatEffect(int index) => index switch
    {
        0 => $"基础攻击 +{(int)(Stat(0) * .7)}",
        1 => $"暴击 {CritChance * 100:0.#}% · 闪避 {DodgeChance * 100:0.#}%",
        2 => $"生命 +{(int)(Stat(2)*1.5)} · 防御 +{(int)(Stat(2)*.3)}",
        3 => $"技能增伤 {SpellBonus * 100:0.#}%",
        4 => $"折扣 {CharmDiscount*100:0.#}% · 保药 {PreserveChance*100:0.#}% · 奇遇 {EventChance*100:0.#}%",
        5 => $"异常抗性 {Resistance * 100:0.#}%",
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private double AddStat(int index, double change)
    {
        double before = BaseStat(index);
        double value = Math.Min(100, before + change);
        switch (index)
        {
            case 0: S.Strength = value; break;
            case 1: G.Agility = value; break;
            case 2: S.Constitution = value; break;
            case 3: G.Intellect = value; break;
            case 4: G.Charm = value; break;
            case 5: G.Will = value; break;
        }
        return value - before;
    }

    public Course[] Courses { get; }

    private Course[] MakeCourses() => [
        Lesson("combat"),
        Lesson("magic"),
        Lesson("strength"),
        new("agility","敏捷训练","敏捷 2~4 · 疲劳 +4",1,0),
        new("will","意志冥想","意志 2~4 · 心情 +2",1,0),
        new("charm","社交练习","魅力 2~4 · 心情 +3",1,0),
        Lesson("books"),
        Lesson("meditate"),
        Lesson("work"),
        Lesson("home"),
        new("power","力量特训","力量 5~8 · 疲劳 +6",2,50),
        new("speed","敏捷特训","敏捷 5~8 · 疲劳 +6",2,50),
        new("spirit","意志特训","意志 5~8 · 疲劳 +5",2,50),
        new("speech","口才特训","魅力 5~8 · 疲劳 +5",2,50)
    ];

    public Exam[] Exams { get; } = [
        new("D",4,18,1,"训练加成"),
        new("C",8,35,2,"天赋一阶 · 盾卫"),
        new("B",12,45,3,"高阶特训"),
        new("A",16,55,4,"高阶天赋 · 莉娜"),
        new("S",20,65,6,"传说英雄")
    ];

    public int TrainingBonus => G.Passed.Count * 10;
    public int Qualified(Exam exam) => Enumerable.Range(0,6).Count(i => BaseStat(i) >= exam.Threshold);
    public bool CanResit(Exam exam) => S.Stage == Stage.Village && WeekNumber >= exam.Week &&
        !G.Passed.Contains(exam.Grade) && Qualified(exam) >= exam.Count;
    public string ExamState(Exam exam)
    {
        if (G.Passed.Contains(exam.Grade)) return "已通过";
        if (WeekNumber < exam.Week) return $"第 {exam.Week} 周";
        return CanResit(exam) ? "可补考" : $"还差 {exam.Count - Qualified(exam)} 项";
    }

    public void Resit(string grade)
    {
        var exam = Exams.Single(e => e.Grade == grade);
        if (!CanResit(exam)) throw new InvalidOperationException($"Exam unavailable: {grade}");
        G.Passed.Add(grade);
        Announce($"{grade} 级补考通过，开放{exam.Reward}。训练加成升至 {TrainingBonus}%。");
    }

    // Save files count completed weeks. The original calendar and exam tables count the current one.
    public int WeekNumber => S.Week + 1;
    private static int MonthAt(int elapsed) => (elapsed / 4 + 2) % 12 + 1;
    private static int YearAt(int elapsed) => (elapsed / 4 + 2) / 12 + 1;

    // A preview and the actual week must agree. Derive a stable per-run draw
    // without consuming the battle/story random stream when the diary is read.
    private bool OnCalendar(Occasion e, int elapsed)
    {
        if (e.Season is int first && (MonthAt(elapsed) - first + 12) % 12 >= 3) return false;
        if (e.Probability == 1) return true;
        uint hash = unchecked((uint)elapsed + 2166136261u);
        foreach (byte b in L.Run.ToByteArray()) hash = unchecked((hash ^ b) * 16777619);
        foreach (char c in e.Key) hash = unchecked((hash ^ c) * 16777619);
        return hash / 4294967296.0 < e.Probability;
    }

    public Occasion[] Occasions(int elapsed) => Data.Guild.Calendar.Where(e =>
        (e.Year == null || e.Year == YearAt(elapsed)) && (e.Month == null || e.Month == MonthAt(elapsed)) &&
        (e.Week == null || e.Week == elapsed % 4 + 1) && (e.Total == null || e.Total == elapsed + 1) &&
        (e.Gate == null || Flag(e.Gate)) && OnCalendar(e,elapsed) && (e.Key != "elder_visit_wk10" || !Flag("allen_sacrificed"))).ToArray();

    public string Festival => string.Join(" · ", Occasions(S.Week).Select(e => e.Name));

    public WeekPlan[] WeekList(int offset) => Enumerable.Range(S.Week + offset, 8).Select(elapsed =>
    {
        var names = Occasions(elapsed).Select(e => e.Name)
            .Concat(Exams.Where(e => e.Week == elapsed + 1).Select(e => $"{e.Grade} 级考核")).ToArray();
        var date = $"{YearAt(elapsed)} 年 {MonthAt(elapsed)} 月第 {elapsed % 4 + 1} 周";
        return new WeekPlan(elapsed + 1, date, names.Length > 0 ? string.Join(" · ", names) : "自由安排");
    }).ToArray();

    private void RefreshWeek()
    {
        G.Patience = 3;
        G.TrainedThisWeek = false;
        foreach (var bond in G.Bonds.Values)
        {
            bond.Weekly = 0;
            bond.Talked = false;
        }
        Announce($"本周有 {S.Actions} 点行动力，耐心已恢复。");
        foreach (var exam in Exams.Where(e => e.Week == WeekNumber))
        {
            if (Qualified(exam) >= exam.Count)
            {
                G.Passed.Add(exam.Grade);
                Announce($"{exam.Grade} 级考核通过！训练加成 {TrainingBonus}%，开放{exam.Reward}。");
            }
            else Announce($"{exam.Grade} 级考核未通过。练到 {exam.Count} 项基础属性达到 {exam.Threshold}，可在学院补考。");
        }
    }

    public string TrainingReason(Course course)
    {
        if (S.Stage != Stage.Village) return "请返回城镇";
        if (course.Gold > 0)
        {
            if (!G.Passed.Contains("B")) return "需通过 B 级考核";
            if (S.Level < 8) return "需达到 8 级";
        }
        if (S.Fatigue >= 80 && course.Key is not ("home" or "meditate")) return "请先休息";
        if (Data.Schedule.Jobs.TryGetValue(course.Key, out var task))
        {
            string reason = GateReason(task.Id);
            if (reason != "") return reason;
            if (Patience < Attention(task.Id)) return $"耐心需 {Attention(task.Id)} 点";
        }
        if (S.Gold < course.Gold) return "金币不足";
        return S.Actions < course.Cost ? "行动不足" : "";
    }

    public void Train(string key)
    {
        var course = Courses.Single(c => c.Key == key);
        var reason = TrainingReason(course);
        if (reason != "") throw new InvalidOperationException(reason);
        S.Actions -= course.Cost;
        S.Gold -= course.Gold;
        double rate = CourseFactor(key);
        string Gain(int i, double amount) => $"{StatNames[i]} +{AddStat(i, amount * rate):0.##}";
        string result;
        int fatigue, mood;
        if (Data.Schedule.Jobs.TryGetValue(key, out var job))
        {
            G.Patience -= Attention(job.Id);
            var gains = job.Stats.Select(stat => Gain(DragonRidge.Schedule.Attribute(stat.Key), stat.Value)).ToList();
            if (job.Income > 0)
            {
                S.Gold += job.Income;
                gains.Add($"金币 +{job.Income}");
            }
            if (key == "combat") G.CombatScore += job.Score;
            if (key == "magic") G.MagicScore += job.Score;
            if (job.Score > 0) gains.Add($"学分 +{job.Score}");
            (result, fatigue, mood) = (string.Join("，", gains), job.Fatigue, job.Mood);
        }
        else
        {
            (result, fatigue, mood) = key switch
            {
                "agility" => (Gain(1,2 + 2*Roll()),4,0),
                "will" => (Gain(5,2 + 2*Roll()),3,2),
                "charm" => (Gain(4,2 + 2*Roll()),2,3),
                "power" => (Gain(0,5 + 3*Roll()),6,-2),
                "speed" => (Gain(1,5 + 3*Roll()),6,-2),
                "spirit" => (Gain(5,5 + 3*Roll()),5,-1),
                "speech" => (Gain(4,5 + 3*Roll()),5,-1),
                _ => throw new ArgumentException($"Unknown course {key}.")
            };
        }
        RestAndMood(fatigue,mood);
        string details = result.Length > 0 ? $"{result}，" : "";
        Announce($"{course.Name}，{details}疲劳 {fatigue:+0;-0;0}，心情 {mood:+0;-0;0}。");
    }

    public string BoostReason => S.Stage != Stage.Village ? "请返回城镇" :
        WeekNumber < 15 ? "第 15 周开放" : G.Boosts >= 3 ? "次数已用完" :
        G.TrainedThisWeek ? "本周已完成" : S.Actions < 2 ? "行动不足" : S.Gold < 200 ? "金币不足" : "";
    public void Boost(int index)
    {
        if (BoostReason != "" || BaseStat(index) >= 100) throw new InvalidOperationException("Training unavailable.");
        S.Gold -= 200;
        S.Actions -= 2;
        G.TrainedThisWeek = true;
        G.Boosts++;
        double gain = AddStat(index, 8 + Draw(5));
        RestAndMood(6,-1);
        Announce($"启发特训完成，{StatNames[index]} +{gain:0.##}，还可特训 {3-G.Boosts} 次。");
    }
}
