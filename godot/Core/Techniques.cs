using System;
using System.Linq;

namespace DragonRidge;

public record Technique(Move Move, string Name, string Description, int Level, int Cooldown);

public sealed partial class Adventure
{
    internal SkillStep AtLevel(Move move)
    {
        var ranks = Data.Skills[move];
        return ranks[^1].Level <= S.Level ? ranks[^1] : ranks[0];
    }

    private double Power(Move move, string field) => AtLevel(move).Values[field];
    private int Duration(Move move, string field) => (int)Power(move, field);
    // Only one whirlwind debuff can be active in an encounter. The saved duration
    // remains on its original property so pre-mod campaigns resume deterministically.
    public string Reach(Move move) => Data.Extra.Targets[AtLevel(move).Key];
    private string TargetOf(Move move,string actor) => move==Move.Custom ? Art(actor).Target : Reach(move);
    public bool CanAimRear(Move move,string actor="") => HasRear && (move==Move.Custom || Data.Skills.ContainsKey(move)) &&
        TargetOf(move,actor) is "ranged" or "magic" or "pierce";
    public double BackRate(Move move,string actor="") => move == Move.Legend ? 1 : TargetOf(move,actor) switch
    {
        "magic" or "ranged" => .7, "pierce" => .8, _ => 1
    };
    private bool Sweeps(Move move) => move is Move.Skill or Move.Wheel or Move.Counter && Reach(move) == "aoe";
    private bool HitOne(Move move, string actor) => move == Move.Assist ? actor != "lina" :
        move == Move.Strike || (move==Move.Custom || Data.Skills.ContainsKey(move)) && TargetOf(move,actor) is not ("self" or "aoe");

    public bool VenomWheel => Data.Extra.Ailments[AtLevel(Move.Wheel).Key] == "poison";
    private string AilmentKey => VenomWheel ? "poison" : "bleed";
    public string AilmentName => VenomWheel ? "中毒" : "流血";
    private double AilmentRate => VenomWheel ? Data.Extra.EnemyPoison : Rules.EnemyBleedDmgPercent;
    private long BleedLimit => (long)Effects.TotalRounds * Duration(Move.Wheel, "debuffDuration");
    public bool CanExecute => ExecuteAt(0);
    public int ExecuteLimit => (int)Math.Ceiling((Airborne ? EscortFoe.Hp : Foe.Hp) * Power(Move.Vital, "executeThreshold")) - 1;
    public bool ExecuteAt(int guard) => (Airborne ? Dragon.Guards[guard].Health : Battle.Health) <= ExecuteLimit;
    public bool ShowArts => Data.Extra.Arts.Count>0 || S.Level >= 3 || Data.Skills.Any(p => p.Key != Move.Skill && S.Level >= p.Value[0].Level);
    public Technique[] Arts => Data.Skills.Keys.Select(Describe).ToArray();

    public Technique Describe(Move move)
    {
        var rank = AtLevel(move);
        if (Data.Extra.Programs.ContainsKey(rank.Key)) return new(move,rank.Name,SkillText(move),rank.Level,rank.Cooldown);
        double Effect(string name) => rank.Values[name];
        string description = move switch
        {
            Move.Skill => $"{Effect("damageMultiplier")} 倍攻击",
            Move.Wheel => $"全体 {Effect("damageMultiplier")} 倍，{AilmentName} {Effect("debuffDuration")} 回合",
            Move.Cry => $"回血 {Effect("healPercent"):0%}，攻 +{Effect("buffMultiplier"):0%} 持续 {Effect("buffDuration")} 回合",
            Move.Counter => $"生命 <{Effect("hpThresholdPercent"):0%} 时，{Effect("damageMultiplier")} 倍攻击",
            Move.Break => $"敌防御 -{Effect("defReducePercent"):0%} 持续 {Effect("defReduceDuration")} 回合",
            Move.Legend => $"{Effect("damageMultiplier")} 倍，可穿透 {Effect("ignoreDefPercent"):0%} 防御",
            Move.Awaken => $"攻 +{Effect("atkBuff"):0%} 防 +{Effect("defBuff"):0%}，冷却加速",
            Move.Vital => $"敌生命 <{Effect("executeThreshold"):0%} 时 {Effect("executeMultiplier")} 倍",
            Move.Rally => $"下 {Effect("rallyStacks")} 次技能命中伤害 ×{Effect("damageMultiplier")}",
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };
        if (move == Move.Wheel && !Sweeps(move)) description = description[2..];
        if (move != Move.Wheel && Sweeps(move)) description = "全体 " + description;
        if (Reach(move) is "ranged" or "magic" || move != Move.Legend && Reach(move) == "pierce")
            description = "远程 " + description;
        return new(move, rank.Name, description, rank.Level, rank.Cooldown);
    }

