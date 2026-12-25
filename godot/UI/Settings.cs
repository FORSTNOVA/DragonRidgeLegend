using Godot;
using System;
using System.IO;
using System.Linq;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private static readonly int[] Widths = [960, 1280, 1440, 1600, 1920];
    private static readonly string[] Channels = ["effects", "music", "ambience"];
    private int[] _volumes = [70, 35, 25];
    private int _width = 1280;
    private bool _englishUI;
    private bool English
    {
        get => _englishUI;
        set
        {
            _englishUI=value;
            TranslationServer.SetLocale(value ? "en" : "zh_CN");
        }
    }

    private void SwitchLanguage()
    {
        English = !English;
        _badge.QueueFree();
        MakeBadge();
        SavePreferences();
    }

    private string _windowLabel => $"窗口  {_width} × {_width*9/16}";

    private void ReadPreferences()
    {
        using var file = new ConfigFile();
        Error status = file.Load(_prefs);
        if (status != Error.Ok) throw new IOException($"Cannot read {_prefs}: {status}");
        Variant RequireKey(string key, Variant.Type type)
        {
            if (!file.HasSectionKey("play", key)) throw new InvalidDataException($"Missing setting {key} in {_prefs}.");
            var value = file.GetValue("play", key);
            if (value.VariantType != type) throw new InvalidDataException($"Invalid setting {key} in {_prefs}.");
            return value;
        }
        _quiet = RequireKey("mute", Variant.Type.Bool).AsBool();
        _still = RequireKey("reduce_motion", Variant.Type.Bool).AsBool();
        // Versions 1–3 stored only these two toggles.
        int count=file.GetSectionKeys("play").Length;
        if (count is not (2 or 7 or 8)) throw new InvalidDataException($"Unexpected settings in {_prefs}.");
        English=false;
        if (count==2) return;
        if (count==8)
            English=RequireKey("language",Variant.Type.String).AsString() switch
            {
                "zh-CN"=>false,
                "en"=>true,
                var code=>throw new InvalidDataException($"Invalid language {code} in {_prefs}.")
            };
        int Number(string key)
        {
            long value = RequireKey(key, Variant.Type.Int).AsInt64();
            if (value is < 0 or > 1920) throw new InvalidDataException($"Bad setting {key} in {_prefs}.");
            return (int)value;
        }
        _volumes = Channels.Select(Number).ToArray();
        _width = Number("width");
        bool fullscreen = RequireKey("fullscreen", Variant.Type.Bool).AsBool();
        if (!Widths.Contains(_width) || _volumes.Any(v => v is < 0 or > 100 || v % 5 != 0))
            throw new InvalidDataException($"Bad window size or volume in {_prefs}.");
        SetSize();
        if (fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
    }

    private void SavePreferences()
    {
        try { WritePreferences(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"DRL_SETTINGS_FAIL {_prefs}: {error}");
            OS.Alert(Localize($"设置未能写入磁盘。请检查空间与写入权限，修复后重新调整设置。\n{_prefs}\n{error.Message}"), Localize("设置保存失败"));
        }
    }

    private void WritePreferences()
    {
        using var file = new ConfigFile();
        file.SetValue("play", "language", English ? "en" : "zh-CN");
        file.SetValue("play", "mute", _quiet);
        file.SetValue("play", "reduce_motion", _still);
        for (int i=0; i<Channels.Length; i++) file.SetValue("play", Channels[i], _volumes[i]);
        file.SetValue("play", "width", _width);
        file.SetValue("play", "fullscreen", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen);
        var status = file.Save(_prefs + ".tmp");
        if (status != Error.Ok) throw new IOException($"Cannot save {_prefs}: {status}");
        File.Move(_prefs + ".tmp", _prefs, true);
    }

    private void UpdateOptions(bool audio, bool fromGame)
    {
        if (audio) _quiet = !_quiet;
        else _still = !_still;
        ApplyMixer();
        SavePreferences();
        Options(fromGame);
    }

    private void AdjustVolume(int index, int delta, bool fromGame)
    {
        _volumes[index] = Math.Clamp(_volumes[index] + delta, 0, 100);
        ApplyMixer();
        SavePreferences();
        Options(fromGame);
    }

    private void SetSize()
    {
        var screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        var size = new Vector2I(_width, _width*9/16);
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(screen.Position + (screen.Size - size) / 2);
    }

    private void CycleSize(bool fromGame)
    {
        var screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Size;
        var list = Widths.Where(w => w <= screen.X && w*9/16 + 42 <= screen.Y).ToArray();
        if (list.Length == 0)
        {
            Confirm("屏幕空间不足", "可用区域无法容纳 960 × 540 窗口。\n请切换全屏或提高桌面分辨率。", "切换全屏",
                () => { Fullscreen(); Options(fromGame); }, () => Options(fromGame));
            return;
        }
        _width = list[(Array.IndexOf(list, _width) + 1) % list.Length];
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        SetSize();
        SavePreferences();
        Options(fromGame);
    }

    private void Fullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        if (full) SetSize();
        SavePreferences();
    }
}
