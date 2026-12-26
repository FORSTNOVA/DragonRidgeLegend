using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public record BossMove(string Name,string Hint,string Target,int PowerPercent,int PiercePercent,
    int Poison,int Burn,int Stun,int Erosion,int Fear,int Exhaust,int DrainPercent,int Barrier,int HealPercent,int Summon,string Action);
public record BossMechanic(string Kind,int Guard,string TrustFlag);
public record PhaseRules(bool CarryDamage,bool Cleanse,int EntryCostPercent,int AttackStepPercent,int ArmorStep,int CollapseTurn);
public record BossPhase(string Name,string Hint,int HpPercent,int Barrier,int Guards,int Reinforcements,
    int AttackPercent,int Armor,string[] Order,string Action,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PhaseRules? Rules=null);
public record BossProfile(int Guard,BossPhase[] Phases,Dictionary<string,BossMove> Moves);

// The telegraph is a committed decision. Loading a save never calls the mod
// again for the same phase, decision, or turn.
public sealed class BossClock
{
    public int Turn { get; set; }
    public string Move { get; set; } = "";
    public int Barrier { get; set; }
    public int Reserves { get; set; }
}

public sealed partial class Adventure
{
    public bool CustomBoss => Effects.Boss!=null;
    private BossClock Clock => Effects.Boss!;
    public BossProfile BossPlan => Data.Extra.Bosses[Data.Foes[Battle.Monster].Key];
    public int BossPhaseNumber => Effects.Phase;
    public int BossBarrier => Clock.Barrier;
    private BossPhase CurrentPhase => BossPlan.Phases[Effects.Phase-1];
    private static readonly BossMove Collapse=new("自毁","本回合首领会自毁，不会发动攻击。","hero",0,0,0,0,0,0,0,0,0,0,0,0,"");
    private bool Collapsing => CurrentPhase.Rules is { CollapseTurn: >0 } r && r.CollapseTurn==Clock.Turn;
    public BossMove ActiveBossMove => Collapsing ? Collapse : BossPlan.Moves[Clock.Move];
    private int PhaseAttack => CurrentPhase.Rules is { } r ?
        (int)Math.Min(300,CurrentPhase.AttackPercent+(long)Math.Max(0,Clock.Turn-1)*r.AttackStepPercent) :
        CurrentPhase.AttackPercent;
    private int PhaseArmor => CurrentPhase.Rules is { } r ?
        (int)Math.Clamp(CurrentPhase.Armor+(long)Math.Max(0,Clock.Turn-1)*r.ArmorStep,-5000,5000) :
        CurrentPhase.Armor;
    private bool ValidBossTurn()
    {
        int transitions=BossPlan.Phases.Take(Effects.Phase-1).Count(p=>p.Rules is not { CarryDamage:true });
        if (Clock.Turn<1 || Clock.Turn>Battle.Round-transitions ||
            CurrentPhase.Rules is { CollapseTurn: >0 } r && Clock.Turn>r.CollapseTurn) return false;
        if (Collapsing) return Clock.Move=="collapse";
        string[] order=CurrentPhase.Order;
        return order.Contains(Clock.Move) && (Data.Subscribers.ContainsKey("onBossTurn") || Clock.Move==order[(Clock.Turn-1)%order.Length]);
    }
    private int PhaseHp(BossPhase phase) => Foe.Hp*phase.HpPercent/100;
    private int PhaseFloor => Effects.Phase==BossPlan.Phases.Length ? 0 : PhaseHp(BossPlan.Phases[Effects.Phase]);
    private int BossPower => (int)((long)FoePower(Foe.Attack)*PhaseAttack*ActiveBossMove.PowerPercent/10000);

    private void ValidateBoss(string file)
    {
        bool profiled=S.Fight is { } battle && Data.Extra.Bosses.ContainsKey(Data.Foes[battle.Monster].Key);
        if (profiled!=CustomBoss || (S.Fight?.Intent==Intent.Pattern)!=profiled)
            throw new InvalidDataException($"Mismatched boss profile in {file}.");
        if (!profiled) return;
        if (InFormation || P.Formation.Count!=0 || Effects.Phase>BossPlan.Phases.Length ||
            Battle.Round!=Round || !ValidBossTurn() ||
            Battle.Power!=BossPower || Battle.Health<=PhaseFloor || Battle.Health>PhaseHp(CurrentPhase) ||
            Effects.Armor!=PhaseArmor || Effects.EnrageAttack!=0 || Effects.Frenzy!=0 || Effects.Excess!=0 ||
            Clock.Barrier<0 || Clock.Barrier>Math.Max(CurrentPhase.Barrier,CurrentPhase.Order.Max(k=>BossPlan.Moves[k].Barrier)) ||
            Clock.Reserves<0 || Clock.Reserves>CurrentPhase.Reinforcements ||
            Dragon.Guards.Count>Math.Min(3,CurrentPhase.Guards+CurrentPhase.Reinforcements-Clock.Reserves) ||
            Effects.Fallen.Any(i=>i!=BossPlan.Guard) ||
            Effects.Fallen.Count+Dragon.Guards.Count>BossPlan.Phases.Take(Effects.Phase).Sum(p=>p.Guards+p.Reinforcements)-Clock.Reserves)
            throw new InvalidDataException($"Invalid boss phase, move or guards in {file}.");
    }

