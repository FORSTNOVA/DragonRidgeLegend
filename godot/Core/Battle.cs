using System;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    public Encounter Battle => S.Fight!;
    public Monster Foe => Data.Foes[Battle.Monster];
    public int EscapePercent => Foe.Boss || Foe.Key == "fire_lizard" ? 0 : Math.Min(100, 50 + 3 * S.Level);
    public int Round => Effects.TotalRounds + 1;
    public string PhaseName => Foe.Key switch
    {
        "netharion" => Effects.Phase switch { 1 => "封印之间", 2 => "飞升", 3 => "龙怒", _ => throw new InvalidOperationException() },
        "fire_lizard" => $"飞升 · 火蜥蜴剩余 {2 - Effects.Fallen.Count} 只",
        "shadow_knight" when Effects.Phase == 2 => $"暗影狂化 {Effects.Frenzy}/5",
        "bandit_scout" when P.Formation.Count > 0 => "山道伏击 · 双敌",
        "mountain_bandit" => "伏击 2/2",
        _ => Foe.Boss ? "首领战" : "遭遇战"
    };

    // Keep the original weighted formations. A run of ordinary fights leads to
    // a guaranteed story encounter, so a bad streak cannot hide the next chapter.
    public string Hunt(Region region) => region.Key switch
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
        int ticket = Draw(100);
        int index = 0;
        var groups = Area.Groups;
        while (ticket >= groups[index].Weight) ticket -= groups[index++].Weight;
        var group = groups[index];
        var hunt = Hunt(Area);
        if (hunt != "")
        {
            P.Attempts.TryAdd(Area.Key, 0);
            int misses = P.Attempts[Area.Key];
            if (misses >= Guarantee(Area) || hunt == "void_voice" && Data.Foes[group.Members[0]].Key == "netharion")
                group = groups.Single(g => Data.Foes[g.Members[0]].Key == hunt);
            P.Attempts[Area.Key] = Data.Foes[group.Members[0]].Key == hunt ? 0 : misses + 1;
        }
        P.Formation.AddRange(group.Members);
    }

    private void StartBattle()
    {
        S.Stage = Stage.Battle;
        Spawn(Data.EnergyStart, 0, 0, 0, PrepareAllies());
    }

    private void Spawn(int energy, int cooldown, int poison, int combo, string log)
    {
        int index = P.Formation[0];
        P.Formation.RemoveAt(0);
        var monster = Data.Foes[index];
        int health = monster.Hp - Team.ReserveDamage;
        Team.ReserveDamage = 0;
        if (monster.Key == "netharion" && Effects.Phase == 2)
        {
            health = Math.Max(monster.Hp * 26 / 100, monster.Hp / 2 - Effects.Excess);
            Effects.Excess -= monster.Hp / 2 - health;
            log = "火蜥蜴已倒下。奈萨里奥俯冲而来！";
        }
        Effects.Armor = Effects.Shatter = Effects.EnrageAttack = 0;
        Effects.Bleed = Team.ReserveBleed;
        Team.ReserveBleed = 0;
        S.Fight = new Encounter
        {
            Monster = index, Health = health, Energy = energy, Poison = poison,
            Cooldown = cooldown, Combo = combo, Log = log
        };
        Plan(false);
    }

    private void NextWave(string log)
    {
        var old = Battle;
        Spawn(old.Energy, old.Cooldown, old.Poison, old.Combo, log);
    }

    private bool ChangePhase(int damage)
    {
        var b = Battle;
        int remaining = b.Health - damage;
        b.Health = Math.Max(0, remaining);
        if (Foe.Key == "shadow_knight" && Effects.Phase == 1 && b.Health > 0 && b.Health * 100 <= Foe.Hp * 51)
        {
            Effects.Phase = 2;
            Effects.Armor -= Foe.Defense / 5;
            b.Log = "莫德雷德的诅咒失控。每回合攻升防降，五回合后反噬！";
            return true;
        }
        if (Foe.Key != "netharion" || damage == 0) return false;
        if (Effects.Phase == 1 && b.Health <= Foe.Hp / 2)
        {
            Effects.Excess = Foe.Hp / 2 - remaining;
            b.Health = Foe.Hp / 2;
            Effects.Phase = 2;
            int lizard = Data.Foes.Select((m,i) => (m,i)).Single(pair => pair.m.Key == "fire_lizard").i;
            P.Formation.AddRange([lizard, lizard, b.Monster]);
            b.Log = "魔龙振翅飞升！先击退两只火蜥蜴。";
            return true;
        }
        if (Effects.Phase == 2 && b.Health <= Foe.Hp * 26 / 100)
        {
            Effects.Phase = 3;
            int threshold = Foe.Hp * 26 / 100;
            Effects.Excess += threshold - remaining;
            b.Health = threshold - Foe.Hp * 5 / 100;
            b.Log = "奈萨里奥燃烧生命，发出最后的龙吼！";
            return true;
        }
        return false;
    }

    public Exchange Act(Move move)
    {
        if (!Can(move)) throw new InvalidOperationException($"Unavailable action: {move}.");
        return Resolve(move, "hero", false);
    }

    private Exchange Resolve(Move move, string actor, bool rear)
    {
        var b = Battle;
        bool crit = false, evaded = false, escaped = false;
        int dealt = 0, received = 0, healed = 0, venom = 0, splash = 0;
        int defeatedBefore = Effects.Fallen.Count;
        string log;
        TickSkills();
        TickAllies();
        switch (move)
        {
            case Move.Assist:
                log = AssistTurn(actor, rear, out dealt, out splash, out healed);
                break;
            case Move.Strike:
                if (Roll() < .05 + Foe.Dodge)
                {
                    log = $"{Foe.Name}闪开了剑锋";
                    b.Combo = 0;
                    b.Energy += (int)(Data.EnergyGain * .4);
                }
                else
                {
                    dealt = Hit(1, EnemyDefense);
                    crit = Has("agi_t3_phantom") && !Team.FirstHitUsed || Roll() < CritChance + .03 * b.Combo;
                    Team.FirstHitUsed = true;
                    if (crit) dealt = CriticalStrike(dealt);
                    dealt = ScaleDamage(dealt, false);
                    b.Combo = Math.Min(10, b.Combo + 1);
                    b.Energy += Data.EnergyGain;
                    log = crit ? $"暴击！造成 {dealt} 点伤害" : $"挥剑造成 {dealt} 点伤害";
                }
                break;
            case Move.Guard:
                log = $"{GuardName}，防御力 +{GuardBonus}";
                break;
            case Move.Recover:
                Effects.Stun--;
                log = "你从眩晕中恢复";
                break;
            case Move.Potion:
                S.Potions--;
                healed = Heal(PotionHeal);
                log = $"使用药水，回复 {healed} 点生命";
                break;
            case Move.Escape:
                escaped = Draw(100) < EscapePercent;
                log = escaped ? "你趁隙脱离战斗" : "退路被挡住了";
                break;
            default:
                log = TechniqueTurn(move, out dealt, out healed, out splash);
                break;
        }

        int energyAfterMove = Math.Min(100, b.Energy);
        if (Effects.Bleed > 0 && !escaped)
        {
            int bleed = Math.Max(1, Foe.Hp / 20);
            dealt += bleed;
            Effects.Bleed--;
            log += $"，流血 {bleed}";
        }
        if (Team.ReserveBleed > 0 && !escaped)
        {
            splash += Math.Max(1, Rear.Hp / 20);
            Team.ReserveBleed--;
        }
        if (splash > 0)
        {
            log += $"，{Rear.Name}受到 {splash} 点伤害" + (splash >= RearHealth ? "倒下" : "");
            DamageRear(splash);
        }
        if (Foe.Key == "netharion" && Effects.Phase == 3 && Effects.Excess > 0 && dealt > 0)
        {
            dealt += Effects.Excess;
            log += $"，余劲 {Effects.Excess}";
            Effects.Excess = 0;
        }
        var response = b.Intent;
        string actionText = log + "。";
        bool phaseChanged = ChangePhase(dealt);
        bool counter = !escaped && !phaseChanged && b.Health > 0 && actor != "mordred";
        if (!escaped && b.Poison > 0 && b.Health > 0)
        {
            venom = Math.Max(1, (int)(MaxHealth * .04));
            b.Poison--;
            S.Health -= venom;
            log += $"，毒伤 {venom}";
            if (S.Health <= 0) ProtectHero(ref log);
            if (S.Health <= 0) counter = false;
        }
        if (!escaped) AllyPoison(ref log);
        string target = TargetKey;
        if (counter)
        {
            if (response == Intent.Prepare) log += "。敌人正在蓄力";
            else if (target == "hero" && response is Intent.Attack or Intent.Critical && Roll() < DodgeChance)
            {
                evaded = true;
                log += "。你闪开了攻击";
            }
            else
            {
                received = ReceiveBlow(target, RawDamage(move == Move.Guard), Telegraph, false, ref log, ref phaseChanged);
            }
        }
        // A living reserve acts even when this turn defeated or stunned the front enemy.
        var support = !escaped && S.Health > 0 && HasRear
            ? CounterFromRear(move == Move.Guard, ref log, ref phaseChanged) : null;
        int kills = Effects.Fallen.Count - defeatedBefore + (b.Health == 0 ? 1 : 0);
        if (kills > 0 && S.Health > 0 && !escaped)
        {
            int gain = Heal(kills * (int)(MaxHealth * PassiveValue("healOnKill")));
            if (gain > 0) log += $"，嗜血恢复 {gain}";
        }
        b.Energy = Math.Min(100, b.Energy);
        Effects.TotalRounds++;
        Effects.Cry = Math.Max(0, Effects.Cry - 1);
        Effects.Shatter = Math.Max(0, Effects.Shatter - 1);
        Effects.Awake = Math.Max(0, Effects.Awake - 1);
        if (!phaseChanged) b.Log = log + "。";
        var turn = new Exchange(move, dealt, crit, healed, response, received, venom, evaded, counter,
            energyAfterMove, actionText, b.Log, target, splash, support);
        if (escaped) Finish(Outcome.Escape);
        else if (S.Health <= 0) Finish(Outcome.Defeat);
        else if (phaseChanged && Foe.Key == "netharion" && Effects.Phase == 2) NextWave(b.Log);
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
        return turn;
    }

    private void Finish(Outcome outcome)
    {
        int xp = 0, gold = 0, drops = 0, promotion = 0;
        if (outcome == Outcome.Victory)
        {
            S.Wins++;
            RestAndMood(0, Foe.Boss ? 10 : 3);
            foreach (int index in Effects.Fallen)
            {
                var foe = Data.Foes[index];
                P.Defeated.Add(index);
                gold += foe.GoldMin + Draw(foe.GoldMax - foe.GoldMin + 1);
                xp += foe.Experience;
            }
            if (Roll() < Data.PotionChance && S.Potions < Data.PotionLimit) drops = 1;
            else if (Roll() < Data.GoldChance && S.Gold < 600) gold += gold / 2;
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
            gold = -S.Gold;
            S.Gold = 0;
            S.Health = MaxHealth;
        }
        P.Formation.Clear();
        G.Battle = new SquadBattle();
        S.Report = new Report(outcome, Battle.Monster, Effects.TotalRounds, xp, gold, drops, promotion, Battle.Log);
        S.Fight = null;
        S.Stage = Stage.Report;
    }

    private int GainExperience(int xp)
    {
        int promotion = 0;
        S.Experience += xp;
        while (S.Level < Data.Levels.Length && S.Experience >= Rank.Experience)
        {
            // A boosted reward can cross two thresholds. Keep the intermediate
            // scene in the saved report queue; the final one follows the victory.
            if (promotion != 0) ScheduleGrowth(promotion);
            S.Experience -= Rank.Experience;
            promotion = ++S.Level;
            S.Health = MaxHealth;
            if (promotion == 4) P.HasBlade = true;
        }
        if (S.Level == Data.Levels.Length) S.Experience = 0;
        return promotion;
    }
}
