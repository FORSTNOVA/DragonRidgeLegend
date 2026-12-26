using Godot;
using System;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    // Edit out routine weeks in the highlight reel by playing them through the
    // normal rules between shots. PlayCampaign covers the uninterrupted UI run.
    private async Task Seek(Func<bool> reached, string cue)
    {
        int commands = 0;
        while (!reached())
        {
            Require(++commands <= 1200 && Hero.Stage != Stage.Choice, $"Missed reel cue {cue}, {_view}");
            if (Hero.Stage == Stage.Crossroad) GD.Print($"DRL_CHOICE {_game.WeekNumber} {_game.CurrentScene} during {cue}");
            ChapterRoute.Step(_game, 0);
        }
        GD.Print($"DRL_CUE {_game.WeekNumber} {cue}");
        SaveAndShow();
        await Frame();
        await Frame();
    }

    private async Task Shot(string name, double seconds)
    {
        await Capture(name);
        await Hold(seconds);
    }

    private async Task SceneShot(string key, string name, double seconds)
    {
        await Seek(() => Hero.Stage == Stage.Story && _game.CurrentScene == key, name);
        await Shot(name, seconds);
    }

    private async Task BattleShot(string enemy, string name, double seconds)
    {
        await Seek(() => Hero.Stage == Stage.Battle && _game.Foe.Key == enemy, name);
        await Shot(name, seconds);
    }

    private async Task StoryReel()
    {
        _testSeed = 705; // Encounter the mine and ruins bosses before the capital.
        await Frame();
        await Frame();
        await Press("New", "TrialRules");
        await Press("Standard", "Story");
        await Seek(() => Hero.Stage == Stage.Answer, "elena");
        await Shot("01-Elena", 3.6);
        await Press("Answer0", "Story");
        await Shot("02-Reply", 2.9);
        await Seek(() => Hero.Stage == Stage.Village && ChapterRoute.Job(_game) == "Explore" &&
            ChapterRoute.Route(_game) == "cavern", "cavern departure");
        await Shot("03-Ashford", 1.9);
        await Press("Explore", "Map");
        await Shot("04-Map", 2.95);
        await Press("Route_cavern", "Destination");
        await Shot("05-CaveRoute", 2.8);
        await Press("Depart", "Story");
        await Shot("06-Cave", 4.6);
        await Press("Next", "Story");
        await Shot("07-Dialogue", 2.85);
        await Press("Next", "Battle");
        await Shot("08-Battle", 1.6);
        await Press("Arts", "Arts");
        await Shot("09-Skills", 2);
        await Press("Skill", "Battle", "Report");
        await Hold(.65);
        await SceneShot("level_4", "10-Blade", 3.4);
        await BattleShot("dark_mage", "11-Zeras", 1.6);
        await Issue(ChapterRoute.Turn(_game));
        await Hold(.6);
        await SceneShot("travel_boulder", "12-Boulder", 3.2);
        await BattleShot("shadow_whelp", "13-Whelp", 2.25);
        await Issue(ChapterRoute.Turn(_game));
        await Hold(.5);
        await BattleShot("mountain_bandit", "14-Bandit", 2);
        await SceneShot("level_9", "15-Silver", 3.5);
        await Press("Next", "Story");
        await Shot("16-Clouds", 3.3);
        await SceneShot("travel_luminara", "17-Tower", 3.3);
        await BattleShot("ancient_guardian", "18-Ruins", 2.1);
        await SceneShot("visit_dragon_shrine", "19-Shrine", 3.2);
        await Seek(() => Hero.Stage == Stage.Village && _game.Contact && Hero.Level >= 15 &&
            !Hero.Path.Entered.Contains("capital_road"), "royal route");
        await Press("Explore", "Map");
        await Shot("20-Luminara", 2.1);
        await Press("Town3", "Map");
        await Shot("21-Capital", 2.6);
        await SceneShot("mordred_intro", "22-Duel", 3.4);
        await BattleShot("shadow_knight", "23-Mordred", 1.8);
        await Press("Arts", "Arts");
        await Shot("24-Arts", 2.4);
        await Press("Skill", "Battle");
        await Shot("25-Frenzy", 1.5);
        await Issue(ChapterRoute.Turn(_game));
        await Hold(.55);
        await SceneShot("visit_capital_underground", "26-Crypt", 3.55);
        await SceneShot("level_18", "27-Rift", 3.1);
        await BattleShot("void_voice", "28-Voice", 2.1);
        await Issue(ChapterRoute.Turn(_game));
        await Hold(.7);
        await SceneShot("dragon_intro", "29-DragonTalk", 3.4);
        await BattleShot("netharion", "30-Dragon", 2.4);
        await Issue(Move.Wheel);
        await BattleShot("fire_lizard", "31-Summons", 1.5);
        await Seek(() => Hero.Stage == Stage.Battle && _game.DragonDuel && _game.Effects.Phase==2, "flight");
        await Issue(Move.Strike);
        Require(Hero.Stage==Stage.Battle && _game.Effects.Phase==3, "dragon did not land alive");
        await Shot("32-Rage", 1.7);
        await Issue(ChapterRoute.Turn(_game));
        await Seek(() => Hero.Stage == Stage.Choice, "choice");
        await Shot("33-Choice", 4);
        GD.Print("DRL_REEL_END ", Engine.GetProcessFrames());
        foreach (var id in new[] { "sacrifice", "corruption", "purification" })
        {
            await Press("Choose_" + id, "Story");
            await Capture("34-" + id);
            if (id == "purification")
            {
                await Press("Skip", "Story");
                await Press("Skip", "Story");
                await Capture("35-Home");
            }
            await FinishScenes();
            await Capture("36-" + id);
            if (id != "purification") await Press("Revisit", "Choice");
        }
        await Press("Continue", "Village");
        await Press("Journal", "Journal");
        await Capture("37-Journal");
        await Press("History", "History");
        await Capture("38-History");
        await Press("Back", "Journal");
        await Press("Notes", "Rumors");
        await Capture("39-Rumors");
        await Press("Back", "Village");
        await Press("ShopGear", "Armory");
        await Capture("40-Armory");
        await Press("Back", "Village");
        await Press("Explore", "Map");
        await Press("Town2", "Map");
        await Press("Route_dragon_shrine", "Destination");
        await Capture("41-ShrineRoute");
        await Press("File32", "Dossier");
        await Capture("42-Profile");
        await Press("Back", "Destination");
        await Press("Cancel", "Map");
        await Press("Back", "Village");
        await Press("Pause", "Options");
        await Press("Home", "Title");
        await Capture("43-Title");
        await Press("Chapters", "Chapters");
        await Capture("44-Chapters");
        await Press("Chapter_cavern", "Story");
        await Press("Pause", "Options");
        await Press("Home", "Title");
        await Press("Chapters", "Chapters");
        await Capture("45-ContinueTrial");
        await Press("ContinueTrial", "Story");
        Require(_game.CurrentScene == "visit_cavern", "trial start should open at the cavern entrance");
        Playback(_data.World.Scenes["cave_elena"], 0, 0);
        await Frame();
        await Capture("46-CaveElena");
    }
}
