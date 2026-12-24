using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    // The short reel idles only on the interesting screens. The same Press
    // sequence is also exercised without a display in the exported game.
    private async Task PartyReel()
    {
        await Frame();
        await Frame();
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Press("Smith","Village");
        await Press("ShopGear","Armory");
        await Shot("01-Armory",1.6);
        await Press("Weapon1","Village");
        Require(_game.WeaponTier == 1 && Hero.Gold == 26, "first weapon");
        await Press("Social","Social");
        await Shot("02-Elder",1.7);
        await Press("Npc_hans","Social");
        await Press("Talk_hans_chat","Social");
        Require(_game.Relation("hans").Affection == 2 && _buttons["Talk_hans_chat"].Disabled, "weekly conversation");
        await Press("Back","Village");
        await Seek(() => Hero.Stage == Stage.Village && Hero.Level == 6 && Hero.Path.Town == 1, "recruitment");
        await Shot("03-Boulder",1.6);
        await Press("Party","Party");
        await Shot("04-Elena",2.1);
        await Press("Recruit","Story");
        await Shot("05-Invite",3.1);
        await Press("Next","Village");
        Require(_game.Joined("elena") && _game.Known("invite_elena"), "failed to invite");
        await Press("Social","Social");
        await Press("Npc_elena","Social");
        await Shot("06-Encounter",1.8);
        await Press("Talk_gen_chat","Social");
        if (Hero.Actions < 2)
        {
            await NextWeek("Social");
        }
        await Press("Visit_chat","Social");
        await Press("Visit_chat","Social");
        Require(_buttons["Visit_chat"].Disabled && _game.Patience == 1, "weekly outing cap");
        await NextWeek("Social");
        Require(_game.Patience == 3 && _game.Relation("elena").Weekly == 0, "new week");
        // Skip routine conversations between the first meeting and the first memory.
        for (int week = 1; week <= 3; week++)
        {
            _game.Talk("elena","gen_chat");
            _game.Socialize("elena","chat");
            _game.Socialize("elena","chat");
            if (Hero.Week == 4) await CheckOre();
            else ChapterRoute.PassWeek(_game);
        }
        Require(_game.Known("week_hans_ore"), "weekly choice was not archived");
        _game.Talk("elena","gen_chat");
        _game.Socialize("elena","chat");
        Require(_game.Relation("elena").Affection == 19, "first memory threshold");
        SaveAndShow();
        await Frame();
        await Press("Social","Social");
        await Press("Npc_elena","Social");
        await Press("Visit_gift","Story");
        await Press("Next","Story");
        await Shot("07-Memory",3);
        await Reload("Story");
        await Press("Next","Village");
        Require(_game.Known("first_elena"), "friendship memory missing");
        GD.Print("DRL_BOND_PASS invite=elena memory=first_elena reload=exact");
        await Press("Pause","Options");
        await Press("Home","Title");
        await CheckParty();
    }

    private async Task CheckOre()
    {
        SaveAndShow();
        await Frame();
        await Press("Week","Confirm");
        await Press("Yes","Weekly");
        Require(_game.Choosing && _game.ThisWeek("hans_ore"), "week 5 ore choice");
        await Shot("06-Ore",2.5);
        await Reload("Weekly");
        int affection = _game.Relation("hans").Affection;
        double strength = Hero.Strength;
        await Press("Choice0","Weekly");
        await Shot("06-Result",1.7);
        await Reload("Weekly");
        Require(!_game.Choosing && !_buttons.ContainsKey("Choice0") && Hero.Strength == strength + 2 &&
            _game.Relation("hans").Affection == affection + 3, "weekly reward after reload");
        await Press("ContinueWeek","Village");
        var ready = File.ReadAllBytes(_save);
        await Press("Bulletin","Weekly");
        Require(!_buttons.ContainsKey("Choice1"), "choice available again");
        await Press("ContinueWeek","Village");
        Require(ready.SequenceEqual(File.ReadAllBytes(_save)), "weekly reward replay");
        GD.Print("DRL_WEEK_PASS event=hans_ore reload=before,after replay=unchanged");
    }

    private async Task PartySummit()
    {
        await Seek(() => Hero.Stage == Stage.Battle && _game.Foe.Key == "netharion", "party at the summit");
        await Shot("22-Dragon",2);
        await Press("Allies","CommandPanel");
        await Hold(1.1);
        await Press("Assist_silverwing","Battle");
        Require(_game.HasRear && _game.Foe.Key == "fire_lizard" && _game.Effects.Phase == 2, "dragon takeoff");
        await Shot("23-Summons",1.8);
        var before = File.ReadAllBytes(_partySave);
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("Chapters","Chapters");
        await Press("PartyResume","Battle");
        _game.Save(_save);
        Require(before.SequenceEqual(File.ReadAllBytes(_partySave)) && _game.HasRear, "summon resume drift");
        await Press("Allies","CommandPanel");
        Require(_buttons["Assist_silverwing"].Disabled,"summon reset cooldown");
        await Press("Assist_lina","Battle");
        Require(!_game.HasRear && _game.Foe.Key == "netharion" && _game.Effects.Fallen.Count == 2,"summon sweep");
        await Shot("24-Descent",1.6);
        await Issue(ChapterRoute.Turn(_game));
        Require(_game.Effects.Phase == 3 && _game.Team.Allies.Count == 6, "dragon fury");
        await Shot("25-Fury",2);
        await Issue(ChapterRoute.Turn(_game));
        Require(Hero.Report!.Outcome == Outcome.Victory && _game.Effects.Fallen.Count == 3, "party boss victory");
        await Shot("26-Summit",1.9);
        GD.Print("DRL_REEL_END ",Engine.GetProcessFrames());
        await Press("Return","Story");
        await FinishScenes();
        await Press("Choose_purification","Story");
        await FinishScenes();
        await Press("Continue","Village");
        Require(_game.Purified && _game.HasMedallion && _game.G.Lineup.Count == 6, "team lost after ending");
        GD.Print("DRL_SQUAD_END_PASS phases=3 summons=2 members=6 ending=purification");
    }

    private async Task CheckTownKeys()
    {
        var saved = File.ReadAllBytes(_partySave);
        await Shortcut(Key.Escape, "Options");
        await Shortcut(Key.H, "Title");
        await Shortcut(Key.C, "Chapters");
        await Shortcut(Key.P, "Village");
        foreach (var (key, menu) in new[] { (Key.P, "Party"), (Key.F, "Social"), (Key.A, "Academy"), (Key.B, "Armory") })
        {
            await Shortcut(key, menu);
            await Shortcut(Key.Escape, "Village");
        }
        await Shortcut(Key.Y, "Weekly");
        await Shortcut(Key.Enter, "Village");
        Require(_save == _partySave && saved.SequenceEqual(File.ReadAllBytes(_partySave)), "town shortcuts modified progress");
        GD.Print("DRL_KEYS_PASS trial=C,7,Q resume=C,P town=P,F,A,B,Y");
    }

    private async Task CheckParty()
    {
        var main = File.ReadAllBytes(_mainSave);
        bool previous = File.Exists(_trialSave);
        byte[]? chapter = previous ? File.ReadAllBytes(_trialSave) : null;
        await Shortcut(Key.C, "Chapters");
        await Shot("08-Chapters",1.5);
        await Shortcut(Key.Key7, "Battle");
        Require(_game.HasRear && _game.Team.Allies.Count == 6 && _save == _partySave, "company demo");
        await Shot("09-Ambush",2);
        await Shortcut(Key.Q, "CommandPanel");
        await Shortcut(Key.Escape, "Battle");
        await Press("Arts","Arts");
        await Press("Passives","Passives");
        await Shot("09-Passives",2);
        await Press("Back","Arts");
        await Press("Back","Battle");
        await Press("Allies","CommandPanel");
        await Shot("10-Orders",3);
        await Press("SwitchRow","Battle");
        Require(!_game.HeroFront && _game.Round == 1 && _game.TargetKey == "mordred", "formation switch");
        await Press("Allies","CommandPanel");
        await Press("Rear_elena","Battle");
        Require(!_game.HasRear && _game.Team.Allies["elena"].Cooldown == 3 &&
            _game.Team.Allies["mordred"].Hp < _game.Member("mordred").Hp, "rear strike or allied intercept");
        await Shot("11-Intercept",1.6);
        var before = File.ReadAllBytes(_partySave);
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("Chapters","Chapters");
        await Press("TrialParty","Confirm");
        await Press("Cancel","Chapters");
        await Press("PartyResume","Battle");
        _game.Save(_save);
        Require(before.SequenceEqual(File.ReadAllBytes(_partySave)) && !_game.HeroFront, "party reload drift");
        await Press("Allies","CommandPanel");
        Require(_buttons["Assist_elena"].Disabled && !_buttons.ContainsKey("Rear_elena"), "ally cooldown or rear revival");
        await Press("Assist_mordred","Report");
        Require(Hero.Report!.Experience == 155 && _game.Effects.Fallen.Count == 2, "ambush double reward");
        await Shot("12-Reward",1.5);
        await Press("Return","Village");
        await Press("Party","Party");
        await Press("Mate_mordred","Party");
        await Press("ShiftMate","Party");
        await Press("Mate_alwyn","Party");
        await Press("ShiftMate","Party");
        Require(_game.FrontCount == 2 && _game.InFront("alwyn"), "formation lineup");
        await Shot("13-Vanguard",1.6);
        await Press("Mate_silverwing","Party");
        await Shot("14-Silverwing",1.9);
        int max = _game.MaxHealth;
        await Press("Recruit","Party");
        Require(_game.MaxHealth < max, "remove silverwing");
        await Press("Recruit","Party");
        Require(_game.MaxHealth == max, "re-invite silverwing");
        await Press("Mate_lina","Party");
        await Shot("15-Lina",1.8);
        await Press("ToSocial","Social");
        await Press("Npc_elena","Social");
        await Shot("16-Companion",2.1);
        await Press("Week","Confirm");
        await Press("Yes","Weekly");
        await Shot("16-Week",2.1);
        if (_game.Choosing) await Press(_game.ChoiceReason(0) == "" ? "Choice0" : "Choice1", "Weekly");
        await Press("ContinueWeek","Social");
        await Press("Visit_adventure","Social");
        Require(_game.Relation("elena").Closeness >= 35, "adventure bond");
        await Press("Back","Village");
        await Press("Academy","Academy");
        await Shot("17-Academy",1.7);
        await Press("Stat3","Academy");
        await Press("Train_magic","Academy");
        Require(_game.G.MagicScore == 10, "training score");
        await Press("CoursePage1","Academy");
        await Shot("18-Courses",1.6);
        await Press("ExamTab","Academy");
        await Shot("19-Exams",2);
        await Press("ToTalents","Talents");
        int atk = _game.Attack;
        await Press("Learn","Talents");
        await Press("Node_str_t2_power_edge","Talents");
        await Press("Learn","Talents");
        await Press("Node_str_t3_legend_blade","Talents");
        await Shot("20-Talents",2.4);
        await Press("Learn","Talents");
        Require(_game.Attack > atk && _game.G.Talents.Count == 3, "talent attributes");
        await Press("ResetTree","Confirm");
        await Press("Cancel","Talents");
        await Press("Back","Academy");
        await Press("Back","Village");
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("Chapters","Chapters");
        await Press("TrialParty","Confirm");
        await Press("Yes","Battle");
        await Press("Allies","CommandPanel");
        await Hold(1.2);
        await Press("Assist_lina","Report");
        Require(Hero.Report!.Rounds == 1 && Hero.Report.Experience == 155, "Lina area attack");
        await Shot("21-Area",1.6);
        await PartySummit();
        Require(main.SequenceEqual(File.ReadAllBytes(_mainSave)), "party demo altered main");
        Require(previous == File.Exists(_trialSave) && (!previous || chapter!.SequenceEqual(File.ReadAllBytes(_trialSave))),
            "party demo altered chapter");
        GD.Print("DRL_PARTY_PASS members=6 ambush=2 save=isolated command=rear,shift,aoe talents=3");
    }
}
