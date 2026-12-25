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
    private long BleedLimit => (long)Effects.TotalRounds * Duration(Move.Wheel, "debuffDuration");
    public bool CanExecute => ExecuteAt(0);
    public int ExecuteLimit => (int)Math.Ceiling((Airborne ? Lizard.Hp : Foe.Hp) * Power(Move.Vital, "executeThreshold")) - 1;
    public bool ExecuteAt(int guard) => (Airborne ? Dragon.Guards[guard].Health : Battle.Health) <= ExecuteLimit;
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
            Move.Counter => $"生命 <{Effect("hpThresholdPercent"):0%} 时，{Effect("damageMultiplier")} 倍攻击",
            Move.Break => $"敌防御 -{Effect("defReducePercent"):0%} 持续 {Effect("defReduceDuration")} 回合",
            Move.Legend => $"{Effect("damageMultiplier")} 倍，可穿透 {Effect("ignoreDefPercent"):0%} 防御",
            Move.Awaken => $"攻 +{Effect("atkBuff"):0%} 防 +{Effect("defBuff"):0%}，冷却加速",
            Move.Vital => $"敌生命 <{Effect("executeThreshold"):0%} 时 {Effect("executeMultiplier")} 倍",
            Move.Rally => $"下 {Effect("rallyStacks")} 次技能命中伤害 ×{Effect("damageMultiplier")}",
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };
        return new(move, rank.Name, description, rank.Level, rank.Cooldown);
    }

    public bool Enhanced(Move move) => AtLevel(move) != Data.Skills[move][0];
    public int Cost(Move move)
    {
        if (move == Move.Legend) return Rules.EnergyMax;
        return Enhanced(move) ? 0 : Data.EnergyCost;
    }
    private bool SwordGuard => !L.Classic && S.Level >= 13;
    public string GuardName => SwordGuard ? "剑阵·守护" : "防御";
    public int GuardBonus => Data.DefenseBonus + (int)PassiveValue("defendExtraDef") + (SwordGuard ? Defense / 2 : 0);
    public string SkillState(Technique art)
    {
        if (S.Level < art.Level) return $"{art.Level} 级解锁";
        if (Dragon.Afraid) return "恐惧中";
        if (Effects.Stun > 0) return "眩晕中";
        if (art.Move == Move.Legend && Effects.UltimateUsed) return "已施放";
        if (art.Move == Move.Skill && Battle.Cooldown > 0) return $"冷却 {Battle.Cooldown}";
        if (Effects.Timers.TryGetValue(art.Move, out int turns)) return $"冷却 {turns}";
        if (art.Move == Move.Counter && S.Health >= MaxHealth * Power(Move.Counter, "hpThresholdPercent")) return "生命过高";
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

    public int AttackNow
    {
        get
        {
            int value = ArmedAttack;
            if (Effects.Cry > 0) value = (int)(value * (1 + Power(Move.Cry,"buffMultiplier")));
            if (Effects.Awake > 0) value = (int)(value * (1 + Power(Move.Awaken,"atkBuff")));
            return Bless(value);
        }
    }

    public int DefenseNow => Effects.Awake > 0 ? (int)(Defense * (1 + Power(Move.Awaken,"defBuff"))) : Defense;
    public int EnemyDefense => EffectiveDefense(Math.Max(0, Foe.Defense + Effects.Armor), Effects.Shatter, Exhausted);
    private int EffectiveDefense(int defense, int shatter, bool exhausted)
    {
        if (exhausted) defense /= 2;
        return shatter > 0 ? (int)(defense * (1 - Power(Move.Break, "defReducePercent"))) : defense;
    }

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

    public int StrikePreview(int roll, int guard = 0) =>
        StrikeDamage(roll, guard, Has("agi_t3_phantom") && !Team.FirstHitUsed);

    private int StrikeDamage(int roll, int guard, bool critical)
    {
        int damage = Math.Max(1, AttackNow + roll - MeleeDefense(guard));
        if (critical) damage = CriticalStrike(damage);
        damage = ScaleDamage(damage);
        return Exhausted ? damage * 3 / 2 : damage;
    }

    // SkillSystem.execute has two distinct damage paths. The power, whirlwind
    // and counter skills apply INT and the party bonus, then roll 0..4. The
    // three specialized attacks use fixed damage and no random draw.
    private int SkillImpact(Move move, double scale, int defense, bool rallied, int roll)
    {
        if (rallied) scale *= Power(Move.Rally, "damageMultiplier");
        int damage = Math.Max(1, (int)(AttackNow * scale) - defense);
        bool magic = move is Move.Skill or Move.Wheel or Move.Counter;
        if (magic) damage = (int)(damage * (1 + Stat(3) * .005));
        damage = (int)(damage * (1 + SkillTalentBonus));
        if (magic && Joined("lina")) damage = (int)(damage * 1.10);
        return ScaleDamage(damage) + roll;
    }

    private int Hit(Move move, double scale, int defense)
    {
        bool rallied = Effects.Rally > 0;
        if (rallied) Effects.Rally--;
        int roll = move is Move.Skill or Move.Wheel or Move.Counter ? Draw(5) : 0;
        return SkillImpact(move, scale, defense, rallied, roll);
    }

    private string TechniqueTurn(Move move, bool rear, int guard, out int damage, out int heal, out int splash)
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
                damage = Hit(move, Effect("damageMultiplier"), MeleeDefense(guard));
                break;
            case Move.Wheel:
                double scale = Effect("damageMultiplier");
                damage = Hit(move, scale, EnemyDefense);
                int bleed = (int)Effect("debuffDuration");
                Effects.Bleed += bleed;
                if (HasRear)
                {
                    splash = Hit(move, scale, Escorted ? GuardDefense(0) : Rear.Defense);
                    if (!Escorted) Team.ReserveBleed += bleed;
                }
                break;
            case Move.Cry:
                Effects.Cry = (int)Effect("buffDuration") + 1;
                heal = Heal((int)(MaxHealth * Effect("healPercent")));
                return $"{art.Name}，回复 {heal} 点生命，攻击提升";
            case Move.Counter:
                damage = Hit(move, Effect("damageMultiplier"), MeleeDefense(guard));
                break;
            case Move.Break:
                damage = Hit(move, Effect("damageMultiplier"), MeleeDefense(guard));
                if (Airborne) Dragon.Guards[guard].Shatter = (int)Effect("defReduceDuration") + 1;
                else Effects.Shatter = (int)Effect("defReduceDuration") + 1;
                break;
            case Move.Awaken:
                Effects.Awake = (int)Effect("duration") + 1;
                return $"{art.Name}，攻击与防御提升，冷却加快";
            case Move.Vital:
                damage = Hit(move, Effect(ExecuteAt(guard) ? "executeMultiplier" : "damageMultiplier"), MeleeDefense(guard));
                break;
            case Move.Legend:
                Effects.UltimateUsed = true;
                int defense = (int)((rear ? Airborne ? EnemyDefense : Rear.Defense : MeleeDefense(guard)) * (1 - Effect("ignoreDefPercent")));
                if (rear)
                {
                    splash = Hit(move, Effect("damageMultiplier"), defense);
                    return $"{art.Name}贯穿前排";
                }
                damage = Hit(move, Effect("damageMultiplier"), defense);
                break;
            case Move.Rally:
                Effects.Rally += (int)Effect("rallyStacks");
                return $"{art.Name}，下 {Effects.Rally} 次技能命中伤害增加";
            default: throw new ArgumentOutOfRangeException(nameof(move));
        }
        return $"{art.Name}造成 {damage} 点伤害";
    }
}
