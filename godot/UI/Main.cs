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
    private GlossaryIndex _glossary = null!;
    private EnglishBook _english = null!;
    private readonly HashSet<string> _observedText = [];
    private bool _auditEnglish;
    private readonly HashSet<string> _englishGaps = [];
    private readonly HashSet<string> _englishOverflows = [];
    private string Localize(string text)
    {
        if (!English) return text;
        var result = _english.Show(text);
        if (_smoke && _observedText.Add(text))
        {
            if (EnglishBook.HasChinese(result)) _englishGaps.Add($"{_view} | {text} → {result}");
            if (_auditEnglish)
                GD.Print("DRL_EN_TEXT ", System.Text.Json.JsonSerializer.Serialize(new[]{_view, text, result}));
        }
        return result;
    }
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
    private NativeSession _plugins = null!;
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
        var pack = Mods.Load(root, chapter, bindings, _safeMode, _plugins);
        _data = pack.Chapter;
        _glossary = new GlossaryIndex(_english.Bind(_data.Catalog));
        if (_english.NativeEntries>0) _extensions.Add($"模组原文    {_english.NativeEntries} 条未提供英文");
        _extensions.AddRange(pack.Report);
        _variant = pack.Variant;
        _movieSources = pack.Movies;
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
        _auditEnglish = _smoke && OS.GetCmdlineUserArgs().Contains("--audit-english");
        _devtools = OS.GetCmdlineUserArgs().Contains("--devtools");
        // The audio test captures the master bus before its output gain. It
        // must stay silent even when explicitly tested on a hardware driver.
        if (_smoke && OS.GetCmdlineUserArgs().Contains("--synth-test")) AudioServer.SetBusMute(0,true);
        string folder = _smoke ? Path.Combine(Path.GetTempPath(), $"RidgeTest-{Guid.NewGuid():N}") : OS.GetUserDataDir();
        if (_devtools && !_smoke) folder = Path.Combine(folder, "devtools");
        _mainSave = Path.Combine(folder, "journey.json");
        _trialSave = Path.Combine(folder, "chapter-demo.json");
        _partySave = Path.Combine(folder, "companions-demo.json");
        _prefs = Path.Combine(folder, "options.cfg");
        _serif = ReadAsset<FontFile>("res://Art/Serif.ttf");
        _sans = ReadAsset<FontFile>("res://Art/Sans.ttf");
        _silhouette = new ShaderMaterial { Shader = ReadAsset<Shader>("res://Art/Silhouette.gdshader") };
        GetWindow().MinSize = new Vector2I(800, 450);
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += QuitGame;
        _page = new Control();
        AddChild(_page);
        _safeMode = OS.GetCmdlineUserArgs().Contains("--safe-mode");
        string root = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") :
            Path.GetDirectoryName(OS.GetExecutablePath())!;
        try
        {
            var hostRoot=OS.HasFeature("editor") ? Path.Combine(root,".local","native") : root;
            string host=Path.Combine(hostRoot,"DragonRidge.PluginHost.exe");
            _plugins=System.Environment.GetEnvironmentVariable("DRL_ELECTRON") is string electron
                ? new NativeSession(host,_devtools,!OS.HasFeature("editor")) { ElectronPath=electron }
                : new NativeSession(host,_devtools,!OS.HasFeature("editor"));
            _english=new EnglishBook(Godot.FileAccess.GetFileAsString("res://Data/English.json"));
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
            if (_smoke && OS.GetCmdlineUserArgs().Contains("--english")) English=true;
            MakeBadge();
            _bank = SoundBank.Read(Godot.FileAccess.GetFileAsString("res://Data/Synth.json"));
        }
        catch (Exception error) when (SaveError(error))
        {
            StartupError(error);
            return;
        }
        StartCampaign(root,folder);
        if (_smoke && _view!="StartupError") RunWalkthrough();
    }

    private void StartCampaign(string root,string folder)
    {
        try
        {
            LoadCampaign(root);
            LoadCinematics(folder);
            if (!_safeMode && Path.Exists(Path.Combine(root, "Soundtrack"))) LoadPack(root);
            ConnectBuses();
            _native = new SynthOutput(this,_bank);
            _extensions.Insert(0,_trackStatus);
        }
        catch (PluginApprovalRequired request)
        {
            PluginConsent(request.Plugin,()=>
            {
                _plugins.Approve(request.Plugin);
                _pendingPlugin=null;
                StartCampaign(root,folder);
            });
            return;
        }
        catch (Exception error) when (SaveError(error))
        {
            StartupError(error);
            return;
        }
        ApplyMixer();
        TitleScreen();
        GD.Print("DRL_READY ", ProjectSettings.GetSetting("application/config/version").AsString(), " ", _save);
    }

    private void StartupError(Exception error)
    {
        _plugins?.Dispose();
        GD.PushError($"DRL_STARTUP_FAIL {error}");
        Refresh("StartupError", "Dawn", .8f, .9f, .55f);
        Box(147, 123, 1146, 566, .97f, true);
        Center("无法载入配置", 200, 159, 1040, 65, 37, Coral, true);
        Line(218, 244, 1004);
        string message = error is ScriptFault ? error.Message : Localize(error.Message);
        ScrollableText("Diagnostic", message, 222, 272, 996, 150, 19, follow: false);
        Type("请检查上述文件后重新启动。启动参数 -- --safe-mode 可明确停用外部模组和音轨。",
            222, 452, 996, 78, 20, Amber, wrap:true);
        Btn("Exit", "退出游戏", 575, 567, 290, 64, QuitGame, true, 22, true, Key.Escape, Key.Enter);
        if (_smoke) GetTree().Quit(1);
    }

    private readonly SoundLimit _soundLimit = new();
    private SoundBank _bank = null!;
    private SynthOutput _native = null!;

    private static string OverrideKey(string key)
    {
        if (key.StartsWith("combo_", StringComparison.Ordinal)) return "sfx_combo";
        if (key.StartsWith("break_", StringComparison.Ordinal)) return "sfx_combo_break";
        return key;
    }

    private bool IsExternal(string key) => _layers.ContainsKey(key) || _sounds.ContainsKey(OverrideKey(key));

    private void Play(string sound)
    {
        if (_quiet || _volumes[0] == 0 || _closing || _view is "StartupError" or "PluginConsent") return;
        if (_view != "Listening" && sound.StartsWith("sfx_",StringComparison.Ordinal) &&
            !_soundLimit.Admit(Time.GetTicksMsec())) return;
        if (_sounds.TryGetValue(OverrideKey(sound),out var external)) external.Play();
        else _native.Play(sound);
        if (sound == "sfx_ui_achievement") _duckTime = 1.7;
    }

    private void StopEffect(string key)
    {
        if (_sounds.TryGetValue(key,out var player)) player.Stop();
        else _native.Cancel(key);
    }

    private async void QuitGame()
    {
        if (_closing) return;
        await Shutdown(0);
    }

    private async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    // Shutdown and _ExitTree can both run, including when a frame limit
    // interrupts a normal shutdown. Stop each player exactly once.
    private ulong? _audioStop;

    private ulong StopAudio()
    {
        if (_audioStop is ulong stopped) return stopped;
        _native?.Dispose();
        foreach (var player in _sounds.Values) player.Stop();
        foreach (var layer in _layers.Values) layer.Player.Stop();
        _audioStop = Time.GetTicksUsec();
        return _audioStop.Value;
    }

    // Stop() queues the release on the driver thread. The most recent mix
    // must have started after the stop request, regardless of game speed.
    private static bool MixerPending(ulong stopped)
    {
        ulong elapsed = Time.GetTicksUsec() - stopped;
        bool pending = elapsed <= AudioServer.GetTimeSinceLastMix() * 1_000_000;
        if (pending && elapsed > 1_000_000)
            throw new TimeoutException($"Audio driver {AudioServer.GetDriverName()} did not process the stop request.");
        return pending;
    }

    private async System.Threading.Tasks.Task Shutdown(int code)
    {
        _closing = _locked = true;
        ulong stopped = StopAudio();
        while (MixerPending(stopped)) await Frame();

        // Complete pending native wrapper finalizers while the C# bindings and
        // main-thread release queue are still alive. This runs only on exit.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await Frame();
        GetTree().Quit(code);
    }

    public override void _ExitTree()
    {
        _plugins?.Dispose();
        if (_native != null)
        {
            // Engine-driven exits (--quit-after) have no more process frames.
            // Join the mix that consumed Stop() before freeing the buses.
            ulong stopped = StopAudio();
            while (MixerPending(stopped)) OS.DelayUsec(1000);
            AudioServer.Lock();
            AudioServer.Unlock();
        }
        // Remove buses from highest index to lowest, after the players stop.
        if (_musicBus != null) AudioServer.RemoveBusEffect(0,_meterIndex);
        _meter.Dispose();
        _airBus?.Dispose();
        _musicBus?.Dispose();
        _primary.Dispose();
        _regular.Dispose();
        _primaryCompact?.Dispose();
        _regularCompact?.Dispose();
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
        var before = Progress();
        try { step(); }
        catch (ScriptFault error)
        {
            ScriptProblem(error);
            return;
        }
        if (Commit())
        {
            ProgressSounds(before);
            ShowStage();
        }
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
        if (_view != view)
        {
            if (view == "Options") Play("sfx_menu");
            if (view is "Armory" or "Lodge" or "Facility" or "Party" or "Academy" or "Map")
                Play("sfx_ui_menu_open");
        }
        if (_view == "Listening")
        {
            _outputLevel = null;
            _outputDb = null;
        }
        _paceBar = null;
        _view = view;
        _backdrop = backdrop;
        if (view is not ("StartupError" or "PluginConsent" or "ScriptProblem" or "Listening")) SelectSound(view, backdrop);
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
        _weather = SceneWeather(view,backdrop);
        if (_weather is { } weather)
        {
            var layer = _motes;
            layer.Draw += () => DrawAtmosphere(layer,weather.Motif,weather.Season,weather.Rain,weather.Night,
                weather.Outdoor,(float)_time);
        }
        else _motes.Draw += PaintMotes;
    }

    public override void _Process(double delta)
    {
        if (!_closing && _view is not ("StartupError" or "PluginConsent"))
        {
            if (_native.Failure is { } error)
            {
                GD.PushError($"DRL_AUDIO_FAIL {error}");
                _closing = true;
                GetTree().Quit(1);
                return;
            }
            TickStoryPace(delta);
            Autosave(delta);
            FadeChannels(delta);
            if (_outputLevel != null) UpdateLevel();
            if (_badge.Visible)
            {
                _badgeTime -= delta;
                if (_badgeTime <= 0) _badge.Hide();
                else if (!_still && _badgeTime < .35)
                    _badge.Modulate = new Color(Colors.White, (float)(_badgeTime / .35));
            }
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
        if (HandleCinematic(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11 && _view is not ("StartupError" or "PluginConsent")) Fullscreen();
        else if (_devtools && !_locked && key.Keycode == Key.Quoteleft && _view is "Village" or "Battle" or "DevConsole")
        {
            if (_view == "DevConsole") CloseConsole();
            else ShowConsole();
        }
        else if (!_locked && _keys.TryGetValue(key.Keycode, out var b) && !b.Disabled)
            b.EmitSignal(BaseButton.SignalName.Pressed);
        else return;
        GetViewport().SetInputAsHandled();
    }
}
