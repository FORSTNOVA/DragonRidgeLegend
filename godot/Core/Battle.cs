using System;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    public Encounter Battle => S.Fight!;
    public Monster Foe => EnemyAt(Battle.Monster, Area);
    public Monster EnemyAt(int index, Region zone)
    {
        var template = Data.Foes[index];
        // The original boss creates summons from fixed template stats after regional scaling.
        if (template.Key == "fire_lizard") return template;
        // startScriptedBattle promotes these two legacy rows to phase bosses.
        bool scripted=P.Story.Graph?.Fight!=null;
        if (scripted && template.Key is "enemy_dark_knight" or "enemy_dragon_boss")
            template=template with { Key=Chapter.EncounterKey(template.Key) };
        double scale = L.Classic && !scripted ? zone.Scale : 1;
        if (Data.Extra.Scaled) scale *= 1 + (Math.Min(Data.Extra.MaxLevel, S.Level) - 1) * Data.Extra.LevelScaling;
        if (scale == 1) return template;
        return template with {
            Hp = (int)(template.Hp * scale), Attack = (int)(template.Attack * scale),
            Defense = (int)(template.Defense * scale), Experience = (int)(template.Experience * scale),
            GoldMin = Data.Extra.ClassicFoes.Contains(template.Key) ? (int)(template.GoldMin * scale) : template.GoldMin,
            GoldMax = Data.Extra.ClassicFoes.Contains(template.Key) ? (int)(template.GoldMax * scale) : template.GoldMax
        };
    }
    public int EscapePercent => Foe.Boss || Foe.Key == "fire_lizard" ||
        InFormation && Line.Others.Any(u => AtSlot(u.Slot).Boss) ? 0 : Math.Min(100, (int)Math.Round(100 * (Rules.FleeBaseChance + Rules.FleePerLevelBonus * S.Level)));
    public int Round => Effects.TotalRounds + 1;
    public string PhaseName => CustomBoss ? CurrentPhase.Name : Foe.Key switch
    {
        _ when DragonDuel => Effects.Phase switch { 1 => "封印之间", 2 => "飞升", 3 => "龙怒", _ => throw new InvalidOperationException() },
        "fire_lizard" => $"飞升 · 火蜥蜴剩余 {2 - Effects.Fallen.Count} 只",
        _ when KnightDuel && Effects.Phase == 2 => $"暗影狂化 {Effects.Frenzy}/5",
        _ when InFormation => $"列阵 · 剩余 {Line.Others.Count + 1}/{Layout.Members.Length}",
        "bandit_scout" when P.Formation.Count > 0 => "山道伏击 · 双敌",
        "mountain_bandit" => "伏击 2/2",
        _ => Foe.Boss ? "首领战" : "遭遇战"
    };

    // Keep the original weighted formations. A run of ordinary fights leads to
    // a guaranteed story encounter, so a bad streak cannot hide the next chapter.
    public string Hunt(Region region) => Data.CustomMain ? "" : region.Key switch
    {
        "cavern" when !Defeated("dark_mage") => "dark_mage",
        "eastern_wilds" when !Defeated("wild_guardian") => "wild_guardian",
        "boulder_mines" when !Defeated("shadow_whelp") => "shadow_whelp",
        "dragon_shrine" when !Defeated("ancient_dragon_golem") => "ancient_dragon_golem",
        "dragon_shrine" when !Defeated("memory_of_selvator") => "memory_of_selvator",
        "capital_road" when !Defeated("shadow_knight") => "shadow_knight",
        "peak" when !Defeated("void_voice") => "void_voice",
        "peak" when !Defeated("netharion") => "netharion",
        _ => ""
    };

    private static int Guarantee(Region area) => area.Secret ? 6 : 4;
    public int HuntsLeft(Region area)
    {
        int limit = Guarantee(area) + 1;
        return P.Attempts.TryGetValue(area.Key, out int visited) ? limit - visited : limit;
    }

    private void ChooseGroup()
    {
        var groups = Area.Groups;
        int ticket = Draw(groups.Sum(g => g.Weight));
        int index = 0;
        while (ticket >= groups[index].Weight) ticket -= groups[index++].Weight;
        var group = groups[index];
        var hunt = Hunt(Area);
        if (hunt != "")
        {
            P.Attempts.TryAdd(Area.Key, 0);
            int misses = P.Attempts[Area.Key];
            if (misses >= Guarantee(Area) || hunt == "void_voice" && Data.Foes[group.Members[0]].Key == "netharion")
            {
                index = Array.FindIndex(groups,g => Data.Foes[g.Members[0]].Key == hunt);
                group = groups[index];
            }
            P.Attempts[Area.Key] = Data.Foes[group.Members[0]].Key == hunt ? 0 : misses + 1;
        }
        if (UsesRanks(group)) Effects.Line = new EnemyLine { Group = index };
        P.Formation.AddRange(group.Members);
    }

    private void StartBattle()
    {
        L.Dragon = new DragonState();
        L.Turns.Clear();
        L.Forecast = "";
        S.Stage = Stage.Battle;
        Spawn(Data.EnergyStart, 0, 0, 0, PrepareAllies());
        if (InFormation) DeployLine();
        if (DragonDuel && FlyingFormation && DiscoveryRoll() < .5)
        {
            CallGuards(1);
            Battle.Log += $"{Foe.Name}身旁出现了一只{EscortFoe.Name}！";
        }
        Dispatch("onBattleStart",phase:Effects.Phase);
        if (CustomBoss)
        {
            EnterBossPhase(1);
            PlanBoss();
        }
        else if (SpecialDuel)
        {
            SpecialPhase(1);
            Plan(false);
        }
        Dispatch("onTurnStart",phase:Effects.Phase);
    }

    private void Spawn(int energy, int cooldown, int poison, int combo, string log)
    {
        int index = P.Formation[0];
        P.Formation.RemoveAt(0);
        var monster = EnemyAt(index, Area);
        int health = monster.Hp - Team.ReserveDamage;
        if (monster.Key == "netharion" && Effects.Phase == 2)
        {
            health = monster.Hp / 2 - Team.ReserveDamage;
            log = "火蜥蜴已倒下。奈萨里奥俯冲而来！";
        }
        Team.ReserveDamage = 0;
        Effects.Armor = Effects.EnrageAttack = 0;
        Effects.Wounds=Effects.Reserve;
        Effects.Reserve=new();
        Effects.Shatter = Team.ReserveShatter;
        Team.ReserveShatter = 0;
        Effects.Bleed = Team.ReserveBleed;
        Team.ReserveBleed = 0;
        S.Fight = new Encounter
        {
            Monster = index, Health = health, Energy = energy, Poison = poison,
            Cooldown = cooldown, Combo = combo, Log = log
        };
        if (Data.Extra.Bosses.ContainsKey(Data.Foes[index].Key)) Effects.Boss=new BossClock();
        else if (!SpecialDuel) Plan(false);
    }

    private void NextWave(string log)
    {
        var old = Battle;
        Spawn(old.Energy, old.Cooldown, old.Poison, old.Combo, log);
        if (DragonDuel)
        {
            ApplyFlightDamage();
            if (Battle.Health==0)
            {
                Effects.Fallen.Add(Battle.Monster);
                Finish(Outcome.Victory);
            }
            else Plan(false);
        }
    }

    private bool ChangePhase(int damage)
    {
        if (CustomBoss) return DamageBoss(damage);
        var b = Battle;
        int remaining = b.Health - damage;
        b.Health = Math.Max(0, remaining);
        if (KnightDuel && Effects.Phase==1 && b.Health<=Foe.Hp*51/100)
        {
            Effects.Armor-=Math.Max(0,Foe.Defense+Effects.Armor)/5;
            b.Log=$"{Foe.Name}的诅咒失控。每回合攻升防降，五回合后反噬！";
            SpecialPhase(2);
            return true;
        }
        if (!DragonDuel || damage==0) return false;
        if (Effects.Phase==1 && b.Health<=Foe.Hp/2)
        {
            EnterFlight(remaining);
            return true;
        }
        if (Effects.Phase==2 && b.Health<=Foe.Hp*26/100)
        {
            LandDragon(remaining);
            return true;
        }
        return false;
    }

    public Exchange Act(Move move, bool rear = false, int guard = 0)
    {
        if (!Can(move)) throw new InvalidOperationException($"Unavailable action: {move}.");
        if (rear && !CanAimRear(move)) throw new InvalidOperationException("The rear target is out of reach.");
        return Resolve(move, "hero", rear, guard);
    }

    private int PoisonDamage => Battle.Poison > 0 ? (int)(MaxHealth * Rules.PlayerPoisonDmgPercent) : 0;
    private int BurnDamage => Dragon.Burn > 0 ? MaxHealth / 20 : 0;
    public int StartDamage
    {
        get
        {
            int poison = PoisonDamage;
            return poison >= S.Health ? poison : poison + BurnDamage;
        }
    }

    // The player pays ongoing damage before attacking, drinking or fleeing.
    // A death save cancels this command and returns control without an enemy turn.
    private (int Poison, int Burn, string Log) StartTurn()
    {
        TickSkills();
        TickAllies();
        int poison = 0, burn = 0;
        string log = "";
        if (Battle.Poison > 0)
        {
            poison = PoisonDamage;
            Battle.Poison--;
            S.Health = Math.Max(0, S.Health - poison);
            log = $"毒伤 {poison}。";
        }
        if (Dragon.Burn > 0 && S.Health > 0)
        {
            burn = BurnDamage;
            Dragon.Burn--;
            S.Health = Math.Max(0, S.Health - burn);
            log += $"灼烧 {burn}。";
        }
        return (poison,burn,log);
    }

    private void RecordTurn(string log)
    {
        Effects.TotalRounds++;
        TickBuffs();
        Effects.Cry = Math.Max(0, Effects.Cry - 1);
        Effects.Awake = Math.Max(0, Effects.Awake - 1);
        L.Turns.Add($"第 {Effects.TotalRounds} 回合  ·  {log}。");
        RecordEvent(L.Turns[^1]);
    }

    private Exchange Interrupted(Move move, int poison, int burn, string log)
    {
        log += "行动中断";
        ProtectHero(ref log);
        if (S.Health == 1) L.Survived = true;
        RecordTurn(log);
        var b = Battle;
        b.Log = log + "。";
        var turn = new Exchange(move, 0, false, 0, b.Intent, 0, poison, false, false, b.Energy,
            b.Log, b.Log, "hero", 0, null, burn, 0, new TurnEvents { Interrupted = true });
        if (S.Health == 0) Finish(Outcome.Defeat);
        else
        {
            b.Round++;
            Dispatch("onTurnStart",phase:Effects.Phase);
        }
        return turn;
    }

    private Exchange Resolve(Move move, string source, bool rear, int guard)
    {
        bool pick = ChooseGuard(move, source, rear);
        int slot = 0;
        if (InFormation)
        {
            var targets = FormationTargets(move, source, rear);
            if ((uint)guard >= targets.Length) throw new ArgumentOutOfRangeException(nameof(guard), guard, "Unreachable seat.");
            slot = targets[guard].Slot;
        }
        else if (guard < 0 || guard >= (pick ? Dragon.Guards.Count : 1))
            throw new ArgumentOutOfRangeException(nameof(guard), guard, "Invalid target for this action.");
        var b = Battle;
        bool crit = false, evaded = false, escaped = false;
        int dealt = 0, received = 0, healed = 0, splash = 0;
        int defeatedBefore = Effects.Fallen.Count, shield = Team.Shield, energy = b.Energy;
        var events = new TurnEvents();
        string log;
        var (venom,burn,ticks) = StartTurn();
        if (S.Health == 0) return Interrupted(move,venom,burn,ticks);
        if (InFormation) Focus(slot);
        CastResult? cast=null;
        string actor=move==Move.Assist ? source : "hero";
        string artId=move==Move.Custom ? source : Data.Skills.ContainsKey(move) ? AtLevel(move).Key : "";
        if (Data.Extra.Programs.TryGetValue(artId,out var program))
        {
            cast=ExecuteArt(move,artId,rear,guard,program,out log);
            dealt=cast.Against(Effects.Wounds);
            splash=cast.Against(Escorted ? Dragon.Guards[guard].Wounds : Effects.Reserve);
            healed=cast.Healed;
            crit=cast.Critical;
        }
        else switch (move)
        {
            case Move.Assist:
                log = AssistTurn(actor, rear, out dealt, out splash, out healed);
                break;
            case Move.Strike:
                var recipient = Airborne ? EscortFoe : Foe;
                if (Roll() < Rules.DodgeBaseChance + recipient.Dodge)
                {
                    log = $"{recipient.Name}闪开了剑锋";
                    events.Missed = true;
                    b.Energy += (int)(Data.EnergyGain * .4);
                }
                else
                {
                    int roll = Draw(6);
                    crit = Has("agi_t3_phantom") && !Team.FirstHitUsed || Roll() < CritChance + Rules.ComboCritBonusPerCombo * b.Combo;
                    events.FirstHit = !Team.FirstHitUsed;
                    Team.FirstHitUsed = true;
                    dealt = StrikeDamage(roll, guard, crit);
                    // Only a landed sword attack changes the critical streak.
                    if (!crit && b.Combo >= 3) events.BrokenCombo = b.Combo;
                    L.Criticals = crit ? L.Criticals + 1 : 0;
                    events.CriticalStreak = L.Criticals;
                    L.BestStreak = Math.Max(L.BestStreak, L.Criticals);
                    b.Combo = crit ? Math.Min(Rules.ComboMaxLevel, b.Combo + 1) : 0;
                    b.Energy += Data.EnergyGain;
                    log = crit ? $"暴击！造成 {dealt} 点伤害" : $"挥剑造成 {dealt} 点伤害";
                }
                break;
            case Move.Guard:
                log = $"{GuardName}，防御力 +{GuardBonus}";
                break;
            case Move.Recover:
                log = Dragon.Afraid ? "你克服了恐惧" : "你从眩晕中恢复";
                Dragon.Afraid = false;
                Effects.Stun = 0;
                break;
            case Move.Potion:
                bool saved = DiscoveryRoll() < PreserveChance;
                if (!saved) S.Potions--;
                healed = Heal(PotionHeal);
                log = $"使用药水，回复 {healed} 点生命" + (saved ? "，魅力使你保留了这瓶药水" : "");
                break;
            case Move.Escape:
                escaped = Draw(100) < EscapePercent;
                log = escaped ? "你趁隙脱离战斗" : "退路被挡住了";
                break;
            default:
                log = TechniqueTurn(move, rear && !InFormation, guard, out dealt, out healed, out splash);
                break;
        }

        if (cast==null && Airborne && !Sweeps(move) && actor != "lina")
        {
            // The dragon stays the primary health bar. Flip melee and ranged destinations.
            (dealt, splash) = (splash, dealt);
            if (dealt > 0) log += CustomBoss ? $"，命中{Foe.Name} {dealt}" : $"，命中魔龙 {dealt}";
            if (pick) log = $"{EscortFoe.Name} {guard+1}  ·  {log}";
            else if (splash > 0) log += $"，{EscortFoe.Name}挡在前排";
        }
        int energyAfterMove = Math.Min(Rules.EnergyMax, b.Energy);
        int direct = dealt;
        events.BleedTick = !escaped && (Effects.Bleed > 0 || Team.ReserveBleed > 0 || Dragon.Guards.Any(g => g.Bleed > 0));
        if (!escaped)
        {
            dealt+=HurtOverTime(Effects.Wounds,Foe,events,ref log);
            if (Effects.Reserve.Marks.Count>0) splash+=HurtOverTime(Effects.Reserve,Rear,events,ref log);
        }
        if (Effects.Bleed > 0 && !escaped)
        {
            int bleed = Math.Max(1, (int)(Foe.Hp * AilmentRate));
            dealt += bleed;
            Effects.Bleed--;
            log += $"，{AilmentName} {bleed}";
        }
        if (Team.ReserveBleed > 0 && !escaped)
        {
            splash += Math.Max(1, (int)(Rear.Hp * AilmentRate));
            Team.ReserveBleed--;
        }
        var front = Dragon.Guards.ToArray();
        if (InFormation && !escaped) HitLine(move, actor, direct, cast, events, ref log);
        else if (Escorted) HitEscorts(front, move, actor, splash, guard, cast, events, ref log);
        else if (splash > 0)
        {
            log += $"，{Rear.Name}受到 {splash} 点伤害" + (splash >= RearHealth ? "倒下" : "");
            DamageRear(splash);
        }
        if (DragonDuel && Effects.Phase == 3 && Effects.Excess > 0 && dealt > 0)
        {
            dealt += Effects.Excess;
            log += $"，余劲 {Effects.Excess}";
            Effects.Excess = 0;
        }
        var response = b.Intent;
        if (InFormation && direct > 0) log = $"{slot+1}号 {Foe.Name}  ·  {log}";
        log = ticks + log;
        if (CustomBoss && BossBarrier>0 && dealt>0) log+=$"，首领护盾吸收 {Math.Min(BossBarrier,dealt)}";
        string actionText = log + "。";
        if (!escaped) TickAllyDamage(ref log);
        string target = TargetKey;
        bool erosion=response==Intent.Breath || CustomBoss && ActiveBossMove.Erosion>0;
        int struck=0;
        bool phaseChanged = ChangePhase(dealt);
        // Collapse ends the phase even when the ally's stun prevents an attack.
        bool collapse = CustomBoss ? Collapsing : response==Intent.Frenzy && Effects.Frenzy==5;
        bool counter = !escaped && !phaseChanged && b.Health > 0 && (actor != "mordred" || collapse);
        string[] victims = counter && WideAttack ? AffectedRank() : [target];
        if (counter)
        {
            if (collapse)
            {
                b.Health=0;
                log+=CustomBoss ? $"。{Foe.Name}自毁" : $"。诅咒吞噬了{Foe.Name}";
            }
            else if (response == Intent.Hesitate) log += $"。{Foe.Name}犹豫了一瞬，没有出剑";
            else if (response == Intent.Exhaust) log += "。魔龙力竭，无法反击";
            else if (response == Intent.Prepare) log += "。敌人正在蓄力";
            else if (target == "hero" && response is Intent.Attack or Intent.Critical && Roll() < DodgeChance)
            {
                evaded = true;
                log += "。你闪开了攻击";
            }
            else
            {
                foreach (var id in victims)
                {
                    struck++;
                    int amount = ReceiveBlow(id, DamageAgainst(id, move == Move.Guard), Telegraph, events, ref log, ref phaseChanged);
                    if (id == target) received = amount;
                    if ((CustomBoss || DragonDuel) && (phaseChanged || b.Health==0 || S.Health<=0)) break;
                    AfterDragonAction(id,events,ref log);
                }
            }
        }
        // A living reserve acts even when this turn defeated or stunned the front enemy.
        RearBlow? support = null;
        if (!escaped && S.Health > 0)
        {
            if (InFormation) support = LineTurns(move == Move.Guard, events, ref log);
            else if (!phaseChanged && b.Health>0 && (CustomBoss ? Escorted : DragonDuel && FlyingFormation))
                support = EscortTurns(front, move == Move.Guard, ref log, ref phaseChanged);
            else if (HasRear && !Escorted)
                support = CounterFromRear(move == Move.Guard, ref log, ref phaseChanged);
        }
        if (counter && !phaseChanged && b.Health>0 && S.Health>0)
        {
            if (CustomBoss) ResolveBossMove(ref log);
            else if (DragonDuel) Dragon.Sequence = (Dragon.Sequence + 1) % (Effects.Phase == 2 ? 2 : 3);
        }
        if (Dragon.Marks.Count > 0) AgeMarks(erosion,victims.AsSpan(0,struck));
        if (S.Health == 1) L.Survived = true;
        int kills = Effects.Fallen.Count - defeatedBefore + (b.Health == 0 ? 1 : 0);
        if (kills > 0 && S.Health > 0 && !escaped)
        {
            int gain = Heal(kills * (int)(MaxHealth * PassiveValue("healOnKill")));
            if (gain > 0) log += $"，嗜血恢复 {gain}";
        }
        b.Energy = Math.Min(Rules.EnergyMax, b.Energy);
        Effects.Shatter = Math.Max(0, Effects.Shatter - 1);
        Team.ReserveShatter = Math.Max(0, Team.ReserveShatter - 1);
        RecordTurn(log);
        if (!phaseChanged) b.Log = log + "。";
        events.ShieldBroken = shield > 0 && Team.Shield == 0;
        events.EnergyFull = b.Energy == Rules.EnergyMax && Math.Min(energy, energyAfterMove) < Rules.EnergyMax;
        events.EnemyFell = kills > 0;
        events.TargetHealth = b.Health;
        var turn = new Exchange(move, dealt, crit, healed, response, received, venom, evaded, counter,
            energyAfterMove, actionText, b.Log, target, splash, support, burn, struck, events);
        if (escaped) Finish(Outcome.Escape);
        else if (S.Health <= 0) Finish(Outcome.Defeat);
        else if (InFormation) AdvanceLine(counter && response == Intent.Prepare);
        else if (phaseChanged && DragonDuel && Effects.Phase == 2 && !FlyingFormation) NextWave(b.Log);
        else if (b.Health == 0)
        {
            Effects.Fallen.Add(b.Monster);
            if (P.Formation.Count > 0) NextWave($"{Foe.Name}倒下了，下一名敌人冲了上来。");
            else Finish(Outcome.Victory);
        }
        else
        {
            b.Round++;
            Plan(counter && response == Intent.Prepare && !phaseChanged);
        }
        if (S.Stage==Stage.Battle) Dispatch("onTurnStart",phase:Effects.Phase);
        return turn;
    }

    private void Finish(Outcome outcome)
    {
        int xp = 0, gold = 0, drops = 0, promotion = 0;
        if (outcome == Outcome.Victory)
        {
            S.Wins++;
            L.Kills += Effects.Fallen.Count;
            G.Blessings = Foe.Key == "netharion" ? 0 : Math.Max(0, G.Blessings - 1);
            RestAndMood(0, Foe.Boss ? 10 : 3);
            foreach (int index in Effects.Fallen)
            {
                var foe = EnemyAt(index, Area);
                RecordVictory(Area,index);
                gold += foe.GoldMin + Draw(foe.GoldMax - foe.GoldMin + 1);
                xp += foe.Experience;
            }
            if (Roll() < Data.PotionChance && S.Potions < Data.PotionLimit) drops = 1;
            else if (Roll() < Data.GoldChance && S.Gold < 600) gold += (int)(gold * Rules.DropGoldMultiplier);
            xp = Spoils(xp);
            gold = Spoils(gold);
            S.Potions += drops;
            S.Gold += gold;
            promotion = GainExperience(xp);
            if (Foe.Key == "netharion") S.Health = MaxHealth;
        }
        else if (outcome == Outcome.Defeat)
        {
            RestAndMood(0, -15);
            G.Darkness = Math.Min(150, G.Darkness + 5);
            G.Blessings = 0;
            L.LostBlade = P.HasBlade;
            P.Armor = G.Weapon = 0;
            gold = Data.Extra.LimitedLoss
                ? -Math.Min(Data.Extra.LossCap, (int)(S.Gold * Data.Extra.LossPercent))
                : -S.Gold;
            S.Gold += gold;
            S.Health = MaxHealth;
        }
        if (outcome==Outcome.Defeat) Dispatch("onDeath",phase:Effects.Phase);
        Dispatch("onBattleEnd",outcome:outcome.ToString(),phase:Effects.Phase);
        Effects.SpecialTurn=0;
        L.WillSaved = false;
        L.Dragon = new DragonState();
        L.Criticals = 0;
        P.Formation.Clear();
        Effects.Line = null;
        if (CustomBoss)
        {
            Effects.Boss=null;
            Effects.Phase=1;
            Effects.Armor=0;
        }
        Effects.Arts=new();
        Effects.Wounds=new();
        Effects.Reserve=new();
        G.Battle = new SquadBattle();
        S.Report = new Report(outcome, Battle.Monster, Effects.TotalRounds, xp, gold, drops, promotion, Battle.Log);
        S.Fight = null;
        S.Stage = Stage.Report;
    }

    private int GainExperience(int xp)
    {
        int promotion = 0;
        S.Experience += xp;
        while (S.Level < LevelLimit && S.Experience >= Rank.Experience)
        {
            // A boosted reward can cross two thresholds. Keep the intermediate
            // scene in the saved report queue; the final one follows the victory.
            if (promotion != 0) ScheduleGrowth(promotion);
            S.Experience -= Rank.Experience;
            promotion = ++S.Level;
            S.Health = MaxHealth;
            Dispatch("onLevelUp",phase:Effects.Phase);
            if (!Data.CustomMain && promotion == 4)
            {
                P.HasBlade = true;
                G.Weapon = 0;
                L.LostBlade = false;
            }
        }
        if (S.Level == LevelLimit) S.Experience = 0;
        return promotion;
    }
}
