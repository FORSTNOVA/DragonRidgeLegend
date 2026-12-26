using System;
using System.Collections.Generic;

namespace DragonRidge;

public sealed partial class Adventure
{
    private sealed record Ability(string Name, int Percent, int Add = 0, int Defense = 100, int Poison = 0, bool Stuns = false);

    // Names and effects follow the enemy special keys in the source battle system.
    private static readonly Dictionary<string, Ability> Specials = new()
    {
        ["charge"] = new("獠牙冲锋", 130, 2),
        ["poisonDart"] = new("淬毒吹箭", 100, Poison: 2),
        ["rage"] = new("狂暴", 150),
        ["boneArmor"] = new("骨甲护体", 0),
        ["darkBolt"] = new("暗影箭", 140, 3),
        ["shadowCurse"] = new("暗影诅咒", 130),
        ["venomBite"] = new("暗影毒素", 130, Poison: 3),
        ["natureRage"] = new("自然之怒", 180),
        ["packTactics"] = new("群狼战术", 180),
        ["boulderThrow"] = new("投掷巨岩", 160, 5, Stuns: true),
        ["shadowFlame"] = new("暗影吐息", 200),
        ["shadowStep"] = new("暗影步", 200, Defense: 50),
        ["ambush"] = new("伏击", 200, Defense: 50),
        ["shieldBash"] = new("盾击", 120, Stuns: true),
        ["shadowAmbush"] = new("暗影伏击", 220),
        ["darkStorm"] = new("暗影风暴", 180, Poison: 2),
        ["devourShadow"] = new("吞噬暗影", 170),
        ["crystalShard"] = new("辉石晶片", 150, 6),
        ["ancientWrath"] = new("古龙之怒", 200, 10),
        ["dragonEcho"] = new("龙魂回响", 150, Stuns: true),
        ["deathCharge"] = new("死亡冲锋", 200),
        ["formationStrike"] = new("军阵合击", 160, 3),
        ["assassinate"] = new("致命刺杀", 300, Defense: 30),
        ["shadowBlade"] = new("暗影刀锋", 230),
        ["voidBolt"] = new("虚空之箭", 250),
        ["profaneLight"] = new("亵渎之光", 220),
        ["earthShatter"] = new("震裂大地", 220, 8, Stuns: true),
        ["boneLance"] = new("龙牙骨矛", 200, Poison: 1),
        ["riftSlash"] = new("裂隙斩", 240, Defense: 60),
        ["bloodFrenzy"] = new("龙血沸腾", 260),
        ["dragonJudgment"] = new("龙神审判", 300, 15),
        ["heroicBlade"] = new("英雄剑技", 250),
        ["windGust"] = new("狂风", 160, Stuns: true),
        ["fleshMend"] = new("血肉缝合", 0),
        ["voidSlash"] = new("虚空斩", 280),
        ["voidLash"] = new("虚空触须", 250),
        ["voidAnnihilate"] = new("虚空湮灭", 350, Defense: 30),
        ["dragonCataclysm"] = new("灭世龙息", 400)
    };

    public static bool KnownAbility(string key) => key == "0" || Specials.ContainsKey(key);
    public string AbilityName(Monster foe) => foe.Special switch
    {
        "0" => "普通攻击",
        "charge" or "poisonDart" or "rage" or "boneArmor" or "darkBolt" or "shieldBash" or "fireBreath" or "shadowFlame"
            => Data.Extra.Terms["special_name_" + foe.Special],
        _ => Specials[foe.Special].Name
    };
    public string Telegraph => ActionName(Foe, Battle.Intent);
    private string ActionName(Monster foe, Intent intent) => intent switch
    {
        Intent.Pattern => ActiveBossMove.Name,
        Intent.Special => AbilityName(foe),
        Intent.Hesitate => "迟疑",
        Intent.Frenzy => Effects.Frenzy == 5 ? "诅咒反噬" : Effects.Frenzy % 2 == 1 ? "暗影爆发" : "狂乱斩",
        Intent.Claws => "龙爪撕裂", Intent.Barrage => "暗影弹幕", Intent.Roar => "终焉咆哮",
        Intent.Breath => "暗影吐息", Intent.FallingFire => "陨落之火", Intent.Exhaust => "魔龙力竭", Intent.Chaos => "暗影狂乱",
        Intent.Rush or Intent.Poison => AbilityName(foe), Intent.Attack => "普通攻击",
        Intent.Prepare => "蓄力", Intent.Heavy => "蓄力重击", Intent.Critical => "暴击",
        _ => throw new ArgumentOutOfRangeException(nameof(intent))
    };

    public int Incoming(bool guarding) => DamageAgainst(TargetKey,guarding).Damage;

    private int TargetDefense(string target, bool guarding) => target == "hero" ?
        DefenseNow + (guarding ? GuardBonus : 0) :
        Member(target).Defense * (Joined("alwyn") && InFront(target) ? 110 : 100) / 100;

    private readonly record struct Blow(int Raw, int Blocked, int Damage);

    // Use the same order for the forecast and the hit. A critical amplifies
    // only the damage left after absorption. Life steal reads the raw hit.
    private Blow CalculateHit(string target, int power, bool critical)
    {
        int raw = ExposureDamage(target,power);
        int blocked = target == "hero" ? Math.Min(Team.Shield,raw) : 0;
        int damage = raw - blocked;
        if (critical) damage = (int)(damage * Rules.EnemyCritMultiplier);
        return new(raw,blocked,ReceivedBy(target, damage));
    }

