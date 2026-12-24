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

    private async Task CheckExtensions()
    {
        await Frame();
        await Frame();
        if (_safeMode)
        {
            Require(_variant == "" && _layers.Count == 0 && _art.Count == 0 && _data.Foes[1].Hp == 25 &&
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
        await Press("Skip","Village");
        Require(_cue == new SoundCue("bgm_town_ashford","ashford_village") && town.Selected && air.Selected &&
            !title.Selected && town.Player.Playing && air.Player.Playing && !battle.Player.Playing, "town audio layers");
        await WaitFor(1);
        Require(title.Gain == 0 && !title.Player.Playing && town.Gain == 1 && air.Gain == 1, "crossfade incomplete");
        await Press("ShopGear","Armory");
        await WaitFor(1);
        Require(street.Selected && street.Player.Playing && street.Gain == 1 && !air.Player.Playing && town.Gain == 1,
            "street ambience or retained village theme");
        await Press("Back","Village");
        await WaitFor(1);
        Require(!street.Player.Playing && air.Gain == 1 && town.Gain == 1, "village ambience did not resume");
        float ambience = air.Player.VolumeDb;
        float initial = town.Player.VolumeDb;
        await Press("Pause","Options");
        await Press("More1","Options");
        Require(town.Player.VolumeDb > initial && air.Player.VolumeDb == ambience, "music affected ambience");
        await Press("Less2","Options");
        Require(air.Player.VolumeDb < ambience && town.Player.VolumeDb > initial, "ambience affected music");
        await Press("Mute","Options");
        Require(town.Player.StreamPaused && air.Player.StreamPaused, "mute failed");
        await Press("Mute","Options");
        Require(!town.Player.StreamPaused && !air.Player.StreamPaused, "unmute failed");
        await Press("Addons","Addons");
        await Capture("Installed");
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
        await Press("Explore","Destination");
        await WaitFor(1);
        Require(!_layers.Values.Any(l => l.Selected || l.Player.Playing), "unassigned area did not stay silent");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        await WaitFor(1);
        Require(battle.Selected && battle.Player.Playing && battle.Gain == 1 && _game.Foe.Hp == 36 &&
            _game.Foe.GoldMin == 22 && _game.Foe.GoldMax == 28 && _game.Battle.Health == 36, "modded encounter");
        Require(File.Exists(_mainSave) && Path.GetFileName(_mainSave) == $"journey.{_variant}.json" &&
            !File.Exists(Path.Combine(Path.GetDirectoryName(_mainSave)!, "journey.json")), "mod save isolation");
        GD.Print("DRL_PACK_PASS art,modded encounter,isolated save,5 audio cues,loop,crossfade,mixer,settings");
    }
}
