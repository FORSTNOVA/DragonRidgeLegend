using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    // Look up by template, not display alias. A mod can borrow the combat
    // rules without claiming a main-story kill or unlocking the dragon ending.
    private BossMechanic? Preset => Data.Extra.Mechanics.TryGetValue(Data.Foes[Battle.Monster].Key,out var ai) ? ai : null;
    public bool DragonDuel => !CustomBoss && !InFormation &&
        (Preset is { } ai ? ai.Kind=="netharion" : Foe.Key=="netharion");
    public bool KnightDuel => !CustomBoss && !InFormation &&
        (Preset is { } ai ? ai.Kind=="mordred" : Foe.Key=="shadow_knight");
    public bool FlyingFormation => L.Classic || Preset is { Kind:"netharion" };
    private string TrustFlag => Preset is { } ai ? ai.TrustFlag : "trusted_mordred";
    private bool SpecialDuel => DragonDuel || KnightDuel;
    public bool HasSpecialGuide => KnightDuel || DragonDuel && Preset!=null;

    private void SpecialPhase(int phase)
    {
        Effects.Phase=phase;
        Effects.SpecialTurn=0;
        Dispatch("onBossPhase",phase:phase);
    }

    private void EnterFlight(int remaining)
    {
        Effects.Excess=Foe.Hp/2-remaining;
        Battle.Health=Foe.Hp/2;
        Dragon.Sequence=0;
        ClearEnemyDebuffs();
        if (FlyingFormation)
        {
            CallGuards(2);
            Battle.Log=$"{Foe.Name}飞至后排，前方有 {Dragon.Guards.Count} 只{EscortFoe.Name}。";
        }
        else
        {
            int lizard=LizardIndex;
            P.Formation.AddRange([lizard,lizard,Battle.Monster]);
            Battle.Log="魔龙振翅飞升！先击退两只火蜥蜴。";
        }
        SpecialPhase(2);
        if (FlyingFormation) ApplyFlightDamage();
    }

    private void ApplyFlightDamage()
    {
        int remaining=Battle.Health-Effects.Excess;
        Effects.Excess=0;
        if (remaining<=Foe.Hp*26/100) LandDragon(remaining);
        else Battle.Health=remaining;
    }

    private void LandDragon(int remaining)
    {
        Dragon.Guards.Clear();
        Dragon.Sequence=0;
        ClearEnemyDebuffs();
        Battle.Health=Math.Max(0,remaining-Foe.Hp*5/100-Effects.Excess);
        Effects.Excess=0;
        Battle.Log=$"{Foe.Name}燃烧生命，发出最后的龙吼！";
        SpecialPhase(3);
    }

    // _createEnemyFromKey does not assign _baseDef. Each frenzy turn
    // removes 20% of the remaining whole DEF, retaining fractional DEF.
    // Pre-0.11 saves already include past losses in Armor and start this clock at zero.
    private double FrenzyDefense(double defense)
    {
        for (int turn=0;turn<Effects.SpecialTurn;turn++)
            defense-=Math.Floor(defense)*.2;
        return defense;
    }

    private void PlanKnight(int attack)
    {
        int n=++Effects.Frenzy;
        int enraged=attack*11/10;
        Effects.EnrageAttack=enraged-FoePower(Foe.Attack);
        string action=n==5 ? "collapse" : Flag(TrustFlag) && DiscoveryRoll()<.4 ? "hesitate" : "frenzy";
        string selected=Dispatch("onBossTurn",phase:2,intent:action,allowedMoves:n==5 ? null : ["hesitate","frenzy"]);
        (Battle.Intent,Battle.Power)=selected switch
        {
            "hesitate" => (Intent.Hesitate,0),
            "collapse" => (Intent.Frenzy,0),
            "frenzy" => (Intent.Frenzy,enraged*(n%2==0 ? 18 : 13)/10),
            _ => throw new InvalidOperationException("Invalid knight action.")
        };
    }

    private void ValidateSpecialBoss(string file)
    {
        if (S.Fight==null || !SpecialDuel)
        {
            if (Effects.SpecialTurn!=0) throw new InvalidDataException($"Unexpected special boss clock in {file}.");
            return;
        }
        if (Effects.SpecialTurn<0 || Effects.SpecialTurn>Battle.Round ||
            Preset!=null && (Effects.SpecialTurn==0 || P.Formation.Count!=0 || Effects.Excess!=0) ||
            KnightDuel && (Effects.Phase>2 || Effects.Phase==1 && Effects.Frenzy!=0 ||
                Effects.Phase==2 && (Effects.Frenzy==0 || Effects.SpecialTurn>Effects.Frenzy || Battle.Intent is not (Intent.Hesitate or Intent.Frenzy) ||
                    Effects.Frenzy==5 && (Battle.Intent!=Intent.Frenzy || Battle.Power!=0))) ||
            DragonDuel && (Effects.Frenzy!=0 || Effects.Phase==2 && Dragon.Sequence>1 ||
                Battle.Intent is not (Intent.Claws or Intent.Breath or
                Intent.Barrage or Intent.FallingFire or Intent.Exhaust or Intent.Roar or Intent.Chaos)))
            throw new InvalidDataException($"Invalid special boss state in {file}.");
        if (Preset==null) return; // Older campaigns did not serialize a phase turn.
        int floor=Effects.Phase switch { 1 => Foe.Hp/2, 2 => Foe.Hp*26/100, _ => 0 };
        int ceiling=Effects.Phase switch { 1 => Foe.Hp, 2 => Foe.Hp/2, _ => Foe.Hp*26/100-Foe.Hp*5/100 };
        if (DragonDuel && (Battle.Health<=floor || Battle.Health>ceiling ||
                Effects.Fallen.Any(i=>i!=GuardIndex) || Dragon.Aim!=0 && Battle.Intent!=Intent.FallingFire ||
                Effects.Phase==1 && Battle.Intent==Intent.Barrage) ||
            KnightDuel && (Effects.Fallen.Count!=0 || (Effects.Phase==2)!=(Battle.Health<=Foe.Hp*51/100) ||
                Effects.Phase==2 && Effects.Frenzy!=Effects.SpecialTurn))
            throw new InvalidDataException($"Invalid phase threshold or escort count in {file}.");
    }
}
