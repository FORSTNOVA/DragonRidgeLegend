using System;
using System.Linq;

namespace DragonRidge;

public partial class Main
{
    // Compare completed commands, never a redraw or the initial load of a save.
    private readonly record struct ProgressState(int Town, int Areas, int Quests, int Fragments, int Party,
        int Gold, int Potions, int Armor, int Weapon, bool Blade, int Level, int Talents, int Health);

    private ProgressState Progress() => new(_game.P.Town, _game.P.Entered.Count, _game.Map.Quests.Count(_game.Reached),
        _game.L.Fragments, _game.G.Lineup.Count, Hero.Gold, Hero.Potions, _game.P.Armor, _game.G.Weapon,
        _game.BladeEquipped, Hero.Level, _game.G.Talents.Count, Hero.Health);

    private void ProgressSounds(ProgressState old)
    {
        var next = Progress();
        if (next.Town != old.Town) Play("sfx_travel_whoosh");
        if (next.Areas > old.Areas)
        {
            Play("sfx_zone_discovery");
            if (_game.Area.Secret) Play("sfx_secret_found");
            if (_game.Area.Key == "dragon_shrine") Play("sfx_stone_door");
            if (_game.Area.Key == "capital_underground") Play("sfx_rift_expand");
        }
        if (next.Fragments > old.Fragments) Play("sfx_rare_drop");
        if (next.Quests > old.Quests) Play("sfx_quest_complete");
        if (next.Party > old.Party) Play("sfx_party_join");
        if (next.Gold > old.Gold) Play("sfx_ui_gold_get");
        if (next.Potions > old.Potions) Play("sfx_ui_item_get");
        if (next.Weapon > old.Weapon || next.Armor > old.Armor) Play("sfx_equip_get");
        if (next.Blade && !old.Blade) Play("sfx_hero_blade");
        if (next.Level > old.Level) Play("sfx_levelup");
        if (next.Talents > old.Talents || _data.Skills.Values.Any(ranks =>
            ranks.Any(rank => rank.Level > old.Level && rank.Level <= next.Level))) Play("sfx_skill_learn");
        if (_view == "Lodge") Play("sfx_campfire");
        if (next.Health > old.Health && Hero.Stage != Stage.Report) Play("sfx_heal");
    }

    private CombatState? _battleIntro;
    private void BattleIntro()
    {
        if (_battleIntro != _game.Effects)
        {
            _battleIntro = _game.Effects;
            Play("sfx_encounter");
            Play("sfx_battle_intro");
            Play("sfx_sword_draw");
            if (_game.Foe.Key == "netharion") Play("sfx_dragon_roar");
        }
    }

    private void ActionSounds(Exchange turn, SkillCue? cue)
    {
        switch (turn.Move)
        {
            case Move.Strike:
                if (turn.Events.Missed)
                {
                    Play("sfx_attack_miss");
                }
                else
                {
                    Play(turn.Critical ? "sfx_attack_crit" : "sfx_attack_hit");
                    if (turn.Events.FirstHit) Play("sfx_first_blood");
                    if (turn.Events.BrokenCombo > 0) Play("break_" + Math.Min(turn.Events.BrokenCombo,9));
                    if (turn.Critical) Play("combo_" + Math.Min(turn.Events.CriticalStreak,13));
                }
                break;
            case Move.Guard: Play("sfx_defend"); break;
            case Move.Potion: Play("sfx_potion_use"); break;
            case Move.Escape: Play(Hero.Report is {Outcome: Outcome.Escape} ? "sfx_flee" : "sfx_flee_fail"); break;
            case Move.Recover: break;
            default:
                if (cue is { Sound:string key }) Play(key);
                else Play(turn.Move switch
                {
                    Move.Skill => "sfx_skill_power_strike",
                    Move.Wheel => "sfx_skill_whirlwind_slash",
                    Move.Cry => "sfx_skill_battle_cry",
                    Move.Counter => "sfx_skill_last_stand",
                    Move.Awaken or Move.Rally or Move.Break or Move.Legend or Move.Vital or Move.Assist or Move.Custom => "sfx_skill",
                    _ => throw new ArgumentOutOfRangeException(nameof(turn.Move))
                });
                if (turn.Move is Move.Cry or Move.Rally or Move.Awaken) Play("sfx_status_buff");
                if (turn.Move == Move.Wheel) Play(_game.VenomWheel ? "sfx_status_poison" : "sfx_status_bleed");
                if (turn.Move == Move.Awaken) Play("sfx_magic_burst");
                if (turn.Move == Move.Legend) Play("sfx_dragon_roar");
                break;
        }
        if (turn.Heal > 0) Play(turn.Move==Move.Potion ? _data.Extra.PotionSound : "sfx_heal");
        if (turn.Events.BleedTick) Play(_game.VenomWheel ? "sfx_tick_poison" : "sfx_tick_bleed");
    }

    private void ResponseSounds(Exchange turn, Monster foe)
    {
        if (turn.Countered)
        {
            switch (turn.Response)
            {
                case Intent.Attack or Intent.Heavy or Intent.Pattern: Play("sfx_enemy_attack"); break;
                case Intent.Critical: Play("sfx_enemy_crit"); break;
                case Intent.Special or Intent.Rush or Intent.Poison: Play(SoundCue.SpecialCues[foe.Special]); break;
                case Intent.Roar: Play("sfx_dragon_roar"); break;
                case Intent.Breath or Intent.Barrage or Intent.Claws: Play("sfx_special_dragon"); break;
                case Intent.FallingFire: Play("sfx_special_fire"); break;
                case Intent.Chaos: Play("sfx_special_void"); break;
                case Intent.Frenzy: Play("sfx_special_shadow"); break;
            }
        }
        if (turn.Events.Burned) Play("sfx_status_burn");
        if (turn.Events.Stunned) Play("sfx_status_stun");
        if (turn.Events.Poisoned) Play("sfx_status_poison");
        if (turn.Events.ShieldBroken) Play("sfx_shield_break");
        if (turn.Events.EnergyFull) Play("sfx_quest_complete");
        bool hurt = turn.Target == "hero" && turn.Received > 0;
        for (var ally = turn.Support; ally != null; ally = ally.Next)
            if (ally.Target == "hero" && ally.Damage > 0) hurt = true;
        if (hurt) Play(turn.Move == Move.Guard ? "sfx_block" : "sfx_player_hurt");
    }

    private void ResultSounds(Exchange turn, Monster foe, int blessings)
    {
        if (turn.Events.EnemyFell) Play("sfx_enemy_death");
        if (Hero.Report is { Outcome: Outcome.Victory } won)
        {
            if (foe.Boss)
            {
                Play("sfx_boss_death");
                Play("sfx_boss_victory");
            }
            else Play("sfx_death");
            Play("sfx_victory");
            if (won.Potions > 0) Play("sfx_rare_drop");
            if (blessings > 0 && _game.G.Blessings == 0) Play("sfx_blessing_fade");
        }
        if (Hero.Report is { Outcome: Outcome.Defeat })
        {
            Play("sfx_player_death");
            Play("sfx_defeat");
        }
    }
}
