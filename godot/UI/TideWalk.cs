using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckTide(bool expectFault)
    {
        _testSeed=117;
        await Frame();
        Require(_data.CustomMain && _data.Endings.Length==3 && _variant.Length>0,"TideMod campaign");
        await Capture("TideTitle");
        await Shortcut(Key.C,"CampaignInfo");
        await Capture("TideCampaign");
        await Shortcut(Key.Escape,"Title");
        await Shortcut(Key.L,"Cabinet");
        Require(!_buttons.ContainsKey("Original") && !_buttons.ContainsKey("Mode"),"separate campaign slots");
        await Press("Back","Title");
        await Press("New","TrialRules");
        await Press("Standard","Story");
        Require(_game.CurrentScene=="graph/story_prologue/well","custom opening");
        await Press("Next","Story");
        await Press("Next","Story");
        await Capture("TideOath");
        await Press("Route0","Village");
        await Reload("Village");
        await Shortcut(Key.G,"Chapel");
        Require(!_buttons.ContainsKey("Vow") && !_buttons.ContainsKey("Relics"),"no vanilla quest actions");
        await Shortcut(Key.J,"Journal");
        await Press("Quests","QuestView");
        Require(_game.QuestPages().Length==2 && _game.P.Story.Quest=="quest_tide","own quest chain");
        await Press("Follow","QuestView");
        Require(!_buttons.ContainsKey("Follow"),"last linked quest");
        await Capture("TideQuest");
        await Press("Back","Journal");
        await Press("History","History");
        Require(Memories().Count==3 && Memories().All(p=>p.Title==_data.CampaignTitle),"history contains only played scenes");
        await Press("Memory0","Playback");
        await Press("Back","History");
        await Press("Back","Journal");
        await Capture("TideJournal");
        await Press("Back","Village");
        await Press("Explore","Destination");
        await Press("Depart","Story");
        Require(_game.P.Story.Quest=="quest_belfry" && _game.QuestPages().Length==1,"Lua story node advances journal");
        await Press("Skip","Battle");
        Require(_game.CustomBoss && _game.Telegraph=="余音" && _game.Flag("bell_echo"),"Lua chose opening move");
        await Reload("Battle");
        if (expectFault)
        {
            var previous=File.ReadAllBytes(_mainSave);
            await Press("Guard","ScriptProblem");
            var detail=_page.GetNode<RichTextLabel>("Diagnostic");
            var scroll=detail.GetVScrollBar();
            Require(detail.SelectionEnabled && detail.GetParsedText().Contains("second tide test fault [b]literal[/b]") &&
                detail.GetParsedText().EndsWith("detail 18") && scroll.MaxValue>scroll.Page && scroll.Value==0 &&
                detail.Position.Y+detail.Size.Y<454,"long script diagnostic must be readable above the restart instructions");
            await Capture("TideScriptError");
            scroll.Value=scroll.MaxValue;
            await Frame();
            Require(scroll.Value>0 && scroll.Value+scroll.Page>=scroll.MaxValue-1,"the last line must be reachable");
            Autosave(3600);
            Require(_buttons.Count==1 && _buttons.ContainsKey("Exit") && previous.SequenceEqual(File.ReadAllBytes(_mainSave)),
                "failed turn must not reach the autosave");
            GD.Print("DRL_SCRIPT_FAULT_PASS guarded turn failed, previous save intact");
            return;
        }
        await Press("Intel","Intel");
        await Shortcut(Key.B,"PatternGuide");
        await Capture("TideGuide");
        await Press("Back","Battle");
        int phase=0, turns=0;
        while (Hero.Stage==Stage.Battle && ++turns<=40)
        {
            if (phase!=_game.BossPhaseNumber)
            {
                phase++;
                Require(_game.P.Story.Variables!.Single().Value==phase,"one phase event");
                await Reload("Battle");
                await Capture("TidePhase"+phase);
                if (phase==2)
                {
                    await Shortcut(Key.B,"PatternGuide");
                    await Shortcut(Key.Escape,"Battle");
                    Require(_game.Airborne && _game.Rear.Key=="bell_sprite","custom escort in front");
                    await Press("Guard","Battle");
                    await Press("Guard","Battle");
                    Require(_game.Dragon.Guards.Count==2,"additional guard materialized");
                    await Capture("TideGuards");
                    await Reload("Battle");
                }
            }
            await Issue(Move.Strike);
        }
        Require(phase==3 && Hero.Report?.Outcome==Outcome.Victory,"all authored phases and victory");
        await Capture("TideReport");
        await Press("Return","Story");
        Require(_game.StoryBranch && _game.StoryChoices[0].Enabled,"echo unlock");
        await Press("Route0","Story");
        await Reload("Story");
        await Press("Skip","Finale");
        await Capture("TideFinale");
        Require(_game.Ending.Key=="bell_home","promised ending");
        await Press("Continue","Village");
        await Press("Journal","Journal");
        await Press("Revisit","Story");
        await Press("Next","Finale");
        var final=File.ReadAllBytes(_mainSave);
        await Press("Title","Title");
        await Press("Records","Collection");
        Require(!_buttons.ContainsKey("Mode"),"no vanilla trial tabs");
        await Press("Gallery","Collection");
        await Capture("TideGallery");
        await Press("Replay_bell_home","Playback");
        await Press("Back","Collection");
        Require(final.SequenceEqual(File.ReadAllBytes(_mainSave)),"gallery changed a campaign save");
        await Press("Back","Title");
        await Press("Resume","Finale");
        await Press("NewPlus","Confirm");
        await Press("Yes","Story");
        Require(_game.L.Cycle==2 && _game.CurrentScene=="graph/story_prologue/well" && !_game.Flag("bell_echo"),
            "custom campaign new cycle");
        GD.Print("DRL_TIDE_PASS ",_variant," Lua, oath, phase guide, summon, reload, conclusion, gallery, NG+");
    }
}
