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
        var args=OS.GetCmdlineUserArgs();
        bool native=args.Any(arg=>arg.StartsWith("--test-forge-sha256=",System.StringComparison.Ordinal));
        bool anvil=args.Contains("--anvil-test"), failedAddon=args.Contains("--anvil-fault-test");
        bool lantern=args.Contains("--lantern-test");
        int bonus=(native ? 5 : 0)+(anvil ? 7 : 0)+(failedAddon ? 13 : 0)+(lantern ? 8 : 0);
        Require(Hero.Gold==_data.Hero.Gold+bonus && _game.P.Story.Flags.Contains("forge_oath")==native &&
            _game.P.Story.Flags.Contains("star_stamp")==failedAddon,"native bonuses and campaign flags");
        await Press("Next","Story");
        await Capture("ForgeChoice");
        await Press("Route"+route,"Battle");
        if (route==0) Require(_game.Battle.Intent==Intent.Breath,"JS opening decision");
        if (route==1) Require(_game.Flag("sentry_remembers"),"JS trust flag");
        int initialEnergy=_data.EnergyStart+(native ? 1 : 0)+(anvil ? 3 : 0)+(lantern ? 2 : 0);
        Require(_game.Battle.Energy==initialEnergy,"native phase hook");
        await Reload("Battle");
        Require(_game.Battle.Energy==initialEnergy && Hero.Gold==_data.Hero.Gold+bonus,"no repeated native hooks on load");
        if (fault)
        {
            byte[] before=File.ReadAllBytes(_mainSave);
            await Press("Guard","ScriptProblem");
            var diagnostic=_page.GetNode<RichTextLabel>("Diagnostic").GetParsedText();
            string file=failedAddon ? "TestHook.node" : "forge.js";
            string reason=failedAddon ? "anvil turn test fault" : "forge test fault";
            Require(diagnostic.Contains(file+" / onBossTurn") && diagnostic.Contains(reason),"script fault context");
            Autosave(3600);
            Require(before.SequenceEqual(File.ReadAllBytes(_mainSave)),"script failure must not replace the previous save");
            await Capture(failedAddon ? "AnvilError" : "ForgeError");
            GD.Print(failedAddon ? "DRL_ADDON_FAULT_PASS" : "DRL_JS_FAULT_PASS");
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
                if (lantern)
                {
                    var saved=_game.P.Story.Variables!;
                    Require(saved["LanternMod/js/lantern.js/welcome"]==8 &&
                        saved["LanternMod/js/lantern.js/charge"]==2*phase,"persistent lamp state after reload");
                    await Capture($"LanternPhase{phase}");
                }
                else await Capture($"Forge{route}Phase{phase}");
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
        if (lantern) GD.Print($"DRL_LANTERN_PASS bonus={bonus} energy={initialEnergy} phases={phase} variant={_variant}");
        else if (anvil) GD.Print($"DRL_ADDON_PASS bonus={bonus} energy={initialEnergy} native={native} variant={_variant}");
        else GD.Print($"DRL_FORGE_PASS route={route} phases={phase} native={native} variant={_variant}");
    }
}
