using System;
using System.Linq;

namespace DragonRidge;

public record Talent(string Key, string Name, int Cost, int Level, string Requirement, string Effect,
    params (int Stat, int Value)[] Needs);

public sealed partial class Adventure
{
    public Talent[] Tree { get; } = [
        new("str_t1_sword_mastery","剑术精进",120,4,"力量 20","力量 +3，攻击 +2",(0,20)),
        new("str_t2_power_edge","锋刃之力",350,8,"力量 35","力量 +5，暴击伤害 +10%",(0,35)),
        new("str_t3_legend_blade","传说剑技",600,14,"力量 50","力量 +8，攻击 +8，技能伤害 +15%",(0,50)),
        new("agi_t1_shadow_step","影步",120,4,"敏捷 20","敏捷 +3，闪避 +3%",(1,20)),
        new("agi_t2_keen_edge","锐眼",350,8,"敏捷 35","敏捷 +5，暴击率 +5%",(1,35)),
        new("agi_t3_phantom","幻影之刃",600,14,"敏捷 50","敏捷 +8，闪避 +8%，首次命中的挥剑必暴击",(1,50)),
        new("con_t1_iron_body","铁躯",120,4,"体魄 20","体魄 +3，生命上限 +20",(2,20)),
        new("con_t2_fortress","不破之壁",350,8,"体魄 35","体魄 +5，防御 +5",(2,35)),
        new("con_t3_thorns","荆棘之甲",600,14,"体魄 50","体魄 +8，生命上限 +50，反伤 10%",(2,50)),
        new("wil_t1_blood_fury","血性",120,4,"意志 20","意志 +3，异常抗性 +5%",(5,20)),
        new("wil_t2_berserker","狂战士",350,8,"意志 35","意志 +5，生命 ≤40% 时伤害 +20%",(5,35)),
        new("wil_t3_undying","不死之魂",600,14,"意志 50","意志 +8，免死 +1，低生命额外增伤 10%",(5,50)),
        new("cross_balanced","均衡发展",300,6,"任意 3 项达到 30","全属性 +3"),
        new("cross_warrior","战技交融",400,10,"力量 40 · 敏捷 30","攻击 +5，闪避 +3%",(0,40),(1,30)),
        new("cross_paladin","圣骑士",400,10,"力量 40 · 体魄 40","攻击 +5，防御 +5",(0,40),(2,40)),
        new("cross_duelist","决斗者",400,10,"敏捷 40 · 意志 30","暴击率 +3%，异常抗性 +5%",(1,40),(5,30)),
        new("cross_warden","守望者",400,10,"体魄 40 · 意志 40","生命上限 +30，每场免死次数 +1",(2,40),(5,40)),
        new("cross_sage","贤者",400,10,"智力 40 · 意志 40","技能伤害 +10%，异常抗性 +5%",(3,40),(5,40)),
        new("ult_legend_hero","传说英雄",1000,18,"六项属性均达到 60","全属性 +5，所有伤害 +10%")
    ];

    private bool Has(string key) => G.Talents.Contains(key);
    private int TalentStat(int index)
    {
        int all = (Has("cross_balanced") ? 3 : 0) + (Has("ult_legend_hero") ? 5 : 0);
        if (index is 3 or 4) return all;
        int start = index == 5 ? 9 : index * 3;
        return all + (Has(Tree[start].Key) ? 3 : 0) + (Has(Tree[start+1].Key) ? 5 : 0) +
            (Has(Tree[start+2].Key) ? 8 : 0);
    }

