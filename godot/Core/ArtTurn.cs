using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    // Status travels with an enemy, even when the lead changes or two seats share the same template.
    private sealed record ArtTarget(Monster Foe,int Health,double Defense,Wounds Wounds,bool Front,int Bleed,int Shatter)
    {
        public int Damage { get; set; }
        public int Remaining=>Math.Max(0,Health-Damage);
    }

    private sealed class CastResult
    {
        public bool Critical;
        public int Healed;
        public readonly Dictionary<Wounds,int> Damage=[];
        public int Against(Wounds target)=>Damage.TryGetValue(target,out int n) ? n : 0;
    }

    private IEnumerable<ArtTarget> ArtTargets(string target,bool rear,int guard)
    {
        if (target=="self") yield break;
        bool all=target=="aoe";
        bool primary=InFormation || !HasRear || rear==Airborne;
        if (all || primary)
            yield return new(Foe,Battle.Health,LeadDefense,
                Effects.Wounds,InFormation ? Line.Lead<Layout.Front : !Airborne,Effects.Bleed,Effects.Shatter);
        if (InFormation)
        {
            if (all)
                foreach (var unit in Line.Others.OrderBy(u=>u.Slot))
                {
                    var monster=AtSlot(unit.Slot);
                    yield return new(monster,unit.Health,EffectiveDefense(Math.Max(0,monster.Defense+unit.Armor),unit.Shatter,false),
                        unit.Wounds,unit.Slot<Layout.Front,unit.Bleed,unit.Shatter);
                }
        }
        else if (Escorted)
        {
            for (int i=0;i<Dragon.Guards.Count;i++)
                if (all || !primary && i==guard)
                {
                    var unit=Dragon.Guards[i];
                    yield return new(EscortFoe,unit.Health,EffectiveDefense(EscortFoe.Defense,unit.Shatter,false),
                        unit.Wounds,Airborne,unit.Bleed,unit.Shatter);
                }
        }
        else if (HasRear && (all || rear))
            yield return new(Rear,RearHealth,EffectiveDefense(Rear.Defense,Team.ReserveShatter,false),Effects.Reserve,false,
                Team.ReserveBleed,Team.ReserveShatter);
    }

    private bool StepAllowed(ArtStep step,ArtTarget? target)
    {
        bool met=step.When switch
        {
            null=>true,
            {Kind:"flag"} t=>Flag(t.Key),
            {Kind:"not_flag"} t=>!Flag(t.Key),
            {Kind:"self_poisoned"}=>Battle.Poison>0,
            {Kind:"energy_at_least"} t=>Battle.Energy>=t.Value,
            {Kind:"combo_at_least"} t=>Battle.Combo>=t.Value,
            {Kind:"round_at_least"} t=>Round>=t.Value,
            {Kind:"self_hp_below"} t=>S.Health<MaxHealth*t.Value,
            {Kind:"self_hp_at_least"} t=>S.Health>=MaxHealth*t.Value,
            {Kind:"target_hp_below"} t=>target!.Remaining<target.Foe.Hp*t.Value,
            {Kind:"target_hp_at_least"} t=>target!.Remaining>=target.Foe.Hp*t.Value,
            {Kind:"target_front"}=>target!.Front,
            {Kind:"target_back"}=>!target!.Front,
            {Kind:"target_boss"}=>target!.Foe.Boss,
            {Kind:"target_has"} t=>target!.Wounds.Marks.ContainsKey(t.Key) ||
                t.Key=="shatter" && target.Shatter>0 || t.Key==AilmentKey && target.Bleed>0,
            _=>throw new InvalidDataException($"Unknown skill condition {step.When.Kind}.")
        };
        return met && (step.Chance==1 || step.Chance>0 && Roll()<step.Chance);
    }

    private int ArtHit(ArtStep step,ArtTarget target,double rate,CastResult result)
    {
        double armor=target.Wounds.Reduce(target.Defense);
        if (step.Pierce>0) armor=Math.Floor(armor*(1-step.Pierce));
        double power=RallyPower(step.Value);
        if (Effects.Rally>0)
        {
            Effects.Rally--;
            power*=Power(Move.Rally,"damageMultiplier");
        }
        int damage=Math.Max(1,(int)Math.Floor(Math.Floor(AttackNow*power)-armor));
        if (step.Critical && Roll()<CritChance)
        {
            result.Critical=true;
            damage=CriticalStrike(damage);
        }
        int bonus=step.Min==step.Max ? step.Min : step.Min+Draw(step.Max-step.Min+1);
        return Math.Max(1,(int)(ScaleDamage((int)(damage*(1+SpellBonus)))*rate)+bonus);
    }

    private CastResult ExecuteArt(Move move,string id,bool rear,int guard,ArtProgram program,out string log)
    {
        string target;
        if (move==Move.Custom)
        {
            var art=Art(id);
            Pay(art);
            log=art.Name;
            target=art.Target;
        }
        else
        {
            Pay(move);
            log=AtLevel(move).Name;
            target=Reach(move);
        }
        var result=new CastResult();
        var targets=ArtTargets(target,rear,guard).ToArray();
        // A rear slot stays in that row for conditions after its protectors fall.
        // Only an attack aimed through a living front line pays the reach penalty.
        double rate=rear ? BackRate(move,id) : 1;
        foreach (var step in program.Steps)
        {
            if (step.Enemy)
            {
                int sum=0, hits=0;
                foreach (var enemy in targets)
                {
                    if (enemy.Remaining==0 || !StepAllowed(step,enemy)) continue;
                    if (step.Op=="hit")
                    {
                        for (int n=0;n<step.Count && enemy.Remaining>0;n++)
                        {
                            int damage=ArtHit(step,enemy,rate,result);
                            enemy.Damage+=damage;
                            sum+=damage;
                            hits++;
                        }
                    }
                    else
                    {
                        int extra=step.Op=="shatter" ? 1 : 0;
                        enemy.Wounds.Marks[step.Op]=new(step.Value,step.Count+extra);
                        hits++;
                    }
                }
                if (hits>0) log+=step.Op=="hit" ? $"，命中 {hits} 次（伤害 {sum}）" : $"，{StatusName(step.Op)}持续 {step.Count} 回合";
            }
            else if (StepAllowed(step,null))
            {
                switch (step.Op)
                {
                    case "drain":
                    case "heal":
                        int basis=step.Op=="heal" ? MaxHealth : targets.Sum(e=>e.Health-e.Remaining);
                        int gained=Heal((int)(basis*step.Value));
                        result.Healed+=gained;
                        log+=$"，恢复 {gained} 点生命";
                        break;
                    case "shield":
                        int before=Team.Shield;
                        Team.Shield=Math.Min(Math.Max(MaxHealth,ShieldCapacity),Team.Shield+(int)(MaxHealth*step.Value));
                        log+=$"，护盾 +{Team.Shield-before}";
                        break;
                    case "energy":
                        int old=Battle.Energy;
                        Battle.Energy=Math.Min(Rules.EnergyMax,Battle.Energy+(int)step.Value);
                        log+=$"，能量 +{Battle.Energy-old}";
                        break;
                    case "cleanse":
                        Battle.Poison=Dragon.Burn=0;
                        log+="，净化中毒和灼烧";
                        break;
                    case "atk" or "def" or "haste" or "rally":
                        int extra=step.Op=="rally" ? 0 : 1;
                        Effects.Arts.Buffs[step.Op]=new(step.Value,step.Count+extra);
                        log+=$"，{StatusName(step.Op)} {step.Count}";
                        break;
                    default: throw new InvalidDataException($"Unknown art step {step.Op}.");
                }
            }
        }
        foreach (var enemy in targets) result.Damage.Add(enemy.Wounds,enemy.Damage);
        return result;
    }
}
