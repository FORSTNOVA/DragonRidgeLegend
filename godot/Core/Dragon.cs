using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public record Erosion(int Stacks, int Remaining);

public sealed class DragonState
{
    public List<Hatchling> Guards { get; set; } = [];
    public int Sequence { get; set; }
    public int Aim { get; set; }
    public int Burn { get; set; }
    public bool Afraid { get; set; }
    public Dictionary<string,Erosion> Marks { get; set; } = [];
}

public sealed partial class Adventure
{
    public DragonState Dragon => L.Dragon;
    public double FearChance => Math.Max(0,1-Stat(5)*.008);
    public bool MustRecover => Dragon.Afraid || Effects.Stun > 0;
    public bool Exhausted => S.Stage==Stage.Battle &&
        (Battle.Intent==Intent.Exhaust || Battle.Intent==Intent.Pattern && ActiveBossMove.Exhaust==1);
    public int MarksOn(string id) => Dragon.Marks.TryGetValue(id,out var mark) ? mark.Stacks : 0;
    public bool WideAttack => Battle.Intent is Intent.Breath or Intent.Barrage or Intent.Chaos ||
        Battle.Intent==Intent.Pattern && ActiveBossMove.Target is "front" or "back" or "all";

    private void ValidateDragon(string file)
    {
        ValidateEscorts(file);
        if (Dragon.Sequence is < 0 or > 2 || Dragon.Burn is < 0 or > 3 || Dragon.Aim is < 0 or >= 1200 ||
            Dragon.Marks.Any(m => m.Key != "hero" && !Joined(m.Key) ||
                m.Value is null || m.Value.Stacks is < 1 or > 3 || m.Value.Remaining is < 1 or > 3) ||
            CustomBoss && (Dragon.Sequence!=0 || Dragon.Aim!=0 && ActiveBossMove.Target!="falling" ||
                Dragon.Afraid && !BossPlan.Moves.Values.Any(m=>m.Fear>0) ||
                Dragon.Burn!=0 && !BossPlan.Moves.Values.Any(m=>m.Burn>0) ||
                Dragon.Marks.Count>0 && !BossPlan.Moves.Values.Any(m=>m.Erosion>0)) ||
            !CustomBoss && (Dragon.Sequence>0 || Dragon.Burn>0 || Dragon.Afraid || Dragon.Marks.Count>0 || Dragon.Aim>0) &&
                (S.Stage!=Stage.Battle || !DragonDuel && Foe.Key!="fire_lizard"))
            throw new InvalidDataException($"Invalid dragon encounter in {file}.");
    }

    private void PlanDragon(int attack)
    {
        int n = Dragon.Sequence;
        int fury = attack * 13 / 10;
        string[] cycle=Effects.Phase switch
        {
            1 => ["claws","breath","breath"],
            2 => ["fallingFire","barrage"],
            3 => ["roar","exhaust","chaos"],
            _ => throw new InvalidOperationException("Invalid dragon phase.")
        };
        string action=Dispatch("onBossTurn",phase:Effects.Phase,intent:cycle[n],allowedMoves:cycle);
        (Battle.Intent,Battle.Power)=action switch
        {
            "claws" => (Intent.Claws, attack*2 + Draw(4)),
            "breath" => (Intent.Breath, attack*15/10 + Draw(3)),
            "fallingFire" => (Intent.FallingFire, attack*2 + Draw(5)),
            "barrage" => (Intent.Barrage, attack*12/10 + Draw(3)),
            "roar" => (Intent.Roar, fury*4 + Draw(8)),
            "exhaust" => (Intent.Exhaust, 0),
            "chaos" => (Intent.Chaos, fury*15/10 + Draw(3)),
            _ => throw new InvalidOperationException("Invalid dragon action.")
        };
        Dragon.Aim=Battle.Intent==Intent.FallingFire ? Draw(1200) : 0;
    }

    // Pick a row first, then a living unit within it. Saving the roll keeps
    // targeting stable across reloads while still allowing a formation change.
    private string FireTarget()
    {
        var living = Targets().ToArray();
        bool front = Dragon.Aim < 480;
        var rank = living.Where(t => t.Front == front).ToArray();
        var candidates = rank.Length == 0 ? living : rank;
        return candidates[Dragon.Aim % candidates.Length].Key;
    }

    private string[] AffectedRank()
    {
        var targets = Targets().Where(t => Battle.Intent switch
        {
            Intent.Pattern => ActiveBossMove.Target=="all" || t.Front==(ActiveBossMove.Target=="front"),
            Intent.Breath => t.Front, Intent.Barrage => !t.Front, Intent.Chaos => true,
            _ => throw new InvalidOperationException("Not an area attack.")
        }).Select(t => t.Key).ToArray();
        // With the requested rank empty, the dragon attacks the hero.
        return targets.Length == 0 ? ["hero"] : targets;
    }

    private int ExposureDamage(string target, int damage) => damage * (10 + MarksOn(target)) / 10;

    private int AilmentLength()
    {
        int turns = 3;
        for (double chance = Resistance; chance > 0 && turns > 1; chance -= .2)
            if (DiscoveryRoll() < chance) turns--;
        return turns;
    }

    private string ApplyErosion(string target,int amount)
    {
        int layers=Math.Min(3,MarksOn(target)+amount);
        int duration=target=="hero" ? AilmentLength() : 3;
        if (Dragon.Marks.TryGetValue(target,out var active)) duration=Math.Max(duration,active.Remaining);
        Dragon.Marks[target]=new(layers,duration);
        return $"，侵蚀 {layers} 层";
    }

    private string ApplyFear()
    {
        Dragon.Afraid=DiscoveryRoll()<FearChance;
        return Dragon.Afraid ? "，下回合陷入恐惧" : "，抵抗了恐惧";
    }

    private void AfterDragonAction(string target, TurnEvents events, ref string log)
    {
        switch (Battle.Intent)
        {
            case Intent.Breath:
                log+=ApplyErosion(target,1);
                break;
            case Intent.FallingFire when target == "hero":
                events.Burned = true;
                Dragon.Burn = Math.Max(Dragon.Burn,AilmentLength());
                log += $"，灼烧 {Dragon.Burn} 回合";
                break;
            case Intent.Chaos when target == "hero":
                log+=ApplyFear();
                break;
        }
    }

    private void AgeMarks(bool refreshed, ReadOnlySpan<string> targets)
    {
        foreach (var (id,mark) in Dragon.Marks.ToArray())
        {
            if (refreshed && targets.Contains(id)) continue; // Applied or refreshed this turn.
            if (mark.Remaining == 1) Dragon.Marks.Remove(id);
            else Dragon.Marks[id] = mark with { Remaining = mark.Remaining - 1 };
        }
    }
}
