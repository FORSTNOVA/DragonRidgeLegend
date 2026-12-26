using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed class Hatchling
{
    public required int Health { get; set; }
    public int Bleed { get; set; }
    public int Shatter { get; set; }
    public Wounds Wounds { get; set; }=new();
}

public sealed partial class Adventure
{
    // On the original difficulty the dragon remains the active combatant while
    // its escorts change rows. Only the escorts are targeted by ordinary melee.
    private int LizardIndex => Array.FindIndex(Data.Foes, m => m.Key == "fire_lizard");
    private int GuardIndex => CustomBoss ? BossPlan.Guard : LizardIndex;
    private Monster EscortFoe => EnemyAt(GuardIndex,Area);
    public bool Escorted => Dragon.Guards.Count > 0;
    public bool Airborne => Escorted && (CustomBoss || Effects.Phase == 2);
    public string EscortHealth => string.Join(" · ", Dragon.Guards.Select(l => l.Health));
    public int GuardDefense(int index) => DefenseOf(Dragon.Guards[index]);
    private int DefenseOf(Hatchling guard) => guard.Wounds.Reduce(EffectiveDefense(EscortFoe.Defense, guard.Shatter, false));
    private int MeleeDefense(int index) => Airborne ? GuardDefense(index) : EnemyDefense;
    public bool AimAtEscort(Move move, string actor, bool rear) =>
        Airborne ? !rear && HitOne(move,actor) : rear;

    public bool ChooseGuard(Move move, string actor, bool rear) =>
        Airborne && Dragon.Guards.Count > 1 && AimAtEscort(move, actor, rear);

    private void ValidateEscorts(string file)
    {
        bool native=L.Classic && S.Stage==Stage.Battle && Foe.Key=="netharion" &&
            Effects.Phase!=3 && Dragon.Guards.Count<=(Effects.Phase==1 ? 1 : 3);
        if (Escorted && (!CustomBoss && !native || P.Formation.Count != 0 ||
            Team.ReserveBleed != 0 || Team.ReserveDamage != 0 ||
            Dragon.Guards.Any(l => l is null || l.Health < 1 || l.Health > EscortFoe.Hp || l.Bleed < 0 ||
                l.Bleed > BleedLimit || l.Shatter < 0 || l.Shatter > Duration(Move.Break,"defReduceDuration"))))
            throw new InvalidDataException($"Invalid escorts in {file}.");
    }

    private void CallGuards(int count)
    {
        for (int i=0; i<count; i++) Dragon.Guards.Add(new Hatchling { Health = EscortFoe.Hp });
    }

    private void TakeFlight()
    {
        CallGuards(2);
        int threshold = Foe.Hp * 26 / 100;
        int carried = Math.Min(Effects.Excess, Battle.Health - threshold);
        Battle.Health -= carried;
        Effects.Excess -= carried;
        Effects.Shatter = Effects.Bleed = 0;
        Effects.Wounds=new();
        Battle.Log = $"魔龙飞至后排，前方有 {Dragon.Guards.Count} 只火蜥蜴。用旋风斩或远程技能打击后排！";
    }

    private void DamageGuard(Hatchling target, int amount)
    {
        target.Health -= amount;
        if (target.Health <= 0)
        {
            Dragon.Guards.Remove(target);
            Effects.Fallen.Add(GuardIndex);
        }
    }

    private void HitEscorts(Hatchling[] guards, Move move, string actor, int damage, int index, CastResult? cast, TurnEvents events, ref string log)
    {
        bool all = Sweeps(move) || actor == "lina";
        int hits = 0, losses = 0;
        for (int i = 0; i < guards.Length; i++)
        {
            var guard = guards[i];
            int hit = all || i == index ? damage : 0;
            if (cast!=null) hit=cast.Against(guard.Wounds);
            else if (Sweeps(move) && i > 0)
                hit = Hit(move,Power(move,"damageMultiplier"), DefenseOf(guard));
            hit+=HurtOverTime(guard.Wounds,EscortFoe,events,ref log);
            if (cast==null && move == Move.Wheel && (all || i == index && damage > 0)) guard.Bleed += Duration(move, "debuffDuration");
            if (guard.Bleed > 0)
            {
                hit += Math.Max(1, (int)(EscortFoe.Hp * AilmentRate));
                guard.Bleed--;
            }
            if (guard.Shatter > 0) guard.Shatter--;
            if (hit > 0)
            {
                DamageGuard(guard, hit);
                hits++;
                if (guard.Health <= 0) losses++;
            }
        }
        if (hits > 0) log += $"，命中{EscortFoe.Name} {hits} 只" + (losses > 0 ? $"，击倒 {losses} 只" : "");
    }

    // Each living lizard gets a separate hit, including shields, retaliation,
    // death saves and retargeting when the front line falls.
    private RearBlow? EscortTurns(Hatchling[] front, bool guarding, ref string log, ref bool phaseChanged)
    {
        if (!CustomBoss && Effects.Phase == 2)
        {
            int count = Battle.Intent == Intent.FallingFire ? 2 : 1;
            if (Dragon.Guards.Count < count)
            {
                log += $"。魔龙补召 {count-Dragon.Guards.Count} 只火蜥蜴";
                CallGuards(count-Dragon.Guards.Count);
            }
        }
        string attack=$"{EscortFoe.Name}追击";
        RearBlow? blows = null;
        int nextSlot = front.Length;
        foreach (var guard in Dragon.Guards.ToArray())
        {
            string target = MeleeTarget;
            int raw = FoePower(EscortFoe.Attack) + Draw(3) - TargetDefense(target,guarding);
            int damage = ReceiveBlow(target, CalculateHit(target,Math.Max(1,raw),false), attack, null,
                ref log, ref phaseChanged, guard);
            // Keep the actor's pre-hit slot even if retaliation removes it. Reinforcements
            // receive fresh slots so that they never animate a defeated guard.
            int slot = Array.IndexOf(front, guard);
            var strike = new RearBlow(target,attack,damage,false, Slot: slot < 0 ? nextSlot++ : slot);
            blows = blows == null ? strike : blows.Append(strike);
            if (S.Health <= 0) break;
        }
        return blows;
    }
}
