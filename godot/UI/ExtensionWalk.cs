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

    private async Task CheckMoviePack()
    {
        await Frame();
        var source=_movieSources["skill_dragon_awakening"];
        string video=_clips[_data.Cinematics[Move.Awaken].Key].File;
        Require(source.Muted && !video.StartsWith("res://",StringComparison.Ordinal) &&
            File.Exists(video) && _clips[_data.Cinematics[Move.Legend].Key].File.EndsWith("wind.ogv",StringComparison.Ordinal),"external movie registration");
        if (source.Source.EndsWith(".mp4",StringComparison.Ordinal))
        {
            var again=source.Prepare(Path.GetDirectoryName(video)!,null);
            Require(video==again,"MP4 cache miss");
            GD.Print("DRL_MP4_PASS cached MP4 import without starting FFmpeg twice");
        }
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Press("Explore","Destination");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        await Issue(Move.Awaken);
        _skipNextCinematic=true;
        await Issue(Move.Legend);
        Require(_game.Round==3 && !_skipNextCinematic && _playing==null && _game.Effects.ShownClips.SetEquals([_data.Cinematics[Move.Awaken].Key,_data.Cinematics[Move.Legend].Key]),
            "external movie interrupted combat");
        await Reload("Battle");
        Require(_game.Round==3 && _game.Effects.UltimateUsed,"external movie replay lost effects");
        GD.Print("DRL_MOVIES_PASS custom video, mute, full playback, skip, combat and reload");
    }

    private async Task CheckRanks()
    {
        _testSeed = 1499;
        await Frame();
        await Press("Options","Options");
        await Press("Addons","Addons");
        await Press("Glossary","Glossary");
        await Press("Next","Glossary");
        await Press("Prev","Glossary");
        await Press("Group4","Glossary");
        ((LineEdit)_page.FindChild("Query", true, false)).Text = "skill_desc_power_strike";
        await Press("Find","Glossary");
        Require(_page.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "skill_desc_power_strike"),
            "glossary did not find the skill");
        await Capture("Lexicon");
        await Press("Clear","Glossary");
        await Press("Group7","Glossary");
        Require(_buttons.ContainsKey("Row6") && _data.Catalog.Changed.All(key=>_data.Catalog.English.ContainsKey(key)) &&
            _data.Catalog.Changed.Contains("dialogue_iris_ready"), "bilingual mod entries missing");
        await Press("Back","Addons");
        await Press("Back","Options");
        await Press("Back","Title");
        await Press("New", "TrialRules");
        await Press("Standard", "Story");
        await Press("Skip", "Village");
        Require(_game.Festival.Contains("巡林队点名"),"calendar event missing");
        await Press("Pause","Options");
        await Press("Records","Collection");
        await Press("NextPage","Collection");
        bool Labelled(string value)
        {
            string expected=English ? _english.Show(value) : value;
            return _page.FindChildren("*", "Label", true, false).OfType<Label>().Any(l=>l.Text==expected);
        }
        Require(Labelled("初领肩章") && Labelled("隐藏成就") && !Labelled("踏入林间"),"hidden achievement revealed");
        await Press("PrevPage","Collection");
        await Press("Prizes","Prizes");
        await Press("NextPage","Prizes");
        Require(Labelled("达成后揭晓") && _buttons["Prize_rank_patrol"].Disabled, "secret prize exposed");
        await Press("Prize_rank_apprentice","Prizes");
        Require(_game.Title=="巡林学徒" && _buttons.ContainsKey("Prize_rank_apprentice"),"custom title or page lost");
        await Capture("Badge");
        await Press("Back","Collection");
        await Press("Back","Options");
        await Press("Back","Village");
        await Reload("Village");
        Require(_game.Title=="巡林学徒","custom title lost on reload");
        await Press("World","Map");
        await Shortcut(Key.Key1,"Map");
        Require(Labelled("磐石镇") && _buttons.ContainsKey("Travel") && _buttons["Route_boulder_mines"].Disabled &&
            Labelled("第1站  ·  剧情提前开放"),"map display order and alternate town unlock");
        await Capture("Outpost");
        await Press("Travel","Story");
        await Press("Skip","Village");
        await Reload("Village");
        Require(_game.Town.Key=="boulder" && _game.Known("travel_boulder"),"map order changed save destination");
        await Press("World","Map");
        await Shortcut(Key.Key2,"Map");
        await Press("Travel","Village");
        Require(_game.Town.Key=="ashford","second station slot");
        GD.Print("DRL_MAP_PASS travel order, flag unlock, locked region, previous town and reload");
        await Press("Journal","Journal");
        await Shortcut(Key.Q,"QuestView");
        Require(Labelled("林中追迹") && Labelled("当前线索"),"new quest lead missing");
        await Capture("Leads");
        await Press("Follow","QuestView");
        Require(Labelled(_data.World.Quests.Single(q=>q.Key=="quest_forest_cleared").Name),"wrong quest link");
        await Press("Back","Journal");
        await Press("Notes","Rumors");
        await Press("NextNotes","Rumors");
        await Press("Note5","Story");
        await Press("Next","Story");
        await Reload("Story");
        Require(_game.Pages[Hero.Page].Body.StartsWith("前哨站"),"town bulletin page not restored");
        await Press("Next","Village");
        GD.Print("DRL_NOTES_PASS quest objective, next quest, extra town notice and page reload");
        await Press("Social","Social");
        await Press("NextResidents","Social");
        Require(!_buttons.ContainsKey("Npc_hans") && _buttons.ContainsKey("Npc_bram"),"resident pagination");
        await Press("Npc_iris","Social");
        Require(Labelled("29 岁") && Labelled("巡林队向导"),"new resident details");
        await Capture("Guide");
        await Press("News","LocalNews");
        Require(Labelled("汉斯说你出师了。要是四面受敌，先找准斥候的位置。"),"level-based new dialogue");
        await Press("Back","Social");
        await Press("Talk_gen_chat","Social");
        Require(_buttons["Talk_gen_chat"].Disabled,"repeat visit was not locked");
        await Press("PrevResidents","Social");
        await Press("Back","Village");
        await Reload("Village");
        Require(_game.Relation("iris") is {Affection:2,Talked:true}, "custom resident progress lost");
        GD.Print("DRL_RESIDENT_PASS extra residents, second page, conditional news, conversation and reload");
        await Press("Agenda", "Agenda");
        int cash = Hero.Gold, ap = Hero.Actions;
        await Press("Plan2","ExtraPlans");
        Require(_buttons["PlanDo1"].Disabled && _buttons["PlanDo3"].Disabled, "week and season checks");
        await Shortcut(Key.Right,"ExtraPlans");
        Require(_buttons["PlanDo4"].Disabled,"course level");
        await Press("PrevPlans","ExtraPlans");
        await Press("PlanDo0","ExtraPlans");
        Require(Hero.Gold == cash+16 && Hero.Actions == ap-1 && _game.Patience == 3 && _game.Stat(4) == 5.72, "extra job effects");
        await Capture("Tasks");
        await Shortcut(Key.Tab,"Activities");
        await Press("Back","Agenda");
        await Press("Back","Village");
        await Reload("Village");
        Require(Hero.Gold == cash+16 && Hero.Actions == ap-1,"extra job save");
        GD.Print("DRL_ACTIVITIES_PASS extra work, page limit, calendar checks, standard jobs and reload");
        await Press("Agenda","Agenda");
        await Press("Plan4", "Activities");
        await Capture("Market");
        await Press("Activity2", "Armory");
        Require(Labelled("松香露") && Labelled("伊莉丝的药水柜台"),"mod item or inn host missing");
        await Press("AllGoods","Armory");
        Require(Labelled("布拉姆  ·  去古道前，记得检查剑刃和皮甲。"),"mod stall holder and greeting");
        await Press("Lodge","Lodge");
        Require(Labelled("伊莉丝") && Labelled("你也看见林边的灯了吧？进来歇歇脚。"),"mod inn host and greeting");
        await Capture("Host");
        await Press("Back", "Village");
        await Press("Explore", "Destination");
        await Press("Depart", "Story");
        await Press("Next","Story");
        await Reload("Story");
        Require(_game.Pages[Hero.Page].Body.Contains("铁匠铺") && _game.Pages.Length == 4,"inserted forest scene");
        await Press("Next","Story");
        await Capture("PatchStory");
        Require(!_game.Flag("patrol_briefed"),"action ran before last page of the speech");
        await Press("Next","Story");
        await Reload("Story");
        Require(_game.Flag("patrol_briefed") && _game.Flag("zone_lamp_hill_unlocked") &&
            _game.QuestPages()[_game.CurrentQuest].Source=="剧情指引","story actions lost after reload");
        await Press("Skip", "Battle");
        Require(_rankActors.Count == 4 && _game.HasRear, "four enemies expected");
        Require(_book.Earned.Contains("rank_patrol"),"forest achievement not unlocked");
        GD.Print("DRL_PROGRESS_PASS hidden achievement, page navigation, custom title, reload and forest flag");
        Require(Labelled("松香露") && _data.Extra.PotionSound=="sfx_special_heal","potion name and sound in combat");
        await Capture("Patrol");
        await Press("Strike", "FormationTargets");
        await Capture("Select");
        await Shortcut(Key.Escape, "Battle");
        Require(_game.Round == 1, "cancelled aim spent a turn");
        await Press("Arts", "Arts");
        await Press("Skill", "FormationTargets");
        await Press("Pick1", "Battle");
        await Reload("Battle");
        var line = _game.FormationViews();
        Require(line[0].Health == 40 && line[1].Health < 40 && _game.Round == 2, "selected slime not preserved");
        await Press("Arts", "Arts");
        await Press("Wheel", "Battle");
        await Reload("Battle");
        Require(_game.FormationViews().All(u => u.Bleed > 0 && u.Health < u.Foe.Hp), "area damage lost");
        await Capture("Wounds");
        int savedEnergy = _game.Battle.Energy;
        await Press("Arts","Arts");
        await Press("Break","Reach");
        await Shortcut(Key.Escape,"Battle");
        Require(_game.Round==3 && _game.Battle.Energy==savedEnergy,"cancelled ranged art spent a turn");
        await Press("Arts","Arts");
        await Press("Break","Reach");
        await Capture("Distance");
        await Shortcut(Key.Key2,"FormationTargets");
        bool flames=false;
        void SeeGraphic(Node node) { if (node is AbilityFlare { Kind:FlareKind.Burn }) flames=true; }
        GetTree().NodeAdded+=SeeGraphic;
        await Press("Pick1","Battle");
        GetTree().NodeAdded-=SeeGraphic;
        Require(flames && _game.Presentation(Move.Break) is {Sound:"sfx_special_fire"},"overridden effect did not play");
        GD.Print("DRL_HOST_PASS shop, inn, potion, skill sound selector and visible burn effect");
        await Reload("Battle");
        Require(_game.Round==4 && _game.FormationViews().Single(u=>u.Slot==3).Shatter==3 &&
            _game.FormationViews().Where(u=>u.Slot!=3).All(u=>u.Shatter==0),"ranged break missed its selected target");
        GD.Print("DRL_DISTANCE_PASS early grant, ranged art, cancel, back row, shatter and reload");
        DateTime tick = File.GetLastWriteTimeUtc(_save).AddMinutes(-1);
        File.SetLastWriteTimeUtc(_save, tick);
        _saveAge = _data.Extra.SaveMs / 1000d - .04;
        await Press("Pause", "Options");
        await WaitFor(.2);
        Require(File.GetLastWriteTimeUtc(_save) == tick, "timer wrote while reviewing options");
        await Press("Back", "Battle");
        await WaitFor(.2);
        Require(File.GetLastWriteTimeUtc(_save) > tick && _saveAge < 1 &&
            Adventure.Load(_data, _save).FormationViews().SequenceEqual(_game.FormationViews()), "timed ranked save");
        GD.Print("DRL_GLOSSARY_PASS filtered skill, schedule shops, pause-safe timed save");
        await Press("Pause","Options");
        await Press("Home","Title");
        await Press("New","Confirm");
        await Press("Yes","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Press("World","Map");
        await Shortcut(Key.Right,"Map");
        Require(_buttons.ContainsKey("Route_lamp_hill") && !_buttons.ContainsKey("Route_woods"),"fourth route");
        await Capture("Hill");
        await Press("Route_lamp_hill","Destination");
        await Press("Cancel","Map");
        Require(_buttons.ContainsKey("Route_lamp_hill"),"lost route page");
        await Shortcut(Key.Pagedown,"Map");
        Require(_buttons.ContainsKey("Town4") && _buttons.ContainsKey("Route_mist_road"),"fifth town");
        await Capture("Post");
        await Press("Travel","Story");
        await Press("Skip","Village");
        await Reload("Village");
        Require(_game.Town.Key=="pinepost" && _game.Known("travel_pinepost"),"new location save");
        await Press("Notes","Rumors");
        Require(!_buttons.ContainsKey("GuildHall"),"extra station without guild");
        await Press("Note0","Story");
        Require(_game.Pages[0].Body.Contains("值守簿"),"notice at the new station");
        await Press("Skip","Village");
        await Press("World","Map");
        await Press("Route_mist_road","Destination");
        await Press("Cancel","Map");
        await Press("Back","Village");
        await Press("Agenda","Agenda");
        await Shortcut(Key.Key1,"ExtraPlans");
        await Press("PlanDo0","Destination");
        await Press("Cancel","ExtraPlans");
        Require(Hero.Actions==10 && Hero.Gold==30 && _game.Patience==3,"preview charged travel fees");
        await Capture("Lantern");
        await Press("PlanDo0","Destination");
        await Press("Depart","Story");
        await Reload("Story");
        Require(Hero.Actions==7 && Hero.Gold==26 && _game.Patience==2 && Hero.Fatigue==7,"route charges");
        Require(_game.Pages[0].Voice=="布拉姆" && _game.Pages[0].Body.Contains("跟着灯走"),"route dialogue");
        await Press("Skip","Battle");
        await Reload("Battle");
        Require(_game.Area.Key=="mist_road" && _game.Foe.Key=="forest_boar","new route pool");
        await Capture("Fog");
        for(int i=0;i<8 && Hero.Stage==Stage.Battle;i++) await Press("Strike","Battle","Report");
        Require(Hero.Report is { Outcome:Outcome.Victory },"victory on new route");
        await Press("Return","Story");
        Require(_game.Pages[0].Voice=="布拉姆" && _game.Pages[0].Body.Contains("梯子"),"victory scene did not run");
        await Press("Next","Story");
        await Reload("Story");
        Require(Hero.Page==1 && !_game.Flag("post_lit"),"post dialogue advanced too soon");
        await Capture("Lights");
        await Press("Skip","Village");
        await Reload("Village");
        Require(_game.Flag("post_lit") && _game.QuestPages()[_game.CurrentQuest].Name=="灯火归途",
            "victory action did not update the current quest");
        GD.Print("DRL_INTERLUDE_PASS defeat trigger, second page reload, flag and quest");
        await Press("Explore","Map");
        await Shortcut(Key.Pageup,"Map");
        await Press("Town0","Map");
        await Press("Travel","Village");
        await Reload("Village");
        Require(_game.P.Town==0 && _game.Known("visit_mist_road") && _game.HuntCount(_game.Zone("woods"))==0,"return from added route");
        GD.Print("DRL_EXTRA_MAP_PASS new route, fifth town, dialogue, battle, victory, return and reload");
        GD.Print("DRL_RANKS_PASS four actors, cancel, selected duplicate, reload and whirlwind");
    }

    private async Task CheckSiteArt()
    {
        _testSeed=1499;
        await Frame();
        await Press("New","TrialRules");
        await Press("Standard","Story");
        await Press("Skip","Village");
        await Press("World","Map");
        await Press("NextTowns","Map");
        var card=_buttons["Town4"].FindChildren("*","TextureRect",true,false).OfType<TextureRect>().Single();
        Require(card.Texture==_art["zones/pinepost_card"] &&
            ((TextureRect)_page.GetChild(0)).Texture==_art["res://Art/ModTown_pinepost.png"],"new town art and card");
        await Capture("PinepostArt");
        await Press("Travel","Story");
        await Press("Skip","Village");
        await Reload("Village");
        Require(_game.Town.Art=="ModTown_pinepost" &&
            ((TextureRect)_page.GetChild(0)).Texture==_art["res://Art/ModTown_pinepost.png"],"custom town image");
        await Press("World","Map");
        await Press("Route_mist_road","Destination");
        await Press("Depart","Story");
        await Press("Skip","Battle");
        await Reload("Battle");
        Require(_game.Foe.Key=="forest_boar" && _game.Area.Art=="ModZone_mist_road" &&
            ((TextureRect)_page.GetChild(0)).Texture==_art["res://Art/ModZone_mist_road.png"],"custom battle image");
        GD.Print("DRL_SITE_ART_PASS fifth town, map card and new battle backdrop in the live scene tree");
    }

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
        GD.Print("DRL_ORIGINAL_MOD_PASS 10 tables, 5 images, four optional effects, two stock pages, new gear, dialogue, creature and reload");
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
