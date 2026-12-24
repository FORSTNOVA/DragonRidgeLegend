using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public partial class Main
{
    private sealed class Layer(AudioStreamPlayer player, int channel)
    {
        public readonly AudioStreamPlayer Player = player;
        public readonly int Channel = channel;
        public bool Selected;
        public float Gain;
    }

    private readonly Dictionary<string, Layer> _layers = [];
    private SoundCue _cue = new("", "");
    private readonly List<string> _extensions = [];
    private string[] _extensionLines => _extensions.SelectMany(text =>
        Enumerable.Range(0,(text.Length+51)/52).Select(i => text.Substring(i*52, Math.Min(52, text.Length-i*52)))).ToArray();
    private string _trackStatus => _safeMode ? "安全模式 · 外部音轨已关闭" :
        _layers.Count == 0 ? "未安装音轨 · 可在 Soundtrack 自行配置" :
        $"已载入 {_layers.Count} 条音轨 · 未配置的场景保持安静";

    private static AudioStream ExternalStream(string path)
    {
        AudioStream? stream = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".ogg" => AudioStreamOggVorbis.LoadFromFile(path),
            ".mp3" => AudioStreamMP3.LoadFromFile(path),
            ".wav" => AudioStreamWav.LoadFromFile(path),
            _ => throw new InvalidDataException($"Unsupported audio file {path}.")
        };
        if (stream == null || stream.GetLength() <= 0) throw new InvalidDataException($"Cannot decode audio file {path}.");
        switch (stream)
        {
            case AudioStreamOggVorbis vorbis: vorbis.Loop = true; break;
            case AudioStreamMP3 mp3: mp3.Loop = true; break;
            case AudioStreamWav wav:
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                break;
        }
        return stream;
    }

    private void LoadPack(string root)
    {
        var cues = SoundCue.ReadPack(root);
        var cache = new Dictionary<string, AudioStream>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, path) in cues)
        {
            if (!cache.ContainsKey(path)) cache.Add(path, ExternalStream(path));
            var player = new AudioStreamPlayer { Name = name, Stream = cache[path], VolumeDb = -80 };
            AddChild(player);
            int channel = SoundCue.MusicKeys.Contains(name) ? 1 : 2;
            _layers.Add(name, new Layer(player, channel));
            _extensions.Add($"{(channel == 1 ? "音乐" : "环境声")}    {name}    /    {Path.GetFileName(path)}");
        }
    }

    private void SelectSound(string view, string art)
    {
        switch (view)
        {
            case "Title": PlayCue(new("bgm_title","")); break;
            case "Village" or "Map" or "Destination" or "Chapel": PlayCue(_game.SoundFor(art)); break;
            case "Armory" or "Facility": PlayCue(_game.SoundFor(_game.Town.Art) with { Ambience = "city" }); break;
            case "Relics": PlayCue(_game.SoundFor("Sanctuary")); break;
            case "Battle":
                var battle = _game.Foe.Key is "netharion" or "fire_lizard" ? "bgm_battle_final" :
                    _game.Foe.Boss ? "bgm_battle_boss" : "bgm_battle_normal";
                PlayCue(new(battle, ""));
                break;
            case "Choice" or "Finale": PlayCue(new("bgm_story_sacrifice","")); break;
            case "Playback":
                PlayCue(new(art.EndsWith("End",StringComparison.Ordinal) ? "bgm_story_sacrifice" : "bgm_story_revelation",""));
                break;
            case "Story" or "Crossroad" or "Answer":
                if (Hero.Stage == Stage.Story && _game.P.Resume == Stage.Finale)
                    PlayCue(new("bgm_story_sacrifice",""));
                else if (Hero.Stage == Stage.Forest) PlayCue(_game.SoundFor("Whisper"));
                else if (Hero.Stage is Stage.Story or Stage.Answer or Stage.Crossroad && _game.P.Resume == Stage.Battle)
                    PlayCue(_game.SoundFor(_game.Area.Art));
                else if (art is "Dream" or "Silver" or "Sanctuary") PlayCue(_game.SoundFor(art));
                else PlayCue(new("bgm_story_revelation", ""));
                break;
            case "Report":
                PlayCue(Hero.Report!.Outcome == Outcome.Defeat || _data.Foes[Hero.Report.Monster].Key == "netharion"
                    ? new("bgm_story_sacrifice", "") : _game.SoundFor(_game.Town.Art));
                break;
            case "Journal" or "Rumors" or "Party" or "Academy" or "Talents" or "Social" or "Weekly":
                PlayCue(_game.SoundFor(_game.Town.Art));
                break;
            // Menus and subpanels keep the underlying scene's position.
        }
    }

    private void PlayCue(SoundCue cue)
    {
        if (_cue == cue) return;
        _cue = cue;
        foreach (var (key, layer) in _layers)
        {
            bool next = key == cue.Music || key == cue.Ambience;
            if (next && !layer.Selected && layer.Gain == 0)
            {
                layer.Player.Play();
                ApplyGain(layer);
            }
            layer.Selected = next;
        }
    }

    private void FadeChannels(double delta)
    {
        foreach (var layer in _layers.Values)
        {
            float next = Mathf.MoveToward(layer.Gain, layer.Selected ? 1 : 0, (float)delta / .8f);
            if (next == layer.Gain) continue;
            layer.Gain = next;
            if (next == 0) layer.Player.Stop();
            else ApplyGain(layer);
        }
    }

    private void ApplyGain(Layer layer)
    {
        layer.Player.StreamPaused = _quiet || _volumes[layer.Channel] == 0;
        layer.Player.VolumeDb = Mathf.LinearToDb(Math.Max(.0001f, layer.Gain * _volumes[layer.Channel] / 100f));
    }

    private void ApplyMixer()
    {
        foreach (var (key, player) in _sounds)
        {
            if (_quiet || _volumes[0] == 0) player.Stop();
            else player.VolumeDb = (key == "Click" ? -14 : -9) + Mathf.LinearToDb(_volumes[0] / 100f);
        }
        foreach (var layer in _layers.Values) ApplyGain(layer);
    }
}
