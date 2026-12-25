using System.Text.Json;
using System.Text.Json.Nodes;
using DragonRidge;

static class SynthCases
{
    private sealed record Route(string Art, string Music, string Ambience);

    public static void Verify(Chapter chapter, Action<bool,string> check)
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Synth.json"));
        var bank = SoundBank.Read(json);
        check(bank.Music.Count==17 && bank.Scores.Count==16 && bank.Ambience.Count==22 &&
            bank.Effects.Count==117 && bank.Calls.Count==5,"original synth programs");
        check(bank.Music["bgm_zone_mines"] != bank.Music["bgm_town_ashford"] &&
            bank.Music["bgm_zone_underground"] == bank.Music["bgm_zone_cavern"],"original score routing");
        foreach (var (name,voice) in bank.Speakers)
            check(bank.Dialogue("「"+name+"」")=="voice_"+voice,"speaker "+name);
        check(bank.Dialogue("路人")=="voice_male","unlisted speaker tone");
        foreach (var key in SoundCue.EffectKeys.Concat(SoundCue.AlertKeys).Concat(SoundCue.ExtraKeys))
            check(SoundCue.OneShot(key),"one shot or alert "+key);

        var classic = Adventure.Begin(chapter,7,true);
        classic.ReadPage(true);
        var routes = JsonSerializer.Deserialize<Route[]>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory,"Fixtures","AudioRoutes.json")))!;
        check(routes.Length==60,"four seasons at fifteen original locations");
        for (int i=0; i<routes.Length; i++)
        {
            var route = routes[i];
            classic.S.Week = (i%4)*12;
            var cue = classic.SoundFor(route.Art);
            check(cue == new SoundCue(route.Music,route.Ambience),$"original scene {route.Art}/{classic.Season}");
        }

        var gate = new SoundLimit();
        for (int n=0;n<32;n++) check(gate.Admit(1000),"burst limit");
        check(!gate.Admit(1300) && gate.Admit(1301),"trailing 300ms voice limit");

        void Reject(Action<JsonNode> damage, string description)
        {
            var root = JsonNode.Parse(json)!;
            damage(root);
            try { SoundBank.Read(root.ToJsonString()); }
            catch (Exception error) when (error is JsonException or InvalidDataException)
            {
                check(error.Message.Length>0,description);
                return;
            }
            throw new Exception("Accepted malformed sound bank: "+description);
        }
        Reject(root => root["Ambience"]!.AsObject().Remove("forest"),"missing habitat");
        Reject(root => root["Effects"]!["sfx_ui_hover"]![0]!["Wave"]="missing","unknown oscillator");
        Reject(root => root["Effects"]!["sfx_skill_dragon_qi"]=new JsonArray(),"empty effect");
        Reject(root => root["Patches"]![0]!["Points"]![1]!["At"]=0,"zero-duration automation");
        Reject(root => root["Scores"]!["bgm_title"]!["Steps"]![0]![1]!["Patch"]=-1,"bad patch index");
        Reject(root => root["Calls"]!["Birds"]!["Min"]=0,"invalid recurring event");
        Reject(root => root["Heart"]![0]!["Glide"]=-.1,"negative pitch ramp");
        Reject(root => root["Music"]!["bgm_zone_mines"]="ghost","unknown music program");
        Reject(root => root["Effects"]!["heartbeat"]=new JsonArray(),"duplicate alert");
        Reject(root => root["Speakers"]!["玛莎"]="unknown","unknown voice");
        Reject(root => root["Patches"]![0]!["Script"]="unexpected","unexpected executable field");

        const int rate = 44100;
        var synth = new Synthesizer(bank,rate,new Random(212));
        float[] buffer = new float[Synthesizer.Block];
        double Energy(int channel, int frames)
        {
            double sum=0;
            for (int at=0;at<frames;at+=buffer.Length)
            {
                var block = buffer.AsSpan(0,Math.Min(buffer.Length,frames-at));
                synth.Render(channel,block);
                foreach (var x in block)
                {
                    if (!(Math.Abs(x)<=1)) throw new Exception("Invalid sample on "+channel);
                    sum += x*x;
                }
            }
            return sum;
        }

        foreach (var key in bank.Effects.Keys.Append("heartbeat"))
        {
            synth.Play(key);
            check(Energy(0,rate*2)>0 && synth.Voices(0)==0 && Energy(0,512)==0,"bounded "+key);
        }
        foreach (var key in bank.Music.Keys)
        {
            synth.Select(1,key,true);
            check(Energy(1,rate*3)>0 && synth.Voices(1)<=16,"score "+key);
        }
        foreach (var key in bank.Ambience.Keys)
        {
            synth.Select(2,key,true);
            check(Energy(2,rate)>0 && synth.Voices(2)<=6,"habitat "+key);
        }

        synth.Play("sfx_dragon_roar");
        synth.Play("heartbeat");
        synth.Cancel("heartbeat");
        check(Energy(0,rate/5)>0,"selective cancellation silenced action");
        synth.SilenceEffects();
        check(Energy(0,rate)==0,"echo after mute");
        for (int i=0;i<32;i++) synth.Play("sfx_boss_victory");
        check(Energy(0,2*rate)>0 && synth.Voices(0)==0,"polyphonic release and peak limit");

        // Crossfading the same key must not restart the title introduction.
        foreach (int channel in new[]{1,2})
        {
            string key = channel==1 ? "bgm_title" : "forest_night";
            var other = new Synthesizer(bank,rate,new Random(101));
            var twin = new Synthesizer(bank,rate,new Random(101));
            other.Select(channel,key,false);
            twin.Select(channel,key,false);
            float[] sibling = new float[buffer.Length];
            for (int i=0;i<300;i++)
            {
                if (i==100) twin.Select(channel,key,false);
                other.Render(channel,buffer);
                twin.Render(channel,sibling);
                if (!buffer.SequenceEqual(sibling)) throw new Exception("Same scene restarted "+key);
            }
            twin.Select(channel,"",false);
            twin.Render(channel,sibling);
            check(sibling.Any(x=>x!=0),"unexpected hard cut "+key);
            for (int i=0;i<80;i++) twin.Render(channel,sibling);
            check(twin.Voices(channel)==0 && sibling.All(x=>x==0),"voice after fade "+key);
        }
        // Cover both phrase endings, sustained voices, drift, repeat calls and
        // the natural ends of the wind and rain noise buffers.
        synth.Select(1,"bgm_story_revelation",true);
        synth.Select(2,"forest_night",true);
        for (int second=0;second<120;second++)
            check(Energy(1,rate)>0 && Energy(2,rate)>0 && synth.Voices(1)<=16 && synth.Voices(2)<=7,
                "unbounded scene voices at "+second);
        check(synth.Voices(1)==4,"story must retain only sub and pad after its last step");
        synth.Select(1,"bgm_battle_boss",true);
        check(Energy(1,rate*60)>0 && synth.Voices(1) is >4 and <=16,"looping battle");
        for (int i=0;i<400;i++)
        {
            synth.Select(1,SoundCue.MusicKeys[i%17],false);
            synth.Select(2,SoundCue.AmbienceKeys[i%22],false);
            Energy(1,1024);
            Energy(2,1024);
        }
        synth.Select(1,"",false);
        synth.Select(2,"",false);
        Energy(1,rate);
        Energy(2,rate);
        check(synth.Voices(1)+synth.Voices(2)==0 && Energy(1,2048)+Energy(2,2048)==0,
            "voice or scheduler survived 400 scene changes");
        Console.WriteLine("PASS 157 synth entries, 120s ambient/story, 60s battle, 400 transitions, invalid banks, limits");
    }
}
