using System;
using System.Collections.Generic;

namespace DragonRidge;

// Only the mixer owns these objects. Game actions submit messages, never
// mutations of the live voice lists. Channels match the three volume controls.
internal sealed class Synthesizer
{
    public const int Block = 512;
    private readonly SoundBank _bank;
    private readonly int _rate;
    private readonly Random _random;
    private readonly List<SoundVoice> _effects = [];
    private readonly List<Scene>[] _scenes = [[], []];
    private readonly float[] _scratch = new float[Block];
    private long _clock;

    public Synthesizer(SoundBank bank, int rate, Random random)
    {
        if (rate is < 16000 or > 384000) throw new ArgumentOutOfRangeException(nameof(rate), rate, "Unsupported output mix rate.");
        _bank = bank;
        _rate = rate;
        _random = random;
        // Build the shared tables before starting the playback thread.
        Periodic.Table("sine",1,rate);
    }

    private uint Seed() => (uint)_random.Next(1,int.MaxValue);

    public void Play(string key)
    {
        if (key == "heartbeat")
        {
            foreach (var pulse in _bank.Heart) _effects.Add(new SoundVoice(_rate,_clock,pulse));
        }
        else
        {
            foreach (var n in _bank.Effects[key])
                _effects.Add(new SoundVoice(key,_rate,_clock,n,_random.NextDouble(),_random.NextDouble(),Seed()));
        }
    }

    public void Cancel(string key) => _effects.RemoveAll(voice => voice.Key == key);
    public void SilenceEffects() => _effects.Clear();

    public void Select(int channel, string key, bool immediate)
    {
        var scenes = _scenes[channel-1];
        if (immediate) scenes.Clear();
        bool found = false;
        foreach (var scene in scenes)
        {
            scene.Selected = scene.Key == key;
            found |= scene.Selected;
        }
        if (!found && key.Length > 0) scenes.Add(new Scene(this,key,channel,immediate));
    }

    public void Render(int channel, Span<float> output)
    {
        output.Clear();
        if (channel == 0)
        {
            RenderVoices(_effects,_clock,output);
            _clock += output.Length;
        }
        else
        {
            var scenes = _scenes[channel-1];
            var block = _scratch.AsSpan(0,output.Length);
            for (int i=scenes.Count-1; i>=0; i--)
            {
                var scene = scenes[i];
                block.Clear();
                scene.Render(block,output);
                if (!scene.Selected && scene.Fade == 0) scenes.RemoveAt(i);
            }
        }

        // Simultaneous attacks can exceed unity. Preserve normal levels and
        // apply a smooth knee only to the top 15% of the range.
        for (int i=0; i<output.Length; i++)
        {
            float x = output[i];
            if (Math.Abs(x) > .85f)
                output[i] = MathF.CopySign(.85f + .15f*MathF.Tanh((Math.Abs(x)-.85f)/.15f),x);
        }
    }

    private static void RenderVoices(List<SoundVoice> voices, long position, Span<float> output)
    {
        long end = position+output.Length;
        for (int i=voices.Count-1; i>=0; i--)
        {
            var voice = voices[i];
            if (voice.Start < end) voice.Mix(position,output);
            if (voice.End <= end) voices.RemoveAt(i);
        }
    }

    internal int Voices(int channel)
    {
        if (channel == 0) return _effects.Count;
        int count = 0;
        foreach (var scene in _scenes[channel-1]) count += scene.Voices;
        return count;
    }

    private sealed class Scene
    {
        internal readonly string Key;
        internal bool Selected = true;
        internal int Fade { get; private set; }
        internal int Voices => _voices.Count + _noise.Count;
        private readonly Synthesizer _owner;
        private readonly int _rate, _fadeLength;
        private readonly List<SoundVoice> _voices = [];
        private readonly List<WeatherNoise> _noise = [];
        private readonly List<Recurring> _calls = [];
        private readonly Score? _score;
        private long _at, _nextStep, _step, _nextBreath, _rampEnd;
        private double _breath = 1, _ramp, _drift;
        private sealed class Recurring(string name, Wildlife call)
        {
            public readonly string Name = name;
            public readonly Wildlife Call = call;
            public long At;
        }

