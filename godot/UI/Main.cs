using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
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
    private bool _locked, _quiet, _still, _smoke, _closing;
    private double _time;
    private string _backdrop = "Dawn";

    private static T ReadAsset<T>(string path) where T : Resource =>
        GD.Load<T>(path) ?? throw new FileNotFoundException("Required Godot asset: " + path);

    public override void _Ready()
    {
        _smoke = OS.GetCmdlineUserArgs().Contains("--forest-test");
        string folder = _smoke ? Path.Combine(Path.GetTempPath(), $"RidgeTest-{Guid.NewGuid():N}") : OS.GetUserDataDir();
        Directory.CreateDirectory(folder);
        _mainSave = Path.Combine(folder, "journey.json");
        _trialSave = Path.Combine(folder, "chapter-demo.json");
        _partySave = Path.Combine(folder, "companions-demo.json");
        _prefs = Path.Combine(folder, "options.cfg");
        _data = Chapter.Read(Godot.FileAccess.GetFileAsString("res://Data/Chapter.json"));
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
        if (File.Exists(_prefs))
        {
            var options = new ConfigFile();
            Error status = options.Load(_prefs);
            if (status != Error.Ok) throw new IOException($"Cannot read {_prefs}: {status}");
            _quiet = options.GetValue("play", "mute").AsBool();
            _still = options.GetValue("play", "reduce_motion").AsBool();
        }
        GetWindow().MinSize = new Vector2I(800, 450);
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += QuitGame;
        _page = new Control();
        AddChild(_page);
        TitleScreen();
        GD.Print("DRL_READY 0.3.0 ", _save);
        if (_smoke) RunWalkthrough();
    }

    private void Play(string sound)
    {
        if (!_quiet && !_closing) _sounds[sound].Play();
    }

    private async void QuitGame()
    {
        if (_closing) return;
        _closing = _locked = true;
        await StopAudio();
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task StopAudio()
    {
        // The audio mixer owns a playback reference until it processes Stop().
        foreach (var player in _sounds.Values) player.Stop();
        await WaitFor(.14);
    }

    private void UpdateOptions(bool audio, bool fromGame)
    {
        if (audio) _quiet = !_quiet;
        else _still = !_still;
        var options = new ConfigFile();
        options.SetValue("play", "mute", _quiet);
        options.SetValue("play", "reduce_motion", _still);
        var status = options.Save(_prefs);
        if (status != Error.Ok) throw new IOException($"Cannot save {_prefs}: {status}");
        Options(fromGame);
    }

    private void Begin()
    {
        _game = Adventure.Begin(_data, _smoke ? 700u : (uint)Random.Shared.NextInt64(0, 1L << 32));
        SaveAndShow();
    }

    private void Resume()
    {
        try { _game = Adventure.Load(_data, _save); }
        catch (Exception error) when (error is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Save load failed: {_save}\n{error}");
            Confirm("无法读取存档", $"这份存档已损坏或无法访问，文件已原样保留。\n请检查存档目录里的 {Path.GetFileName(_save)}。", "打开目录",
                () => OS.ShellOpen(OS.GetUserDataDir()), TitleScreen);
            return;
        }
        ShowStage();
    }

    private bool Commit()
    {
        try
        {
            _game.Save(_save);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Cannot save {_save}: {error}");
            _locked = false;
            Confirm("保存失败", "本次进度未写入。请检查磁盘空间和目录权限。\n返回标题会放弃刚才的操作。", "重新保存",
                SaveAndShow, TitleScreen, "返回标题");
            return false;
        }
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

    private static void Fullscreen()
    {
        var mode = DisplayServer.WindowGetMode();
        DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen
            ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11) Fullscreen();
        else if (!_locked && _keys.TryGetValue(key.Keycode, out var b) && !b.Disabled)
            b.EmitSignal(BaseButton.SignalName.Pressed);
        else return;
        GetViewport().SetInputAsHandled();
    }
}
