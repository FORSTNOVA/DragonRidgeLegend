using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckSynth()
    {
        using var tap = new AudioEffectCapture { BufferLength = 2 };
        int index = AudioServer.GetBusEffectCount(0);
        AudioServer.AddBusEffect(0,tap);
        int rate = (int)AudioServer.GetMixRate();

        // Read actual stereo samples after the bus filters and user volumes.
        // This clock is independent of accelerated video frames.
        async Task<double> Rms(string label, int ms, int skip)
        {
            int count = rate*ms/1000, start = rate*skip/1000;
            ulong due = Time.GetTicksMsec()+5000;
            while (!tap.CanGetBuffer(count))
            {
                Require(Time.GetTicksMsec() < due,$"Mixer stalled during {label} at {tap.GetFramesAvailable()} frames.");
                await Frame();
            }
            var block = tap.GetBuffer(count);
            double total = 0;
            int silentRun = 0, longest = 0;
            for (int i=start; i<block.Length; i++)
            {
                var frame = block[i];
                Require(frame.IsFinite() && frame.X == frame.Y && Math.Abs(frame.X) <= 1,"Invalid synth output in " + label);
                total += frame.X*frame.X;
                silentRun = frame.X==0 ? silentRun+1 : 0;
                longest = Math.Max(silentRun,longest);
            }
            double rms = Math.Sqrt(total/(count-start));
            GD.Print($"DRL_MIX {label} rms={rms:F7} silent_run={longest}");
            if (label is "mines" or "forest_rain" or "rain replay" or "independent ambience" or "title resumed")
                Require(longest < 128, $"Unexpected {longest}-sample gap in {label}");
            return rms;
        }

        try
        {
            Require(_layers.Count == 0 && _sounds.Count == 0 && _native.Cue == new SoundCue("bgm_title",""),
                "Expected stock synthesizer");
            Require(Library.SelectMany(g => g).Select(item => item.Key).Order()
                .SequenceEqual(_bank.Music.Keys.Concat(_bank.Ambience.Keys).Concat(_bank.Effects.Keys)
                    .Append("heartbeat").Order()),"listening room and synth bank disagree");
            await Shortcut(Key.O,"Options");
            await Press("Addons","Addons");
            await Shortcut(Key.T,"Listening");
            tap.ClearBuffer();
            Require(await Rms("stop",340,230)<.000001,"title or click leaked into audition");
            int skips = _native.Skips;
            await Shortcut(Key.Key8,"Listening");
            Require(_listened!.Key=="bgm_zone_mines" && _native.Cue.Music == _listened.Key,"mine selection");
            tap.ClearBuffer();
            Require(await Rms("mines",550,180)>.0001,"silent mines");
            await Capture("Music");
            await Shortcut(Key.Right,"Listening");
            await Press("Sample14","Listening");
            Require(_listened.Key=="bgm_battle_final" && _native.Cue.Ambience=="","final battle sample");
            await Shortcut(Key.Tab,"Listening");
            await Press("NextPage","Listening");
            await Press("Sample10","Listening");
            Require(_listened.Key=="forest_rain" && _native.Cue==new SoundCue("","forest_rain"),"rain selection");
            tap.ClearBuffer();
            Require(await Rms("forest_rain",490,170)>.0004,"silent rain");
            Require(_outputLevel!.Size.X > 0 && _outputDb!.Text.EndsWith(" dBFS",StringComparison.Ordinal),
                "meter did not detect rain output");
            await Capture("Listening");
            await Shortcut(Key.Space,"Listening");
            tap.ClearBuffer();
            Require(await Rms("rain stopped",380,220)<.000001,"rain after stop");
            Require(_outputLevel!.Size.X == 0,"level meter after stop");
            await Shortcut(Key.Enter,"Listening");
            tap.ClearBuffer();
            Require(await Rms("rain replay",420,180)>.0004,"no rain replay");
            await Press("Group2","Listening");
            await Press("StopSound","Listening");
            tap.ClearBuffer();
            Require(await Rms("before attack",330,220)<.000001,"sample was not isolated");
            tap.ClearBuffer();
            await Press("Sample0","Listening");
            Require(_native.LastEffect=="sfx_attack_crit" && await Rms("attack",380,0)>.001,"attack onset");
            tap.ClearBuffer();
            Require(await Rms("attack tail",350,240)<.000001,"attack did not stop");
            await Press("Group3","Listening");
            await Press("Sample3","Listening");
            Require(_native.LastEffect=="sfx_skill_whirlwind_slash","named skill");
            await Shortcut(Key.Right,"Listening");
            tap.ClearBuffer();
            await Press("Sample10","Listening");
            Require(_native.LastEffect=="heartbeat" && await Rms("heartbeat",470,0)>.001,"heartbeat playback");
            await Press("Sample11","Listening");
            Require(_native.LastEffect=="critical_alarm","alarm playback");
            await Press("Group4","Listening");
            await Press("Sample6","Listening");
            Require(_native.LastEffect=="voice_dragon","dragon tone");
            await Shortcut(Key.Tab,"Listening");
            await Shortcut(Key.Right,"Listening");
            await Shortcut(Key.Right,"Listening");
            await Press("Sample21","Listening");
            Require(_native.LastEffect=="break_9","combo page");
            await Shortcut(Key.Left,"Listening");
            await Press("Sample12","Listening");
            Require(_native.LastEffect=="combo_13","combo cap");
            await Shortcut(Key.Escape,"Addons");
            Require(_native.Cue == new SoundCue("bgm_title",""),"return did not restore title");
            await Press("Back","Options");
            await Press("Mute","Options");
            await Press("Addons","Addons");
            await Press("Listen","Listening");
            await Press("Sample1","Listening");
            await Capture("Silent");
            tap.ClearBuffer();
            Require(_quiet && await Rms("mute",490,240)<.000001,"sound despite mute");
            await Press("Back","Addons");
            await Press("Back","Options");
            await Press("Mute","Options");
            await Press("Back","Title");
            tap.ClearBuffer();
            Require(!_quiet && await Rms("title resumed",790,430)>.0001,"silent title after unmuting");

            await Press("Options","Options");
            int music = _volumes[1];
            for (int i=0;i<music;i+=5) await Press("Less1","Options");
            await Press("Addons","Addons");
            await Press("Listen","Listening");
            await Press("Sample2","Listening");
            tap.ClearBuffer();
            Require(!_quiet && _volumes[1]==0 && await Rms("music zero",450,210)<.000001,"music at zero");
            await Press("Group1","Listening");
            await Press("Sample0","Listening");
            tap.ClearBuffer();
            Require(await Rms("independent ambience",460,200)>.0004,"music volume affected the air");
            await Press("Back","Addons");
            await Press("Back","Options");
            for (int i=0;i<music;i+=5) await Press("More1","Options");
            await Press("Back","Title");
            GD.Print("DRL_BUFFER driver=",AudioServer.GetDriverName()," skips=",_native.Skips-skips);
            Require(_native.Skips == skips,"generator underrun in active playback");
            await Press("New","TrialRules");
            await Press("Standard","Story");
            for (int page=0;page<4;page++) await Shortcut(Key.Space,"Story");
            Require(_native.LastEffect=="voice_elder","opening dialogue did not select the elder tone");
            await Press("Skip","Village");
            byte[] before = File.ReadAllBytes(_mainSave);
            var source = _cue;
            await Press("Pause","Options");
            await Press("Addons","Addons");
            await Press("Listen","Listening");
            await Press("Sample3","Listening");
            await Press("Back","Addons");
            Require(_native.Cue == source && _cue == source,"village cue was not restored");
            await Press("Back","Options");
            await Press("Back","Village");
            Require(File.ReadAllBytes(_mainSave).SequenceEqual(before),"audition changed the game");
            GD.Print("DRL_SYNTH_PASS rate=",rate," channels=3 library=157 keys, stop, replay, alerts, mute, restore");
        }
        finally { AudioServer.RemoveBusEffect(0,index); }
    }
}
