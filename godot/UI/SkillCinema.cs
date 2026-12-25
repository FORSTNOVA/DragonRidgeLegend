using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    private readonly Dictionary<string, VideoStreamTheora> _clips = [];
    private Dictionary<string, ModMovie> _movieSources = [];
    private VideoStreamPlayer? _playing;
    private bool _skipClip;

    private void LoadCinematics(string folder)
    {
        string moviesFolder = Path.Combine(folder, "movies");
        string? ffmpeg = System.Environment.GetEnvironmentVariable("DRAGONRIDGE_FFMPEG");

        VideoStreamTheora LoadClip(string path) =>
            path.StartsWith("res://", StringComparison.Ordinal)
                ? ReadAsset<VideoStreamTheora>(path)
                : new VideoStreamTheora { File = path };

        foreach (var cue in _data.Cinematics.Values)
        {
            string path = _movieSources.TryGetValue(cue.Key, out var movie)
                ? movie.Prepare(moviesFolder, ffmpeg)
                : $"res://Clips/{cue.Key}.ogv";
            _clips.Add(cue.Key, LoadClip(path));
        }

        foreach (var movie in _movieSources.Values)
        {
            if (movie.Extra is { } extra)
                _clips.Add(extra.Key, LoadClip(movie.Prepare(moviesFolder, ffmpeg)));
        }
    }

    private Cinematic? PresentationFor(Move move, string id)
    {
        if (_movieSources.TryGetValue(id, out var movie) && movie.Extra is { } extra)
            return extra;
        return _data.Cinematics.TryGetValue(move, out var cue) ? cue : null;
    }

    private bool HandleCinematic(InputEvent input)
    {
        if (_playing == null) return false;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or
            InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space or Key.Escape or Key.Enter })
            _skipClip = true;
        return true;
    }

    private async Task ShowCinematic(Move move, Cinematic cue, string displayName)
    {
        var overlay = Surface(_page, 0, 0, 1440, 810);
        float pad = 2 * cue.Shake;
        var player = Put(overlay, new VideoStreamPlayer
        {
            Expand = true,
            Stream = _clips[cue.Key],
            Name = "Cinematic",
            Volume = _quiet || _movieSources.TryGetValue(cue.Key, out var movie) && movie.Muted ? 0 : _volumes[0] / 100f
        }, -pad, -pad, 1440 + 2 * pad, 810 + 2 * pad);
        Put(overlay, new ColorRect { Color = new Color(0, 0, 0, .64f) }, 0, 746, 1440, 64);
        Type(displayName, 52, 749, 520, 54, 24, Amber, heading: true, parent: overlay);
        Type("空格或点击跳过", 1040, 749, 350, 54, 18, Cream, HorizontalAlignment.Right, parent: overlay);
        if (_testPack && _movieSources.TryGetValue(cue.Key, out var declared) && declared.Muted)
            Require(player.Volume == 0, "muted clip played with sound");
        if (cue.Flash > 0)
        {
            var flash = Rect(0, 0, 1440, 810, new Color(new Color(cue.Color), cue.Opacity));
            var fade = flash.CreateTween();
            fade.TweenProperty(flash, "modulate:a", 0, cue.Flash / 1000d);
            fade.TweenCallback(Callable.From(flash.QueueFree));
        }
        var intro = player.CreateTween();
        player.Modulate = new Color(1, 1, 1, 0);
        intro.TweenProperty(player, "modulate:a", 1, .18);
        if (cue.Shake > 0)
        {
            var shake = player.CreateTween();
            var start = player.Position;
            for (int i = 0; i < 6; i++)
                shake.TweenProperty(player, "position", start + new Vector2(i % 2 == 0 ? 1 : -1, i % 3 - 1) * (cue.Shake * (6 - i) / 6f), .04);
            shake.TweenProperty(player, "position", start, .04);
        }
        _skipClip = false;
        _playing = player;
        bool finished = false;
        player.Finished += () => finished = true;
        player.Play();
        if (!player.IsPlaying()) throw new InvalidDataException($"Cannot play skill cinematic {cue.Key}.");
        ulong started = Time.GetTicksMsec();
        while (!finished && !_skipClip && !_closing)
        {
            await Frame();
            if (Time.GetTicksMsec() - started > 14000) throw new InvalidDataException($"Playback timed out for {cue.Key}.");
        }
        if (_smoke)
        {
            string tag = move == Move.Custom ? cue.Key : move.ToString();
            string result = finished ? "finish" : _skipClip ? "skip" : "closed";
            GD.Print($"DRL_CLIP {tag} {result} {(Time.GetTicksMsec() - started) / 1000d:0.00}");
        }
        player.Stop();
        _playing = null;
        overlay.QueueFree();
    }
}
