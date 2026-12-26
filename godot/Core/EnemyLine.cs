using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

// The focused enemy lives in Encounter. Each of the other seats owns only its
// enemy-specific state. Moving focus never moves the hero's timers or energy.
public sealed record EnemyState(int Slot, int Health, int Armor, int Bleed, int Shatter, int Rage,
    Intent Intent, int Power)
{
    public Wounds Wounds { get; init; }=new();
}
public sealed class EnemyLine
{
    public required int Group { get; init; }
    public int Lead { get; set; }
    public List<EnemyState> Others { get; set; } = [];
}

public sealed record EnemyView(int Slot, bool Front, Monster Foe, int Health, int Defense,
    int Bleed, int Shatter, string Action);
public sealed record RankHit(int Slot, int Damage, bool Down, RankHit? Next);

public sealed partial class Adventure
{
    public bool InFormation => Effects.Line != null;
    private EnemyLine Line => Effects.Line!;
    private Formation Layout => Area.Groups[Line.Group];
    private Monster AtSlot(int slot) => EnemyAt(Layout.Members[slot],Area);

    private bool UsesRanks(Formation group) => group.Members.Length > 1 &&
        !(group.Front == 1 && group.Members.Length == 2 && Data.Foes[group.Members[0]].Key == "bandit_scout" &&
          Data.Foes[group.Members[1]].Key == "mountain_bandit");

    private EnemyState CaptureEnemy(int slot) => new(slot,Battle.Health,Effects.Armor,Effects.Bleed,
        Effects.Shatter,Effects.EnrageAttack,Battle.Intent,Battle.Power) { Wounds=Effects.Wounds };

    private void Activate(EnemyState next)
    {
        Line.Lead = next.Slot;
        Battle.Monster = Layout.Members[next.Slot];
        Battle.Health = next.Health;
        Battle.Intent = next.Intent;
        Battle.Power = next.Power;
        Effects.Armor = next.Armor;
        Effects.Bleed = next.Bleed;
        Effects.Shatter = next.Shatter;
        Effects.Wounds=next.Wounds;
        Effects.EnrageAttack = next.Rage;
    }

    private void Focus(int slot)
    {
        if (slot == Line.Lead) return;
        int i = Line.Others.FindIndex(unit => unit.Slot == slot);
        var next = Line.Others[i];
        Line.Others[i] = CaptureEnemy(Line.Lead);
        Activate(next);
    }

    private void DeployLine()
    {
        var leader = CaptureEnemy(0);
        for (int slot = 1; slot < Layout.Members.Length; slot++)
        {
            Battle.Monster = Layout.Members[slot];
            Battle.Health = Foe.Hp;
            Effects.Wounds=new();
            Plan(false);
            Line.Others.Add(CaptureEnemy(slot));
        }
        P.Formation.Clear();
        Activate(leader);
    }

    private int UnitDefense(EnemyState unit) =>
        (int)unit.Wounds.Reduce(EffectiveDefense(Math.Max(0,AtSlot(unit.Slot).Defense + unit.Armor),unit.Shatter,false));

    public EnemyView[] FormationViews() =>
        Line.Others.Append(CaptureEnemy(Line.Lead)).OrderBy(u => u.Slot)
            .Select(unit => new EnemyView(unit.Slot,unit.Slot < Layout.Front,AtSlot(unit.Slot),unit.Health,
                UnitDefense(unit),unit.Bleed,unit.Shatter,ActionName(AtSlot(unit.Slot),unit.Intent))).ToArray();

    private EnemyState FirstRear => Line.Others.Where(u => u.Slot >= Layout.Front).MinBy(u => u.Slot)!;
    private bool BackProtected => Line.Lead < Layout.Front && Line.Others.Any(u => u.Slot >= Layout.Front);

    public EnemyView[] FormationTargets(Move move,string actor,bool rear)
    {
        var units = FormationViews();
        if (HitOne(move,actor))
            return units.Where(u => rear ? !u.Front : !units[0].Front || u.Front).ToArray();
        return [units[0]];
    }

    private void HitLine(Move move,string actor,int damage,CastResult? cast,TurnEvents events,ref string log)
    {
        foreach (var unit in Line.Others.OrderBy(u => u.Slot).ToArray())
        {
            int hit = actor == "lina" ? damage : 0;
            int bleed = unit.Bleed;
            if (cast!=null) hit=cast.Against(unit.Wounds);
            else if (Sweeps(move))
            {
                hit = Hit(move,Power(move,"damageMultiplier"),UnitDefense(unit));
                if (move == Move.Wheel) bleed += Duration(move,"debuffDuration");
            }
            hit+=HurtOverTime(unit.Wounds,AtSlot(unit.Slot),events,ref log);
            if (bleed > 0)
            {
                hit += Math.Max(1,(int)(AtSlot(unit.Slot).Hp * AilmentRate));
                events.BleedTick = true;
                bleed--;
            }
            int hp = unit.Health - hit;
            if (hit > 0)
            {
                events.Hits = new RankHit(unit.Slot, hit, hp <= 0, events.Hits);
                log += $"，{unit.Slot+1}号 {AtSlot(unit.Slot).Name} -{hit}";
            }
            if (hp <= 0)
            {
                Line.Others.Remove(unit);
                Effects.Fallen.Add(Layout.Members[unit.Slot]);
            }
            else Line.Others[Line.Others.IndexOf(unit)] = unit with { Health=hp, Bleed=bleed };
        }
    }

