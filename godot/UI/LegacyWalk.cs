using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckCabinet()
    {
        var original = File.ReadAllBytes(_save);
        await Press("Pause","Options");
        await Press("Less0","Options");
        await Press("More1","Options");
        await Press("More2","Options");
        Require(_volumes.SequenceEqual(new[] {65,40,30}), "independent mixer controls");
        await Shot("03-Options",1.5);
        await Press("Addons","Addons");
        await Capture("03b-Addons");
        await Press("Back","Options");
        await Shortcut(Key.L,"Cabinet");
        Require(!_buttons.ContainsKey("Save_0") && _buttons["Load_1"].Disabled, "invalid slot state");
        foreach (var n in new[] {1,2})
        {
            await Press("Save_" + n,"Confirm");
            await Press("Yes","Cabinet");
            Require(original.SequenceEqual(File.ReadAllBytes(SlotPath(n))), "manual save changed the campaign");
        }
        await Shot("04-Cabinet",2.1);
        await Press("Back","Options");
        await Press("Back","Village");
        await Press("Smith","Village");
        byte[] revised = File.ReadAllBytes(_save);
        Require(!original.SequenceEqual(revised), "smith did not advance the save");
        await Shortcut(Key.Escape,"Options");
        await Press("Slots","Cabinet");
        await Press("Save_2","Confirm");
        await Press("Cancel","Cabinet");
        Require(original.SequenceEqual(File.ReadAllBytes(SlotPath(2))), "cancel overwrote a slot");
        await Press("Save_2","Confirm");
        await Press("Yes","Cabinet");
        await Press("Delete_2","Confirm");
        await Press("Yes","Cabinet");
        string[] Backups(int slot) => Directory.GetFiles(Path.GetDirectoryName(_save)!,Path.GetFileName(SlotPath(slot)) + ".*.bak");
        var files = Backups(2).Select(File.ReadAllBytes).ToArray();
        Require(_buttons["Load_2"].Disabled && !File.Exists(SlotPath(2)) && files.Length == 2 &&
            files.Any(original.SequenceEqual) && files.Any(revised.SequenceEqual), "overwrite and deletion backups");
        await Press("Load_1","Confirm");
        await Press("Yes","Village");
        Require(original.SequenceEqual(File.ReadAllBytes(_save)) && original.SequenceEqual(File.ReadAllBytes(SlotPath(1))) &&
            revised.SequenceEqual(File.ReadAllBytes(Backups(0).Single())) && _game.L.Classic, "manual load backup or difficulty");
        GD.Print("DRL_SLOTS_PASS cancel,overwrite,delete,load,backup=exact");
    }

    private async Task ReadAtSchool()
    {
        // Weeks of ordinary training between the two highlights. Stop at the first temptation.
        for (int n=0; n<250 && (_game.Stat(0)<64 || _game.Stat(3)<60); n++)
        {
            if (Hero.Actions > 0) _game.Train(Hero.Fatigue >= 28 ? "home" : _game.Stat(0)<64 ? "strength" : "books");
            else if (_game.WeekNumber == 9)
            {
                SaveAndShow();
                await Frame();
                await Press("Week","Confirm");
                await Press("Yes","Weekly");
                if (_game.Choosing) await Press(_game.ChoiceReason(0) == "" ? "Choice0" : "Choice1","Weekly");
                await Press("ContinueWeek","Crossroad");
                Require(_game.CurrentScene == "way_first", "week ten temptation");
                await Shot("08-Whisper",2.7);
                await Press("Path0","Village");
            }
            else ChapterRoute.PassWeek(_game);
        }
        Require(_game.Stat(3)>=60 && _game.Known("way_first"), "training did not reach insight");
    }

    private async Task LegacyReel()
    {
        _testSeed = 949; // Wolf patrol, dragon and goddess dreams, three guards.
        await Frame();
        await Frame();
        await Capture("00-Title");
        await Press("New","TrialRules");
        await Shot("01-Rules",2.5);
        await Shortcut(Key.Key2,"Story");
        await Press("Skip","Village");
        await Press("Smith","Village");
        await Shortcut(Key.G,"Chapel");
        await Press("Pray","Chapel");
        Require(_game.G.Blessings == 1 && _game.L.Classic && Hero.Gold == 50, "prayer or difficulty");
        await Shot("02-Chapel",2.25);
        await Press("Back","Village");
        await CheckCabinet();
        await Press("Social","Social");
        await Press("Npc_hans","Social");
        await Shortcut(Key.N,"LocalNews");
        await Capture("04b-Hans");
        await Press("Back","Social");
        await Press("Back","Village");
        await Seek(() => Hero.Stage == Stage.Crossroad && _game.CurrentScene == "way_vow","vow");
        if (!_record) await Reload("Crossroad");
        await Shot("05-Vow",3.2);
        await Press("Path1","Village");
        await Seek(() => Hero.Stage == Stage.Village && Hero.Level >= 4,"deep woods");
        await Press("Explore","Map");
        await Press("Route_woods","Destination");
        await Shortcut(Key.X,"Destination");
        await Shot("06-Patrol",2.1);
        await Press("Depart","Battle");
        Require(_game.Foe.Key == "shadow_wolf_pup" && Hero.Actions == 6, "wrong patrol");
        await Shot("07-Wolf",1.5);
        await Issue(ChapterRoute.Turn(_game));
        await Seek(() => Hero.Stage == Stage.Village, "return from patrol");
        await ReadAtSchool();
        await Seek(() => Hero.Stage == Stage.Crossroad && _game.CurrentScene == "way_warning","warning");
        await Shot("09-Warning",2.5);
        await Press("Path1","Village");
        await Seek(() => Hero.Stage == Stage.Crossroad && _game.CurrentScene == "way_second","second temptation");
        Require(_game.WeekNumber == 16, "second temptation week");
        await Shot("09a-Temptation",2.1);
        await Press("Path0","Village");
        await Seek(() => Hero.Stage == Stage.Story && _game.CurrentScene == "awaken_blade", "awaken the blade");
        await Shot("09b-Blade",2.2);
        await Seek(() => Hero.Stage == Stage.Crossroad && _game.CurrentScene == "way_village","rescue");
        await Shot("10-Rescue",2.7);
        await Press("Path0","Village");
        await Seek(() => Hero.Stage == Stage.Story && _game.CurrentScene == "contract", "dragon pact");
        Require(_game.Known("awaken_blade") && _game.Contact, "dragon pact before awakening");
        await Shot("10a-Contract",2.3);
        await Seek(() => Hero.Stage == Stage.Story && _game.CurrentScene == "dream_dragon","dragon dream");
        await Shot("10b-DragonDream",2.2);
        await Seek(() => Hero.Stage == Stage.Village && _game.Contact && Hero.Level >= 15,"shrine");
        await TravelClick(_game.Zone("dragon_shrine"));
        await Seek(() => Hero.Stage == Stage.Story && _game.CurrentScene == "tear","goddess tear");
        await Shot("11-Tear",2.5);
        await Seek(() => Hero.Stage == Stage.Village,"shrine completed");
        await Press("Inn","Lodge");
        await Press("RestDay","Story");
        Require(_game.HasTear && _game.Known("dream_dragon") && _game.CurrentScene == "dream_goddess", "goddess dream after the dragon");
        await Shot("12-Dream",2.4);
        await FinishScenes();
        await NextWeek("Village");
        await Press("Chapel","Chapel");
        await Press("Relics","Relics");
        await Shot("13-Relics",2.2);
        await Press("Back","Chapel");
        await Press("Dream","Destination");
        await Shot("14-Route",2.3);
        await Press("Depart","Story");
        await Capture("14b-DreamEntry");
        await Seek(() => Hero.Stage == Stage.Village,"first dream");
        for (int visit = 0; visit < 3; visit++)
        {
            await Press("Again","Destination");
            await Press("Depart","Battle");
            if (_game.Foe.Key == "void_spawn") break;
            await Seek(() => Hero.Stage == Stage.Village, "return through dream");
        }
        Require(_game.Foe.Key == "void_spawn" && _game.CanPeek, "void spawn or training");
        await Shot("15-Void",1.7);
        await Press("Guard","Battle");
        await Press("Arts","Arts");
        await Press("Awaken","Battle");
        Require(_game.Effects.Awake>0, "awakening failed");
        await Seek(() => Hero.Stage == Stage.Crossroad && _game.CurrentScene == "way_final","last temptation");
        await Shot("16-Final",3.1);
        await Press("Path1","Battle","Story");
        await Seek(() => Hero.Stage == Stage.Battle && _game.Foe.Key == "netharion", "classic boss");
        Require(_game.Foe.Hp == 360 && _game.Corrupted, "classic dragon strength or corruption");
        await Shot("17-Dragon",1.5);
        // A rear ultimate now deals lethal damage through the landing.
        // Exercise both finishes from the same pre-fight manual save.
        await Press("Pause","Options");
        await Press("Slots","Cabinet");
        await Press("Save_3","Confirm");
        await Press("Yes","Cabinet");
        await Press("Back","Options");
        await Press("Back","Battle");
        for (int i=0;i<3;i++) await Issue(Move.Strike);
        Require(_game.Airborne && _game.Dragon.Guards.Count == 3, "opening escort and two summons");
        await Shot("17b-Flight",2.1);
        int dragonHp = _game.Battle.Health;
        await Issue(Move.Strike);
        await Issue(Move.Strike);
        Require(_game.Dragon.Guards.Count == 1 && _game.Battle.Health == dragonHp, "melee bypassed the guards");
        await Issue(Move.Strike);
        Require(_game.Dragon.Guards.Count == 2 && _game.Can(Move.Legend) && _game.Effects.Fallen.Count == 3,
            "airborne reinforcements and ultimate charge");
        await Shortcut(Key.T,"Intel");
        int round = _game.Round;
        await Press("Peek","Intel");
        Require(_buttons["Peek"].Disabled && _game.Round == round && _game.Insight.Contains('\n'), "once per battle forecast");
        await Shot("18-Intel",3.2);
        await Press("BossGuide","BossGuide");
        await Shot("18c-Guide",2.6);
        await Press("Back","Intel");
        if (!_record)
        {
            await Press("Turn1","TurnDetail");
            await Capture("18b-Record");
            await Press("Back","Intel");
        }
        await Press("Back","Battle");
        if (!_record) await Reload("Battle");
        await Press("Arts","Arts");
        await Shot("19-Rear",1.8);
        await Press("LegendRear","Report");
        Require(Hero.Report!.Outcome==Outcome.Victory && _game.Effects.Phase==3 && _game.Effects.UltimateUsed &&
            _game.Effects.Fallen.Count==4,"rear ultimate should kill only the dragon and the three defeated guards");
        await Press("Pause","Options");
        await Press("Slots","Cabinet");
        await Press("Load_3","Confirm");
        await Press("Yes","Battle");
        Require(_game.Effects.Phase==1 && !_game.Effects.UltimateUsed && _game.CanPeek,"dragon rematch state");
        for (int i=0;i<3;i++) await Issue(Move.Guard);
        await Issue(Move.Skill);
        Require(!_game.HasRear && _game.Effects.Phase==3 && _game.Battle.Health>0,"overflow into rage");
        await Issue(Move.Guard);
        Require(_game.Exhausted && _game.Can(Move.Counter), "roar into exhaustion");
        await Shot("19b-Exhausted",1.8);
        await Issue(Move.Counter);
        Require(Hero.Report!.Outcome == Outcome.Victory && _game.L.Turns.Count == Hero.Report.Rounds,
            "dragon turn history or result");
        await Press("Intel","Intel");
        Require(_buttons["Peek"].Disabled, "peek allowed during settlement");
        await Press("Next","Intel");
        await Press("Prev","Intel");
        await Shot("20-Report",2);
        await Press("Back","Report");
        await Press("Return","Story");
        await FinishScenes();
        Require(_game.L.Choices.Count == 6 && _game.HasTear && _game.Corrupted, "missed a crossing");
        GD.Print("DRL_TACTICS_PASS classic=1.8 intel,forecast,turns=",_game.L.Turns.Count," rear,awaken,counter");
        await NewEndings();
    }

    private async Task NewEndings()
    {
        async Task Finish(string decision, string fate)
        {
            await Press("Choose_"+decision,"Story");
            await FinishScenes();
            Require(Hero.Stage == Stage.Finale && _game.Ending.Key == fate, "wrong ending " + fate);
        }
        await Shot("21-Choice",2.8);
        await Finish("purification","mortal");
        await Shot("22-Mortal",2.5);
        await Press("Continue","Village");
        await Press("Chapel","Chapel");
        await Shot("23-Cleanse",2.3);
        await Press("Cleanse","Confirm");
        await Press("Yes","Chapel");
        Require(_buttons["Cleanse"].Disabled && !_game.HasTear && !_game.Corrupted, "cleansing must consume the tear");
        await Press("Back","Village");
        await Press("Journal","Journal");
        await Press("Revisit","Choice");
        await Finish("retire","hermit_wisdom");
        await Shot("24-Wisdom",2.5);
        await Press("Continue","Village");
        await Press("Chapel","Chapel");
        await Press("Vow","Crossroad");
        await Press("Path0","Village");
        await Press("Journal","Journal");
        await Press("Revisit","Choice");
        await Finish("retire","hermit_sword");
        await Shot("25-Sword",2.5);
        foreach (var key in new[]{"corruption","sacrifice","purification"})
        {
            await Press("Revisit","Choice");
            await Finish(key,key);
        }
        Require(_book.Endings.Count == 6 && _game.HasMedallion, "missing gallery entries");
        int kills = _book.Kills;
        await Press("Continue","Village");
        await Press("Notes","Rumors");
        await Press("Letter","Playback");
        await Capture("25b-Letter");
        await Press("Back","Rumors");
        await Press("Back","Village");
        int gold = Hero.Gold;
        await Press("Pause","Options");
        await Press("Records","Collection");
        await Press("Prizes","Prizes");
        await Press("Prize_first_kill","Prizes");
        await Press("Prize_first_boss","Prizes");
        Require(Hero.Gold == gold+50 && _game.Title == "屠龙者" && _buttons["Prize_first_kill"].Disabled, "claim income and equip title");
        await Shot("25c-Prizes",2.2);
        await Press("Back","Collection");
        await Press("Back","Options");
        await Press("Back","Village");
        await Reload("Village");
        Require(_game.Title == "屠龙者" && _game.L.Collected.Contains("first_kill"), "lost claimed reward");
        await Press("Journal","Journal");
        await Press("Revisit","Choice");
        await Finish("purification","purification");
        GD.Print("DRL_PRIZES_PASS reward and title persisted, resident dialogue and elder letter");
        var final = File.ReadAllBytes(_mainSave);
        await Press("Title","Title");
        await Shortcut(Key.V,"Collection");
        await Shot("26-Awards",2.4);
        await Press("Gallery","Collection");
        await Shot("27-Gallery",3.1);
        await Press("Replay_hermit_wisdom","Playback");
        await Capture("27b-Replay");
        await Press("Back","Collection");
        Require(final.SequenceEqual(File.ReadAllBytes(_mainSave)), "gallery replay rewrote save");
        await Press("Back","Title");
        await Press("Resume","Finale");
        await Press("NewPlus","Confirm");
        await Shot("28-Cycle",1.5);
        await Press("Yes","Story");
        await Shot("29-NewPlus",2.7);
        GD.Print("DRL_REEL_END ",Engine.GetProcessFrames());
        Require(_game.CurrentScene == "new_plus" && _game.L.Cycle == 2 && Hero.Level == 1 && _game.L.Classic &&
            _book.Endings.Count == 6 && _book.Kills == kills && _game.P.Endings.Count == 0 &&
            _game.L.Honor == "" && _game.L.Collected.Count == 0, "new cycle reset");
        await Press("Skip","Village");
        await Press("Explore","Destination");
        await Press("Depart","Battle","Story");
        Require(Hero.Stage != Stage.Forest, "repeated introduction");
        await FinishScenes();
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("Slots","Cabinet");
        foreach (var mode in new[] {_trialSave,_partySave,_mainSave})
        {
            await Shortcut(Key.Tab,"Cabinet");
            Require(_save == mode && _buttons["Load_1"].Disabled == (mode != _mainSave), "manual slot isolation");
        }
        await Press("Load_1","Confirm");
        await Press("Yes","Village");
        Require(_game.L.Cycle == 1 && _book.Kills == kills && _book.Endings.Count == 6, "collection rolled back with old slot");
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("Records","Collection");
        await Press("Mode","Collection");
        Require(_book.Kills == 0 && _book.Endings.Count == 0 && _save == _trialSave, "gallery mode isolation");
        GD.Print("DRL_LEGACY_PASS patrol,dream,choices=6,cleanse,endings=6,NG+,gallery,slots=isolated");
    }
}