    public string SkillText(Move move) => Data.Extra.Terms["skill_desc_" + AtLevel(move).Key["skill_".Length..]];
    public bool Enhanced(Move move) => AtLevel(move) != Data.Skills[move][0];
    public int Cost(Move move)
    {
        if (Data.Extra.Costs.TryGetValue(AtLevel(move).Key,out int cost)) return cost;
        if (move == Move.Legend) return Rules.EnergyMax;
        return Enhanced(move) ? 0 : Data.EnergyCost;
    }
    private int LimitedArts => Data.Skills.Where(p=>p.Key!=Move.Legend && p.Value.Any(step=>Data.Extra.Once.Contains(step.Key)))
        .Sum(p=>1 << (int)p.Key);
    private bool SwordGuard => !L.Classic && S.Level >= 13;
    public string GuardName => SwordGuard ? "剑阵·守护" : "防御";
    public int GuardBonus => Data.DefenseBonus + (int)PassiveValue("defendExtraDef") + (SwordGuard ? Defense / 2 : 0);
    public string SkillState(Technique art)
    {
        if (S.Level < art.Level) return $"{art.Level} 级解锁";
        if (Dragon.Afraid) return "恐惧中";
        if (Effects.Stun > 0) return "眩晕中";
        if (art.Move == Move.Legend ? Effects.UltimateUsed : (Effects.SpentArts & (1 << (int)art.Move)) != 0)
            return "已施放";
        if (art.Move == Move.Skill && Battle.Cooldown > 0) return $"冷却 {Battle.Cooldown}";
        if (Effects.Timers.TryGetValue(art.Move, out int turns)) return $"冷却 {turns}";
        if (Data.Extra.Programs.TryGetValue(AtLevel(art.Move).Key,out var plan))
        {
            if (plan.Below>0 && S.Health>=MaxHealth*plan.Below) return "生命过高";
        }
        else if (art.Move == Move.Counter && S.Health >= MaxHealth * Power(Move.Counter, "hpThresholdPercent")) return "生命过高";
        return Battle.Energy < Cost(art.Move) ? "能量不足" : "";
    }

    public bool Can(Move move)
    {
        if (S.Stage != Stage.Battle) return false;
        if (MustRecover) return move == Move.Recover;
        return move switch
        {
            Move.Strike or Move.Guard => true,
            Move.Recover or Move.Assist or Move.Custom => false,
            Move.Escape => EscapePercent > 0,
            Move.Potion => S.Potions > 0 && S.Health < MaxHealth,
            _ => SkillState(Describe(move)) == ""
        };
    }