    private RearBlow? LineTurns(bool guarding,TurnEvents events,ref string log)
    {
        int primary = Line.Lead;
        RearBlow? strikes = null;
        foreach (int slot in Line.Others.Select(x => x.Slot).Order().ToArray())
        {
            Focus(slot);
            string target = TargetKey;
            bool dodge = target == "hero" && Battle.Intent is Intent.Attack or Intent.Critical && Roll() < DodgeChance;
            string action = $"{slot+1}号 · {Telegraph}";
            int amount = 0;
            bool phase = false;
            if (dodge) log += $"。闪开了{action}";
            else if (Battle.Intent == Intent.Prepare) log += $"。{Foe.Name}正在蓄力";
            else amount = ReceiveBlow(target,DamageAgainst(target,guarding),action,events,ref log,ref phase);
            var response = new RearBlow(target,action,amount,dodge,Slot:slot);
            strikes = strikes == null ? response : strikes.Append(response);
            Effects.Shatter = Math.Max(0,Effects.Shatter-1);
            if (Battle.Health > 0) Plan(Battle.Intent == Intent.Prepare);
            else
            {
                Effects.Fallen.Add(Battle.Monster);
                events.Hits = new RankHit(slot, 0, true, events.Hits);
            }
            Focus(primary);
            Line.Others.RemoveAll(u => u.Health == 0);
            if (S.Health == 0) break;
        }
        return strikes;
    }

    private void AdvanceLine(bool charged)
    {
        if (Battle.Health == 0)
        {
            Effects.Fallen.Add(Battle.Monster);
            if (Line.Others.Count == 0)
            {
                Finish(Outcome.Victory);
                return;
            }
            var first = Line.Others.MinBy(x => x.Slot)!;
            Line.Others.Remove(first);
            Activate(first);
        }
        else
        {
            Plan(charged);
            Focus(Line.Others.Select(u => u.Slot).Append(Line.Lead).Min());
        }
        Battle.Round++;
    }

    private void ValidateLine(string file)
    {
        if (Effects.Line is not { } line) return;
        var invalid = new InvalidDataException($"Invalid enemy formation in {file}.");
        if (line.Group < 0 || line.Group >= Area.Groups.Length || !UsesRanks(Layout)) throw invalid;
        var members = Layout.Members;
        if (S.Stage != Stage.Battle)
        {
            if (S.Stage is not (Stage.Story or Stage.Crossroad or Stage.Answer) || P.Resume != Stage.Battle ||
                line.Lead != 0 || line.Others.Count != 0 || Effects.Fallen.Count != 0 ||
                !P.Formation.SequenceEqual(members)) throw invalid;
            return;
        }
        if (line.Lead < 0 || line.Lead >= members.Length || members[line.Lead] != Battle.Monster ||
            Effects.Phase != 1 || Team.ReserveDamage != 0 || Team.ReserveBleed != 0 || P.Formation.Count != 0 ||
            line.Others.Any(u => u is null || u.Slot <= line.Lead || u.Slot >= members.Length ||
                u.Health < 1 || u.Health > AtSlot(u.Slot).Hp || u.Power < 0 || u.Rage < 0 ||
                u.Bleed < 0 || u.Bleed > BleedLimit || u.Shatter < 0 || u.Shatter > Duration(Move.Break,"defReduceDuration") ||
                !ValidLineIntent(u,AtSlot(u.Slot))) ||
            line.Others.Select(u => u.Slot).Distinct().Count() != line.Others.Count ||
            !line.Others.Select(u => members[u.Slot]).Append(Battle.Monster).Concat(Effects.Fallen)
                .Order().SequenceEqual(members.Order())) throw invalid;
    }

    private static bool ValidLineIntent(EnemyState unit,Monster foe) => unit.Intent switch
    {
        Intent.Attack or Intent.Critical or Intent.Heavy => true,
        Intent.Prepare => unit.Power == 0,
        Intent.Rush => foe.Special == "charge",
        Intent.Poison => foe.Special == "poisonDart",
        Intent.Special => foe.Special != "0",
        _ => false
    };
}