        public Scene(Synthesizer synth, string key, int channel, bool immediate)
        {
            _owner = synth;
            _rate = synth._rate;
            _fadeLength = (int)(.8*_rate);
            if (immediate) Fade = _fadeLength;
            Key = key;
            var bank = synth._bank;
            if (channel == 1)
            {
                _score = bank.Scores[bank.Music[key]];
                Schedule(_score.Intro,0);
                _nextStep = Frames(_score.Lead);
                _nextBreath = _rate*5;
            }
            else
            {
                var air = bank.Ambience[key];
                _voices.Add(new SoundVoice(_rate,air.Drone));
                _noise.Add(new WeatherNoise(_rate,"noise",air.Noise,air.HighPass,synth.Seed()));
                if (air.Wind > 0) _noise.Add(new WeatherNoise(_rate,"wind",air.Wind,0,synth.Seed()));
                if (air.Rain) _noise.Add(new WeatherNoise(_rate,"rain",.012,0,synth.Seed()));
                foreach (var name in air.Calls)
                {
                    var call = new Recurring(name,bank.Calls[name]);
                    ScheduleNext(call);
                    _calls.Add(call);
                }
            }
        }

        private long Frames(double seconds) => (long)Math.Round(seconds*_rate);

        private void Schedule(SoundNote[] notes, long at)
        {
            double jitter = _owner._random.NextDouble();
            foreach (var n in notes)
                _voices.Add(new SoundVoice(_rate,at,n,_owner._bank.Patches[n.Patch],jitter));
        }

        private void ScheduleNext(Recurring call) => call.At +=
            Frames(call.Call.Min+(call.Call.Max-call.Call.Min)*_owner._random.NextDouble());

        private void Call(Recurring eventCall)
        {
            // A pair of bird calls or a cluster of insect chirps shares its
            // pitch and duration draws, as in the source scheduler.
            double pitch = _owner._random.NextDouble(), stretch = _owner._random.NextDouble();
            var notes = eventCall.Call.Notes;
            int count = eventCall.Name == "Birds" && _owner._random.NextDouble() >= .4 ? 1 : notes.Length;
            for (int i=0; i<count; i++)
                _voices.Add(new SoundVoice(eventCall.Name,_rate,eventCall.At,notes[i],pitch,stretch,_owner.Seed()));
            ScheduleNext(eventCall);
        }

        public void Render(Span<float> scratch, Span<float> output)
        {
            long end = _at+output.Length;
            if (_score != null)
            {
                while (_nextStep < end)
                {
                    var steps = _score.Steps;
                    Schedule(steps[_step%steps.Length],_nextStep);
                    _step++;
                    // Story cues end their sequence after 32 steps. The original
                    // sustained layer stays until the scene changes.
                    _nextStep = !_score.Loop && _step == 2*steps.Length ? long.MaxValue :
                        Frames(_score.Lead+_step*_score.Step);
                }
            }
            foreach (var call in _calls)
                if (call.At < end) Call(call);
            foreach (var texture in _noise) texture.Mix(scratch);
            RenderVoices(_voices,_at,scratch);
            for (int i=0; i<output.Length; i++, _at++)
            {
                if (_score != null && _at == _nextBreath)
                {
                    _drift += .1;
                    _ramp = (1+Math.Sin(_drift)*.03-_breath)/(2*_rate);
                    _rampEnd = _at+2*_rate;
                    _nextBreath += 5*_rate;
                }
                if (_at < _rampEnd) _breath += _ramp;
                Fade = Math.Clamp(Fade+(Selected ? 1 : -1),0,_fadeLength);
                output[i] += scratch[i]*(float)(_breath*Fade/_fadeLength);
            }
        }
    }
}

// Original playSfx admits up to 32 requests in the trailing 300 ms.
// Dialogue, alarms and combo feedback have their own entry points.
internal sealed class SoundLimit
{
    private readonly Queue<ulong> _recent = new(32);
    public bool Admit(ulong millis)
    {
        while (_recent.Count > 0 && millis-_recent.Peek() > 300) _recent.Dequeue();
        if (_recent.Count == 32) return false;
        _recent.Enqueue(millis);
        return true;
    }
}