    private int BonusAttack => (Has("str_t1_sword_mastery") ? 2 : 0) + (Has("str_t3_legend_blade") ? 8 : 0) +
        (Has("cross_paladin") ? 5 : 0) + (Has("cross_warrior") ? 5 : 0);
    private int BonusDefense => (Has("con_t2_fortress") ? 5 : 0) + (Has("cross_paladin") ? 5 : 0);
    private int BonusHealth => (Has("con_t1_iron_body") ? 20 : 0) + (Has("con_t3_thorns") ? 50 : 0) +
        (Has("cross_warden") ? 30 : 0);
    public double CritChance => Rules.CritChanceBase + Stat(1) * .001 + (Has("agi_t2_keen_edge") ? .05 : 0) + (Has("cross_duelist") ? .03 : 0);
    public double DodgeChance => Rules.DodgeBaseChance + Stat(1) * .0008 + PassiveValue("dodgeBonus") + (Has("agi_t1_shadow_step") ? .03 : 0) +
        (Has("agi_t3_phantom") ? .08 : 0) + (Has("cross_warrior") ? .03 : 0);
    public double SpellBonus => (Stat(3)-5) * .005 + (Has("str_t3_legend_blade") ? .15 : 0) +
        (Has("cross_sage") ? .10 : 0) + (Joined("lina") ? .10 : 0);
    public double Resistance => (Stat(5)-5) * .008 + (Has("wil_t1_blood_fury") ? .05 : 0) +
        (Has("cross_duelist") ? .05 : 0) + (Has("cross_sage") ? .05 : 0);
    public int SecondChances => (int)PassiveValue("deathSave") +
        (Has("wil_t3_undying") ? 1 : 0) + (Has("cross_warden") ? 1 : 0);
    public int ShieldCapacity => (int)(MaxHealth * PassiveValue("combatShield"));
    private int ScaleDamage(int amount, bool spell)
    {
        double bonus = Has("ult_legend_hero") ? .1 : 0;
        if (S.Health * 10 <= MaxHealth * 4)
        {
            if (Has("wil_t2_berserker")) bonus += .2;
            if (Has("wil_t3_undying")) bonus += .1;
        }
        if (spell) bonus += SpellBonus;
        int value = amount + (int)(amount * bonus + 1e-9);
        return Exhausted ? value * 3 / 2 : value;
    }

    private string Requirement(Talent node)
    {
        if (S.Level < node.Level) return $"需达到 {node.Level} 级";
        int position = Array.IndexOf(Tree, node);
        if (position < 12)
        {
            if (!G.Passed.Contains("C")) return "需通过 C 级考核";
            if (position % 3 != 0)
            {
                if (!G.Passed.Contains("A")) return "需通过 A 级考核";
                var previous = Tree[position-1];
                if (!Has(previous.Key)) return $"先点亮{previous.Name}";
            }
        }
        if (node.Key == "ult_legend_hero")
        {
            if (!G.Passed.Contains("S")) return "需通过 S 级考核";
            if (Enumerable.Range(0,6).Any(i => BaseStat(i) < 60)) return "六项基础属性需达到 60";
        }
        if (node.Key == "cross_balanced" && Enumerable.Range(0,6).Count(i => BaseStat(i) >= 30) < 3)
            return "三项基础属性需达到 30";
        foreach (var (attr, value) in node.Needs)
            if (BaseStat(attr) < value) return $"基础{StatNames[attr]}需达到 {value}";
        return "";
    }

    public string LearnReason(Talent node)
    {
        if (S.Stage != Stage.Village) return "请返回城镇";
        if (Has(node.Key)) return "已点亮";
        var reason = Requirement(node);
        if (reason != "") return reason;
        return S.Gold >= node.Cost ? "" : $"还差 {node.Cost - S.Gold} 金";
    }

    public void Learn(string key)
    {
        var node = Tree.Single(t => t.Key == key);
        string reason = LearnReason(node);
        if (reason != "") throw new InvalidOperationException(reason);
        int hp = MaxHealth;
        S.Gold -= node.Cost;
        G.Talents.Add(key);
        S.Health += MaxHealth - hp;
        Announce($"点亮「{node.Name}」，{node.Effect}。");
    }

    public int ResetGold => Tree.Where(t => Has(t.Key)).Sum(t => t.Cost) / 2;
    public bool CanReset => S.Stage == Stage.Village && !G.ResetUsed && S.Week >= 10 && G.Talents.Count > 0;
    public void ResetTalents()
    {
        if (!CanReset) throw new InvalidOperationException("Talent reset unavailable.");
        int refund = ResetGold;
        G.ResetUsed = true;
        G.Talents.Clear();
        S.Gold += refund;
        S.Health = Math.Min(S.Health, MaxHealth);
        Announce($"天赋已重置，返还 {refund} 金币，保留等级技能。");
    }
}
