using System;
using System.Linq;

namespace DragonRidge;

public record Topic(string Key, string Name, string Need, int Gain, int Attribute = -1, int Threshold = 0);
public record Outing(string Key, string Name, int Cost, int Patience, int Threshold, int Affection,
    int Affinity, int Mood, int Fatigue, int Experience);

public sealed partial class Adventure
{
    public int Patience => G.Patience;
    public Resident Shopkeeper => Data.Guild.Residents.Single(n=>"npc_"+n.Key==Data.Extra.Shopkeeper);
    public Resident Innkeeper => Data.Guild.Residents.Single(n=>"npc_"+n.Key==Data.Extra.Innkeeper);
    public Bond Relation(string key) => G.Bonds[key];
    public string ResidentAge(string key) => Data.Extra.Profiles[key].Age is "unknown" ? "年龄不详" : Data.Extra.Profiles[key].Age + " 岁";
    public string ResidentRole(string key) => Data.Extra.Profiles[key].Role;

    public Resident[] Residents
    {
        get
        {
            var locals=Data.Guild.Residents.Where(n=>n.Town==P.Town && Present(n.Key));
            if (Data.Extra.Orders.TryGetValue(Town.Key,out var order))
                return locals.Where(n=>order.Contains(n.Key)).OrderBy(n=>Array.IndexOf(order,n.Key)).ToArray();
            return locals.ToArray();
        }
    }

    private bool Present(string key) => key switch
    {
        "hans" or "martha" => Data.Extra.Residents[key] == 1,
        "elder_allen" => Data.Extra.Residents[key] == 1 && !Flag("allen_sacrificed"),
        "edmond" => !Flag("edmond_sacrificed"),
        "otto" or "klaude" => !Flag("shadow_council_exposed"),
        "king_ordwin" => Flag("shadow_council_exposed"),
        _ => !Data.Extra.Residents.TryGetValue(key,out var present) || present==1
    };

    public string Greeting(string key)
    {
        bool Match(string f) => f.StartsWith('!') ? !Flag(f[1..]) : Flag(f);
        int storyLevel=Math.Min(S.Level,Data.Levels.Length);
        return Data.Guild.Greetings[key].First(l =>
            storyLevel >= l.Minimum && storyLevel <= l.Maximum && l.Flags.All(Match)).Body;
    }

    public Topic[] Topics(string key)
    {
        Topic Check(string id, string name, int index, int target, int reward) =>
            new(id, name, $"{StatNames[index]} {Stat(index):0.#} / {target}", reward, index, target);
        switch (key)
        {
            case "hans": return [
                new("hans_chat","闲聊最近的情况","",2),
                Check("hans_bargain","讨价还价",4,25,1),
                Check("hans_wrestle","来一场掰手腕较量",0,30,3)];
            case "elder_allen":
                Topic[] basic = [new("elder_chat","聆听长老的教诲","",2),
                    Check("elder_train","请求战斗指导",0,1,3)];
                return Flag("met_adrian") ? [..basic, new("elder_father","询问父亲的事","",5)] : basic;
            case "mordred": return [
                new("mordred_chat","保持沉默，等待他说话","",1),
                Check("mordred_challenge","接受他的挑战",0,35,5),
                Check("mordred_ask_shadow",G.ShadowTruth ? "再谈暗影诅咒" : "询问他身上的暗影纹路",5,40,5)];
            default: return [
                new("gen_chat","闲聊几句","",2),
                Check("gen_praise","赞美对方",4,15,3),
                Check("gen_help","询问是否需要帮忙",5,20,4)];
        }
    }

    public Outing[] Outings { get; } = [
        new("chat","闲聊",1,1,0,1,0,2,1,0),
        new("gift","送礼",1,1,10,5,0,2,1,0),
        new("date","邀约",2,2,20,8,2,5,2,0),
        new("confide","倾诉心事",1,2,35,6,3,4,1,0),
        new("adventure","共同冒险",3,1,50,10,5,8,5,30)
    ];

    private bool Nearby(string key) => S.Stage == Stage.Village && Residents.Any(n => n.Key == key);
    public string TalkReason(string key)
    {
        if (!Nearby(key)) return "不在本城";
        return Relation(key).Talked ? "本周已交谈，下周可再选话题" : "";
    }

    public string SocialReason(string key, Outing outing)
    {
        if (!Nearby(key)) return "不在本城";
        var bond = Relation(key);
        if (bond.Affection < outing.Threshold) return $"好感需 {outing.Threshold}";
        if (bond.Weekly == 2) return "本周已满";
        if (Patience < outing.Patience) return "耐心不足";
        if (S.Actions < outing.Cost) return "行动不足";
        return "";
    }

    public void Talk(string key, string id)
    {
        string reason = TalkReason(key);
        if (reason != "") throw new InvalidOperationException(reason);
        var topic = Topics(key).Single(t => t.Key == id);
        bool success = topic.Attribute < 0 || Stat(topic.Attribute) >= topic.Threshold;
        int affection = success ? topic.Gain : topic.Gain * 3 / 10;
        Relation(key).Talked = true;
        string detail = "";
        if (!success) detail = "属性尚未达标。";
        else switch (id)
        {
            case "hans_bargain":
                G.Bargain = true;
                detail = "下次购买武器或防具可享九折。";
                break;
            case "hans_wrestle" or "gen_help":
                int gold = id == "hans_wrestle" ? 20 : 10;
                S.Gold += gold;
                detail = $"金币 +{gold}。";
                break;
            case "elder_train":
                AddStat(0, .5);
                detail = "长老纠正了你的握剑姿势。";
                break;
            case "mordred_challenge":
                G.MordredChallenge = true;
                detail = "莫德雷德认可了你的剑术。";
                break;
            case "mordred_ask_shadow":
                G.ShadowTruth = true;
                detail = "他讲起了诅咒的来历。";
                break;
        }
        SpendTime(key, topic.Name, affection, 0, detail);
        PlayQueue(Stage.Village);
    }

    public void Socialize(string key, string id)
    {
        var item = Outings.Single(o => o.Key == id);
        string reason = SocialReason(key, item);
        if (reason != "") throw new InvalidOperationException(reason);
        S.Actions -= item.Cost;
        G.Patience -= item.Patience;
        Relation(key).Weekly++;
        RestAndMood(item.Fatigue, item.Mood);
        string detail = item.Experience > 0 ? $"经验 +{item.Experience}。" : $"心情 +{item.Mood}，疲劳 +{item.Fatigue}。";
        SpendTime(key, item.Name, item.Affection, item.Affinity, detail);
        int promoted = GainExperience(item.Experience);
        ScheduleGrowth(promoted);
        CompleteGrowth(promoted);
    }

    private void SpendTime(string key, string action, int points, int affinity, string detail)
    {
        var who = Data.Guild.Residents.Single(n => n.Key == key);
        var bond = Relation(key);
        int gain = Math.Min(200 - bond.Affection, points);
        int rapport = Math.Min(50 - bond.Closeness, affinity);
        bond.Affection += gain;
        bond.Closeness += rapport;
        var extra = rapport == 0 ? "" : $"，羁绊 +{rapport / 10d:0.0}";
        Announce($"{who.Name} · {action}，好感 +{gain}{extra}。{detail}");
        ScheduleBond(key);
    }

    private void ScheduleBond(string key)
    {
        int points = Relation(key).Affection;
        if (points >= 20) Schedule("first_" + key);
        if (points >= 50) Schedule("trust_" + key);
    }
}
