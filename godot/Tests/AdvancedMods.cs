using DragonRidge;
using System.Text.Json.Nodes;

sealed class TestMod(string path)
{
    public string Root { get; } = path;
    private readonly string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Chapter.json"));
    private readonly string map = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Bindings.json"));
    public void Write(string file, string text)
    {
        var dest = Path.Combine(Root, "Mods", "Patch", file);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.WriteAllText(dest,text);
    }
    public void Use(params string[] names) =>
        Write("mod.manifest.json", System.Text.Json.JsonSerializer.Serialize(new { files = names.Select(n => n + ".json") }));
    public void Table(string name, string text) => Write("config/" + name + ".json", text);
    public ModPack Load(NativeSession? session=null) => Mods.Load(Root, source, map, false, session);
    public void Reject(string needle, Action<bool,string> check)
    {
        try { Load(); }
        catch (Exception e) when (e is InvalidDataException or ScriptFault)
        {
            if (e is ScriptFault) check(e.Message.Contains(" / load") && !e.Message.Contains(" Check "),e.Message);
            check(e.Message.Contains(needle,StringComparison.OrdinalIgnoreCase),e.Message);
            return;
        }
        throw new Exception($"Unrejected invalid mod, expected {needle}.");
    }
}

static class AdvancedMods
{
    public static void Verify(Chapter baseline, string path, Action<bool,string> check)
    {
        var m = new TestMod(path+".overrides");
        m.Use("HeroConfig","LevelNarrative","LocalText_zh-CN","GameParams","SkillEffects","SkillConfig","late/HeroConfig");
        m.Table("HeroConfig", """{"2":{"value":"new_name"},"5":{"value":"5"},"7":{"value":"180"}}""");
        m.Table("late/HeroConfig", """{"7":{"value":"250"}}""");
        m.Table("LevelNarrative", """{"2":{"text":"伸出手。<br>火光跳动。"}}""");
        m.Table("LocalText_zh-CN", """{"new_name":{"zh-CN":"晓星"}}""");
        m.Table("GameParams", """
            {"1":{"value":"25"},"4":{"value":41},"5":{"value":7},"6":{"value":4},
             "11":{"value":0.5},"16":{"value":0.2},"17":{"value":35},"32":{"value":0.1},
             "33":{"value":1500},"36":{"value":80}}
            """);
        m.Table("SkillEffects", """
            {"eff_power_strike":{"damageMultiplier":"2.9"},"eff_last_stand":{"damageMultiplier":"4.2"},
             "eff_battle_cry":{"healPercent":"0.4"},"eff_whirlwind":{"damageMultiplier":"1.3"},
             "toxic":{"effectKey":"toxic","type":"damage_with_debuff","damageMultiplier":"0.2",
               "debuffDuration":"5","debuff":"poison"}}
            """);
        m.Table("SkillConfig", """{"skill_whirlwind":{"effectKey":"toxic"}}""");
        var pack = m.Load();
        Chapter data = pack.Chapter;
        var a = Adventure.Begin(data, 111);
        a.ReadPage(true);
        check(a.Data.Hero.Name == "晓星" && a.Defense == 4 && a.S.Gold == 250 && data.Extra.SaveMs == 1500 &&
            pack.Report.Any(l => l.Contains("后文件覆盖")), "hero reference, defense, interval and later file");
        check(a.DeveloperCommand("level 2").Action == DebugAction.Save &&
            a.S.Stage == Stage.Growth && a.Pages.Length == 4 && a.Pages[1].Body == "火光跳动。", "multi-page level two");
        a.ReadPage();
        a.Save(path);
        a = Adventure.Load(data,path);
        check(a.Pages[a.S.Page].Body == "火光跳动。", "level two page restored");
        a.ReadPage(true);
        a.DeveloperCommand("level 22");
        check(a.S.Level == 22 && a.Rank.Health == 41 && a.Rank.Attack == 7 && a.Rank.Defense == 4 &&
            a.LevelLimit == 25 && a.S.Experience == 0 && data.Extra.Scaled, "campaign cap and post-curve stat gains");
        a.Save(path);
        check(Adventure.Load(data,path).S.Level == 22, "higher-level native slot");

        Adventure Fight(Chapter chapter)
        {
            var game = Adventure.Begin(chapter,700);
            game.ReadPage(true);
            game.Depart();
            game.ReadPage(true);
            return game;
        }
        a = Fight(data with { Hero = data.Hero with { Level=3 } });
        var original = Fight(baseline with { Hero = baseline.Hero with { Level=3 } });
        int hp = a.Foe.Hp;
        check(hp == original.Foe.Hp * 2 && a.Foe.Attack == 2 * original.Foe.Attack &&
              a.Describe(Move.Skill).Description.StartsWith("2.9",StringComparison.Ordinal) &&
              data.Skills[Move.Counter][0].Values["damageMultiplier"] == 4.2 &&
              data.Skills[Move.Cry][0].Values["healPercent"] == .4, "scaling and compact effect keys");
        var wheel = a.Act(Move.Wheel);
        check(a.VenomWheel && wheel.Summary.Contains("中毒 " + hp/10) && a.Effects.Bleed == 4 &&
            wheel.Events.BleedTick && a.Describe(Move.Wheel).Description.Contains("0.2"), "custom effect reference");
        a.Save(path);
        var saved = Adventure.Load(a.Data,path);
        check(a.Act(Move.Guard) == saved.Act(Move.Guard) && a.Effects.Bleed == 3, "modded poison replay");
        foreach (var (chapter,gold,loss) in new[]{(data,250,35),(data,45,9),(baseline,45,45)})
        {
            a = Fight(chapter);
            a.S.Gold = gold;
            a.S.Health = 1;
            a.Battle.Poison = 1;
            a.Act(Move.Guard);
            check(a.S.Report!.Gold == -loss && a.S.Gold == gold-loss, "actual loss, bounded or vanilla");
        }
        m.Use("SkillConfig");
        m.Reject("unknown effect", check);
        m.Table("SkillConfig", """{"skill_whirlwind":{"effectKey":"eff_power_strike"}}""");
        m.Reject("incompatible effect", check);
        m.Table("SkillConfig", """{"skill_whirlwind":{"effectKey":"eff_whirlwind_ii"}}""");
        check(m.Load().Chapter.Skills[Move.Wheel][0].Values["debuffDuration"] == 4, "switch to compatible effect");
        m.Use("GameParams");
        m.Table("GameParams", """{"33":{"value":"0"}}""");
        m.Reject("GameParams/33",check);
        m.Use("SkillEffects");
        m.Table("SkillEffects", """{"eff_whirlwind":{"debuff":"unknown"}}""");
        m.Reject("bleed or poison",check);
        m.Use("EnemyPoolConfig","EnemyTemplateConfig");
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":40}}""");
        m.Table("EnemyPoolConfig","""{"woods":{"enemies":"enemy_slime|0.25|enemy_boar|0.75"}}""");
        var classic = m.Load().Chapter;
        var legacy = classic.World.Regions.Single(r => r.Key=="woods").Groups;
        check(legacy.Select(g => g.Weight).SequenceEqual([25,75]) &&
              legacy.Select(g => classic.Foes[g.Members.Single()].Hp).SequenceEqual([47,65]), "ConfigLoader legacy weighting");
        m.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"mixed","weight":1,"front":["enemy_slime","shadow_slime"],"back":[]}]}}
            """);
        var split = Fight(m.Load().Chapter);
        check(split.FormationViews().Select(u => u.Health).SequenceEqual([47,40]),"two slime sources agree with BattleSystem");
        m.Use("EnemyPoolConfig","EnemyTemplateConfig","EnemyConfig");
        m.Table("EnemyConfig","""{"enemy_slime":{"baseHp":"51","attackType":"ranged"}}""");
        var changed = Fight(m.Load().Chapter);
        check(changed.FormationViews().Select(u => u.Health).SequenceEqual([51,40]) &&
              changed.Data.Extra.Aim["enemy_slime"] == "ranged", "classic edits leave new templates alone");
        m.Use("EnemyPoolConfig","EnemyConfig","LocalText_zh-CN");
        m.Table("LocalText_zh-CN","""{"glass":{"zh-CN":"琉璃蜂"},"tale":{"zh-CN":"总是在微光里盘旋。"}}""");
        m.Table("EnemyConfig","""
            {"bee":{"baseHp":27,"baseAtk":"5","baseDef":2,"goldMin":7,"goldMax":10,"boss":"0",
              "nameKey":"glass","storyKey":"tale","special":"0","xpReward":23,"spriteKey":"shadow_slime"}}
            """);
        m.Table("EnemyPoolConfig","""{"woods":{"enemies":"bee"}}""");
        var custom = Fight(m.Load().Chapter);
        check(custom.Foe.Key == "bee" && custom.Foe.Hp == 27 && custom.Foe.Name == "琉璃蜂" &&
            custom.Foe.Story == "总是在微光里盘旋。", "new legacy creature and default weight");
        custom.Save(path);
        check(Adventure.Load(m.Load().Chapter,path).Foe == custom.Foe,"legacy encounter saves");
        m.Table("EnemyPoolConfig","""{"woods":{"enemies":"bee|-0.1"}}""");
        m.Reject("invalid weight",check);
        m.Table("EnemyPoolConfig","""{"woods":{"enemies":"bee|1","formations":[]}}""");
        m.Reject("either enemies or formations",check);
        Console.WriteLine("PASS EnemyConfig and legacy weighted pools, independent classic and template stats");
        Console.WriteLine("PASS growth parameters, periodic save setting, scaling, loss, effect aliases, redirects and poison");
        var stall=new TestMod(path+".stalls");
        stall.Use("ShopConfig","InnConfig","ConsumableConfig","SkillEffects");
        stall.Table("ShopConfig","""{"shop_blacksmith":{"npcKey":"npc_isabel"}}""");
        stall.Table("InnConfig","""{"inn_boar_rest":{"npcKey":"npc_mia"}}""");
        stall.Table("ConsumableConfig","""{"consumable_potion":{"sfxKey":"sfx_special_heal"}}""");
        stall.Table("SkillEffects","""
            {"skill_effect_power_strike":{"sfxKey":"sfx_hit","vfxKey":"vfx_whirlwind"},
             "eff_power_strike_ii":{"sfxKey":"sfx_special_lightning","vfxKey":"vfx_last_stand"}}
            """);
        var overlay=stall.Load();
        var shop=Adventure.Begin(overlay.Chapter,700);
        check(overlay.Variant=="" && shop.Shopkeeper.Key=="isabel" && shop.Innkeeper.Key=="mia" &&
            shop.Data.Extra.PotionSound=="sfx_special_heal" && shop.Presentation(Move.Skill)==new SkillCue("sfx_hit",FlareKind.Whirlwind),
            "shop, inn, potion and base cues without changing save slot");
        shop.S.Level=7;
        check(shop.Presentation(Move.Skill)==new SkillCue("sfx_special_lightning",FlareKind.LastStand),
            "separate presentation for the upgraded skill");
        foreach (var (table,row,needle) in new (string,string,string)[]{
            ("ShopConfig","""{"shop_blacksmith":{"npcKey":"npc_unknown"}}""","npcKey"),
            ("InnConfig","""{"inn_boar_rest":{"npcKey":"npc_invalid"}}""","npcKey"),
            ("ConsumableConfig","""{"consumable_potion":{"sfxKey":"bgm_title"}}""","sfxKey"),
            ("SkillEffects","""{"eff_legend_strike":{"vfxKey":"vfx_unknown"}}""","vfxKey"),
            ("SkillEffects","""{"eff_legend_strike":{"sfxKey":"sfx_unknown"}}""","sfxKey")})
        {
            stall.Use(table);
            stall.Table(table,row);
            stall.Reject(needle,check);
        }
        Console.WriteLine("PASS shop and inn hosts, cosmetic pack sharing, potion, regular and upgraded skill cues");
    }
}
