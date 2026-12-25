using DragonRidge;
using System.Text.Json.Nodes;

static class ExtensionCases
{
    public static void Verify(string file, Action<bool,string> check)
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Chapter.json"));
        string bindings = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json"));
        string dir = Directory.CreateDirectory(file+".extensions").FullName;
        void Write(string name, string data)
        {
            var path = Path.Combine(dir,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path,data);
        }
        ModPack Load(bool safe=false) => Mods.Load(dir,source,bindings,safe);
        void Reject(Action task, string match)
        {
            try { task(); }
            catch (Exception e) when (e is InvalidDataException or FileNotFoundException)
            {
                check(e.Message.Contains(match,StringComparison.OrdinalIgnoreCase), $"missing context {match}: {e.Message}");
                return;
            }
            throw new Exception("Expected rejection: "+match);
        }
        var normal = Load();
        var walk = Adventure.Begin(normal.Chapter,701);
        walk.ReadPage(true);
        var world = normal.Chapter.World;
        var locations = world.Regions.Select(r => r.Art).Concat(world.Towns.Select(t => t.Art)).Append("Sanctuary");
        foreach (var art in locations)
        {
            var cue = walk.SoundFor(art);
            check(SoundCue.MusicKeys.Contains(cue.Music) && SoundCue.AmbienceKeys.Contains(cue.Ambience),
                "unmapped destination audio " + art);
        }
        check(SoundCue.SpecialCues.Count == 38 && SoundCue.SpecialCues.All(p =>
            Adventure.KnownAbility(p.Key) && SoundCue.EffectKeys.Contains(p.Value)) &&
            normal.Chapter.Foes.Where(m => m.Special != "0").All(m => SoundCue.SpecialCues.ContainsKey(m.Special)),
            "all enemy special sound cues");
        var nights = new Dictionary<string,string>
        {
            ["Ashford"]="ashford_village", ["Boulder"]="boulder_town", ["Luminara"]="luminara_city",
            ["Capital"]="capital", ["Whisper"]="forest", ["Plains"]="plains"
        };
        for (int i=0; i<7; i++) walk.Train("home");
        var day = nights.Keys.ToDictionary(art => art, walk.SoundFor);
        walk.Train("home");
        check(walk.S.Actions == 2, "night threshold");
        foreach (var (art, key) in nights)
        {
            var night = walk.SoundFor(art);
            check(day[art].Ambience == key && night.Ambience == key+"_night" && day[art].Music == night.Music,
                "ambience should change at dusk without restarting music " + art);
        }
        check(walk.SoundFor("Cavern") == new SoundCue("bgm_zone_cavern","cavern") &&
            walk.SoundFor("Sanctuary") == new SoundCue("bgm_story_revelation","goddess_sanctum"),
            "cavern and sanctuary have no night variants");
        Console.WriteLine("PASS audio cues for 12 regions, 4 towns, sanctuary and 6 day/night transitions");
        check(normal.Variant == "" && normal.Chapter.Foes[0].Hp == 18,"unmodified campaign");
        const string a = "Mods/Oak/", b = "Mods/Pine/", manifest = "mod.manifest.json";
        Write(a+manifest,"""{"files":["EnemyTemplateConfig.json"]}""");
        Write(a+"config/EnemyTemplateConfig.json","""{"forest_boar":{"hp":36,"gold":[22,28]}}""");
        check(Load().Variant=="EB59B39227A8B517","0.5 ExampleMod slot names unchanged");
        var tables = JsonNode.Parse(bindings)!["Tables"]!.AsObject();
        var files = new JsonArray();
        foreach (var (name, table) in tables)
        {
            var records = new JsonObject();
            foreach (var (key, row) in table!.AsObject()) records[key] = row!["Source"]!.DeepClone();
            var filename = "config/"+name+".json";
            files.Add(filename);
            Write(a+filename, records.ToJsonString());
        }
        Write(a+manifest, new JsonObject { ["version"]="1", ["priority"]=20, ["files"]=files }.ToJsonString());
        var catalog = Load();
        check(tables.Count == 39 && catalog.Variant == "" && catalog.Chapter.World.Scenes["level_4"].Lines
            .SequenceEqual(normal.Chapter.World.Scenes["level_4"].Lines), "unchanged rows keep the original campaign and text");
        Write(a+manifest,"""{"version":"1","priority":20,"files":["config/LevelNarrative.json","config/TownNarrative.json","config/LocalText_zh-CN.json"]}""");
        Write(a+"config/LevelNarrative.json","""{"4":{"text":"<b>剑上的火光。</b><br>铁匠点头。<br>大门开了。"}}""");
        Write(a+"config/TownNarrative.json","""{"ashford":[{},{},{},{},{"text":"春天。<br/>雨停了。"}],"_global_completed":"{townName}的春天。"}""");
        string first = new('山',81);
        string story = first + "峰。"+new string('雪',68);
        Write(a+"config/LocalText_zh-CN.json", $$$"""
            {"dialogue_hans_level4_text":{"zh-CN":"开炉吧。"},
             "cinematic_hero_blade_glow":{"zh-CN":"光起。<br>剑鸣。"},
             "dialogue_hans_hero_blade_text":{"zh-CN":"{{{story}}}"},
             "narrative_dragon_defeat":{"zh-CN":"归来。"},
             "choice_greet_friendly":{"zh-CN":"你好。"}}
            """);
        var written = Load();
        var episodes = written.Chapter.World.Scenes;
        check(written.Variant.Length==16 && written.Chapter.World.Replies[0]=="你好。" &&
            episodes["level_4"].Lines.Select(l=>l.Body).SequenceEqual(["剑上的火光。","铁匠点头。","大门开了。","开炉吧。"]) &&
            written.Chapter.Conversations[1].Lines["hero_level_4"]=="开炉吧。", "shared text and changed page count");
        var blade = episodes["blade"].Lines;
        check(blade.Length==4 && blade[0].Voice=="铁匠汉斯" && blade[1].Voice==blade[0].Voice &&
            blade[0].Body==first+"峰。" && blade[0].Body+blade[1].Body==story &&
            blade[2]==new Dialogue("旁白","光起。") && blade[3]==new Dialogue("旁白","剑鸣。") &&
            episodes["dragon_win"].Lines.Single().Body=="归来。", "two growing passages and a shorter ending");
        var visit = Adventure.Begin(written.Chapter,700);
        visit.ReadPage(true);
        visit.ReadTown("ashford_rumor_4");
        visit.ReadPage();
        visit.Save(file);
        var restored = Adventure.Load(written.Chapter,file);
        check(restored.S.Page==1 && restored.Pages[1].Body=="雨停了。" &&
            episodes["evermore"].Lines.Single().Body=="阿什福德村的春天。","modded town text and page reload");
        restored.ReadPage();
        check(restored.S.Stage==Stage.Village && restored.Known("ashford_rumor_4"),"modded town exit and history");
        Write(a+"config/LevelNarrative.json","""{"4":{"text":"<br>"}}""");
        Reject(()=>Load(),"Empty narrative");
        Write(a+"config/LevelNarrative.json","""{"4":{"quest":"other"}}""");
        Reject(()=>Load(),"Unknown quest");
        Write(a+"config/LevelNarrative.json","""{"4":{"text":"旧炉。"}}""");
        Write(a+"config/TownNarrative.json","""{"ashford":[{"text":"全新的村庄。"}]}""");
        check(Load().Chapter.World.Towns[0].Notes.Length==1,"full replacement of local notices");
        Write(a+"config/TownNarrative.json","""{"ashford":[{"minLevel":2}]}""");
        Reject(()=>Load(),"every text");
        Console.WriteLine("PASS story mods, chapter pagination, double edits, town and journal reload, structural rejection");
        Write(a+manifest,"""{"version":"1","priority":20,"files":["config/EnemyTemplateConfig.json","config/WeaponConfig.json","config/LocalText_zh-CN.json","config/HeroConfig.json","config/SkillConfig.json","config/SkillEffects.json","config/InnConfig.json","config/GameParams.json","config/ActivityConfig.json","config/FatigueMoodConfig.json","config/CalendarEvents.json"]}""");
        Write(a+"config/CalendarEvents.json","""{"event_birthday":{"trigger":{"month":3,"week":1}},"event_winter_solstice":{"trigger":{"season":"spring","week":1}}}""");
        Write(a+"config/EnemyTemplateConfig.json","""{"shadow_slime":{"hp":35,"gold":[31,37]}}""");
        Write(a+"config/WeaponConfig.json","""{"weapon_1":{"cost":"22","atkBonus":"10"}}""");
        Write(a+"config/LocalText_zh-CN.json","""{"weapon_name_wooden_sword":{"zh-CN":"试炼木剑"},"cinematic_intro_01":{"zh-CN":"再见，故乡。"}}""");
        Write(a+"config/HeroConfig.json","""{"7":{"value":"80"}}""");
        Write(a+"config/SkillConfig.json","""{"skill_power_strike":{"unlockLevel":"1","cooldown":"4"}}""");
        Write(a+"config/SkillEffects.json","""{"skill_effect_power_strike":{"damageMultiplier":"4.5"}}""");
        Write(a+"config/InnConfig.json","""{"inn_boar_rest":{"baseCost":20}}""");
        Write(a+"config/GameParams.json","""{"36":{"value":"30"}}""");
        Write(a+"config/ActivityConfig.json","""{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44","stats":{"STR":"1"}}},"act_study_magic":{"costAP":"1","rewards":{"courseScore":"18"}}}""");
        Write(a+"config/FatigueMoodConfig.json","""{"fatigueTiers":{"fresh":{"eff":1.5}}}""");
        Write(b+manifest,"""{"version":"2","priority":2,"files":["EnemyTemplateConfig.json","EnemyPoolConfig.json"]}""");
        Write(b+"EnemyTemplateConfig.json","""{"shadow_slime":{"hp":21,"atk":31}}""");
        Write(b+"EnemyPoolConfig.json","""{"woods":{"formations":[{"weight":98},{"weight":1},{"weight":1}]}}""");
        var mods = Load();
        var chapter = mods.Chapter;
        var slime = chapter.Foes[0];
        check(mods.Report.Any(m => m.Contains("Pine → Oak")) && slime.Hp == 35 && slime.Attack == 4 &&
            slime.GoldMin == 31 && slime.GoldMax == 37 && slime.Weight == 98, "priority replaces entire row");
        check(mods.Variant.Length == 16 && mods.Variant == Load().Variant && normal.Chapter.Foes[0].Hp == 18, "stable save namespace");
        var trainee = Adventure.Begin(chapter,700);
        trainee.ReadPage(true);
        trainee.Do(Errand.Smith);
        check(trainee.S.Gold == 124 && trainee.S.Actions == 9 && Math.Abs(trainee.S.Strength - 6.8) < 1e-6, "modded smith and training efficiency");
        trainee.Train("magic");
        check(trainee.G.MagicScore == 18 && trainee.S.Actions == 8, "modded course scores and action cost");
        var game = Adventure.Begin(chapter,700);
        check(game.Occasions(0).Select(o=>o.Key).SequenceEqual(["birthday","winter_solstice"]) &&
            !game.Occasions(36).Any(o=>o.Key=="winter_solstice"), "calendar month and season mod rules");
        check(game.S.Gold == 80 && game.Pages[0].Body == "再见，故乡。" && game.InnPrice==21, "modded intro and inn");
        game.ReadPage(true);
        game.BuyWeapon(1);
        check(game.WeaponName == "试炼木剑" && game.Attack == 18 && game.S.Gold == 59,"actual gear purchase");
        game.Depart();
        game.ReadPage(true);
        check(game.Foe == slime && game.Battle.Energy == 30 && game.Can(Move.Skill) &&
            game.Describe(Move.Skill).Description.Contains("4.5"), "modded battle skill and active formation");
        var blow = game.Act(Move.Skill);
        check(blow.Damage>=80 && game.S.Report is { Outcome: Outcome.Victory }, "modded damage in battle");
        Write(a+"config/ActivityConfig.json","""{"act_work_blacksmith":{"costAP":"1","rewards":{"gold":"44","stats":{"STR":"1"}}},"act_study_magic":{"costAP":"1","rewards":{"courseScore":"18"}}}""");
        Write(a+"config/FatigueMoodConfig.json","""{"fatigueTiers":{"fresh":{"eff":1.5}}}""");
        Write(b+manifest,"""{"version":"2","priority":2,"files":["ShopConfig.json"]}""");
        Write(b+"ShopConfig.json","""{"shop_blacksmith":{"weaponPool":"weapon_4|weapon_1","armorPool":"armor_3|armor_1"}}""");
        var shop = Adventure.Begin(Load().Chapter,700);
        shop.ReadPage(true);
        check(shop.WeaponStock.SequenceEqual([4,1]) && shop.ArmorStock.SequenceEqual([3,1]) &&
            ChapterRoute.ArmorUpgrade(shop)==1, "shop stock filtered and reordered without changing equipment IDs");
        shop.S.Gold = 2000;
        foreach (var request in new Action[] { () => shop.BuyWeapon(2), () => shop.BuyArmor(2) })
        {
            try { request(); throw new Exception("Bought item not in store."); }
            catch (InvalidOperationException error) { check(error.Message.Contains("Cannot buy") && shop.S.Gold == 2000, "unlisted purchase rejected"); }
        }
        shop.BuyArmor(1);
        check(ChapterRoute.ArmorUpgrade(shop) == 3, "skip unavailable intermediate armor");
        foreach (string list in new[] { "weapon_4|weapon_4", "weapon_4|weapon_5", "weapon_1|weapon_3" })
        {
            Write(b+"ShopConfig.json", new JsonObject { ["shop_blacksmith"] = new JsonObject { ["weaponPool"]=list } }.ToJsonString());
            Reject(()=>Load(),"ShopConfig");
        }
        Write(b+manifest,"""{"version":"2","priority":2,"files":["../outside.json"]}""");
        Reject(()=>Load(),"../outside");
        check(Load(true).Variant == "" && Load(true).Chapter.Foes[0].Hp==18, "safe mode refuses to inspect invalid packages");
        Write(b+manifest,"""{"version":"2","priority":10,"files":[],"luaScripts":["test.js"]}""");
        Reject(()=>Load(),"scripts");
        Write(b+manifest,"""{"version":"2","priority":10,"files":["WeaponConfig.json"]}""");
        Reject(()=>Load(),"WeaponConfig.json");
        Write(b+"WeaponConfig.json","""{"weapon_1":{"cost":"20","cost":"200"}}""");
        Reject(()=>Load(),"WeaponConfig.json");
        Write(b+"WeaponConfig.json","""{"weapon_1":{"category":"weapon"}}""");
        Reject(()=>Load(),"category");
        Write(b+"WeaponConfig.json","""{"weapon_1":{"tier":"4"}}""");
        Reject(()=>Load(),"tier");
        Write(b+"WeaponConfig.json","""{"weapon_1":{"cost":-50}}""");
        Reject(()=>Load(),"cost");
        Write(b+"WeaponConfig.json","""{"weapon_1":{"cost":"30"}}""");
        Write(b+"assets/Art/Dawn.png","wrong image");
        Reject(()=>Load(),"Dawn.png");
        Write("Soundtrack/manifest.json","""{"bgm_title":"title.ogg"}""");
        Reject(()=>SoundCue.ReadPack(dir),"title.ogg");
        Write("Soundtrack/manifest.json","""{"sfx_guard":"empty.wav"}""");
        Reject(()=>SoundCue.ReadPack(dir),"sfx_guard");
        Write("Soundtrack/manifest.json","""{"sfx_slash":"missing.wav"}""");
        Reject(()=>SoundCue.ReadPack(dir),"missing.wav");
        Write("Soundtrack/manifest.json","""{"bgm_x":"title.ogg"}""");
        Reject(()=>SoundCue.ReadPack(dir),"bgm_x");
        Write("Soundtrack/manifest.json","""{"forest":"../source.wav"}""");
        Reject(()=>SoundCue.ReadPack(dir),"../source");
        var book = new RecordBook();
        game.Save(file);
        var saved=Adventure.Load(chapter,file);
        saved.Save(file,true);
        var archive=Directory.GetFiles(Path.GetDirectoryName(file)!, Path.GetFileName(file)+".*.bak").Single();
        check(File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(archive)), "manual slot archive");
        File.Delete(archive);
        check(book.Capture(game) && !book.Capture(saved) && book.Kills==1, "manual reload never duplicates kills");
        foreach (var folder in new[]{a+"config",a,b+"assets/Art",b+"assets",b,"Mods","Soundtrack",""})
        {
            var path=Path.Combine(dir,folder);
            foreach (var target in Directory.EnumerateFiles(path)) File.Delete(target);
            Directory.Delete(path);
        }
        Console.WriteLine("PASS config priority, localization, equipment, skills, combat, safe mode, invalid inputs, archive and collection");
    }
}
