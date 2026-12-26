using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace DragonRidge;

public partial class Main
{
    private async Task FinishScenes()
    {
        while (Hero.Stage is Stage.Opening or Stage.Growth or Stage.Forest or Stage.Story or Stage.Answer or Stage.Crossroad)
        {
            if (Hero.Stage == Stage.Answer) await Press("Answer0", "Story");
            else if (Hero.Stage == Stage.Crossroad) await Press("Path0", "Story", "Village", "Battle");
            else await Press("Skip", "Story", "Crossroad", "Answer", "Battle", "Village", "Choice", "Finale");
        }
    }

    private async Task Reload(string screen)
    {
        var original = File.ReadAllText(_save);
        await Press("Pause", "Options");
        await Press("Home", "Title");
        await Press("Resume", screen);
        _game.Save(_save);
        Require(original == File.ReadAllText(_save), "state drift on reload: " + screen);
    }

    private async Task Issue(Move move)
    {
        if (_game.ShowArts && _data.Skills.ContainsKey(move))
            await Press("Arts", "Arts");
        if (_game.ChooseGuard(move, "hero", false))
        {
            await Press(move.ToString(), "Targets");
            await Press("Guard0", "Report", "Battle");
        }
        else await Press(move.ToString(), "Report", "Battle");
    }

    private async Task NextWeek(string destination)
    {
        await Press("Week", "Confirm");
        await Press("Yes", "Weekly");
        if (_game.Choosing) await Press(_game.ChoiceReason(0) == "" ? "Choice0" : "Choice1", "Weekly");
        await Press("ContinueWeek", destination, "Story", "Crossroad");
        if (Hero.Stage is Stage.Story or Stage.Crossroad) await FinishScenes();
    }

    private async Task TravelClick(Region zone)
    {
        var before = Hero.Actions;
        if (!_game.HasTraveled) await Press("Explore", "Destination");
        else
        {
            await Press("Explore", "Map");
            if (zone.Town != Hero.Path.Town) await Press("Town" + zone.Town, "Map");
            await Press("Route_" + zone.Key, "Destination");
        }
        Require(before == Hero.Actions, "AP charged on preview");
        await Press("Depart", "Story", "Battle", "Crossroad");
        Require(Hero.Actions == before - zone.Cost && _game.Area == zone, "incorrect departure: " + zone.Key);
    }

