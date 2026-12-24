using System;
using System.Linq;

namespace DragonRidge;

public record Technique(Move Move, string Name, string Description, int Level, int Cooldown);

public sealed partial class Adventure
{
    private SkillStep AtLevel(Move move)
    {
        var ranks = Data.Skills[move];
        return ranks[^1].Level <= S.Level ? ranks[^1] : ranks[0];
    }

    private double Power(Move move, string field) => AtLevel(move).Values[field];
    private int Duration(Move move, string field) => (int)Power(move, field);
    public bool CanExecute => (Airborne ? RearHealth : Battle.Health) <= (Airborne ? Lizard.Hp : Foe.Hp) * Power(Move.Vital, "executeThreshold");
    public bool ShowArts => S.Level >= 3 || Data.Skills.Any(p => p.Key != Move.Skill && S.Level >= p.Value[0].Level);
    public Technique[] Arts => Data.Skills.Keys.Select(Describe).ToArray();

    public Technique Describe(Move move)
    {
        var rank = AtLevel(move);
        double Effect(string name) => rank.Values[name];
        string description = move switch
        {
            Move.Skill => $"{Effect("damageMultiplier")} 倍攻击",
            Move.Wheel => $"全体 {Effect("damageMultiplier")} 倍，流血 {Effect("debuffDuration")} 回合",
            Move.Cry => $"回血 {Effect("healPercent"):0%}，攻 +{Effect("buffMultiplier"):0%} 持续 {Effect("buffDuration")} 回合",
            Move.Counter => $"生命 ≤{Effect("hpThresholdPercent"):0%} 时，{Effect("damageMultiplier")} 倍攻击",
            Move.Break => $"敌防御 -{Effect("defReducePercent"):0%} 持续 {Effect("defReduceDuration")} 回合",
            Move.Legend => $"{Effect("damageMultiplier")} 倍，可穿透 {Effect("ignoreDefPercent"):0%} 防御",
            Move.Awaken => $"攻 +{Effect("atkBuff"):0%} 防 +{Effect("defBuff"):0%}，冷却加速",
            Move.Vital => $"敌生命 ≤{Effect("executeThreshold"):0%} 时 {Effect("executeMultiplier")} 倍",
            Move.Rally => $"下 {Effect("rallyStacks")} 次攻击伤害 ×{Effect("damageMultiplier")}",
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };
        return new(move, rank.Name, description, rank.Level, rank.Cooldown);
    }

    public int Cost(Move move) => move == Move.Legend ? Rules.EnergyMax : Data.EnergyCost;
    public string GuardName => S.Level >= 13 ? "剑阵·守护" : "防御";
    public int GuardBonus => Data.DefenseBonus + (int)PassiveValue("defendExtraDef") + (S.Level >= 13 ? Defense / 2 : 0);
    public string SkillState(Technique art)
    {
        if (S.Level < art.Level) return $"{art.Level} 级解锁";
        if (Dragon.Afraid) return "恐惧中";
        if (Effects.Stun > 0) return "眩晕中";
        if (art.Move == Move.Legend && Effects.UltimateUsed) return "已施放";
        if (art.Move == Move.Skill && Battle.Cooldown > 0) return $"冷却 {Battle.Cooldown}";
        if (Effects.Timers.TryGetValue(art.Move, out int turns)) return $"冷却 {turns}";
        if (art.Move == Move.Counter && S.Health > MaxHealth * Power(Move.Counter, "hpThresholdPercent")) return "生命过高";
        return Battle.Energy < Cost(art.Move) ? "能量不足" : "";
    }

    public bool Can(Move move)
    {
        if (S.Stage != Stage.Battle) return false;
        if (MustRecover) return move == Move.Recover;
        return move switch
        {
            Move.Strike or Move.Guard => true,
            Move.Recover or Move.Assist => false,
            Move.Escape => EscapePercent > 0,
            Move.Potion => S.Potions > 0 && S.Health < MaxHealth,
            _ => SkillState(Describe(move)) == ""
        };
    }

    private void TickSkills()
    {
        int step = Effects.Awake > 0 ? 1 + Duration(Move.Awaken, "cdAccel") : 1;
        Battle.Cooldown = Math.Max(0, Battle.Cooldown - step);
        var timers = Effects.Timers;
        foreach (var move in timers.Keys.ToArray())
        {
            if (timers[move] <= step) timers.Remove(move);
            else timers[move] -= step;
        }
    }

