using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

// Uses an isolated temporary save and the same viewport event dispatch as a real playthrough.
public partial class Main
{
    private uint _testSeed = 700;
    private string? _shots;
    private bool _record;
    private readonly System.Collections.Generic.HashSet<FlareKind> _capturedFlares = [];
    private async void RunWalkthrough()
    {
        try
        {
            var capture = OS.GetCmdlineUserArgs().SingleOrDefault(arg => arg.StartsWith("--capture=", StringComparison.Ordinal));
            if (capture != null)
            {
                if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("Captures require a display.");
                _shots = Path.GetFullPath(capture["--capture=".Length..]);
                Directory.CreateDirectory(_shots);
            }
            // Only the test harness can supply expected digests. Every file
            // still goes through the normal per-launch consent screen.
            var args=OS.GetCmdlineUserArgs();
            int needed=args.Count(a=>a.StartsWith("--test-forge-sha256=",StringComparison.Ordinal) ||
                a.StartsWith("--test-anvil-sha256=",StringComparison.Ordinal) ||
                a.StartsWith("--test-lens-sha256=",StringComparison.Ordinal) ||
                a.StartsWith("--test-page-sha256=",StringComparison.Ordinal));
            while (_pendingPlugin is { } request)
            {
                var (option,shot)=request.Id switch
                {
                    "ForgePlugin/native/Forge.dll" => ("forge","ForgeConsent"),
                    "AnvilPlugin/native/Anvil.node" => ("anvil","AnvilConsent"),
                    "AnvilFault/native/TestHook.node" => ("anvil","AnvilFaultConsent"),
                    "LanternMod/native/Lens.node" => ("lens","LensConsent"),
                    "LanternMod/web/lantern.html" => ("page","PageConsent"),
                    _ => throw new InvalidOperationException($"Unexpected test plugin {request.Id}.")
                };
                Require(_testPack && args.Contains($"--test-{option}-sha256="+request.Sha256),"Test plugin not explicitly approved");
                await Frame();
                Require(!_keys.ContainsKey(Key.Enter) && _keys[Key.Escape]==_buttons["Exit"],"consent keys");
                await Capture(shot);
                await Shortcut(Key.Y,--needed==0 ? "Title" : "PluginConsent");
                GD.Print("DRL_PLUGIN_CONSENT_PASS ",request.Id);
            }
            Require(needed==0,"missing test plugin approval");
            _record = OS.GetCmdlineUserArgs().Contains("--record-route");
            const string transferFlag = "--transfer-test=";
            var input = OS.GetCmdlineUserArgs().SingleOrDefault(arg => arg.StartsWith(transferFlag, StringComparison.Ordinal));
            if (input != null)
            {
                string file=input[transferFlag.Length..];
                var format=Path.GetFileName(file) switch
                {
                    "DragonRidge-indexedDB-2.json" => "IndexedDB",
                    "DragonRidge-localStorage-2.json" => "localStorage",
                    "electron.json" => "Electron",
                    _ => throw new InvalidDataException("Unexpected save fixture: "+file)
                };
                await CheckTransfer(file,format);
            }
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--original-mod-test")) await CheckOriginalMod();
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--inline-test")) await CheckInlineStory();
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--cinder-test")) await CheckCinder(0);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--sentry-test")) await CheckCinder(1);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--furnace-test")) await CheckCinder(2);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--cinder-fault-test")) await CheckCinder(0,true);
            else if (_testPack && args.Contains("--lantern-test")) await CheckCinder(0);
            else if (_testPack && args.Contains("--anvil-test")) await CheckCinder(0);
            else if (_testPack && args.Contains("--anvil-fault-test")) await CheckCinder(0,true);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--tide-test")) await CheckTide(false);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--tide-fault-test")) await CheckTide(true);
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--beacon-test")) await CheckBeacon();
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--ranks-test")) await CheckRanks();
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--site-art-test")) await CheckSiteArt();
            else if (_testPack && OS.GetCmdlineUserArgs().Contains("--movies-test")) await CheckMoviePack();
            else if (_testPack) await CheckExtensions();
            else if (OS.GetCmdlineUserArgs().Contains("--synth-test")) await CheckSynth();
            else if (OS.GetCmdlineUserArgs().Contains("--status-test")) await CheckStatusTurns();
            else if (OS.GetCmdlineUserArgs().Contains("--console-test")) await CheckConsole();
            else if (OS.GetCmdlineUserArgs().Contains("--parity-reel")) await ParityReel();
            else if (OS.GetCmdlineUserArgs().Contains("--legacy-reel")) await LegacyReel();
            else if (OS.GetCmdlineUserArgs().Contains("--party-reel")) await PartyReel();
            else if (OS.GetCmdlineUserArgs().Contains("--story-reel")) await StoryReel();
            else
            {
                await Walk();
                GD.Print("DRL_FOREST_PASS village > destination > forest > battle > victory > village");
                if (!_record)
                {
                    await PlayCampaign();
                    TitleScreen();
                    await Frame();
                    await CheckParty();
                    await CheckTownKeys();
                }
            }
            // The test profile is created for this run under a unique RidgeTest GUID.
            if (_observedText.Count>0)
            {
                foreach (string overflow in _englishOverflows) GD.Print("DRL_EN_FIT ",System.Text.Json.JsonSerializer.Serialize(overflow.Split(" | ",2)));
                var problems=_englishGaps.Concat(_englishOverflows);
                Require(!problems.Any(),"English text check failed\n"+string.Join('\n',problems.Take(12)));
                GD.Print("DRL_ENGLISH_PASS strings=",_observedText.Count," untranslated=0 overflow=0");
            }
            string folder = Path.GetDirectoryName(_mainSave)!;
            string movies=Path.Combine(folder,"movies");
            if (Directory.Exists(movies))
            {
                foreach (var path in Directory.EnumerateFiles(movies,"*.ogv")) File.Delete(path);
                Directory.Delete(movies);
            }
            foreach (var file in Directory.EnumerateFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
            GD.Print("DRL_PASS");
            await Shutdown(0);
        }
        catch (Exception error)
        {
            GD.PushError($"DRL_FAIL during {_view}: {error}");
            await Shutdown(1);
        }
    }

    private async Task Capture(string name)
    {
        GD.Print("DRL_VIEW ", name, " ", GetViewportRect().Size);
        if (_shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var pixels = GetViewport().GetTexture().GetImage();
        var status = pixels.SavePng(Path.Combine(_shots, name + ".png"));
        if (status != Error.Ok) throw new IOException($"Cannot write {name}.png: {status}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private Task Hold(double seconds) => _record ? WaitFor(seconds) : Task.CompletedTask;

    private async Task Shortcut(Key key, string destination)
    {
        var from = _view;
        var viewport = GetViewport();
        foreach (bool down in new[] { true, false })
        {
            using var input = new InputEventKey { Keycode = key, Pressed = down };
            viewport.PushInput(input, true);
        }
        await Frame();
        Require(!_locked && _view == destination, $"{from} + {key} expected {destination}, got {_view}");
        await Frame();
    }

    private async Task Press(string name, params string[] destinations)
    {
        bool selecting = _view is "Targets" or "FormationTargets" && name != "Back";
        var button = _buttons[name];
        Require(!button.Disabled && button.IsVisibleInTree(), $"Unavailable {name}");
        var center = button.GetGlobalRect().GetCenter();
        var viewport = GetViewport();
        using (var motion = new InputEventMouseMotion { Position = center, GlobalPosition = center })
            viewport.PushInput(motion, true);
        foreach (bool down in new[] { true, false })
        {
            using var click = new InputEventMouseButton
            {
                Position = center, GlobalPosition = center, ButtonIndex = MouseButton.Left, Pressed = down,
                ButtonMask = down ? MouseButtonMask.Left : 0
            };
            viewport.PushInput(click, true);
        }
        await Frame();
        if (!_still && (selecting || name == "Strike" && _view is not ("Targets" or "FormationTargets")))
            Require(_locked, $"no attack animation after {name}");
        if (_locked)
        {
            var round = Hero.Fight?.Round;
            using (var input = new InputEventKey { Keycode = Key.Key1, Pressed = true })
                viewport.PushInput(input, true);
            Require(round == Hero.Fight?.Round, "accepted input during animation");
            if (name == "Strike" && round == 4 && _shots != null && Hero.Visits == 1)
            {
                await WaitFor(.32);
                await Capture("10-Strike");
            }
        }
        bool observedClip = false;
        ulong end = Time.GetTicksMsec() + 5000;
        while (_locked && Time.GetTicksMsec() < end)
        {
            // A turn can start with damage ticks before the skill cinematic begins.
            if (!observedClip && _playing != null)
            {
                observedClip = true;
                end = Time.GetTicksMsec() + 16000;
                if (_skipNextCinematic)
                {
                    _skipNextCinematic = false;
                    var round = Hero.Fight?.Round;
                    using var skip = new InputEventKey { Keycode = Key.Space, Pressed = true };
                    viewport.PushInput(skip, true);
                    Require(_skipClip && Hero.Fight?.Round == round, "skip event leaked into combat");
                }
                else if (_shots != null)
                {
                    await WaitFor(1.65);
                    Require(_playing != null && _playing.StreamPosition > 1, "skill video failed to advance");
                    await Capture("Cinematic-" + name);
                }
            }
            if (_shots != null && !_record)
            {
                foreach (var node in _page.GetChildren().OfType<AbilityFlare>())
                    if (_capturedFlares.Add(node.Kind))
                    {
                        await WaitFor(.07);
                        await Capture("Impact-"+node.Kind);
                    }
            }
            await Frame();
        }
        Require(!_locked && destinations.Contains(_view), $"{name} at {center} expected {string.Join('/', destinations)}, got {_view}, locked={_locked}");
        await Frame();
    }

    private async Task Walk()
    {
        await Frame();
        await Frame();
        await Capture("01-Title");
        await Hold(2.3);
        if (!_record)
        {
            await Press("Options", "Options");
            await Press("Mute", "Options");
            await Press("Mute", "Options");
            await Press("Back", "Title");
        }
        await Press("New", "TrialRules");
        await Press("Standard", "Story");
        await Capture("02-Opening");
        double[] times = [2.4, 3.5, 2.2, 1.8, 3.6, 3.4, 3.1, 5.8];
        for (int i = 0; i < 8; i++)
        {
            Require(Hero.Page == i, $"Unexpected story page {Hero.Page}");
            if (i == 4) await Capture("03-Elder");
            if (i == 7) await Capture("04-Departure");
            await Hold(times[i]);
            await Press("Next", i == 7 ? "Village" : "Story");
        }
        await Capture("05-Village");
        await Hold(2.6);
        await Press("Explore", "Destination");
        await Capture("06-Route");
        await Hold(2.4);
        if (!_record)
        {
            await Press("Cancel", "Village");
            Require(Hero.Actions == 10, "preview charged AP");
            await Press("Explore", "Destination");
        }
        await Press("Depart", "Story");
        Require(Hero.Actions == 8, "wrong travel cost");
        await Capture("07-Woods");
        await Hold(4);
        await Press("Next", "Story");
        await Hold(2.5);
        await Press("Next", "Battle");
        Require(_game.Foe.Frame == 1 && _game.Battle.Round == 1, "missing boar");
        await Capture("08-Battle");
        await Hold(2.35);
        await Press("Guard", "Battle");
        if (!_record)
        {
            int health = Hero.Health;
            var intent = _game.Battle.Intent;
            int damage = _game.Incoming(false);
            await Press("Pause", "Options");
            await Press("Home", "Title");
            await Press("New", "Confirm");
            await Press("Cancel", "Title");
            await Press("Resume", "Battle");
            Require(Hero.Health == health && Hero.Actions == 8 && _game.Battle.Round == 2 &&
                _game.Battle.Intent == intent && _game.Incoming(false) == damage, "changed on reload");
            GD.Print("DRL_RESUME_PASS intent, damage, health, actions, round");
        }
        await Capture("09-Guard");
        await Hold(1.16);
        await Press("Potion", "Battle");
        Require(Hero.Potions == 2, "potion not consumed");
        for (int round = 0; Hero.Stage == Stage.Battle; round++)
        {
            Require(round < 12, "battle exceeded 12 strikes");
            int before = _game.Battle.Round;
            await Hold(1.05);
            await Press("Strike", "Battle", "Report");
            if (round == 0 && Hero.Stage == Stage.Battle) await Capture("10-Counter");
            Require(Hero.Stage == Stage.Report || _game.Battle.Round == before + 1, "round did not advance");
        }
        Require(Hero.Report!.Outcome == Outcome.Victory && Hero.Experience == 22, "missing rewards");
        Require(_badge.Visible && _badgeName.Text == Localize("初战告捷"), "first kill was not announced");
        await Capture("11-Result");
        if (!_record)
        {
            await Shortcut(Key.Escape, "Options");
            await Shortcut(Key.V, "Collection");
            Require(_book.Earned.Count == 1 && _book.Kills == 1, "first achievement did not persist");
            await Shortcut(Key.Escape, "Options");
            await Shortcut(Key.Escape, "Report");
            await Reload("Report");
            Require(!_badge.Visible && _book.Kills == 1, "report reload re-issued the first achievement");
            GD.Print("DRL_BADGE_PASS unlock,Esc+V,report,reload=once");
        }
        await Hold(2.85);
        await Press("Return", "Village");
        Require(Hero.Wins == 1 && Hero.Actions == 8, "settlement failed");
        await Capture("12-Return");
        await Hold(2);
        if (_record) GD.Print("DRL_REEL_END ", Engine.GetProcessFrames());
        await Press("Smith", "Village");
        await Press("Study", "Village");
        await Press("Inn", "Lodge");
        await Press("RestDay", "Village", "Story");
        await FinishScenes();
        await Press("Shop", "Village");
        Require(Hero.Health == _game.MaxHealth && Hero.Potions >= 3 && Hero.Actions == 3, "village activities");
        await NextWeek("Village");
        Require(Hero.Week == 1 && Hero.Actions == 12, "weekly recovery");
        var progress = File.ReadAllBytes(_save);
        await Press("Bulletin", "Weekly");
        await Press("ContinueWeek", "Village");
        Require(progress.SequenceEqual(File.ReadAllBytes(_save)), "weekly review changed save");
        await Press("Explore", "Map");
        await Press("Town3", "Map");
        Require(_buttons["Route_peak"].Disabled, "peak open at level one");
        await Press("Town0", "Map");
        await Press("Route_woods", "Destination");
        await Press("File1", "Dossier");
        await Press("Back", "Destination");
        await Press("Depart", "Battle", "Story");
        await FinishScenes();
        Require(Hero.Visits == 2 && Hero.Actions == 10, "second visit");
        await Capture("13-Revisit");
    }

}