    private Blow DamageAgainst(string target, bool guarding)
    {
        if (Battle.Power == 0) return new(0,0,0);
        int defense = TargetDefense(target, guarding);
        int percent = Battle.Intent switch
        {
            Intent.Pattern => 100-ActiveBossMove.PiercePercent,
            Intent.Special => Specials[Foe.Special].Defense,
            Intent.Claws => 80, Intent.Barrage => 70, Intent.Roar => 50,
            _ => 100
        };
        int value = Math.Max(1, Battle.Power - defense * percent / 100);
        return CalculateHit(target,value,Battle.Intent == Intent.Critical);
    }

    private bool ValidIntent(Encounter battle) => battle.Intent switch
    {
        Intent.Pattern => CustomBoss,
        Intent.Attack or Intent.Critical or Intent.Heavy => true,
        Intent.Prepare => battle.Power == 0,
        Intent.Rush => Foe.Special == "charge",
        Intent.Poison => Foe.Special == "poisonDart",
        Intent.Special => Foe.Special != "0",
        Intent.Hesitate or Intent.Frenzy => Foe.Key == "shadow_knight" && Effects.Phase == 2 && Effects.Frenzy > 0,
        Intent.Claws or Intent.Breath => Foe.Key == "netharion" && Effects.Phase == 1,
        Intent.FallingFire => Foe.Key == "netharion" && Effects.Phase == 2,
        // A v2/v3 save can contain a telegraphed barrage on the third turn of phase one.
        Intent.Barrage => Foe.Key == "netharion" && Effects.Phase is 1 or 2,
        Intent.Roar or Intent.Exhaust or Intent.Chaos => Foe.Key == "netharion" && Effects.Phase == 3,
        _ => false
    };

    private void Plan(bool charged)
    {
        var b = Battle;
        int atk = FoePower(Foe.Attack) + Effects.EnrageAttack;
        if (CustomBoss) PlanBoss();
        else if (Foe.Key == "netharion") PlanDragon(atk);
        else if (Foe.Key == "shadow_knight" && Effects.Phase == 2)
        {
            int n = Effects.Frenzy = Math.Min(5, Effects.Frenzy + 1);
            atk = atk * 11 / 10;
            Effects.EnrageAttack = atk - FoePower(Foe.Attack);
            Effects.Armor -= Foe.Defense / 5;
            bool hesitate = n < 5 && L.Choices.TryGetValue("way_warning",out int warning) && warning == 0 &&
                DiscoveryRoll() < .4;
            (b.Intent, b.Power) = hesitate ? (Intent.Hesitate,0) :
                (Intent.Frenzy, n == 5 ? 0 : atk * (n % 2 == 0 ? 18 : 13) / 10);
        }
        else if (charged) (b.Intent, b.Power) = (Intent.Heavy, (int)((atk + 1.5) * 1.8));
        else if (b.Health <= Foe.Hp * .4 && Roll() < Data.ChargeChance)
            (b.Intent, b.Power) = (Intent.Prepare, 0);
        else if (Foe.Special != "0" && Roll() < Data.SpecialChance)
        {
            var special = Specials[Foe.Special];
            b.Intent = Foe.Special switch { "charge" => Intent.Rush, "poisonDart" => Intent.Poison, _ => Intent.Special };
            b.Power = atk * special.Percent / 100 + special.Add;
        }
        else
        {
            b.Intent = Roll() < Rules.EnemyCritChanceBase ? Intent.Critical : Intent.Attack;
            b.Power = atk + Draw(4);
        }
    }

    private string OnHit(int damage, string target, TurnEvents events)
    {
        var b = Battle;
        if (b.Intent==Intent.Pattern) return BossHit(target,damage,events);
        if (b.Intent == Intent.Frenzy)
        {
            if (Effects.Frenzy == 5)
            {
                b.Health = 0;
                return "。诅咒吞噬了莫德雷德";
            }
            if (Effects.Frenzy % 2 != 0) b.Health = Math.Max(0, b.Health - Foe.Hp * 3 / 100);
            return $"。莫德雷德说“{Data.Frenzy[Effects.Frenzy-1]}”";
        }
        if (b.Intent is not (Intent.Special or Intent.Poison)) return "";
        var ability = Specials[Foe.Special];
        // These specials inflict fixed turns in battle_system. Will shortens
        // the dragon's timed effects through status_effects instead.
        if (ability.Poison > 0)
        {
            events.Poisoned = true;
            if (target == "hero") b.Poison += ability.Poison;
            else Team.Allies[target].Poison += ability.Poison;
            return "，中毒";
        }
        if (ability.Stuns)
        {
            events.Stunned = true;
            if (target == "hero") Effects.Stun = 1;
            else Team.Allies[target].Stun = 1;
            return "，眩晕一回合";
        }
        switch (Foe.Special)
        {
            case "rage":
                Effects.Armor = Math.Max(1 - Foe.Defense, Effects.Armor - 2);
                return "，敌防御下降";
            case "boneArmor":
                Effects.Armor += 3;
                return "，敌防御 +3";
            case "profaneLight":
                int lost = Math.Min(3, G.Blessings);
                G.Blessings -= lost;
                return lost > 0 ? $"，祝福 -{lost}" : "";
            case "shadowCurse" or "voidBolt" or "voidLash" when Effects.Cry > 0:
                Effects.Cry = Math.Max(0, Effects.Cry - (Foe.Special == "voidBolt" ? 2 : 1));
                return "，怒吼削弱";
            case "devourShadow" or "fleshMend":
                int hp = Math.Min(Foe.Hp - b.Health, Foe.Special == "fleshMend" ? Foe.Hp / 4 : damage / 2);
                b.Health += hp;
                return $"，敌回复 {hp}";
            case "bloodFrenzy":
                Effects.EnrageAttack = (FoePower(Foe.Attack) + Effects.EnrageAttack) * 115 / 100 - FoePower(Foe.Attack);
                return "，敌攻击提升";
        }
        return "";
    }
}
