using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DragonRidge;

// The bank is an export of the original engine's scheduling calls. No JavaScript,
// expressions or executable mod content is evaluated by the player.
internal readonly record struct LevelPoint(double At, double Level);
internal sealed record Instrument(string Wave, double Length, int LowPass, LevelPoint[] Points);
internal readonly record struct SoundNote(int Patch, double At, double Hz, double Spread);
internal sealed record Score(bool Loop, double Lead, double Step, SoundNote[] Intro, SoundNote[][] Steps);
internal readonly record struct Hit(string Wave, double At, double Hz, double Gain, double Length, double Spread, double Stretch);
internal sealed record Habitat(double Drone, double Wind, bool Rain, string[] Calls, double Noise, int HighPass);
internal sealed record Wildlife(double Min, double Max, Hit[] Notes);
internal readonly record struct Pulse(double At, double Length, double Hz, double EndHz, double Glide, double Gain, double Decay, double Scale);

internal sealed record SoundBank(
    Dictionary<string, string> Music, Dictionary<string, Score> Scores, Instrument[] Patches,
    Dictionary<string, Habitat> Ambience, Dictionary<string, Wildlife> Calls,
    Dictionary<string, Hit[]> Effects, Dictionary<string, string> Speakers, Pulse[] Heart)
{
    public static SoundBank Read(string json)
    {
        var result = JsonSerializer.Deserialize<SoundBank>(json, new JsonSerializerOptions
        {
            RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true, AllowDuplicateProperties = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Missing Synth.json bank.");
        result.Validate();
        return result;
    }

    private void Validate()
    {
        static void Check(bool valid, string key)
        {
            if (!valid) throw new InvalidDataException($"Invalid Synth.json entry: {key}.");
        }

        static bool Oscillator(string type) => type is "sine" or "triangle" or "square" or "sawtooth";
        static bool Pitch(double hz, double spread) => hz > 0 && spread >= 0 && hz + spread < 8000;
        static bool ValidHits(Hit[] notes) => notes.Length > 0 && notes.All(n =>
            (Oscillator(n.Wave) || n.Wave == "noise") && Pitch(n.Hz, n.Spread) && n.At is >= 0 and < 5 &&
            n.Length > 0 && n.Stretch >= 0 && n.Length + n.Stretch < 5 && n.Gain is > 0 and <= 1);

        Check(SoundCue.MusicKeys.ToHashSet().SetEquals(Music.Keys), "music keys");
        Check(SoundCue.AmbienceKeys.ToHashSet().SetEquals(Ambience.Keys), "ambient keys");
        Check(Scores.Keys.ToHashSet().SetEquals(Music.Values), "music programs");
        for (int i = 0; i < Patches.Length; i++)
        {
            var p = Patches[i];
            Check(p != null && Oscillator(p.Wave) && p.Length is >= 0 and < 8 && p.LowPass is >= 0 and < 8000 &&
                p.Points.Length >= 2 && p.Points[0].At == 0 && p.Points.All(v => v.Level is >= 0 and <= 1) &&
                p.Points.Zip(p.Points.Skip(1)).All(pair => pair.First.At < pair.Second.At) &&
                p.Points[^1].At < 8 && (p.Length == 0 || p.Points[^1].At <= p.Length), $"patch {i}");
        }
        bool Valid(SoundNote n) => n.Patch >= 0 && n.Patch < Patches.Length && n.At is >= 0 and < 8 && Pitch(n.Hz,n.Spread);
        foreach (var (id, score) in Scores)
            Check(score != null && score.Step is > .02 and < 8 && score.Lead is >= 0 and < 8 &&
                score.Intro.Length > 0 && score.Intro.All(Valid) && score.Steps.Length == 16 &&
                score.Steps.All(step => step is { Length: > 0 } && step.All(n => Valid(n) && Patches[n.Patch].Length > 0)), id);
        foreach (var (id, air) in Ambience)
            Check(air != null && Pitch(air.Drone,0) && air.Noise is > 0 and < 1 && air.Wind is >= 0 and < 1 &&
                air.HighPass is > 0 and < 8000 && air.Calls.All(Calls.ContainsKey), id);
        foreach (var (id, call) in Calls)
            Check(call != null && call.Min > 0 && call.Max >= call.Min && ValidHits(call.Notes), id);
        var expected = SoundCue.EffectKeys.Concat(SoundCue.ExtraKeys).Append("critical_alarm")
            .Concat(Enumerable.Range(1,13).Select(i => "combo_" + i))
            .Concat(Enumerable.Range(1,9).Select(i => "break_" + i));
        Check(expected.ToHashSet().SetEquals(Effects.Keys), "effect keys");
        foreach (var (id, notes) in Effects) Check(notes != null && ValidHits(notes), id);
        Check(Speakers.Count > 0 && Speakers.All(x => x.Key.Length > 0 && Effects.ContainsKey("voice_" + x.Value)), "speakers");
        Check(Heart.Length == 2 && Heart.All(n => Pitch(n.Hz,0) && Pitch(n.EndHz,0) && n.At is >= 0 and < 1 &&
            n.Length is > 0 and < 1 && n.Glide > 0 && n.Glide <= n.Length && n.Decay > 0 && n.Decay <= n.Length &&
            n.Gain is > 0 and <= 1 && n.Scale is > 0 and <= 1), "heartbeat");
    }

    public string Dialogue(string name)
    {
        foreach (var (token, voice) in Speakers)
            if (name.Contains(token, StringComparison.Ordinal)) return "voice_" + voice;
        // playDialogueTone assigns the adult tone to speakers not in its name map.
        return "voice_male";
    }
}
