using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

// Uses an isolated temporary save and the same viewport event dispatch as a real playthrough.
public partial class Main
{
    private string? _shots;
    private bool _record;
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
            _record = OS.GetCmdlineUserArgs().Contains("--record-route");
            if (OS.GetCmdlineUserArgs().Contains("--party-reel")) await PartyReel();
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
            GD.Print("DRL_PASS");
            File.Delete(_mainSave);
            File.Delete(_trialSave);
            File.Delete(_partySave);
            File.Delete(_prefs);
            Directory.Delete(Path.GetDirectoryName(_mainSave)!);
            QuitGame();
        }
        catch (Exception error)
        {
            GD.PushError($"DRL_FAIL during {_view}: {error}");
            await StopAudio();
            GetTree().Quit(1);
        }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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
            viewport.PushInput(new InputEventKey { Keycode = key, Pressed = down }, true);
        await Frame();
        Require(!_locked && _view == destination, $"{from} + {key} expected {destination}, got {_view}");
        await Frame();
    }

    private async Task Press(string name, params string[] destinations)
    {
        var button = _buttons[name];
        Require(!button.Disabled && button.IsVisibleInTree(), $"Unavailable {name}");
        var center = button.GetGlobalRect().GetCenter();
        var viewport = GetViewport();
        viewport.PushInput(new InputEventMouseMotion { Position = center, GlobalPosition = center }, true);
        foreach (bool down in new[] { true, false })
            viewport.PushInput(new InputEventMouseButton
            {
                Position = center, GlobalPosition = center, ButtonIndex = MouseButton.Left, Pressed = down,
                ButtonMask = down ? MouseButtonMask.Left : 0
            }, true);
        await Frame();
        if (name == "Strike" && !_still) Require(_locked, "no animation on strike");
        if (_locked)
        {
            var round = Hero.Fight?.Round;
            viewport.PushInput(new InputEventKey { Keycode = Key.Key1, Pressed = true }, true);
            Require(round == Hero.Fight?.Round, "accepted input during animation");
            if (name == "Strike" && round == 4 && _shots != null && Hero.Visits == 1)
            {
                await WaitFor(.32);
                await Capture("10-Strike");
            }
        }
        ulong end = Time.GetTicksMsec() + 5000;
        while (_locked && Time.GetTicksMsec() < end) await Frame();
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
        await Press("New", "Story");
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
        await Capture("11-Result");
        await Hold(2.85);
        await Press("Return", "Village");
        Require(Hero.Wins == 1 && Hero.Actions == 8, "settlement failed");
        await Capture("12-Return");
        await Hold(2);
        if (_record) GD.Print("DRL_REEL_END ", Engine.GetProcessFrames());
        await Press("Smith", "Village");
        await Press("Study", "Village");
        await Press("Inn", "Village");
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
