using Godot;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace DragonRidge;

// A single producer feeds the three Godot ring buffers. Loading a save or
// building a screen on the main thread must not stall the audio clock. Only
// the playback resources cross threads, never a Node or the game model.
internal sealed class SynthOutput : IDisposable
{
    private readonly AudioStreamGenerator[] _streams = new AudioStreamGenerator[3];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[3];
    private readonly AudioStreamGeneratorPlayback[] _outputs = new AudioStreamGeneratorPlayback[3];
    private readonly ConcurrentQueue<Action<Synthesizer>> _pending = new();
    private readonly int[] _reserve = new int[3];
    private readonly bool[] _muted = new bool[3];
    private readonly ManualResetEventSlim _done = new(false,0);
    private readonly Task _producer;
    public SoundCue Cue { get; private set; } = new("","");
    public string LastEffect { get; private set; } = "";
    public int Skips => _outputs[0].GetSkips()+_outputs[1].GetSkips()+_outputs[2].GetSkips();
    public AggregateException? Failure => _producer.Exception;

    public SynthOutput(Node parent, SoundBank bank)
    {
        int rate = (int)AudioServer.GetMixRate();
        var synth = new Synthesizer(bank,rate,new Random());
        // Device callbacks consume whole Godot mix blocks. In particular
        // the Dummy driver asks for 4096 frames at once. Queue one device
        // period plus 25 ms, not the ring's entire power-of-two capacity.
        double period = AudioServer.GetTimeSinceLastMix()+AudioServer.GetTimeToNextMix();
        int frames = (int)Math.Round(period*rate);
        int block = Synthesizer.Block;
        int queued = ((frames+block-1)/block + (int)Math.Ceiling(.025*rate/block))*block;
        Vector2[] start = new Vector2[queued];
        string[] buses = ["Master","RidgeMusic","RidgeAir"];
        for (int i=0; i<3; i++)
        {
            var stream = new AudioStreamGenerator { MixRate = rate, BufferLength = (queued+block)/(float)rate };
            var player = new AudioStreamPlayer { Stream = stream, Bus = buses[i], Name = $"Synth{i}" };
            parent.AddChild(player);
            player.Play();
            _streams[i] = stream;
            _players[i] = player;
            var output = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
            _outputs[i] = output;
            _reserve[i] = output.GetFramesAvailable()-queued;
            if (!output.PushBuffer(start))
                throw new InvalidOperationException($"Cannot prime channel {i} with {queued} frames.");
        }
        _producer = Task.Factory.StartNew(() => Feed(synth), TaskCreationOptions.LongRunning);
    }

    private void Feed(Synthesizer synth)
    {
        float[] mono = new float[Synthesizer.Block];
        Vector2[] stereo = new Vector2[Synthesizer.Block];
        do
        {
            while (_pending.TryDequeue(out var action)) action(synth);
            for (int channel=0; channel<_outputs.Length; channel++)
            {
                var target = _outputs[channel];
                int frames = target.GetFramesAvailable()-_reserve[channel];
                for (; frames >= Synthesizer.Block; frames -= Synthesizer.Block)
                {
                    // Keep the playback queues moving while muted. A paused ring
                    // buffer could leak the previous scene when volume returns.
                    if (Volatile.Read(ref _muted[channel])) Array.Clear(mono);
                    else synth.Render(channel,mono);
                    for (int i=0; i<mono.Length; i++) stereo[i] = new Vector2(mono[i],mono[i]);
                    if (!target.PushBuffer(stereo))
                        throw new InvalidOperationException($"Audio buffer rejected channel {channel}.");
                }
            }
        } while (!_done.Wait(4));
    }

    public void SetVolume(int channel, float gain)
    {
        _players[channel].VolumeLinear = .8f * gain;
        Volatile.Write(ref _muted[channel],gain == 0);
        if (channel == 0 && gain == 0) SilenceEffects();
    }

    public void Play(string key)
    {
        LastEffect = key;
        _pending.Enqueue(engine => engine.Play(key));
    }

    public void SilenceEffects()
    {
        LastEffect = "";
        _pending.Enqueue(engine => engine.SilenceEffects());
    }

    public void Cancel(string key) => _pending.Enqueue(engine => engine.Cancel(key));

    public void Select(SoundCue cue, bool immediate)
    {
        if (immediate || cue.Music != Cue.Music)
            _pending.Enqueue(engine => engine.Select(1,cue.Music,immediate || Volatile.Read(ref _muted[1])));
        if (immediate || cue.Ambience != Cue.Ambience)
            _pending.Enqueue(engine => engine.Select(2,cue.Ambience,immediate || Volatile.Read(ref _muted[2])));
        Cue = cue;
    }

    public void Dispose()
    {
        _done.Set();
        try { _producer.GetAwaiter().GetResult(); }
        finally
        {
            _done.Dispose();
            for (int i=0; i<_outputs.Length; i++)
            {
                _players[i].Stop();
                _outputs[i].Dispose();
                _players[i].Stream = null;
                _streams[i].Dispose();
            }
        }
    }
}