    private void BossAction(string text)
    {
        if (text!="") Data.Commands[text].Apply(this);
    }

    private void EnterBossPhase(int phase)
    {
        Effects.Phase=phase;
        var definition=CurrentPhase;
        Effects.Boss=new BossClock {Barrier=definition.Barrier,Reserves=definition.Reinforcements};
        Effects.Armor=definition.Armor;
        if (definition.Rules is { } rules)
        {
            if (rules.Cleanse) ClearEnemyDebuffs();
            Battle.Health-=Foe.Hp*rules.EntryCostPercent/100;
        }
        Dragon.Guards.Clear();
        CallGuards(definition.Guards);
        BossAction(definition.Action);
        Dispatch("onBossPhase",phase:phase);
        Battle.Log+=$"进入「{definition.Name}」。";
    }

    private void PlanBoss()
    {
        var order=CurrentPhase.Order;
        string move=order[Clock.Turn%order.Length];
        Clock.Turn++;
        Effects.Armor=PhaseArmor;
        Clock.Move=Collapsing ? Dispatch("onBossTurn",phase:Effects.Phase,intent:"collapse") :
            Dispatch("onBossTurn",phase:Effects.Phase,intent:move,allowedMoves:order);
        Dragon.Aim=ActiveBossMove.Target=="falling" ? Draw(1200) : 0;
        Battle.Intent=Intent.Pattern;
        Battle.Power=BossPower;
    }

    // Each crossed threshold enters exactly once. The incoming phase decides
    // whether excess damage reaches its shield and then its remaining HP.
    private bool DamageBoss(int damage)
    {
        bool changed=false;
        while (damage>0)
        {
            int blocked=Math.Min(Clock.Barrier,damage);
            Clock.Barrier-=blocked;
            damage-=blocked;
            int taken=Math.Min(damage,Battle.Health-PhaseFloor);
            Battle.Health-=taken;
            damage-=taken;
            if (PhaseFloor==0 || Battle.Health>PhaseFloor) break;
            if (!changed) Battle.Log="";
            changed=true;
            EnterBossPhase(Effects.Phase+1);
            if (CurrentPhase.Rules is not { CarryDamage:true }) break;
        }
        return changed;
    }

    private void ClearEnemyDebuffs()
    {
        Effects.Shatter=Effects.Bleed=0;
        Effects.Wounds=new();
    }

    private string BossHit(string target,int damage,TurnEvents events)
    {
        var move=ActiveBossMove;
        string log="";
        if (move.Poison>0)
        {
            events.Poisoned=true;
            if (target=="hero") Battle.Poison+=move.Poison;
            else Team.Allies[target].Poison+=move.Poison;
            log+="，中毒";
        }
        if (move.Burn>0)
        {
            events.Burned=true;
            int duration=Math.Max(target=="hero" ? Dragon.Burn : Team.Allies[target].Burn,move.Burn);
            if (target=="hero") Dragon.Burn=duration;
            else Team.Allies[target].Burn=duration;
            log+=$"，灼烧 {duration} 回合";
        }
        if (move.Stun>0)
        {
            events.Stunned=true;
            if (target=="hero") Effects.Stun=1;
            else Team.Allies[target].Stun=1;
            log+="，眩晕一回合";
        }
        if (move.Erosion>0) log+=ApplyErosion(target,move.Erosion);
        if (move.Fear>0 && target=="hero") log+=ApplyFear();
        if (move.DrainPercent>0)
            log+=RestoreBoss(damage*move.DrainPercent/100);
        return log;
    }

    private string RestoreBoss(int amount)
    {
        int gain=Math.Min(amount,PhaseHp(CurrentPhase)-Battle.Health);
        Battle.Health+=gain;
        return gain>0 ? $"，敌回复 {gain}" : "";
    }

    // Self effects happen once per move, after all targets and retaliation.
    // New escorts can be targeted next round and do not attack on spawn.
    private void ResolveBossMove(ref string log)
    {
        var move=ActiveBossMove;
        if (move.HealPercent>0) log+=RestoreBoss(Foe.Hp*move.HealPercent/100);
        if (move.Barrier>Clock.Barrier)
        {
            Clock.Barrier=move.Barrier;
            log+=$"，首领护盾 {Clock.Barrier}";
        }
        int count=Math.Min(move.Summon,Math.Min(Clock.Reserves,3-Dragon.Guards.Count));
        if (count>0)
        {
            CallGuards(count);
            Clock.Reserves-=count;
            log+=$"，召来{EscortFoe.Name} ×{count}";
        }
        BossAction(move.Action);
    }
}
