using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main : Control
{
    private Chapter _data = null!;
    private Adventure _game = null!;
    private Journey Hero => _game.S;
    private Control _page = null!;
    private Control _motes = null!;
    private readonly Dictionary<string, AudioStreamPlayer> _sounds = [];
    private readonly Dictionary<Key, Button> _keys = [];
    private readonly Dictionary<string, Button> _buttons = [];
    private FontFile _serif = null!, _sans = null!;
    private ShaderMaterial _silhouette = null!;
    private string _mainSave = "", _trialSave = "", _partySave = "", _save = "", _prefs = "", _view = "";
    private bool _safeMode;
    private bool _locked, _quiet, _still, _smoke, _closing;
    private double _time;
    private string _backdrop = "Dawn";

    private readonly Dictionary<string, Texture2D> _art = [];
    private string _variant = "";

    private T ReadAsset<T>(string path) where T : Resource
    {
        if (_art.TryGetValue(path, out var texture)) return (T)(Resource)texture;
        return GD.Load<T>(path) ?? throw new FileNotFoundException("Required Godot asset: " + path);
    }

    private void LoadCampaign(string root)
    {
        string chapter = Godot.FileAccess.GetFileAsString("res://Data/Chapter.json");
        string bindings = Godot.FileAccess.GetFileAsString("res://Data/Bindings.json");
        var pack = Mods.Load(root, chapter, bindings, _safeMode);
        _data = pack.Chapter;
        _extensions.AddRange(pack.Report);
        _variant = pack.Variant;
        if (_variant.Length > 0)
        {
            _extensions.Insert(0, $"独立存档    {_variant}");
            _mainSave = Path.ChangeExtension(_mainSave, _variant + ".json");
            _partySave = Path.ChangeExtension(_partySave, _variant + ".json");
            _trialSave = Path.ChangeExtension(_trialSave, _variant + ".json");
        }
        foreach (var (asset, file) in pack.Art)
        {
            using var png = new Godot.Image();
            var error = png.Load(file);
            if (error != Error.Ok) throw new InvalidDataException($"Invalid PNG {file}: {error}");
            _art.Add(asset, ImageTexture.CreateFromImage(png));
        }
    }

    public override void _Ready()
    {
        _smoke = OS.GetCmdlineUserArgs().Contains("--forest-test");
        string folder = _smoke ? Path.Combine(Path.GetTempPath(), $"RidgeTest-{Guid.NewGuid():N}") : OS.GetUserDataDir();
        _mainSave = Path.Combine(folder, "journey.json");
        _trialSave = Path.Combine(folder, "chapter-demo.json");
        _partySave = Path.Combine(folder, "companions-demo.json");
        _prefs = Path.Combine(folder, "options.cfg");
        _serif = ReadAsset<FontFile>("res://Art/Serif.ttf");
        _sans = ReadAsset<FontFile>("res://Art/Sans.ttf");
        _silhouette = new ShaderMaterial { Shader = ReadAsset<Shader>("res://Art/Silhouette.gdshader") };
        foreach (string name in new[] { "Click", "Cut", "Impact", "Treasure" })
        {
            var channel = new AudioStreamPlayer
            {
                Name = name, Stream = ReadAsset<AudioStream>($"res://Sound/{name}.wav"),
                VolumeDb = name == "Click" ? -14 : -9, MaxPolyphony = 3
            };
            AddChild(channel);
            _sounds.Add(name, channel);
        }
        GetWindow().MinSize = new Vector2I(800, 450);
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += QuitGame;
        _page = new Control();
        AddChild(_page);
        MakeBadge();
        _safeMode = OS.GetCmdlineUserArgs().Contains("--safe-mode");
        string root = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") :
            Path.GetDirectoryName(OS.GetExecutablePath())!;
        try
        {
            Directory.CreateDirectory(folder);
            if (_smoke)
            {
                var packRoot = OS.GetCmdlineUserArgs().SingleOrDefault(arg => arg.StartsWith("--test-pack=", StringComparison.Ordinal));
                root = folder;
                if (packRoot != null)
                {
                    _testPack = true;
                    root = Path.GetFullPath(packRoot["--test-pack=".Length..]);
                }
                if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
            }
            if (Path.Exists(_prefs)) ReadPreferences();
            LoadCampaign(root);
            if (!_safeMode && Path.Exists(Path.Combine(root, "Soundtrack"))) LoadPack(root);
            _extensions.Insert(0,_trackStatus);
        }
        catch (Exception error) when (SaveError(error))
        {
            StartupError(error);
            return;
        }
        ApplyMixer();
        TitleScreen();
        GD.Print("DRL_READY 0.4.0 ", _save);
        if (_smoke) RunWalkthrough();
    }

    private void StartupError(Exception error)
    {
        GD.PushError($"DRL_STARTUP_FAIL {error}");
        if (_smoke)
        {
            GetTree().Quit(1);
            return;
        }
        Refresh("StartupError", "Dawn", .8f, .9f, .55f);
        Box(147, 123, 1146, 566, .97f, true);
        Center("无法载入配置", 200, 159, 1040, 65, 37, Coral, true);
        Line(218, 244, 1004);
        Type(error.Message, 222, 272, 996, 150, 19, Cream, wrap:true);
        Type("请检查上述文件后重新启动。启动参数 -- --safe-mode 可明确停用外部模组和音轨。",
            222, 452, 996, 78, 20, Amber, wrap:true);
        Btn("Exit", "退出游戏", 575, 567, 290, 64, QuitGame, true, 22, true, Key.Escape, Key.Enter);
    }

    private void Play(string sound)
    {
        if (!_quiet && _volumes[0] > 0 && !_closing) _sounds[sound].Play();
    }

    private async void QuitGame()
    {
        if (_closing) return;
        await Shutdown(0);
    }

    private async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async System.Threading.Tasks.Task Shutdown(int code)
    {
        _closing = _locked = true;
        // Stop() is queued for the audio thread. At a fixed FPS, scene time can
        // advance faster than the mixer, so drain both clocks before tearing down.
        foreach (var player in _sounds.Values) player.Stop();
        foreach (var layer in _layers.Values) layer.Player.Stop();
        ulong stopped = Time.GetTicksMsec();
        await WaitFor(.14);
        while (Time.GetTicksMsec() - stopped < 140) await Frame();

        // Complete pending native wrapper finalizers while the C# bindings and
        // main-thread release queue are still alive. This runs only on exit.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await Frame();
        GetTree().Quit(code);
    }

    public override void _ExitTree()
    {
        _primary.Dispose();
        _regular.Dispose();
        foreach (var shade in _shades.Values) shade.Dispose();
        foreach (var type in _types.Values) type.Dispose();
        _silhouette.Dispose();
        foreach (var texture in _art.Values) texture.Dispose();
    }

    private void SaveAndShow()
    {
        if (Commit()) ShowStage();
    }

    private void Advance(Action step)
    {
        step();
        SaveAndShow();
    }

    private void ShowStage()
    {
        switch (Hero.Stage)
        {
            case Stage.Opening:
            case Stage.Forest:
            case Stage.Growth:
            case Stage.Story: Story(); break;
            case Stage.Answer: Answer(); break;
            case Stage.Crossroad: Crossroad(); break;
            case Stage.Choice: Decision(); break;
            case Stage.Weekly: Weekly(Village); break;
            case Stage.Finale: Finale(); break;
            case Stage.Village: Village(); break;
            case Stage.Battle: Combat(); break;
            case Stage.Report: Settlement(); break;
            default: throw new InvalidDataException("Unknown chapter stage.");
        }
    }

    private void Refresh(string view, string backdrop, float top = .52f, float bottom = .65f, float left = 0)
    {
        _view = view;
        _backdrop = backdrop;
        SelectSound(view, backdrop);
        _keys.Clear();
        _buttons.Clear();
        _page.Hide();
        _page.QueueFree();
        _page = new Control { Name = view, Size = new(1440, 810), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_page);
        Image(_page, ReadAsset<Texture2D>($"res://Art/{backdrop}.png"), 0, 0, 1440, 810);
        if (top > 0) Fade(0, 0, 1440, 270, top, 0);
        if (bottom > 0) Fade(0, 438, 1440, 372, 0, bottom);
        if (left > 0) Fade(0, 0, 850, 810, left, 0, true);
        _motes = Surface(_page, 0, 0, 1440, 810);
        _motes.Draw += PaintMotes;
    }

    public override void _Process(double delta)
    {
        if (!_closing) FadeChannels(delta);
        if (_badge.Visible)
        {
            _badgeTime -= delta;
            if (_badgeTime <= 0) _badge.Hide();
            else if (!_still && _badgeTime < .35)
                _badge.Modulate = new Color(Colors.White, (float)(_badgeTime / .35));
        }
        if (!_still)
        {
            _time += delta;
            _motes.QueueRedraw();
        }
    }

    private void PaintMotes()
    {
        float t = (float)_time;
        for (int i = 1; i <= 42; i++)
        {
            float x = (101 * i * i % 1440) + Mathf.Sin(t * .38f + i) * 29;
            float y = 810 - (i * 163 + t * (8 + i % 11)) % 840;
            float a = .45f + Mathf.Sin(t * 1.2f + i * 21) * .36f;
            var p = new Vector2(x, y);
            _motes.DrawCircle(p, 4 + i % 3, new Color(1, .85f, .4f, a * .095f));
            _motes.DrawCircle(p, 1 + i % 3 * .4f, new Color(1, .94f, .63f, a));
        }
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11 && _view != "StartupError") Fullscreen();
        else if (!_locked && _keys.TryGetValue(key.Keycode, out var b) && !b.Disabled)
            b.EmitSignal(BaseButton.SignalName.Pressed);
        else return;
        GetViewport().SetInputAsHandled();
    }
}
