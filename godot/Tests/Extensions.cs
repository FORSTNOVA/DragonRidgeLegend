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
        check(tables.Count == 20 && catalog.Variant == "" && catalog.Chapter.World.Scenes["level_4"].Lines
            .SequenceEqual(normal.Chapter.World.Scenes["level_4"].Lines), "unchanged rows keep the original campaign and text");
        Write(a+manifest,"""{"version":"1","priority":20,"files":["config/EnemyTemplateConfig.json","config/WeaponConfig.json","config/LocalText_zh-CN.json","config/HeroConfig.json","config/SkillConfig.json","config/SkillEffects.json","config/InnConfig.json","config/GameParams.json","config/ActivityConfig.json","config/FatigueMoodConfig.json"]}""");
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
        Write(b+manifest,"""{"version":"2","priority":2,"files":["../outside.json"]}""");
        Reject(()=>Load(),"../outside");
        check(Load(true).Variant == "" && Load(true).Chapter.Foes[0].Hp==18, "safe mode refuses to inspect invalid packages");
        Write(b+manifest,"""{"version":"2","priority":10,"files":[],"luaScripts":["test.lua"]}""");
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
