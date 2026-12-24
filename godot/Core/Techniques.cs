using System;
using System.Linq;

namespace DragonRidge;

public record Technique(Move Move, string Name, string Description, int Level, int Cooldown);

public sealed partial class Adventure
{
    public Technique[] Arts => [
        new(Move.Skill, S.Level >= 7 ? "龙气斩" : "强力一击", S.Level >= 7 ? "2.5 倍攻击" : "2 倍攻击", 2, 1),
        new(Move.Wheel, S.Level >= 11 ? "龙息斩" : S.Level >= 9 ? "旋风斩·烈" : "旋风斩", S.Level >= 9 ? "全体 2 倍，流血 4 回合" : "全体 1.5 倍，流血 3 回合", 3, S.Level >= 9 ? 1 : 2),
        new(Move.Cry, "战斗怒吼", S.Level >= 11 ? "回血 20%，攻击 +75% 三回合" : "回血 15%，攻击 +50% 三回合", 4, 2),
        new(Move.Counter, "绝地反击", S.Level >= 13 ? "生命 ≤50% 时，3.5 倍攻击" : "生命 ≤40% 时，3 倍攻击", 5, S.Level >= 13 ? 2 : 3),
        new(Move.Break, "破甲击", "攻击，敌防御 -30% 三回合", 10, 2),
        new(Move.Legend, "传说一击", "5 倍攻击，穿透一半防御", 12, 0),
        new(Move.Awaken, "龙之觉醒", "攻 +40% 防 +20%，加速冷却", 15, 4),
        new(Move.Vital, "黎明剑光", "2 倍，敌生命 ≤30% 时 4.5 倍", 16, 2),
        new(Move.Rally, "战前鼓舞", "下三次攻击伤害增加 50%", 19, 3)
    ];

    public int Cost(Move move) => move == Move.Legend ? 100 : Data.EnergyCost;
    public string GuardName => S.Level >= 13 ? "剑阵·守护" : "防御";
    public int GuardBonus => Data.DefenseBonus + (int)PassiveValue("defendExtraDef") + (S.Level >= 13 ? Defense / 2 : 0);
    private int CounterThreshold => S.Level >= 13 ? 50 : 40;
    public string SkillState(Technique art)
    {
        if (S.Level < art.Level) return $"{art.Level} 级解锁";
        if (Effects.Stun > 0) return "眩晕中";
        if (art.Move == Move.Legend && Effects.UltimateUsed) return "已施放";
        if (art.Move == Move.Skill && Battle.Cooldown > 0) return $"冷却 {Battle.Cooldown}";
        if (Effects.Timers.TryGetValue(art.Move, out int turns)) return $"冷却 {turns}";
        if (art.Move == Move.Counter && S.Health * 100 > MaxHealth * CounterThreshold) return "生命过高";
        return Battle.Energy < Cost(art.Move) ? "能量不足" : "";
    }

    public bool Can(Move move)
    {
        if (S.Stage != Stage.Battle) return false;
        if (Effects.Stun > 0) return move == Move.Recover;
        return move switch
        {
            Move.Strike or Move.Guard => true,
            Move.Recover or Move.Assist => false,
            Move.Escape => EscapePercent > 0,
            Move.Potion => S.Potions > 0 && S.Health < MaxHealth,
            _ => SkillState(Arts.Single(a => a.Move == move)) == ""
        };
    }

    private void TickSkills()
    {
        int step = Effects.Awake > 0 ? 3 : 1;
        Battle.Cooldown = Math.Max(0, Battle.Cooldown - step);
        var timers = Effects.Timers;
        foreach (var move in timers.Keys.ToArray())
        {
            if (timers[move] <= step) timers.Remove(move);
            else timers[move] -= step;
        }
    }

    public int AttackNow => (int)(Attack * (1 + (Effects.Cry > 0 ? (S.Level >= 11 ? .75 : .50) : 0)
        + (Effects.Awake > 0 ? .4 : 0)));
    public int DefenseNow => Effects.Awake > 0 ? (int)(Defense * 1.2) : Defense;
    public int EnemyDefense => (int)(Math.Max(0, Foe.Defense + Effects.Armor) * (Effects.Shatter > 0 ? .70 : 1));

    private int Heal(int hp)
    {
        int gain = Math.Min(MaxHealth - S.Health, hp);
        S.Health += gain;
        return gain;
    }

    private int CriticalStrike(int damage)
    {
        int factor = Battle.Combo >= 5 && PassiveValue("comboCritBoost") > 0 ? (int)PassiveValue("comboCritBoost") : 2;
        return damage * (factor * 10 + (Has("str_t2_power_edge") ? 1 : 0)) / 10;
    }

    public int StrikePreview(int roll)
    {
        int damage = Math.Max(1, AttackNow + roll - EnemyDefense);
        if (Effects.Rally > 0) damage += damage / 2;
        if (Has("agi_t3_phantom") && !Team.FirstHitUsed)
            damage = CriticalStrike(damage);
        return ScaleDamage(damage, false);
    }

    private int HitDamage(double scale, int defense, bool rally)
    {
        int damage = Math.Max(1, (int)(AttackNow * scale) + Draw(6) - defense);
        return rally ? damage + damage / 2 : damage;
    }

    private int Hit(double scale, int defense)
    {
        bool rally = Effects.Rally > 0;
        if (rally) Effects.Rally--;
        return HitDamage(scale, defense, rally);
    }

    private string TechniqueTurn(Move move, out int damage, out int heal, out int splash)
    {
        var art = Arts.Single(a => a.Move == move);
        Battle.Energy -= Cost(move);
        if (move == Move.Skill) Battle.Cooldown = art.Cooldown;
        else if (art.Cooldown > 0) Effects.Timers.Add(move, art.Cooldown);
        splash = heal = damage = 0;
        switch (move)
        {
            case Move.Skill:
                damage = Hit(S.Level >= 7 ? 2.5 : 2, EnemyDefense);
                break;
            case Move.Wheel:
                double scale = S.Level >= 9 ? 2 : 1.5;
                bool rally = Effects.Rally > 0;
                damage = Hit(scale, EnemyDefense);
                Effects.Bleed = S.Level >= 9 ? 4 : 3;
                if (HasRear)
                {
                    splash = ScaleDamage(HitDamage(scale, Rear.Defense, rally), true);
                    Team.ReserveBleed = Effects.Bleed;
                }
                break;
            case Move.Cry:
                Effects.Cry = 4;
                heal = Heal((int)(MaxHealth * (S.Level >= 11 ? .2 : .15)));
                return $"战斗怒吼，回复 {heal} 点生命，攻击提升";
            case Move.Counter:
                damage = Hit(S.Level >= 13 ? 3.5 : 3, EnemyDefense);
                break;
            case Move.Break:
                damage = Hit(1, EnemyDefense);
                Effects.Shatter = 4;
                break;
            case Move.Awaken:
                Effects.Awake = 4;
                return "龙之觉醒，攻击与防御提升，冷却加快";
            case Move.Vital:
                damage = Hit(Battle.Health * 10 <= Foe.Hp * 3 ? 4.5 : 2, EnemyDefense);
                break;
            case Move.Legend:
                Effects.UltimateUsed = true;
                damage = Hit(5, EnemyDefense / 2);
                break;
            case Move.Rally:
                Effects.Rally = 3;
                return "鼓舞士气，下三次攻击伤害增加";
            default: throw new ArgumentOutOfRangeException(nameof(move));
        }
        damage = ScaleDamage(damage, true);
        return $"{art.Name}造成 {damage} 点伤害";
    }
}