    private async Task PlayCampaign()
    {
        await Press("Pause", "Options");
        await Press("Still", "Options");
        await Press("Mute", "Options");
        await Press("Home", "Title");
        await Press("New", "Confirm");
        await Press("Yes", "TrialRules");
        await Press("Standard", "Story");
        await Press("Skip", "Village");
        await Press("Notes", "Rumors");
        await Press("Note0", "Story");
        await Press("Skip", "Village");
        await Press("Journal", "Journal");
        await Press("History", "History");
        var backup = File.ReadAllText(_save);
        await Press("Memory0", "Playback");
        await Press("Back", "History");
        await Press("Back", "Journal");
        await Press("Back", "Village");
        Require(File.ReadAllText(_save) == backup, "replay changed progress");
        var reloads = new HashSet<string>();
        var phases = new HashSet<int>();
        var regions = new HashSet<string>();
        for (int i = 0; Hero.Stage != Stage.Choice; i++)
        {
            Require(i < 1200, "campaign did not reach a decision");
            switch (Hero.Stage)
            {
                case Stage.Village:
                    string job = ChapterRoute.Job(_game);
                    switch (job)
                    {
                        case "Explore":
                            var zone = _game.Zone(ChapterRoute.Route(_game));
                            if (regions.Add(zone.Key)) GD.Print("DRL_EXPLORE ", zone.Key, " Lv", Hero.Level);
                            await TravelClick(zone);
                            break;
                        case "Week":
                            await NextWeek("Village");
                            break;
                        case "Blade":
                            await Press("ShopGear", "Armory");
                            await Press("Blade", "Village", "Story");
                            Require(_game.BladeEquipped, "blade not equipped");
                            break;
                        case "Armor":
                            int tier = ChapterRoute.ArmorUpgrade(_game);
                            await Press("ShopGear", "Armory");
                            await Press("Armor" + tier, "Village");
                            Require(Hero.Path.Armor == tier, "armor not equipped");
                            break;
                        case "Inn":
                            await Press("Inn","Lodge");
                            await Press("RestDay","Village","Story");
                            break;
                        case "Smith": await Press(job, "Village"); break;
                        default: throw new InvalidOperationException("Unexpected pilot job: " + job);
                    }
                    break;
                case Stage.Battle:
                    string enemy = _game.Foe.Key;
                    if (enemy == "netharion") phases.Add(_game.Effects.Phase);
                    if (enemy is "mountain_bandit" or "fire_lizard" or "shadow_knight" or "void_voice" or "netharion"
                        && reloads.Add(enemy + _game.Effects.Phase + _game.Effects.Fallen.Count))
                    {
                        await Press("Inspect", "Dossier");
                        await Press("Back", "Battle");
                        await Reload("Battle");
                    }
                    // Limit overkill so both the flying dragon and the landed
                    // dragon have a playable turn, including a save and reload.
                    await Issue(enemy=="netharion" && _game.Effects.Phase<3 ? Move.Strike : ChapterRoute.Turn(_game));
                    break;
                case Stage.Report:
                    await Press("Return", "Village", "Story", "Choice");
                    break;
                case Stage.Forest or Stage.Growth or Stage.Story:
                    if (Hero.Stage == Stage.Story && _game.CurrentScene is "mordred_intro" or "level_19" && Hero.Page == 0)
                        await Reload("Story");
                    await Press("Next", "Story", "Answer", "Battle", "Village", "Choice", "Crossroad");
                    break;
                case Stage.Crossroad:
                    await Reload("Crossroad");
                    await Press("Path0", "Story", "Village", "Battle");
                    break;
                case Stage.Answer:
                    await Reload("Answer");
                    await Press("Answer1", "Story");
                    break;
                default: throw new InvalidOperationException("Unexpected stage " + Hero.Stage);
            }
        }
        Require(_game.Known("challenge") && _game.Known("level_19") && _game.Known("dragon_win"), "boss dialogue missing");
        Require(regions.Count == 11 && phases.SetEquals([1,2,3]),
            $"campaign covered {regions.Count}/11 regions and dragon phases {string.Join(',',phases)}");
        await Reload("Choice");
        var total = (Hero.Gold, Hero.Wins, Hero.Experience);
        foreach (string key in new[] { "purification", "sacrifice", "corruption" })
        {
            await Press("Choose_" + key, "Story");
            await Reload("Story");
            while (_view == "Story") await Press("Next", "Story", "Finale");
            Require(_game.Ending.Key == key, "different ending: " + key);
            GD.Print("DRL_END ", key);
            if (key == "purification")
            {
                Require(_game.HasMedallion, "homecoming missed");
                await Press("Title", "Title");
                await Press("Resume", "Finale");
                await Press("Continue", "Village");
                await Press("Journal", "Journal");
                await Press("History", "History");
                await Press("Next", "History");
                await Press("Prev", "History");
                await Press("Back", "Journal");
                await Press("Revisit", "Choice");
            }
            else if (key == "sacrifice") await Press("Revisit", "Choice");
            else await Press("Continue", "Village");
        }
        Require(total == (Hero.Gold, Hero.Wins, Hero.Experience), "duplicate ending rewards");
        await Press("Explore", "Map");
        await Press("Town2", "Map");
        await Press("Travel", "Village");
        Require(Hero.Path.Town == 2 && Hero.Path.Endings.Count == 3, "lost post-game progress");
        await CheckFacilities();
        GD.Print("DRL_CAMPAIGN_PASS towns=4 regions=", regions.Count, " visits=", Hero.Visits,
            " phases=", phases.Count, " endings=", Hero.Path.Endings.Count, " combat-resumes=", reloads.Count);
        await CheckChapterStarts();
        await CheckPages();
    }

    private async Task CheckFacilities()
    {
        int actions = Hero.Actions;
        foreach (int town in new[] { 2, 3, 1 })
        {
            if (Hero.Path.Town != town)
            {
                await Press("Explore","Map");
                await Press("Town"+town,"Map");
                await Press("Travel","Village");
            }
            await Press("Notes","Rumors");
            await Shortcut(Key.G,"Facility");
            await Capture("Guild"+town);
            Require(_game.Known("guild_"+_game.Town.Key) && _game.GuildRank == "A级冒险者", "local guild rank");
            if (town == 1)
            {
                await Press("InviteElena","Story");
                await Press("Skip","Village");
                Require(_game.Joined("elena"),"guild invitation");
            }
            else
            {
                await Press("Back","Rumors");
                if (town == 3)
                {
                    await Shortcut(Key.P, "Facility");
                    await Capture("Palace");
                    await Press("Back","Rumors");
                }
                await Press("Back","Village");
            }
        }
        Require(Hero.Actions == actions && _game.L.Events.Count == 60 && _game.Known("palace"), "town visits and history");
        await Reload("Village");
        await Press("Journal","Journal");
        await Shortcut(Key.K,"Dispatches");
        await Capture("Log");
        await Shortcut(Key.Right,"Dispatches");
        await Press("Event0","Dispatch");
        await Press("Back","Dispatches");
        await Shortcut(Key.Left,"Dispatches");
        await Press("Back","Journal");
        await Press("Back","Village");
        GD.Print("DRL_TOWN_PASS guilds=3 palace,invitation,log=60,reload");
    }

