using System;

namespace DragonRidge;

// One scheduled oscillator or decaying noise burst. Positions are in samples;
// callbacks and video frames do not determine note lengths.
internal sealed class SoundVoice
{
    public readonly string Key;
    public readonly long Start, End;
    private readonly int _rate;
    private readonly float[]? _wave;
    private readonly bool _lowPass;
    private readonly double _glideFactor, _decayFactor;
    private readonly int _glideFrames, _decayFrames;
    private readonly int _offset, _firstQuantum;
    private readonly long _noiseGainStart;
    private readonly double _initialStep, _shift;
    private readonly LevelPoint[]? _points;
    private double _phase, _step, _level, _slope;
    private int _point, _nextPoint;
    private WhiteNoise _random;
    private Biquad _filter;

    private static int Frames(double seconds, int rate) => (int)Math.Round(seconds * rate);

    private SoundVoice(string key, int rate, long start, double length, string shape, double hz)
    {
        Key = key;
        Start = start;
        _rate = rate;
        End = length == 0 ? long.MaxValue : start + Frames(length,rate);
        if (shape != "noise")
        {
            _wave = Periodic.Table(shape,hz,rate);
            _step = hz * Periodic.Size / rate;
        }
    }

    public SoundVoice(string key, int rate, long start, Hit n, double pitch, double stretch, uint seed)
        : this(key,rate,start+Frames(n.At,rate),n.Length+n.Stretch*stretch,n.Wave,n.Hz+n.Spread*pitch)
    {
        _level = n.Gain;
        _decayFrames = (int)(End-Start);
        _decayFactor = Math.Pow(.001/_level,1d/_decayFrames);
        if (n.Wave == "noise")
        {
            // Buffer sources round a near-integral onset to the sample. Inside
            // a Web Audio block the GainNode's set event takes effect on the
            // first sample at or after its time. At a block boundary it is
            // already active. These differ for the delayed fire burst at 44.1 kHz.
            int at = Frames(n.At,rate);
            _noiseGainStart = at%128 == 0 ? Start : start+(long)Math.Ceiling(n.At*rate);
            _random = new WhiteNoise(seed);
            _filter = new Biquad(rate,(int)Math.Round(n.Hz+n.Spread*pitch),"high");
        }
    }

    public SoundVoice(int rate, long start, Pulse p)
        : this("heartbeat",rate,start+Frames(p.At,rate),p.Length,"sine",p.Hz)
    {
        _level = p.Gain*p.Scale;
        _decayFrames = Frames(p.Decay,rate);
        _decayFactor = Math.Pow(.001/p.Gain,1d/_decayFrames);
        _glideFrames = Frames(p.Glide,rate);
        _glideFactor = Math.Pow(p.EndHz/p.Hz,1d/_glideFrames);
        // Chromium consumes the pitch automation array from index zero in
        // a partial first render quantum. A delayed pulse at 44.1 kHz starts
        // 72 frames into the 128-frame block, leaving 56 frames at 440 Hz.
        _offset = Frames(p.At,rate)%128;
        _firstQuantum = (128-_offset)%128;
        _initialStep = 440d * Periodic.Size / rate;
        _shift = Math.Pow(_glideFactor,-_offset);
    }

    public SoundVoice(int rate, long start, SoundNote note, Instrument patch, double jitter)
        : this("",rate,start+Frames(note.At,rate),patch.Length,patch.Wave,note.Hz+note.Spread*jitter)
    {
        _points = patch.Points;
        _lowPass = patch.LowPass > 0;
        if (_lowPass) _filter = new Biquad(rate,patch.LowPass,"low");
    }

    public SoundVoice(int rate, double drone) : this("",rate,0,0,"sine",drone) => _level = .02;

    private void AdvanceEnvelope()
    {
        var points = _points!;
        var current = points[_point++];
        _level = current.Level;
        if (_point == points.Length)
        {
            _slope = 0;
            _nextPoint = -1;
        }
        else
        {
            var target = points[_point];
            int from = _nextPoint;
            _nextPoint = Frames(target.At,_rate);
            _slope = (target.Level-_level)/(_nextPoint-from);
        }
    }

    public void Mix(long position, Span<float> samples)
    {
        int first = (int)Math.Max(0,Start-position);
        int limit = (int)Math.Min(samples.Length,End-position);
        if (_wave == null)
        {
            for (int i=first; i<limit; i++)
            {
                double rest = (End-position-i)/(double)_decayFrames;
                double gain = position+i < _noiseGainStart ? 1 : _level;
                samples[i] += (float)(_filter.Apply((_random.Next()*2-1)*rest*rest)*gain);
                _level *= _decayFactor;
            }
            return;
        }
        for (int i=first; i<limit; i++)
        {
            long age = position+i-Start;
            if (_points != null && age == _nextPoint) AdvanceEnvelope();
            int idx = (int)_phase;
            double value = (_wave[idx] + (_wave[idx+1]-_wave[idx])*(_phase-idx))*_level;
            samples[i] += (float)(_lowPass ? _filter.Apply(value) : value);
            _phase += age >= _firstQuantum ? _step : age < _offset ? _initialStep : _step*_shift;
            if (_phase >= Periodic.Size) _phase -= Periodic.Size;
            if (age < _glideFrames) _step *= _glideFactor;
            if (age < _decayFrames) _level *= _decayFactor;
            else _level += _slope;
        }
    }
}
