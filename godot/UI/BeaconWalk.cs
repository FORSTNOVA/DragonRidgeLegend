using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckInlineStory()
    {
        _testSeed=1499;
        await Frame();
        Require(English,"inline walkthrough expects English controls");
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Shortcut(Key.J,"Journal");
        await Shortcut(Key.M,"StoryShelf");
        await Press("Book0","Story");
        bool HasLabel(string text)=>_page.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text==text);
        Require(HasLabel("低语森林里还有一盏灯。") && HasLabel("Narrator"),"inline body must retain author text");
        await Press("Next","Story");
        await Reload("Story");
        Require(HasLabel("风停了。"),"lost second literal page");
        await Press("Next","Story");
        Require(HasLabel("Turn east at the old oak.") && HasLabel("Elder Allen"),"dialogue voice or raw body changed");
        await Press("Next","Village");
        Require(!_game.ManualStories.Single().Enabled,"implicit terminal node did not finish");
        GD.Print("DRL_INLINE_PASS StoryUI fixture, empty choices, inline pages and terminal node");
    }

    private async Task CheckBeacon()
    {
        _testSeed=1499;
        await Frame();
        Require(!English && _variant.Length>0,"fresh bilingual pack");
        await Shortcut(Key.F2,"Title");
        Require(English && _buttons["New"].Text=="Start Journey","English title switch");
        await Capture("EnglishTitle");
        await Press("Options","Options");
        await Capture("EnglishOptions");
        await Press("Language","Options");
        Require(!English,"settings Chinese switch");
        await Press("Back","Title");
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Shortcut(Key.J,"Journal");
        await Shortcut(Key.M,"StoryShelf");
        await Capture("Stories");
        await Press("Book0","Story");
        bool custom=OS.GetCmdlineUserArgs().Contains("--beacon-art");
        string background=custom ? "ModStory_river" : "Whisper";
        Require(_game.Scene.Art==background,"custom story background");
        if (custom)
        {
            Require(_paceBar!=null,"cutscene countdown missing");
            await Capture("Timed");
            await Press("Pause","Options");
            await WaitFor(.75);
            Require(_game.CurrentScene=="graph/story_beacon/river","cutscene advanced during pause");
            await Press("Back","Story");
            await WaitFor(.8);
            Require(_game.CurrentScene=="graph/story_beacon/hans" && _paceBar==null,"automatic story advancement");
        }
        else await Press("Next","Story");
        await Press("Skip","Story");
        Require(_game.StoryBranch && !_buttons.ContainsKey("Skip") && _buttons["Route1"].Disabled,"cannot bypass choice");
        await Capture("Crossing");
        await Reload("Story");
        string before=File.ReadAllText(_save);
        await Press("Pause","Options");
        await Shortcut(Key.F2,"Options");
        English=false;
        ReadPreferences();
        Require(English,"language did not persist");
        await Press("Back","Story");
        Require(English && _game.StoryBranch && File.ReadAllText(_save)==before &&
            _buttons["Route0"].GetChildren().OfType<Label>().Any(l=>l.Text=="Light the bow lantern"),
            "switch language at a saved choice");
        await Capture("EnglishChoice");
        await Press("Route0","Story");
        await Reload("Story");
        await Press("Next","Story");
        await Capture("Lesson");
        await Press("Skip","Battle");
        await Reload("Battle");
        Require(_game.Foe.Key=="river_wisp" && _game.ModArts[0].Key=="skill_lantern","new foe and lesson");
        Require(_backdrop==background && _game.BattlePlace=="渡灯人","story duel uses its own art and title");
        await Shortcut(Key.Key4,"Arts");
        await Shortcut(Key.X,"CustomArts");
        Require(!_buttons["Castskill_lantern"].Disabled && _buttons["Castpassive_rivermist"].Disabled,
            "active and unlearned passive");
        await Capture("EnglishArts");
        _skipNextCinematic=true;
        await Press("Castskill_lantern","Battle");
        Require(_game.Effects.ShownClips.Contains("skill_lantern") && !_skipNextCinematic,"custom attack clip was not skipped");
        await Reload("Battle");
        Require(_game.Effects.ShownClips.SetEquals(["skill_lantern"]),"clip history lost on reload");
        Require(_game.Round==2 && _game.EnemyDefense==3 && _game.Effects.Wounds.Marks["burn"].Left==1,
            "cost, cooldown and conditions survive reload");
        await Capture("EnglishDuel");
        await Press("Arts","Arts");
        await Press("CustomArts","CustomArts");
        Require(_buttons["Castskill_lantern"].Disabled,"cooldown missing from menu");
        await Press("Castskill_anchor","Battle");
        Require(_game.Effects.ShownClips.Contains("skill_anchor"),"missing support clip");
        await Reload("Battle");
        Require(_game.Effects.ShownClips.SetEquals(["skill_lantern","skill_anchor"]),"one clip per move per encounter");
        Require(_game.Team.Shield>0 && _game.Effects.Arts.Spent.Contains("skill_anchor"),"barrier and once");
        for (int n=0;n<15 && Hero.Stage==Stage.Battle;n++)
        {
            if (_game.ArtState(_game.Art("skill_lantern"))=="")
            {
                await Press("Arts","Arts");
                await Press("CustomArts","CustomArts");
                await Press("Castskill_lantern","Battle","Report");
            }
            else await Press("Strike","Battle","Report");
        }
        Require(Hero.Report is {Outcome:Outcome.Victory} && _backdrop==background,"victory uses story backdrop");
        await Press("Return","Story");
        await Reload("Story");
        Require(_game.CurrentScene=="graph/scenario_wake/flame","wrong branch after victory");
        await Capture("Homeward");
        await Press("Next","Story");
        await Press("Next","Village");
        await Reload("Village");
        Require(_game.ShieldCapacity>0 && !_game.ManualStories.Single().Enabled,"passive or completion missing");
        Require(!_game.HasTraveled && _buttons.ContainsKey("World") && !_buttons.ContainsKey("Again") &&
            _game.Guide==_game.QuestPages()[_game.CurrentQuest].Brief,"story fight consumed the first expedition");
        await Capture("EnglishVillage");
        GD.Print("DRL_BEACON_PASS ",_variant," branch, language switch, active skill, status, victory, linked chapter and passive");
    }
}
