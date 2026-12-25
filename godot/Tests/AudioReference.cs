using System.Runtime.InteropServices;
using DragonRidge;

static class AudioReference
{
    private sealed class FixedSource : Random
    {
        public override double NextDouble() => .5;
        public override int Next(int minValue, int maxValue) => 37;
    }

    public static void Compare()
    {
        var bank = SoundBank.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Synth.json")));
        using var input = new BinaryReader(Console.OpenStandardInput());
        float[] buffer = new float[Synthesizer.Block];
        var groups = new[]{bank.Effects.Keys.Append("heartbeat").ToArray(),bank.Music.Keys.ToArray(),bank.Ambience.Keys.ToArray()};
        int failed = 0;
        foreach (int rate in new[]{44100,48000})
        foreach (int channel in new[]{0,1,2})
        {
            var synth = new Synthesizer(bank,rate,new FixedSource());
            double minCorrelation = 1, maxLevelError = 0;
            foreach (var expected in groups[channel])
            {
                int hz = input.ReadInt32(), bus = input.ReadInt32(), frames = input.ReadInt32();
                string key = input.ReadString();
                if (hz != rate || channel != bus || expected != key || frames < rate || frames > 20 * rate)
                    throw new InvalidDataException($"Unexpected audio reference {key}/{hz} at {bus}.");
                var reference = new float[frames];
                input.BaseStream.ReadExactly(MemoryMarshal.AsBytes(reference.AsSpan()));
                if (channel==0)
                {
                    synth.SilenceEffects();
                    synth.Play(key);
                }
                else synth.Select(channel,key,true);
                double a=0,b=0,c=0;
                for (int pos=0; pos<frames; pos+=buffer.Length)
                {
                    var block = buffer.AsSpan(0,Math.Min(buffer.Length,frames-pos));
                    synth.Render(channel,block);
                    for (int i=0; i<block.Length; i++)
                    {
                        double x = reference[pos+i], y = block[i];
                        a += x*x;
                        b += y*y;
                        c += x*y;
                    }
                }
                double similarity = c/Math.Sqrt(a*b), db = Math.Abs(10*Math.Log10(a/b));
                if (!(similarity >= .99 && db < .1))
                {
                    Console.Error.WriteLine($"MISMATCH {rate} {key} corr {similarity:F6} RMS error {db:F4} dB");
                    failed++;
                }
                minCorrelation = Math.Min(minCorrelation,similarity);
                maxLevelError = Math.Max(maxLevelError,db);
            }
            Console.WriteLine($"WebAudio rate={rate} channel={channel} N={groups[channel].Length} min correlation={minCorrelation:F6} max RMS difference={maxLevelError:F5}dB");
        }
        if (failed > 0) throw new InvalidDataException($"Web Audio reference mismatches: {failed}.");
    }
}
