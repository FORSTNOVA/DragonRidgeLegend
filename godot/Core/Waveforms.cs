using System;
using System.Collections.Generic;

namespace DragonRidge;

// A shared set of band-limited periodic waves. Keep the phase continuous
// across mixer blocks and omit partials above the output Nyquist frequency.
internal static class Periodic
{
    public const int Size = 4096;
    private static readonly float[] Sine = new float[Size + 1];
    private static readonly int[] Limits = [1,2,3,4,5,6,7,8,9,10,11,12,14,16,20,24,28,32,40,48,56,64,
        80,96,112,128,160,192,224,256,320,384,448,512,640,768,896,1024,1280,1536,1792,2047];
    private static readonly List<float[]> Square = [], Triangle = [], Saw = [];

    static Periodic()
    {
        for (int i=0; i<Size; i++) Sine[i] = (float)Math.Sin(Math.Tau * i / Size);
        var square = new float[Size+1];
        var triangle = new float[Size+1];
        var saw = new float[Size+1];
        // Build each wave once, retaining snapshots at successively higher bandwidths.
        for (int k=1; k<=Limits[^1]; k++)
        {
            bool odd = (k & 1) != 0;
            float inverse = 1f/k, slope = (k & 2) == 0 ? inverse : -inverse;
            for (int i=0; i<Size; i++)
            {
                float x = Sine[i*k & (Size-1)] * inverse;
                saw[i] += odd ? x : -x;
                if (odd)
                {
                    square[i] += x;
                    triangle[i] += x*slope;
                }
            }
            if (k == Limits[Saw.Count])
            {
                Saw.Add((float[])saw.Clone());
                Triangle.Add((float[])triangle.Clone());
                Square.Add((float[])square.Clone());
            }
        }
        Normalize(Saw);
        Normalize(Square);
        Normalize(Triangle);
    }

    private static void Normalize(List<float[]> levels)
    {
        float peak = 0;
        foreach (var x in levels[^1]) peak = Math.Max(peak,Math.Abs(x));
        foreach (var level in levels)
            for (int i=0; i<Size; i++) level[i] /= peak;
    }

    public static float[] Table(string wave, double hz, int rate)
    {
        if (wave == "sine") return Sine;
        int n = Array.BinarySearch(Limits,(int)(rate / (2*hz)));
        if (n < 0) n = ~n - 1;
        return wave switch
        {
            "sawtooth" => Saw[n], "triangle" => Triangle[n], "square" => Square[n],
            _ => throw new ArgumentException("Unknown oscillator " + wave)
        };
    }
}

// Web Audio uses decibels for low/high-pass Q and a linear Q for band-pass.
internal struct Biquad
{
    private readonly double _b0, _b1, _b2, _a1, _a2;
    private double _z1, _z2;

    public Biquad(int rate, int hz, string mode, double q = 1)
    {
        double w = Math.Tau * hz / rate, c = Math.Cos(w);
        double alpha = Math.Sin(w) / (2 * (mode == "band" ? q : Math.Pow(10,q/20)));
        double inverse = 1 / (1+alpha);
        _a1 = -2*c*inverse;
        _a2 = (1-alpha)*inverse;
        (_b0,_b1,_b2) = mode switch
        {
            "high" => ((1+c)*.5*inverse, -(1+c)*inverse, (1+c)*.5*inverse),
            "low" => ((1-c)*.5*inverse, (1-c)*inverse, (1-c)*.5*inverse),
            "band" => (alpha*inverse,0,-alpha*inverse),
            _ => throw new ArgumentException("Unknown filter " + mode)
        };
    }

    public double Apply(double sample)
    {
        double y = sample * _b0 + _z1;
        _z1 = sample * _b1 - _a1 * y + _z2;
        _z2 = sample * _b2 - _a2 * y;
        return y;
    }
}

// Independent audio randomness. Changing the player's volume, rendering speed
// or sound pack must never advance any gameplay random stream.
internal struct WhiteNoise(uint seed)
{
    private uint _state = seed;
    public double Next()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return _state * (1.0 / 4294967296.0);
    }
}

// Reproduce the engine's 4- or 6-second noise buffer by rewinding its source,
// without retaining a multi-megabyte PCM buffer for every location.
internal sealed class WeatherNoise
{
    private readonly uint _seed;
    private readonly int _length;
    private readonly double _gain;
    private readonly string _kind;
    private WhiteNoise _random;
    private Biquad _filter;
    private int _index;
    private double _walk;

    public WeatherNoise(int rate, string kind, double gain, int cutoff, uint seed)
    {
        _kind = kind;
        _seed = seed;
        _gain = gain;
        _random = new WhiteNoise(seed);
        _length = rate * (kind == "wind" ? 6 : 4);
        _filter = kind switch
        {
            "wind" => new Biquad(rate,400,"band",.3),
            "rain" => new Biquad(rate,3000,"high",.4),
            "noise" => new Biquad(rate,cutoff,"high"),
            _ => throw new ArgumentException("Unknown atmosphere " + kind)
        };
    }

    public void Mix(Span<float> samples)
    {
        for (int i=0; i<samples.Length; i++)
        {
            double r = _random.Next();
            double input = _kind switch
            {
                "wind" => Math.Sin(_index*.001 + Math.Sin(_index*.003)*3) * (r*.3+.7),
                "rain" => (r*2-1)*.3,
                _ => _walk = Math.Clamp(_walk+(r-.5)*.02,-1,1)
            };
            samples[i] += (float)(_gain * _filter.Apply(input));
            if (++_index == _length)
            {
                _index = 0;
                _walk = 0;
                _random = new WhiteNoise(_seed);
            }
        }
    }
}
