using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using File=System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckCinder(int route,bool fault=false)
    {
        _testSeed=117;
        await Frame();
        Require(_data.CustomMain && _data.Extra.Mechanics.Count==2 && _variant.Length==16,"CinderMod startup");
        await Press("New","TrialRules");
        await Press("Standard","Story");
        bool native=OS.GetCmdlineUserArgs().Any(arg=>arg.StartsWith("--test-forge-sha256=",System.StringComparison.Ordinal));
        Require(Hero.Gold==_data.Hero.Gold+(native ? 5 : 0) && _game.P.Story.Flags.Contains("forge_oath")==native,
            "DLL bonus and campaign flag");
        await Press("Next","Story");
        await Capture("ForgeChoice");
        await Press("Route"+route,"Battle");
        if (route==0) Require(_game.Battle.Intent==Intent.Breath,"JS opening decision");
        if (route==1) Require(_game.Flag("sentry_remembers"),"JS trust flag");
        Require(_game.Battle.Energy==_data.EnergyStart+(native ? 1 : 0),"native phase hook");
        await Reload("Battle");
        if (fault)
        {
            byte[] before=File.ReadAllBytes(_mainSave);
            await Press("Guard","ScriptProblem");
            var diagnostic=_page.GetNode<RichTextLabel>("Diagnostic").GetParsedText();
            Require(diagnostic.Contains("forge.js / onBossTurn") && diagnostic.Contains("forge test fault"),"JS fault context");
            Autosave(3600);
            Require(before.SequenceEqual(File.ReadAllBytes(_mainSave)),"JS failure must not replace the previous save");
            await Capture("ForgeError");
            GD.Print("DRL_JS_FAULT_PASS");
            return;
        }

        int phase=0,turns=0;
        while (Hero.Stage==Stage.Battle && ++turns<=32)
        {
            if (phase!=_game.Effects.Phase)
            {
                phase++;
                Require(_game.Effects.Phase==phase && _game.P.Story.Variables!["CinderMod/js/forge.js/phases"]==phase,
                    "one decision per phase");
                await Reload("Battle");
                await Capture($"Forge{route}Phase{phase}");
                if (phase==2)
                {
                    await Shortcut(Key.B,_game.CustomBoss ? "PatternGuide" : "SpecialGuide");
                    await Capture("ForgeGuide"+route);
                    await Shortcut(Key.Escape,"Battle");
                }
            }
            Move move;
            if (_game.MustRecover) move=Move.Recover;
            else if (_game.KnightDuel && phase==2)
            {
                // Survive the full frenzy to exercise the fifth-turn collapse in both languages.
                bool heal=_game.Effects.Frenzy<5 && Hero.Health<_game.MaxHealth/2 && _game.Can(Move.Potion);
                move=heal ? Move.Potion : Move.Guard;
            }
            else move=_game.Airborne && _game.Can(Move.Skill) ? Move.Skill : Move.Strike;
            await Issue(move);
        }
        Require(Hero.Report?.Outcome==Outcome.Victory && phase==(route==1 ? 2 : 3),
            $"forge trial {route} ended in {Hero.Stage} / {Hero.Report?.Outcome}, phase {phase}, turn {turns}");
        if (route==1) Require(_game.Effects.Frenzy==5,"sentry must collapse on turn five");
        await Press("Return","Story");
        await Press("Skip","Finale");
        await Capture("ForgeEnding"+route);
        string[] keys=["forge_wing","forge_oath","forge_mill"];
        Require(_game.Ending.Key==keys[route],"forge ending");
        GD.Print($"DRL_FORGE_PASS route={route} phases={phase} native={native} variant={_variant}");
    }
}