    private void TickSkills()
    {
        int step = Effects.Awake > 0 ? 1 + Duration(Move.Awaken, "cdAccel") : 1;
        step+=(int)Buff("haste");
        var extra=Effects.Arts.Cooldown;
        foreach (var id in extra.Keys.ToArray())
        {
            if (extra[id]<=step) extra.Remove(id);
            else extra[id]-=step;
        }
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
            return Bless((int)(value*(1+Buff("atk"))));
        }
    }

    public int DefenseNow => (int)((Effects.Awake > 0 ? (int)(Defense * (1 + Power(Move.Awaken,"defBuff"))) : Defense)*(1+Buff("def")));
    private double LeadDefense
    {
        get
        {
            double defense=Math.Max(0,Foe.Defense+Effects.Armor);
            if (Effects.Phase==2 && KnightDuel) defense=FrenzyDefense(defense);
            return EffectiveDefense(defense,Effects.Shatter,Exhausted);
        }
    }
    private double SkillDefense => Effects.Wounds.Reduce(LeadDefense);
    // A normal attack floors its damage after subtracting defense.
    public int EnemyDefense => (int)Math.Ceiling(SkillDefense);
    private double EffectiveDefense(double defense, int shatter, bool exhausted)
    {
        if (exhausted) defense = Math.Floor(defense/2);
        return shatter > 0 ? Math.Floor(defense * (1 - Power(Move.Break, "defReducePercent"))) : defense;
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
    private int SkillImpact(Move move, double scale, double defense, bool rallied, int roll, bool back)
    {
        if (rallied) scale *= Power(Move.Rally, "damageMultiplier");
        double raw = Math.Max(1, Math.Floor(AttackNow * scale) - defense);
        bool magic = move is Move.Skill or Move.Wheel or Move.Counter;
        if (magic) raw = Math.Floor(raw * (1 + Stat(3) * .005));
        int damage = (int)(raw * (1 + SkillTalentBonus));
        if (magic && Joined("lina")) damage = (int)(damage * 1.10);
        damage = ScaleDamage(damage);
        return (back ? (int)(damage * BackRate(move)) : damage) + roll;
    }

    private int Hit(Move move, double scale, double defense, bool back = false)
    {
        bool rallied = Effects.Rally > 0;
        if (rallied) Effects.Rally--;
        int roll = 0;
        if (move is Move.Skill or Move.Wheel or Move.Counter)
            roll = Data.Extra.Bonuses.TryGetValue(AtLevel(move).Key,out var limits)
                ? limits[0] + Draw(limits[1]-limits[0]+1) : Draw(5);
        return SkillImpact(move, RallyPower(scale), defense, rallied, roll, back);
    }

    private void Pay(Move move)
    {
        var art=AtLevel(move);
        Battle.Energy -= Cost(move);
        if (Data.Extra.Once.Contains(art.Key))
        {
            if (move == Move.Legend) Effects.UltimateUsed = true;
            else Effects.SpentArts |= 1 << (int)move;
        }
        if (move == Move.Skill) Battle.Cooldown = art.Cooldown;
        else if (art.Cooldown > 0) Effects.Timers.Add(move, art.Cooldown);
    }

    private string TechniqueTurn(Move move, bool rear, int guard, out int damage, out int heal, out int splash)
    {
        var art = AtLevel(move);
        double Effect(string name) => art.Values[name];
        Pay(move);
        splash = heal = damage = 0;
        switch (move)
        {
            case Move.Cry:
                Effects.Cry = (int)Effect("buffDuration") + 1;
                heal = Heal((int)(MaxHealth * Effect("healPercent")));
                return $"{art.Name}，回复 {heal} 点生命，攻击提升";
            case Move.Awaken:
                Effects.Awake = (int)Effect("duration") + 1;
                return $"{art.Name}，攻击与防御提升，冷却加快";
            case Move.Rally:
                Effects.Rally += (int)Effect("rallyStacks");
                return $"{art.Name}，下 {Effects.Rally} 次技能命中伤害增加";
        }

        // In a full formation Focus has already selected the victim. The pass ambush and
        // the dragon store the second enemy separately, and swap rows during flight.
        bool all = Sweeps(move);
        bool reserve = rear && !Airborne;
        bool guardHit = Airborne && !rear && !all || Escorted && reserve;
        bool back = rear || InFormation && Line.Lead >= Layout.Front;
        double defense = guardHit ? GuardDefense(guard) : reserve ? ReserveDefense : SkillDefense;
        bool execute = move == Move.Vital && (guardHit ? Dragon.Guards[guard].Health < EscortFoe.Hp * Effect("executeThreshold") :
            reserve ? RearHealth < Rear.Hp * Effect("executeThreshold") : Battle.Health < Foe.Hp * Effect("executeThreshold"));
        double scale = Effect(execute ? "executeMultiplier" : "damageMultiplier");
        if (move == Move.Legend) defense = (int)(defense * (1 - Effect("ignoreDefPercent")));
        int hit = Hit(move,scale,defense,back);
        if (rear) splash = hit;
        else damage = hit;
        if (all && !InFormation && HasRear) splash = Hit(move,scale,Escorted ? GuardDefense(0) : ReserveDefense);

        if (move == Move.Wheel)
        {
            int turns = (int)Effect("debuffDuration");
            if (!reserve && !guardHit) Effects.Bleed += turns;
            if (!Escorted && !InFormation && (reserve || all && HasRear)) Team.ReserveBleed += turns;
        }
        if (move == Move.Break)
        {
            int turns = (int)Effect("defReduceDuration") + 1;
            if (guardHit) Dragon.Guards[guard].Shatter = turns;
            else if (reserve) Team.ReserveShatter = turns;
            else Effects.Shatter = turns;
        }
        if (rear) return move == Move.Legend ? $"{art.Name}贯穿前排" : $"{art.Name}直击后排";
        return $"{art.Name}造成 {hit} 点伤害";
    }
}
