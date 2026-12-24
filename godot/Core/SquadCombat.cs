using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    private string PrepareAllies()
    {
        G.Battle = new SquadBattle { Shield = ShieldCapacity };
        foreach (var id in G.Lineup.Keys) Team.Allies.Add(id, new Ally { Hp = Member(id).Hp });
        if (!Joined("elena")) return "";
        int gain = Heal(MaxHealth / 20);
        return gain == 0 ? "" : $"艾琳娜的魔力共鸣恢复 {gain} 点生命。";
    }

    // The pair in the pass and the dragon's two summons are present at once.
    // The airborne boss remains untargetable until both summons fall.
    public bool HasRear => P.Formation.Count > 0 && (Foe.Key, Data.Foes[P.Formation[0]].Key) is
        ("bandit_scout", "mountain_bandit") or ("fire_lizard", "fire_lizard");
    public Monster Rear => Data.Foes[P.Formation[0]];
    public int RearHealth => Rear.Hp - Team.ReserveDamage;
    public bool CanReachBack(string key) => HasRear && key is "elena" or "adrian" or "silverwing" or "alwyn";

    private void DamageRear(int damage)
    {
        Team.ReserveDamage += damage;
        if (Team.ReserveDamage >= Rear.Hp)
        {
            Effects.Fallen.Add(P.Formation[0]);
            P.Formation.RemoveAt(0);
            Team.ReserveBleed = Team.ReserveDamage = 0;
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
            bool ranged = Battle.Intent is Intent.Barrage or Intent.Poison ||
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
        if (ally.Stun > 0 || Effects.Stun > 0) return "眩晕中";
        return ally.Cooldown > 0 ? $"冷却 {ally.Cooldown}" : "";
    }

    public Exchange Assist(string key, bool rear = false)
    {
        var reason = AssistReason(key);
        if (reason != "" || rear && !CanReachBack(key))
            throw new InvalidOperationException($"Illegal assist by {key}, rear={rear}: {reason}.");
        return Resolve(Move.Assist, key, rear);
    }

    private void TickAllies()
    {
        foreach (var ally in Team.Allies.Values)
        {
            if (ally.Cooldown > 0) ally.Cooldown--;
            if (ally.Stun > 0) ally.Stun--;
        }
    }

    private void AllyPoison(ref string log)
    {
        foreach (var (key, ally) in Team.Allies)
            if (ally.Hp > 0 && ally.Poison > 0)
            {
                ally.Poison--;
                var member = Member(key);
                int loss = Math.Min(ally.Hp, Math.Max(1, member.Hp / 25));
                ally.Hp -= loss;
                log += $"，{member.Name}毒伤 {loss}" + (ally.Hp == 0 ? " 倒下" : "");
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
        damage = rear ? 0 : strength;
        splash = 0;
        string log = $"{member.Name} · {member.Skill}";
        if (!rear) log += $"造成 {damage} 点伤害";
        if (rear || key == "lina" && HasRear)
            splash = key switch { "lina" => strength, "alwyn" => strength * 8 / 10, _ => strength * 7 / 10 };
        if (key == "mordred") log += "，敌人眩晕";
        if (heal > 0) log += $"，回复 {heal}";
        return log;
    }

    private int ReceiveBlow(string target, int damage, string action, bool rear, ref string log, ref bool phaseChanged)
    {
        int blocked = 0;
        if (target == "hero")
        {
            blocked = Math.Min(Team.Shield, damage);
            Team.Shield -= blocked;
            damage -= blocked;
            S.Health -= damage;
            Battle.Energy += Math.Min(30, damage / 2);
            log += "。" + action + (damage > 0 ? $"造成 {damage} 点伤害" : "");
        }
        else
        {
            var ally = Team.Allies[target];
            ally.Hp = Math.Max(0, ally.Hp - damage);
            log += $"。{action}击中{Member(target).Name} -{damage}";
        }
        // Only the front enemy can inflict statuses. The two reserve enemies
        // use ordinary attacks or the bandit's armor-piercing ambush.
        if (!rear) log += OnHit(damage, target);
        if (blocked > 0) log += $"，护盾吸收 {blocked}";
        if (target != "hero")
        {
            if (Team.Allies[target].Hp == 0) log += "，倒下";
        }
        else
        {
            if (S.Health <= 0) ProtectHero(ref log);
            if (Has("con_t3_thorns") && damage > 0 && (rear || Battle.Health > 0))
            {
                int thorns = Math.Max(1, damage / 10);
                if (rear) DamageRear(thorns);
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
        int damage = ReceiveBlow(target, Math.Max(1, power), action, true, ref log, ref phaseChanged);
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
        else if (Joined("silverwing") && Roll() < .30)
        {
            S.Health = 1;
            log += "，银翼挡下致命一击";
        }
    }
}
