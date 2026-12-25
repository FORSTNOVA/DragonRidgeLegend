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
    private double _duckTime;
    private float _musicGain = 1;
    private SoundCue _cue = new("", "");
    private readonly List<string> _extensions = [];
    private string[] _extensionLines => _extensions.SelectMany(text =>
        Enumerable.Range(0,(text.Length+51)/52).Select(i => text.Substring(i*52, Math.Min(52, text.Length-i*52)))).ToArray();
    private string _trackStatus => _safeMode ? "安全模式 · 内置合成器已开启 · 外部音轨已关闭" :
        _layers.Count + _sounds.Count == 0 ? "内置合成器 · 17 组配乐 · 22 种环境声" :
        $"内置合成器 · 外部音轨覆盖 {_layers.Count} 个场景与 {_sounds.Count} 种音效";

    private static AudioStream ExternalStream(string path, bool loop)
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
            case AudioStreamOggVorbis vorbis: vorbis.Loop = loop; break;
            case AudioStreamMP3 mp3: mp3.Loop = loop; break;
            case AudioStreamWav wav:
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
                wav.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
                break;
        }
        return stream;
    }

    private void LoadPack(string root)
    {
        var cues = SoundCue.ReadPack(root);
        // Looping belongs to the stream resource. The same file can be assigned to both roles.
        var cache = new Dictionary<(string Path, bool Loop), AudioStream>();
        foreach (var (name, path) in cues)
        {
            bool loop = !SoundCue.OneShot(name);
            var key = (path,loop);
            if (!cache.TryGetValue(key, out var stream))
            {
                stream = ExternalStream(path, loop);
                cache.Add(key, stream);
            }
            int channel = loop ? SoundCue.MusicKeys.Contains(name) ? 1 : 2 : 0;
            if (loop)
            {
                var player = new AudioStreamPlayer { Name = name, Stream = stream, VolumeDb = -80 };
                AddChild(player);
                _layers.Add(name, new Layer(player, channel));
            }
            else
            {
                var player = new AudioStreamPlayer { Name = name, Stream = stream, MaxPolyphony = 3 };
                AddChild(player);
                _sounds.Add(name, player);
            }
            string type = channel switch { 1 => "音乐", 2 => "环境声", _ => "音效" };
            _extensions.Add($"{type}    {name}    /    {Path.GetFileName(path)}");
        }
    }

    private void SelectSound(string view, string art)
    {
        StopAlerts(view=="Battle" ? (float)Hero.Health / _game.MaxHealth : 1);
        switch (view)
        {
            case "Title": PlayCue(new("bgm_title","")); break;
            case "Village" or "Map" or "Destination" or "Chapel": PlayCue(_game.SoundFor(art)); break;
            case "Armory" or "Lodge" or "Facility": PlayCue(_game.SoundFor(_game.Town.Art) with { Ambience = "city" }); break;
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

    private void PlayCue(SoundCue cue, bool immediate = false)
    {
        if (!immediate) _scene = (_view,_backdrop);
        TuneScene(_view,_backdrop);
        if (!immediate && _cue == cue) return;
        _cue = cue;
        _native.Select(new SoundCue(_layers.ContainsKey(cue.Music) ? "" : cue.Music,
            _layers.ContainsKey(cue.Ambience) ? "" : cue.Ambience),immediate);
        foreach (var (key, layer) in _layers)
        {
            bool next = key == cue.Music || key == cue.Ambience;
            if (immediate)
            {
                layer.Gain = next ? 1 : 0;
                layer.Player.Stop();
            }
            if (next && (immediate || !layer.Selected && layer.Gain == 0))
            {
                layer.Player.Play();
                ApplyGain(layer);
            }
            layer.Selected = next;
        }
    }

    private void FadeChannels(double delta)
    {
        if (_view=="Battle" && Hero.Stage == Stage.Battle && !_quiet && _volumes[0]>0) BattleAlerts(delta);
        float previous = _musicGain * _intensity;
        _intensity = Mathf.MoveToward(_intensity,_wantedIntensity,(float)delta * .6f);
        if (_duckTime > 0)
        {
            _duckTime = Math.Max(0, _duckTime - delta);
            _musicGain = _duckTime > 1.65 ? (float)(1 - (1.7 - _duckTime) * 10) :
                _duckTime > .8 ? .5f : (float)(1 - _duckTime * .625);
        }
        if (previous != _musicGain * _intensity) SetNativeGain(1);
        foreach (var layer in _layers.Values)
        {
            float next = Mathf.MoveToward(layer.Gain, layer.Selected ? 1 : 0, (float)delta / .8f);
            if (next == layer.Gain && (layer.Channel != 1 || previous == _musicGain * _intensity)) continue;
            layer.Gain = next;
            if (next == 0) layer.Player.Stop();
            else ApplyGain(layer);
        }
    }

    private void ApplyGain(Layer layer)
    {
        layer.Player.StreamPaused = _quiet || _volumes[layer.Channel] == 0;
        float gain = layer.Channel == 1 ? layer.Gain * _musicGain * _intensity : layer.Gain;
        layer.Player.VolumeDb = Mathf.LinearToDb(Math.Max(.0001f, gain * _volumes[layer.Channel] / 100f));
    }

    private void SetNativeGain(int channel)
    {
        float gain = channel == 1 ? _musicGain * _intensity : 1;
        _native.SetVolume(channel,_quiet ? 0 : gain * _volumes[channel] / 100f);
    }

    private void ApplyMixer()
    {
        for (int i=0; i<3; i++) SetNativeGain(i);
        foreach (var (key, player) in _sounds)
        {
            if (_quiet || _volumes[0] == 0) player.Stop();
            else player.VolumeDb = (key == "sfx_ui_confirm" ? -14 : -9) + Mathf.LinearToDb(_volumes[0] / 100f);
        }
        foreach (var layer in _layers.Values) ApplyGain(layer);
    }
}
