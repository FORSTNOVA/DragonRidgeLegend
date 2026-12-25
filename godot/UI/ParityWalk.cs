using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    private bool _skipNextCinematic;

    private async Task NewTestJourney()
    {
        await Frame();
        await Frame();
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
    }

    private async Task CheckStatusTurns()
    {
        // Both fights start at the village. Only the opening seed differs.
        async Task FaceScout(int rounds)
        {
            await Press("Explore","Destination");
            await Press("Depart","Story");
            await Press("Skip","Battle");
            Require(_game.Foe.Key=="goblin_scout", "expected poison darts");
            for (int i=0; i<rounds; i++) await Press("Guard","Battle");
            Require(_game.Battle.Poison>0 && _game.StartDamage==2 && Hero.Health<=_game.StartDamage && Hero.Potions==3, "expected a lethal poison tick");
        }
        async Task Revive()
        {
            await Press("Return","Story");
            Require(_game.CurrentScene=="revival", "revival scene missing");
            await Press("Skip","Village");
            Require(Hero.Health==_game.MaxHealth && Hero.Path.Read.Count(id=>id=="revival")==1,
                "revival must restore health and keep a single history entry");
        }
        _testSeed = 6493;
        await NewTestJourney();
        await FaceScout(7);
        await Capture("01-Poison");
        await Press("Potion","Report");
        Require(Hero.Report is {Outcome:Outcome.Defeat,Rounds:8} && Hero.Potions==3 && Hero.Gold==0 &&
            Hero.Report.LastMove.Contains("行动中断"), "poison must interrupt a potion before use");
        await Capture("02-PoisonDefeat");
        await Reload("Report");
        await Press("Intel","Intel");
        Require(_game.L.Turns[^1].Contains("毒伤"),"missing poison in final turn history");
        await Press("Back","Report");
        await Revive();
        await Press("Pause","Options");
        await Press("Still","Options");
        await Press("Back","Village");
        await Press("Explore","Map");
        await Press("Route_woods","Destination");
        await Press("Depart","Story");
        await FinishScenes();
        for (int i=0; Hero.Stage==Stage.Battle && i<30; i++) await Press("Guard","Battle","Report");
        Require(Hero.Report is {Outcome:Outcome.Defeat}, "second defeat missing");
        await Revive();
        await Press("Pause","Options");
        await Press("Home","Title");
        _testSeed = 24721;
        await Press("New","Confirm");
        await Press("Yes","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await FaceScout(8);
        await Press("Potion","Battle");
        await Reload("Battle");
        Require(_game.L.WillSaved && Hero.Health==1 && _game.Battle.Poison==0 && Hero.Potions==3 &&
            _game.Round==10, "will save or suspended action lost on reload");
        await Capture("03-PoisonSave");
        await Press("Potion","Battle");
        Require(Hero.Health==14 && Hero.Potions==2 && _game.Round==11,"next potion did not resolve exactly once");
        GD.Print("DRL_STATUS_PASS poison before potion,defeat,report,repeated revival,will save,reload,potion");
    }

    private async Task CheckConsole()
    {
        Require(_devtools, "console test requires --devtools");
        await NewTestJourney();
        await Shortcut(Key.Quoteleft,"DevConsole");
        async Task Command(string text, string destination, bool click=false)
        {
            var edit = _page.GetNode<LineEdit>("CommandInput");
            Require(edit.HasFocus(), "no focus on command entry");
            edit.InsertTextAtCaret(text);
            if (click) await Press("Run", destination);
            else await Shortcut(Key.Enter, destination);
        }
        await Command("stats","DevConsole");
        await Command("gold 100","DevConsole",true);
        int gold = Hero.Gold;
        Require(gold == _data.Hero.Gold + 100 && Adventure.Load(_data,_save).S.Gold == gold, "developer gold");
        await Command("mood 101","DevConsole");
        Require(Hero.Mood == 100 && _page.GetNode<RichTextLabel>("Transcript").Text.Contains(Localize("心情和疲劳必须在 0 到 100 之间。")), "invalid input");
        await Command("event blade","Playback");
        await Press("Back","DevConsole");
        Require(!_game.P.HasBlade && !_game.Known("blade"), "preview granted item or story credit");
        await Capture("DevConsole");
        await Command("endgame","Confirm");
        await Press("Cancel","DevConsole");
        Require(!File.Exists(_trialSave), "cancelled developer command wrote trial");
        await Command("battle woods","Story");
        await Press("Skip","Battle");
        await Shortcut(Key.Quoteleft,"DevConsole");
        await Command("level 5","DevConsole");
        Require(Hero.Level == 1, "promotion during battle");
        await Shortcut(Key.Escape,"Battle");
        await Reload("Battle");
        Require(Hero.Gold == gold && _game.Round == 1, "development save reload");
        GD.Print("DRL_DEV_PASS query,edit,validation,preview,cancel,battle,reload");

        var main = File.ReadAllBytes(_mainSave);
        await Shortcut(Key.Quoteleft,"DevConsole");
        await Command("endgame","Confirm");
        await Press("Yes","Battle");
        _skipNextCinematic = true;
        await Issue(Move.Awaken);
        Require(!_skipNextCinematic && _playing == null && _game.Round == 2 && _game.Effects.Awake == 3,
            "skip must preserve the awakening effect and advance just one round");
        await Issue(Move.Guard);
        await Issue(Move.Guard);
        Require(_game.Can(Move.Awaken),"accelerated awakening cooldown");
        await Issue(Move.Awaken);
        Require(_game.Round == 5 && _game.Effects.ShownClips.SetEquals([_data.Cinematics[Move.Awaken].Key]) && main.SequenceEqual(File.ReadAllBytes(_mainSave)),
            "recast lost the battle or mutated the main save");
        GD.Print("DRL_CLIP_PASS skip,repeat,round=5,main=unchanged");
    }

    private async Task CheckWeather()
    {
        void AdvanceTo(int week)
        {
            while (_game.WeekNumber < week) ChapterRoute.PassWeek(_game);
            SaveAndShow();
        }
        AdvanceTo(10);
        await Frame();
        await NextWeek("Village");
        Require(_weather is { Season:"春", Rain:true } && _cue.Ambience=="ashford_village_rain", "village rain");
        await Shot("09a-Rain",1.7);
        await Press("Explore","Map");
        Require(_weather is { Rain:true } && _buttons["Route_cavern"].Disabled, "travel during rain");
        await Shot("09b-Roads",1.7);
        await Press("Route_woods","Destination");
        Require(_weather is { Motif:"woods",Rain:true } && _cue.Ambience=="forest_rain", "forest rain");
        await Capture("09c-ForestRain");
        await Press("Cancel","Map");
        await Press("Back","Village");
        foreach (var (week,season,scene) in new[] { (13,"夏","09d-Summer"),(25,"秋","09e-Autumn"),(37,"冬","09f-Winter") })
        {
            AdvanceTo(week);
            await Frame();
            Require(_weather is {Rain:false,Night:false} sky && sky.Season==season, scene);
            await Shot(scene,1.3);
        }
        await Reload("Village");
        Require(_weather is {Season:"冬", Outdoor:true} && _game.WeekNumber==37,"winter reload");
        GD.Print("DRL_WEATHER_PASS seasons=4 forest and village rain,night,travel ratings,winter reload");
    }

    private async Task ParityReel()
    {
        Require(!_devtools, "parity route must use normal controls");
        await NewTestJourney();
        await Shortcut(Key.Quoteleft,"Village");
        Require(_weather is {Motif:"ashford",Season:"春",Night:false,Rain:false}, "spring morning");
        await Shot("01-Village",1.35);
        var start = File.ReadAllBytes(_save);
        await Shortcut(Key.D,"Agenda");
        await Shot("02-Agenda",2.8);
        Require(_buttons["Prev"].Disabled && _game.WeekList(0)[3].Events.Contains("D 级考核"), "agenda D preview");
        for (int p=1; p<=5; p++) await Shortcut(Key.Right,"Agenda");
        Require(_buttons["Next"].Disabled, "agenda last page");
        await Shot("03-Winter",1.6);
        await Shortcut(Key.Left,"Agenda");
        await Press("Week","Confirm");
        await Press("Cancel","Agenda");
        await Shortcut(Key.Key7,"Activities");
        await Capture("03a-Special");
        await Press("Activity2","Academy");
        await Press("Back","Village");
        await Shortcut(Key.D,"Agenda");
        await Shortcut(Key.Key6,"Activities");
        await Capture("03b-Recovery");
        await Shortcut(Key.Escape,"Agenda");
        Require(start.SequenceEqual(File.ReadAllBytes(_save)), "agenda navigation changed progress");
        await Press("Plan2","Activities");
        await Shot("04-Jobs",1.6);
        int income = _game.SmithJob.Income;
        for (int n=0; n<4; n++) await Press("Activity0","Activities");
        Require(Hero.Actions == 2 && Hero.Gold == _data.Hero.Gold + income*4 &&
            !_buttons["Activity0"].Disabled, "work pays once per command");
        await Shortcut(Key.Escape,"Agenda");
        await Shortcut(Key.Key1,"Destination");
        Require(_weather is {Motif:"woods",Night:true} && _game.Risk(_game.Area)=="危险", "night travel warning");
        await Capture("04a-Night");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        await Issue(Move.Guard);
        for(int i=0; Hero.Stage == Stage.Battle && i<12; i++) await Issue(Move.Strike);
        Require(Hero.Stage == Stage.Report && Hero.Report!.Outcome == Outcome.Victory, "forest victory");
        await Press("Return","Village");
        Require(Hero.Actions == 0 && Hero.Health < _game.MaxHealth, "expected an injured hero after work and exploration");
        await Shortcut(Key.D,"Agenda");
        await Press("Plan2","Activities");
        Require(_buttons["Activity0"].Disabled,"out of actions but job was enabled");
        await Press("Back","Agenda");
        await Press("Back","Village");
        GD.Print("DRL_AGENDA_PASS pages=6 work,exam,rest,explore,no-cost-preview");

        await Shortcut(Key.B,"Armory");
        await Shot("05-Shop",2.4);
        await Shortcut(Key.Key2,"Armory");
        await Shot("06-Weapons",2.1);
        Require(!_buttons.ContainsKey("Armor1"),"weapon filter");
        await Shortcut(Key.Key3,"Armory");
        Require(!_buttons.ContainsKey("Weapon1"),"armor filter");
        await Capture("06a-Armor");
        await Shortcut(Key.Key4,"Armory");
        int gold = Hero.Gold, bottles = Hero.Potions, price = _game.PotionPrice;
        await Press("Bottle","Armory");
        await Press("Bottle","Armory");
        Require(Hero.Potions == bottles+2 && Hero.Gold == gold-2*price, "repeat potion sales");
        await Shot("07-Potions",1.9);
        await Shortcut(Key.I,"Lodge");
        Require(_buttons["RestDay"].Disabled && !_buttons["Night"].Disabled, "inn availability at zero AP");
        await Shot("08-Lodge",2.5);
        int fee = _game.InnPrice, fatigue = Hero.Fatigue, mood = Hero.Mood;
        await Shortcut(Key.Key2,"Story");
        await FinishScenes();
        Require(Hero.Gold == gold-2*price-fee && Hero.Health == _game.MaxHealth &&
            Hero.Fatigue == fatigue && Hero.Mood == mood && Hero.Actions == 0,"night stay economics");
        await Shortcut(Key.Key3,"Lodge");
        Require(_buttons["Night"].Disabled,"full HP cannot pay twice");
        await Press("GoShop","Armory");
        await Press("Weapon1","Village");
        await Shortcut(Key.B,"Armory");
        await Press("Armor1","Village");
        await Reload("Village");
        Require(_game.P.Armor == 1 && _game.WeaponTier == 1 && Hero.Potions == bottles+2, "equipped item persistence");
        await Shortcut(Key.B,"Armory");
        await Shortcut(Key.Key5,"Armory");
        await Shot("09-Loadout",2.2);
        await Shortcut(Key.Escape,"Village");
        await Shortcut(Key.D,"Agenda");
        await NextWeek("Agenda");
        Require(_game.WeekNumber == 2 && _game.Festival != "", "second week and entrance");
        await Shortcut(Key.Escape,"Village");
        GD.Print("DRL_COMMERCE_PASS filters,repeat potions,zero AP inn,gear,reload");
        await CheckWeather();
        var journey = File.ReadAllBytes(_mainSave);
        await Press("Pause","Options");
        await Press("Home","Title");
        await Shortcut(Key.C,"Chapters");
        await Shortcut(Key.Key8,"Battle");
        Require(_weather is {Motif:"boss"}, "boss atmosphere");
        await Shot("10-Showdown",1.4);
        await Issue(Move.Skill);
        var guards = _game.Dragon.Guards.ToArray();
        Require(_game.Airborne && guards.Length == 3, "showdown guard formation");
        int hp = _game.Battle.Health, round = _game.Round;
        await Shortcut(Key.Key1,"Targets");
        await Shot("11-Targets",2.4);
        await Shortcut(Key.Escape,"Battle");
        Require(_game.Round == round, "target preview cost a turn");
        await Shortcut(Key.Q,"CommandPanel");
        await Press("Assist_elena","Targets");
        await Shot("12-Orders",1.9);
        await Press("Guard2","Battle");
        Require(guards[0].Health == 35 && guards[1].Health == 35 && guards[2].Health <= 0 &&
            _game.Battle.Health == hp && _game.Team.Allies["elena"].Cooldown == 3, "companion aimed at wrong guard");
        await Shot("13-Flank",1.8);
        await Shortcut(Key.Key1,"Targets");
        await Capture("14-Pair");
        await Press("Guard1","Battle");
        Require(guards[0].Health == 35 && guards[1].Health == 35 && _game.Round == round+2 &&
            _game.Battle.Log.Contains("火蜥蜴 2") && _game.Battle.Log.Contains("闪开"), "selected guard did not dodge");
        await Shot("15-Dodge",1.5);
        await Press("Arts","Arts");
        await Press("Break","Targets");
        await Shot("16-Break",1.6);
        await Press("Guard1","Battle");
        Require(guards[0].Health == 35 && guards[1].Health < 35 && _game.Round == round+3, "hero aimed at wrong guard");
        await Shot("17-Strike",1.8);
        Require(journey.SequenceEqual(File.ReadAllBytes(_mainSave)), "targeting demo changed main save");
        GD.Print("DRL_TARGETS_PASS cancel,ally-3,dodge-2,hero-2,main=unchanged");
        GD.Print("DRL_REEL_END ", Engine.GetProcessFrames());
    }
}