    public int AttackNow => (int)(Attack * (1 + (Effects.Cry > 0 ? Power(Move.Cry,"buffMultiplier") : 0)
        + (Effects.Awake > 0 ? Power(Move.Awaken,"atkBuff") : 0)));
    public int DefenseNow => Effects.Awake > 0 ? (int)(Defense * (1 + Power(Move.Awaken,"defBuff"))) : Defense;
    public int EnemyDefense => (int)(Math.Max(0, Foe.Defense + Effects.Armor) * (Effects.Shatter > 0 ? 1 - Power(Move.Break,"defReducePercent") : 1)) / (Exhausted ? 2 : 1);

    private int Heal(int hp)
    {
        int gain = Math.Min(MaxHealth - S.Health, hp);
        S.Health += gain;
        return gain;
    }

    private int CriticalStrike(int damage)
    {
        double factor = Battle.Combo >= 5 && PassiveValue("comboCritBoost") > 0 ? PassiveValue("comboCritBoost") : Rules.CritMultiplier;
        return (int)(damage * (factor + (Has("str_t2_power_edge") ? .1 : 0)));
    }

    public int StrikePreview(int roll)
    {
        int damage = Math.Max(1, AttackNow + roll - MeleeDefense);
        if (Effects.Rally > 0) damage = (int)(damage * Power(Move.Rally, "damageMultiplier"));
        if (Has("agi_t3_phantom") && !Team.FirstHitUsed)
            damage = CriticalStrike(damage);
        return ScaleDamage(damage, false);
    }

    private int HitDamage(double scale, int defense, bool rally)
    {
        int damage = Math.Max(1, (int)(AttackNow * scale) + Draw(6) - defense);
        return rally ? (int)(damage * Power(Move.Rally, "damageMultiplier")) : damage;
    }

    private int Hit(double scale, int defense)
    {
        bool rally = Effects.Rally > 0;
        if (rally) Effects.Rally--;
        return HitDamage(scale, defense, rally);
    }

    private string TechniqueTurn(Move move, bool rear, out int damage, out int heal, out int splash)
    {
        var art = AtLevel(move);
        double Effect(string name) => art.Values[name];
        Battle.Energy -= Cost(move);
        if (move == Move.Skill) Battle.Cooldown = art.Cooldown;
        else if (art.Cooldown > 0) Effects.Timers.Add(move, art.Cooldown);
        splash = heal = damage = 0;
        switch (move)
        {
            case Move.Skill:
                damage = Hit(Effect("damageMultiplier"), MeleeDefense);
                break;
            case Move.Wheel:
                double scale = Effect("damageMultiplier");
                bool rally = Effects.Rally > 0;
                damage = Hit(scale, EnemyDefense);
                Effects.Bleed = (int)Effect("debuffDuration");
                if (HasRear)
                {
                    splash = ScaleDamage(HitDamage(scale, Rear.Defense, rally), true);
                    if (!Escorted) Team.ReserveBleed = Effects.Bleed;
                }
                break;
            case Move.Cry:
                Effects.Cry = (int)Effect("buffDuration") + 1;
                heal = Heal((int)(MaxHealth * Effect("healPercent")));
                return $"{art.Name}，回复 {heal} 点生命，攻击提升";
            case Move.Counter:
                damage = Hit(Effect("damageMultiplier"), MeleeDefense);
                break;
            case Move.Break:
                damage = Hit(Effect("damageMultiplier"), MeleeDefense);
                if (Airborne) Dragon.Guards[0].Shatter = (int)Effect("defReduceDuration") + 1;
                else Effects.Shatter = (int)Effect("defReduceDuration") + 1;
                break;
            case Move.Awaken:
                Effects.Awake = (int)Effect("duration") + 1;
                return $"{art.Name}，攻击与防御提升，冷却加快";
            case Move.Vital:
                damage = Hit(Effect(CanExecute ? "executeMultiplier" : "damageMultiplier"), MeleeDefense);
                break;
            case Move.Legend:
                Effects.UltimateUsed = true;
                int defense = (int)((rear ? Airborne ? EnemyDefense : Rear.Defense : MeleeDefense) * (1 - Effect("ignoreDefPercent")));
                if (rear)
                {
                    splash = ScaleDamage(Hit(Effect("damageMultiplier"), defense), true) * 8 / 10;
                    return $"{art.Name}贯穿前排";
                }
                damage = Hit(Effect("damageMultiplier"), defense);
                break;
            case Move.Rally:
                Effects.Rally = (int)Effect("rallyStacks");
                return $"{art.Name}，下 {Effects.Rally} 次攻击伤害增加";
            default: throw new ArgumentOutOfRangeException(nameof(move));
        }
        damage = ScaleDamage(damage, true);
        return $"{art.Name}造成 {damage} 点伤害";
    }
}
