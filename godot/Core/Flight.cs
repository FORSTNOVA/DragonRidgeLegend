using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed class Hatchling
{
    public required int Health { get; set; }
    public int Bleed { get; set; }
    public int Shatter { get; set; }
}

public sealed partial class Adventure
{
    // On the original difficulty the dragon remains the active combatant while
    // its escorts change rows. Only the escorts are targeted by ordinary melee.
    private int LizardIndex => Array.FindIndex(Data.Foes, m => m.Key == "fire_lizard");
    private Monster Lizard => Data.Foes[LizardIndex];
    public bool Escorted => Dragon.Guards.Count > 0;
    public bool Airborne => Escorted && Effects.Phase == 2;
    public string EscortHealth => string.Join(" · ", Dragon.Guards.Select(l => l.Health));
    private int GuardDefense => (int)(Lizard.Defense *
        (Dragon.Guards[0].Shatter > 0 ? 1 - Power(Move.Break,"defReducePercent") : 1));
    private int MeleeDefense => Airborne ? GuardDefense : EnemyDefense;
    public bool AimAtEscort(Move move, string actor, bool rear) =>
        Airborne ? !rear && move != Move.Wheel && actor != "lina" : rear;

    private void ValidateEscorts(string file)
    {
        if (Escorted && (!L.Classic || S.Stage != Stage.Battle || Foe.Key != "netharion" || P.Formation.Count != 0 ||
            Effects.Phase == 3 || Dragon.Guards.Count > (Effects.Phase == 1 ? 1 : 3) ||
            Team.ReserveBleed != 0 || Team.ReserveDamage != 0 ||
            Dragon.Guards.Any(l => l is null || l.Health < 1 || l.Health > Lizard.Hp || l.Bleed < 0 ||
                l.Bleed > Duration(Move.Wheel,"debuffDuration") || l.Shatter < 0 || l.Shatter > Duration(Move.Break,"defReduceDuration"))))
            throw new InvalidDataException($"Invalid fire lizards in {file}.");
    }

    private void CallGuards(int count)
    {
        for (int i=0; i<count; i++) Dragon.Guards.Add(new Hatchling { Health = Lizard.Hp });
    }

    private void TakeFlight()
    {
        CallGuards(2);
        int threshold = Foe.Hp * 26 / 100;
        int carried = Math.Min(Effects.Excess, Battle.Health - threshold);
        Battle.Health -= carried;
        Effects.Excess -= carried;
        Effects.Shatter = Effects.Bleed = 0;
        Battle.Log = $"魔龙飞至后排，前方有 {Dragon.Guards.Count} 只火蜥蜴。用旋风斩或远程技能打击后排！";
    }

    private void DamageGuard(Hatchling target, int amount)
    {
        target.Health -= amount;
        if (target.Health <= 0)
        {
            Dragon.Guards.Remove(target);
            Effects.Fallen.Add(LizardIndex);
        }
    }

    private void HitEscorts(Move move, string actor, int damage, ref string log)
    {
        bool all = move == Move.Wheel || actor == "lina";
        int hits = 0, losses = 0;
        var front = Dragon.Guards[0];
        foreach (var guard in Dragon.Guards.ToArray())
        {
            int hit = all || guard == front ? damage : 0;
            if (move == Move.Wheel) guard.Bleed = Effects.Bleed + 1; // Main bleed already ticked.
            if (guard.Bleed > 0)
            {
                hit += Math.Max(1, (int)(Lizard.Hp * Rules.EnemyBleedDmgPercent));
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
        if (hits > 0) log += $"，命中火蜥蜴 {hits} 只" + (losses > 0 ? $"，击倒 {losses} 只" : "");
    }

    // Each living lizard gets a separate hit, including shields, retaliation,
    // death saves and retargeting when the front line falls.
    private RearBlow? EscortTurns(bool guarding, ref string log, ref bool phaseChanged)
    {
        if (Effects.Phase == 2)
        {
            int count = Battle.Intent == Intent.FallingFire ? 2 : 1;
            if (Dragon.Guards.Count < count)
            {
                log += $"。魔龙补召 {count-Dragon.Guards.Count} 只火蜥蜴";
                CallGuards(count-Dragon.Guards.Count);
            }
        }
        RearBlow? blows = null;
        foreach (var guard in Dragon.Guards.ToArray())
        {
            string target = MeleeTarget;
            int raw = FoePower(Lizard.Attack) + Draw(3) - TargetDefense(target,guarding);
            int damage = ReceiveBlow(target, ExposureDamage(target,Math.Max(1,raw)), "火蜥蜴追击", true,
                ref log, ref phaseChanged, guard);
            var strike = new RearBlow(target,"火蜥蜴追击",damage,false);
            blows = blows == null ? strike : blows.Append(strike);
            if (S.Health <= 0) break;
        }
        return blows;
    }
}
