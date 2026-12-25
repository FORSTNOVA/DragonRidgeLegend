using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private bool _testPack;

    private async Task CheckOriginalMod()
    {
        _testSeed=1499;
        await Frame();
        Require(_variant.Length==16 && _art.Count==5 && _data.Foes.Length==43 &&
            _data.Opening[4].Body.Contains("前爪") && _data.World.Quests[0].Name=="林边的脚印","original data pack");
        Require(_native.Cue.Music == "bgm_title" && _sounds.Count == 5 &&
            _sounds["sfx_slash"].Stream == _sounds["sfx_attack_hit"].Stream &&
            _sounds.Values.Select(effect => effect.Stream).Distinct().Count() == 4,"short sounds pack");
        await Press("New","TrialRules");
        Require(_sounds["sfx_ui_confirm"].Playing,"short sounds missing click");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Press("ShopGear","Armory");
        await Press("WeaponNext","Armory");
        await Press("ArmorNext","Armory");
        Require(_game.Greeting("hans").Contains("灰狼") && !_buttons.ContainsKey("Blade"),"second shelf and dialogue");
        await Capture("AddedStock");
        await Press("Weapons","Armory");
        await Shortcut(Key.Right,"Armory");
        Require(_page.GetChildren().OfType<TextureRect>().Any(i=>i.Texture==_art["weapons/ash"]),"weapon icon");
        await Shortcut(Key.Left,"Armory");
        await Press("WeaponNext","Armory");
        await Press("Weapon4","Village");
        await Press("ShopGear","Armory");
        await Press("Remedies","Armory");
        Require(_page.GetChildren().OfType<TextureRect>().Any(i=>i.Texture==_art["npc/npc_martha"]),"Martha portrait");
        await Press("Armors","Armory");
        await Shortcut(Key.Right,"Armory");
        await Press("Armor5","Village");
        Require(_game.WeaponBonus==4 && _game.ArmorBonus==1 && Hero.Gold==4,"gear stats");
        await Press("Explore","Destination");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        await Reload("Battle");
        Require(_game.Foe.Key=="ash_wolf" && _game.Battle.Health==24 &&
            ((TextureRect)_page.GetChild(0)).Texture==_art["res://Art/Whisper.png"] &&
            ((AtlasTexture)_opponent.GetChildren().OfType<TextureRect>().Single().Texture).Atlas==_art["enemies/ash_wolf"],
            "new foe and original battle art after reload");
        Require(_mainSave.EndsWith("."+_variant+".json",StringComparison.Ordinal),"isolated original package slot");
        GD.Print("DRL_ORIGINAL_MOD_PASS 9 tables, 5 images, four optional effects, two stock pages, new gear, dialogue, creature and reload");
    }

    private async Task CheckExtensions()
    {
        await Frame();
        await Frame();
        if (_safeMode)
        {
            Require(_variant == "" && _layers.Count == 0 && _sounds.Count == 0 && _native.Cue.Music == "bgm_title" && _art.Count == 0 && _data.Foes[1].Hp == 25 &&
                Path.GetFileName(_mainSave) == "journey.json", "external content active in safe mode");
            GD.Print("DRL_SAFE_PASS original data, graphics, audio and save path");
            return;
        }

        var title = _layers["bgm_title"];
        var town = _layers["bgm_town_ashford"];
        var air = _layers["ashford_village"];
        var street = _layers["city"];
        var battle = _layers["bgm_battle_normal"];
        Require(_variant.Length == 16 && _art.Count == 1 && _data.Foes[1].Hp == 36 &&
            ((TextureRect)_page.GetChild(0)).Texture == _art["res://Art/Dawn.png"], "art or example mod inactive");
        Require(_layers.Count == 5 && title.Player.Stream.GetLength() > 0 && title.Selected && title.Player.Playing,
            "audio file was not decoded or started");
        await WaitFor(1);
        Require(title.Gain == 1 && title.Player.Playing && !air.Player.Playing, "title fade-in or loop failed");
        await Press("New","TrialRules");
        await Press("Standard","Story");
        var start = _sounds["sfx_title_start"];
        var click = _sounds["sfx_ui_confirm"];
        var opening = _sounds["sfx_ui_menu_open"];
        Require(_sounds.Count == 11 && _native.Cue == new SoundCue("bgm_story_revelation","") && start.Playing && click.Playing &&
            start.Stream != air.Player.Stream && click.Stream != town.Player.Stream && opening.Stream != street.Player.Stream &&
            start.Stream == _sounds["sfx_ui_achievement"].Stream, "one-shot cache, replacement or title event");
        await Press("Skip","Village");
        Require(_cue == new SoundCue("bgm_town_ashford","ashford_village") && town.Selected && air.Selected &&
            !title.Selected && town.Player.Playing && air.Player.Playing && !battle.Player.Playing, "town audio layers");
        await WaitFor(1);
        Require(title.Gain == 0 && !title.Player.Playing && town.Gain == 1 && air.Gain == 1, "crossfade incomplete");
        await Press("ShopGear","Armory");
        Require(opening.Playing && _airBus!.Space.CutoffHz == 5000, "shop event or room filter");
        await WaitFor(1);
        Require(street.Selected && street.Player.Playing && street.Gain == 1 && !air.Player.Playing && town.Gain == 1,
            "street ambience or retained village theme");
        await Press("Back","Village");
        await WaitFor(1);
        Require(!street.Player.Playing && air.Gain == 1 && town.Gain == 1, "village ambience did not resume");
        float ambience = air.Player.VolumeDb;
        float initial = town.Player.VolumeDb;
        Require(!opening.Playing && !start.Playing && !click.Playing, "one-shot unexpectedly looped");
        Play("sfx_ui_achievement");
        await WaitFor(.2);
        Require(_sounds["sfx_ui_achievement"].Playing && Mathf.IsEqualApprox(town.Player.VolumeDb, initial - 6.0206f)
            && air.Player.VolumeDb == ambience, "achievement did not duck only the music channel");
        await WaitFor(1.6);
        Require(Mathf.IsEqualApprox(town.Player.VolumeDb, initial), "music did not recover after ducking");
        await Press("Pause","Options");
        float effects = click.VolumeDb;
        await Press("Less0","Options");
        Require(click.VolumeDb < effects && town.Player.VolumeDb == initial && air.Player.VolumeDb == ambience,
            "effect volume affected underlying loops");
        await Press("More0","Options");
        await Press("More1","Options");
        Require(town.Player.VolumeDb > initial && air.Player.VolumeDb == ambience, "music affected ambience");
        await Press("Less2","Options");
        Require(air.Player.VolumeDb < ambience && town.Player.VolumeDb > initial, "ambience affected music");
        await Press("Mute","Options");
        Require(town.Player.StreamPaused && air.Player.StreamPaused && !click.Playing, "mute failed");
        await Press("Mute","Options");
        Require(!town.Player.StreamPaused && !air.Player.StreamPaused, "unmute failed");
        await Press("Addons","Addons");
        await Capture("Installed");
        await Press("Listen","Listening");
        await Press("Sample1","Listening");
        Require(IsExternal("bgm_town_ashford") && town.Player.Playing && !air.Player.Playing &&
            _native.Cue == new SoundCue("",""),"external audition duplicated native music");
        await Press("Sample5","Listening");
        Require(!town.Player.Playing && _native.Cue == new SoundCue("bgm_zone_forest",""),"native forest audition");
        await Press("Group3","Listening");
        await Press("Sample3","Listening");
        Require(_sounds["sfx_skill_whirlwind_slash"].Playing && _native.LastEffect=="","named technique override");
        await Press("Sample1","Listening");
        Require(_sounds["sfx_status_buff"].Playing,"status override");
        await Press("Group4","Listening");
        await Press("Sample6","Listening");
        Require(_sounds["voice_dragon"].Playing && _native.LastEffect=="","speaker override");
        await Press("Back","Addons");
        Require(!_sounds["voice_dragon"].Playing && town.Player.Playing && air.Player.Playing &&
            _native.Cue == new SoundCue("",""),"restore both external channels");
        GD.Print("DRL_OVERLAY_PASS native and external audition, custom skill, status and dialogue");
        await Press("Back","Options");
        if (DisplayServer.GetName() != "headless")
        {
            await Press("Window","Options");
            await WaitFor(.3);
            Require(DisplayServer.WindowGetSize() == new Vector2I(_width,_width*9/16), "window size mismatch");
            await Shortcut(Key.F11,"Options");
            await WaitFor(.3);
            Require(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen, "fullscreen mismatch");
            await Shortcut(Key.F11,"Options");
            await WaitFor(.3);
            Require(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed, "window mode mismatch");
            GD.Print("DRL_WINDOW_PASS size=",_width," fullscreen and back");
        }
        // Reload the actual on-disk configuration, including channel volumes.
        int width = _width;
        _volumes = [0,0,0];
        ReadPreferences();
        Require(_volumes.SequenceEqual(new[]{70,40,20}) && !_quiet && _width == width, "setting round trip");
        await Press("Back","Village");
        await Press("Notes","Rumors");
        int note = Array.FindIndex(_game.Notes,n => n.Id == "ashford_rumor_4");
        Require(note >= 0, "opening note unavailable");
        await Press("Note"+note,"Story");
        Require(_game.Pages.Length == 2 && _game.Pages[0].Body == "春天。", "missing modded pages");
        await Press("Next","Story");
        await Reload("Story");
        Require(Hero.Page == 1 && _game.Pages[1].Body == "雨停了。", "town page did not resume");
        await Press("Next","Village");
        Require(_game.Known("ashford_rumor_4"), "town journal not updated");
        GD.Print("DRL_NARRATIVE_PASS modified town pages, resume and journal");
        await Press("Explore","Destination");
        await WaitFor(1);
        Require(!_layers.Values.Any(l => l.Selected || l.Player.Playing) &&
            _native.Cue == new SoundCue("bgm_zone_forest","forest"), "unassigned forest must use its native sound");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        var encounter = _sounds["sfx_encounter"];
        Require(encounter.Playing, "encounter never started");
        await WaitFor(1);
        Require(battle.Selected && battle.Player.Playing && battle.Gain == 1 && _game.Foe.Hp == 36 &&
            _game.Foe.GoldMin == 22 && _game.Foe.GoldMax == 28 && _game.Battle.Health == 36, "modded encounter");
        Require(File.Exists(_mainSave) && Path.GetFileName(_mainSave) == $"journey.{_variant}.json" &&
            !File.Exists(Path.Combine(Path.GetDirectoryName(_mainSave)!, "journey.json")), "mod save isolation");
        await WaitFor(.3);
        Require(!encounter.Playing, "non-looping battle cue kept playing");
        await Press("Pause","Options");
        await Press("Still","Options");
        await Press("Back","Battle");
        await Press("Guard","Battle");
        Require(_sounds["sfx_defend"].Playing && !encounter.Playing, "guard event or encounter retrigger");
        var pulse = _sounds["heartbeat"];
        var alarm = _sounds["critical_alarm"];
        Require(_musicBus != null && !AudioServer.IsBusEffectEnabled(_musicBus.Index,1) &&
            !pulse.Playing && !alarm.Playing && _airBus!.Space.CutoffHz == 3000, "battle ambience or initial alerts");
        for (int step=1;step<10;step++) await Press("Guard","Battle");
        Require(Hero.Health==15 && pulse.Playing && !alarm.Playing && AudioServer.IsBusEffectEnabled(_musicBus!.Index,1) &&
            Mathf.IsEqualApprox(_musicBus.State.CutoffHz,600+600f*15/57), "low-health filter and pulse");
        for (int step=0;step<3;step++) await Press("Guard","Battle");
        Require(Hero.Health==8 && !alarm.Playing && _alarmPeriod is >= 1 and <= 1.5,
            "critical alarm must wait for the original interval");
        await WaitFor(_alarmIn+.12);
        Require(alarm.Playing && _alarmIn>0 && _pulseIn>0, "critical health alarm");
        await Capture("Critical");
        await Press("Potion","Battle");
        Require(Hero.Health*10>_game.MaxHealth*3 && !pulse.Playing && !alarm.Playing &&
            !AudioServer.IsBusEffectEnabled(_musicBus!.Index,1), "alerts and music filter after healing");
        GD.Print("DRL_ALERT_PASS HP=15 pulse,HP=8 alarm,potion recovery,ambient filters");
        GD.Print("DRL_PACK_PASS art,modded encounter,isolated save,5 loops,11 effects,one-shot,ducking,crossfade,mixer,settings");
    }
}
