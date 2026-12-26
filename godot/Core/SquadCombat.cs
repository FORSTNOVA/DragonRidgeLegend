using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    public double PreserveChance => Stat(4) * .004;
    public bool Inspired(string key) => Stat(4) >= 40 && Team.Allies[key].Hp > 0 &&
        Team.Allies[key].Hp * 10 < Member(key).Hp * 3;
    private int ReceivedBy(string target, int damage) =>
        target != "hero" && Inspired(target) ? damage * 7 / 10 : damage;

    private string PrepareAllies()
    {
        G.Battle = new SquadBattle { Shield = ShieldCapacity };
        foreach (var id in G.Lineup.Keys) Team.Allies.Add(id, new Ally { Hp = Member(id).Hp });
        if (!Joined("elena")) return "";
        int gain = Heal(MaxHealth / 20);
        return gain == 0 ? "" : $"艾琳娜的魔力共鸣恢复 {gain} 点生命。";
    }

    // The pass ambush and standard dragon wave share two enemy slots.
    // Classic flight keeps the dragon targetable behind its guards (Flight.cs).
    public bool HasRear => InFormation ? BackProtected : Escorted || P.Formation.Count > 0 && (Foe.Key, Data.Foes[P.Formation[0]].Key) is
        ("bandit_scout", "mountain_bandit") or ("fire_lizard", "fire_lizard");
    public Monster Rear => InFormation ? AtSlot(FirstRear.Slot) : Escorted ? EscortFoe : EnemyAt(P.Formation[0], Area);
    private int ReserveDefense => (int)Effects.Reserve.Reduce(EffectiveDefense(Rear.Defense,Team.ReserveShatter,false));
    public int RearHealth => InFormation ? FirstRear.Health : Escorted ? Dragon.Guards[0].Health : Rear.Hp - Team.ReserveDamage;
    public bool CanReachBack(string key) => HasRear && key is "elena" or "adrian" or "silverwing" or "alwyn";

    private void DamageRear(int damage)
    {
        Team.ReserveDamage += damage;
        if (Team.ReserveDamage >= Rear.Hp)
        {
            Effects.Fallen.Add(P.Formation[0]);
            P.Formation.RemoveAt(0);
            Team.ReserveShatter = Team.ReserveBleed = Team.ReserveDamage = 0;
            Effects.Reserve=new();
        }
    }

    private IEnumerable<(string Key, bool Front, double Con, int Life)> Targets()
    {
        yield return ("hero", HeroFront, Stat(2), S.Health);
        foreach (var (key, ally) in Team.Allies)
            if (ally.Hp > 0)
                yield return (key, InFront(key), key switch { "mordred" => 16, "alwyn" => 20, _ => 0 }, ally.Hp);
    }

    // Melee presses the weakest constitution in the front row. Projectiles seek
    // the most injured back-row unit. Stable ordering also resolves ties on load.
    private string MeleeTarget => Targets().OrderByDescending(t => t.Front).ThenBy(t => t.Con).First().Key;

    public string TargetKey
    {
        get
        {
            if (Team.Allies.Count == 0) return "hero";
            if (WideAttack) return AffectedRank()[0];
            if (Battle.Intent==Intent.Pattern) return ActiveBossMove.Target switch
            {
                "hero" => "hero",
                "highestHp" => Targets().MaxBy(t => t.Life).Key,
                "falling" => FireTarget(),
                "melee" => MeleeTarget,
                "ranged" => Targets().OrderBy(t=>t.Front).ThenBy(t=>t.Life).First().Key,
                _ => throw new InvalidOperationException("Invalid single-target move.")
            };
            if (Battle.Intent == Intent.Frenzy) return "hero";
            if (Battle.Intent == Intent.Claws) return MeleeTarget;
            if (Battle.Intent == Intent.FallingFire) return FireTarget();
            if (Battle.Intent == Intent.Roar) return Targets().MaxBy(t => t.Life).Key;
            bool ranged = Data.Extra.Aim.TryGetValue(Foe.Key,out var aim) ? aim is "ranged" or "magic" :
                Battle.Intent == Intent.Poison ||
                Battle.Intent == Intent.Special && Foe.Special is "darkBolt" or "shadowCurse" or
                "boulderThrow" or "crystalShard" or "voidBolt" or "profaneLight" or "boneLance";
            return ranged ? Targets().OrderBy(t => t.Front).ThenBy(t => t.Life).First().Key
                : MeleeTarget;
        }
    }
    public string TargetName => TargetKey == "hero" ? Data.Hero.Name : Member(TargetKey).Name;

    public string AssistReason(string key)
    {
        if (S.Stage != Stage.Battle || !Joined(key)) return "未出战";
        var ally = Team.Allies[key];
        if (ally.Hp == 0) return "已倒下";
        if (Dragon.Afraid) return "恐惧中";
        if (ally.Stun > 0 || Effects.Stun > 0) return "眩晕中";
        return ally.Cooldown > 0 ? $"冷却 {ally.Cooldown}" : "";
    }

    public Exchange Assist(string key, bool rear = false, int guard = 0)
    {
        var reason = AssistReason(key);
        if (reason != "" || rear && !CanReachBack(key))
            throw new InvalidOperationException($"Illegal assist by {key}, rear={rear}: {reason}.");
        return Resolve(Move.Assist, key, rear, guard);
    }

    private void TickAllies()
    {
        foreach (var ally in Team.Allies.Values)
        {
            if (ally.Cooldown > 0) ally.Cooldown--;
            if (ally.Stun > 0) ally.Stun--;
        }
    }

    private void TickAllyDamage(ref string log)
    {
        foreach (var (key,ally) in Team.Allies)
        {
            if (ally.Hp>0 && ally.Poison>0)
            {
                ally.Poison--;
                var member=Member(key);
                int loss=Math.Min(ally.Hp,Math.Max(1,member.Hp/25));
                ally.Hp-=loss;
                log+=$"，{member.Name}毒伤 {loss}"+(ally.Hp==0 ? " 倒下" : "");
            }
            if (ally.Hp>0 && ally.Burn>0)
            {
                ally.Burn--;
                var member=Member(key);
                int loss=Math.Min(ally.Hp,Math.Max(1,member.Hp/20));
                ally.Hp-=loss;
                log+=$"，{member.Name}受到 {loss} 点灼烧伤害"+(ally.Hp==0 ? " 倒下" : "");
            }
        }
    }

    private string AssistTurn(string key, bool rear, out int damage, out int splash, out int heal)
    {
        var member = Member(key);
        Team.Allies[key].Cooldown = member.Cooldown;
        int strength = key switch
        {
            "elena" => Attack * 12 / 10 + 5,
            "mordred" => Attack * 15 / 10 + 8,
            "adrian" => Attack * 8 / 10,
            "silverwing" => Attack * 25 / 10 + 15,
            "alwyn" => Attack * 15 / 10 + 5,
            "lina" => Attack * 18 / 10 + 8,
            _ => throw new ArgumentException($"Unknown ally {key}.")
        };
        heal = key == "adrian" ? Heal(MaxHealth * 15 / 100) : 0;
        if (Exhausted) strength = strength * 3 / 2;
        damage = rear ? 0 : strength;
        splash = 0;
        string log = $"{member.Name} · {member.Skill}";
        if (!rear) log += $"造成 {damage} 点伤害";
        if (rear || key == "lina" && !InFormation && HasRear)
        {
            splash = key switch { "lina" => strength, "alwyn" => strength * 8 / 10, _ => strength * 7 / 10 };
            if (InFormation)
            {
                (damage, splash) = (splash, 0);
                log += $"贯穿后排，造成 {damage} 点伤害";
            }
        }
        if (key == "mordred") log += "，敌人眩晕";
        if (heal > 0) log += $"，回复 {heal}";
        return log;
    }

    private int ReceiveBlow(string target, Blow hit, string action, TurnEvents? primary, ref string log, ref bool phaseChanged,
        Hatchling? guard = null)
    {
        int damage = hit.Damage;
        if (target == "hero")
        {
            Team.Shield -= hit.Blocked;
            S.Health -= damage;
            Battle.Energy += Math.Min(Rules.EnergyGainOnHitMax, (int)(damage * Rules.EnergyGainOnHitRatio));
            log += "。" + action + (damage > 0 ? $"造成 {damage} 点伤害" : "");
        }
        else
        {
            var ally = Team.Allies[target];
            if (Inspired(target)) log += "。王者鼓舞，受伤降低三成";
            ally.Hp = Math.Max(0, ally.Hp - damage);
            log += $"。{action}击中{Member(target).Name} -{damage}";
        }
        // Only the front enemy can inflict statuses. The two reserve enemies
        // use ordinary attacks or the bandit's armor-piercing ambush.
        if (primary != null) log += OnHit(hit.Raw, target, primary);
        if (hit.Blocked > 0) log += $"，护盾吸收 {hit.Blocked}";
        if (target != "hero")
        {
            if (Team.Allies[target].Hp == 0) log += "，倒下";
        }
        else
        {
            if (S.Health <= 0) ProtectHero(ref log);
            if (Has("con_t3_thorns") && damage > 0 && (primary == null || Battle.Health > 0))
            {
                int thorns = Math.Max(1, damage / 10);
                if (guard != null) DamageGuard(guard, thorns);
                else if (primary == null) DamageRear(thorns);
                else phaseChanged = ChangePhase(thorns);
                log += $"，反伤 {thorns}";
            }
        }
        return damage;
    }

    private RearBlow CounterFromRear(bool guarding, ref string log, ref bool phaseChanged)
    {
        string target = MeleeTarget;
        bool bandit = Rear.Key == "mountain_bandit";
        if (bandit && target == "hero" && Roll() < DodgeChance)
        {
            log += "。你闪开了后排攻击";
            return new(target, "闪避", 0, true);
        }
        bool ambush = bandit && Roll() < Data.SpecialChance;
        string action = Rear.Name + (ambush ? "伏击" : "追击");
        int defense = TargetDefense(target, guarding);
        int power = ambush ? FoePower(Rear.Attack) * 2 - defense / 2 : FoePower(Rear.Attack) + Draw(bandit ? 4 : 3) - defense;
        int damage = ReceiveBlow(target, CalculateHit(target,Math.Max(1,power),false), action, null, ref log, ref phaseChanged);
        return new(target, action, damage, false);
    }

    private void ProtectHero(ref string log)
    {
        if (Team.DeathSaves < SecondChances)
        {
            Team.DeathSaves++;
            S.Health = 1;
            log += "，免死生效";
        }
        else if (!L.WillSaved && DiscoveryRoll() < Stat(5) * .008)
        {
            L.WillSaved = true;
            S.Health = 1;
            log += "，意志让你撑住了最后一击";
        }
        else if (Joined("silverwing") && Roll() < .30)
        {
            S.Health = 1;
            log += "，银翼挡下致命一击";
        }
    }
}