    private async Task CheckChapterStarts()
    {
        var main = File.ReadAllText(_mainSave);
        await Press("Pause", "Options");
        await Press("Home", "Title");
        foreach (string id in ChapterRoute.Stops)
        {
            await Press("Chapters", "Chapters");
            if (id == "cavern") await Press("Chapter_cavern", "Story");
            else
            {
                var before = File.ReadAllText(_trialSave);
                await Press("Chapter_" + id, "Confirm");
                await Press("Cancel", "Chapters");
                Require(File.ReadAllText(_trialSave) == before, "trial overwritten on cancel");
                await Press("Chapter_" + id, "Confirm");
                await Press("Yes", "Story");
            }
            Require(_game.Area.Key == id && _game.P.Queue.Contains("visit_" + id), "incorrect chapter: " + id);
            await FinishScenes();
            Require(_view == "Battle" && _save == _trialSave, "chapter did not enter combat: " + id);
            var snapshot = File.ReadAllText(_trialSave);
            await Press("Pause", "Options");
            await Press("Home", "Title");
            await Press("Chapters", "Chapters");
            await Press("ContinueTrial", "Battle");
            _game.Save(_save);
            Require(File.ReadAllText(_trialSave) == snapshot, "trial save drift: " + id);
            await Issue(ChapterRoute.Turn(_game));
            if (_view == "Report") await Press("Return", "Village", "Story");
            await Press("Pause", "Options");
            await Press("Home", "Title");
            Require(File.ReadAllText(_mainSave) == main, "main save modified by " + id);
        }
        var previous = File.ReadAllBytes(_trialSave);
        await Shortcut(Key.C,"Chapters");
        await Shortcut(Key.Key8,"Confirm");
        await Press("Cancel","Chapters");
        Require(previous.SequenceEqual(File.ReadAllBytes(_trialSave)), "showdown cancelled but replaced chapter");
        await Press("Showdown","Confirm");
        await Press("Yes","Battle");
        Require(_save == _trialSave && _game.L.Classic && _game.Foe.Key == "netharion" && _game.Foe.Hp == 360 &&
            _game.Joined("elena") && _game.Joined("silverwing") && _game.CanPeek, "incorrect showdown start");
        await Capture("Showdown");
        await Shortcut(Key.T,"Intel");
        await Shortcut(Key.Space,"Intel");
        await Shortcut(Key.Escape,"Battle");
        await Issue(Move.Skill);
        Require(_game.Airborne && _game.Dragon.Guards.Count == 3, "showdown did not start dragon flight");
        var airborne = File.ReadAllBytes(_trialSave);
        int round = _game.Round;
        await Shortcut(Key.Key1,"Targets");
        await Capture("PickTarget");
        await Shortcut(Key.Escape,"Battle");
        Require(round == _game.Round && airborne.SequenceEqual(File.ReadAllBytes(_trialSave)),
            "opening and cancelling target selection consumed a turn or saved");
        await Press("Pause","Options");
        await Press("Home","Title");
        await Shortcut(Key.C,"Chapters");
        await Press("ContinueTrial","Battle");
        _game.Save(_save);
        Require(airborne.SequenceEqual(File.ReadAllBytes(_trialSave)) && _game.Airborne && !_game.CanPeek,
            "resumed showdown lost guards or forecast");
        await Shortcut(Key.Q,"CommandPanel");
        await Capture("ShowdownOrders");
        await Press("Rear_elena","Battle");
        Require(_game.Team.Allies["elena"].Cooldown == 3, "showdown ranged command did not resolve");
        await Press("Pause","Options");
        await Press("Home","Title");
        Require(main == File.ReadAllText(_mainSave), "showdown changed main save");
        GD.Print("DRL_SHOWDOWN_PASS C,8,forecast,flight=3,reload,rear=elena");
        await Press("Resume", "Village");
        Require(_save == _mainSave && Hero.Path.Endings.Count == 3 && _game.Town.Key == "boulder" && _game.Joined("elena") && _game.Known("palace"), "main resume failed");
        GD.Print("DRL_TRIAL_PASS starts=", ChapterRoute.Stops.Length, " resumed=", ChapterRoute.Stops.Length, " main=unchanged");
    }

    private async Task CheckPages()
    {
        int pages = 0;
        foreach (var (id, entry) in _data.World.Scenes.Concat(_data.Guild.Scenes))
        {
            for (int page = 0; page < entry.Lines.Length; page++)
            {
                Playback(entry, page, 0);
                await Frame();
                var body = _page.GetChildren().OfType<Label>().Single(l => l.Text == Localize(entry.Lines[page].Body));
                float bottom = body.Position.Y + body.GetCombinedMinimumSize().Y;
                Require(bottom <= 687 && body.GetLineCount() == body.GetVisibleLineCount(),
                    $"Dialogue overlaps controls in {id} page {page + 1}: bottom={bottom}, lines={body.GetLineCount()} visible={body.GetVisibleLineCount()}.");
                pages++;
            }
        }
        GD.Print("DRL_PAGES_PASS scenes=", _data.World.Scenes.Count + _data.Guild.Scenes.Count, " pages=", pages);
    }
}
