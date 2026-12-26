using DragonRidge;
using System.Text.Json.Nodes;

static class OriginalMods
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var root=Directory.CreateDirectory(path+".mods").FullName;
        string source=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Chapter.json"));
        string map=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json"));
        var original=Path.Combine(AppContext.BaseDirectory,"OriginalMod");
        void Write(string name,string body)
        {
            var dest=Path.Combine(root,"Mods",name);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllText(dest,body);
        }
        foreach (string file in Directory.EnumerateFiles(original,"*.json",SearchOption.AllDirectories))
            Write(Path.Combine("林中",Path.GetRelativePath(original,file)),File.ReadAllText(file));
        ModPack Load()=>Mods.Load(root,source,map,false);
        void Reject(string needle)
        {
            try { Load(); }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                check(e.Message.Contains(needle,StringComparison.OrdinalIgnoreCase),e.Message);
                return;
            }
            throw new Exception($"Required rejection for {needle}.");
        }
        var mod=Load();
        var data=mod.Chapter;
        check(mod.Variant=="81D942D45B614278" && data.Catalog.English["oak_weapon"]=="Ash Spear",
            "bilingual OriginalMod retains its 0.8 save slot");
        var a=Adventure.Begin(data,1499);
        check(a.Pages[4].Body.Contains("前爪") && a.Map.Quests[0].Name=="林边的脚印" &&
            a.Greeting("hans").Contains("灰狼") && data.Conversations[1].Lines["default"]==a.Greeting("hans"),
            "links in original dialogue, NPC, quest and Chinese strings");
        a.ReadPage(true);
        int weapon=a.WeaponStock[4], armor=a.ArmorStock[4];
        a.BuyWeapon(weapon);
        a.BuyArmor(armor);
        check(a.S.Gold==4 && a.WeaponName=="白蜡木短枪" && a.ArmorName=="栎木护腕" &&
            a.WeaponBonus==4 && a.ArmorBonus==1 && !a.BladeEquipped,"new items can be bought");
        a.Depart();
        a.ReadPage(true);
        check(a.Foe.Key=="ash_wolf" && a.Foe.Hp==24 && a.Foe.Atlas==data.Foes.Single(f=>f.Key=="shadow_wolf").Atlas,
            "original weighted pool and new template");
        a.Save(path);
        a=Adventure.Load(Load().Chapter,path);
        check(a.Foe.Key=="ash_wolf" && a.WeaponTier==weapon && a.P.Armor==armor,"new enemy and gear roundtrip");
        while(a.S.Stage==Stage.Battle) a.Act(Move.Strike);
        check(a.S.Report!.Outcome==Outcome.Victory && a.Defeated("ash_wolf"),"modded rewards");
        var imported=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","electron.json")))![0]!;
        imported["hero"]!["weaponKey"]="weapon_ash";
        imported["hero"]!["armorKey"]="armor_oak";
        File.WriteAllText(path,imported.ToJsonString());
        var converted=OriginalSave.Open(data,path).Game;
        check(converted.WeaponTier==weapon && converted.P.Armor==armor,"original modded gear on import");

        const string manifest="二/mod.manifest.json";
        Write(manifest,"""{"priority":2,"files":["GeneratedData\\EnemyConfig.json","HeroConfig.json","GameParams.json","Story_Forest.json"],"luaScripts":["note.lua"]}""");
        Write("二/lua/note.lua","function onGameStart(c) if c.level==2 then drl.gold(17) end end");
        Write("二/config/GeneratedData/EnemyConfig.json","""{"enemy_boar":{"baseHp":"37","baseAtk":"7"}}""");
        Write("二/config/HeroConfig.json","""{"6":{"value":"2"},"9":{"value":"7"}}""");
        Write("二/config/GameParams.json","""{"2":{"value":60},"3":{"value":45}}""");
        Write("二/config/Story_Forest.json","""{"story_forest":{"nodes":{"node_forest_entry":{"textKey":"oak_intro"}}}}""");
        var plus=Load();
        var game=Adventure.Begin(plus.Chapter,1);
        check(plus.Variant!=mod.Variant && plus.Report.Any(x=>x.Contains("note.lua")) && game.S.Gold==plus.Chapter.Hero.Gold+17 && game.S.Level==2 &&
            game.S.Experience==7 && game.Rank.Experience==105 && game.Data.Foes[1] is { Hp:37,Attack:7 } &&
            game.Data.Forest[0].Body.Contains("前爪"),"original manifest, startup script, old table and story links");
        Write(manifest,"""{"priority":8,"files":["WeaponConfig.json","LocalText_en.json","NpcSchedule.json","SkillCinematicConfig.json"]}""");
        Write("二/config/WeaponConfig.json","""{"weapon_1":{"atkBonus":"31"}}""");
        Write("二/config/LocalText_en.json","""{"game_title":{"en":"Ridge Trial"}}""");
        Write("二/config/NpcSchedule.json","""{"schedule_elena":{"schedule":"woods|random|1|cavern|always|peak|always"}}""");
        Write("二/config/SkillCinematicConfig.json","""{"skill_last_stand":{"flash":"rgba(5, 16, 110, .4)"}}""");
        var tuned=Load().Chapter;
        var gear=Adventure.Begin(tuned,700);
        check(tuned.ElenaChance==1 && tuned.Cover.English=="Ridge Trial" &&
            tuned.Cinematics[Move.Counter] is {Color:"05106e",Opacity:.4f},"title, encounter schedule, cinematic appearance");
        gear.ReadPage(true);
        gear.S.Gold=5000;
        gear.BuyWeapon(gear.Map.Weapons.Length);
        while (gear.S.Stage==Stage.Story) gear.ReadPage(true);
        gear.BuyWeapon(1);
        check(gear.WeaponBonus==31 && !gear.BladeEquipped && gear.WeaponUpgrade(gear.Map.Weapons.Length),"stronger user weapons");
        gear.BuyWeapon(gear.Map.Weapons.Length);
        check(gear.BladeEquipped && gear.G.Weapon==0,"recover story sword from stronger weapon");
        Write("二/config/SkillCinematicConfig.json","""{"skill_last_stand":{"flash":"rgba(0,0,400,1)"}}""");
        Reject("rgba");
        Write(manifest,"""{"files":["HeroConfig.json","config/HeroConfig.json"]}""");
        Reject("Duplicate");
        Write(manifest,"""{"files":["HeroConfig.json"],"priority":"ten"}""");
        Reject("priority");
        Write(manifest,"""{"files":["./HeroConfig.json"]}""");
        Reject("Invalid path");
        Write(manifest,"""{"files":["bad\\..\\HeroConfig.json"]}""");
        Directory.CreateDirectory(Path.Combine(root,"Mods","二","config","bad"));
        Reject("Invalid path");
        Write(manifest,"""{"files":["Story_Forest.json"]}""");
        Write("二/config/Story_Forest.json","""{"story_forest":{"nodes":{"node_forest_entry":{"textKey":"missing_text"}}}}""");
        Reject("missing_text");
        Write("二/config/Story_Forest.json","""{"story_forest":{"nodes":{"node_forest_entry":{"next":"nowhere"}}}}""");
        Reject("Structural field");
        Write(manifest,"""{"priority":1,"files":["EnemyPoolConfig.json"]}""");
        Write("二/config/EnemyPoolConfig.json","""{"peak":{"formations":[{"formationId":"only","weight":1,"front":["shadow_slime"],"back":[]}]}}""");
        Reject("Missing required");
        Write("二/config/EnemyPoolConfig.json","""{"woods":{"formations":[{"formationId":"only","weight":1,"front":["bad_foe"],"back":[]}]}}""");
        Reject("bad_foe");
        Write(manifest,"""{"priority":1,"files":["EnemyTemplateConfig.json"]}""");
        Write("二/config/EnemyTemplateConfig.json","""{"ash_wolf":{"name":"狼","hp":10,"atk":3,"def":1,"xp":20,"gold":[1,2],"boss":false,"story":"狼","special":"0"}}""");
        Reject("ash_wolf.png");
        foreach (string file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)) File.Delete(file);
        foreach (string folder in Directory.GetDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))
            Directory.Delete(folder);
        Directory.Delete(root);
        Console.WriteLine("PASS original ten-table expansion, shop, battle, transfer, references, Lua hooks, invalid packs");
    }
}
