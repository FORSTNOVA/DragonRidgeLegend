using DragonRidge;
using System.Text.Json.Nodes;

static class CatalogCases
{
    public static void Verify(Chapter baseline, string path, Action<bool,string> check)
    {
        var m = new TestMod(path + ".words");
        const string zh = "LocalText_zh-CN", en = "LocalText_en";
        var built = new GlossaryIndex(baseline.Catalog);
        check(built.Find(0,"").Length == 397 && built.Find(0,"").Count(x => x.English != null) == 155 &&
            built.Find(7,"").Length == 0 && built.Find(4,"HEAVY BLOW").Any(x => x.Key == "skill_desc_power_strike"),
            "baseline bilingual index and case-insensitive English lookup");
        m.Use(en);
        m.Table(en, """{"skill_desc_power_strike":{"en":"Gather strength."}}""");
        var translated = m.Load();
        check(translated.Variant == "" && new GlossaryIndex(translated.Chapter.Catalog).Find(7,"gather").Single().Section == "战技",
            "display-only translation shares campaign slot");
        m.Table(en, """{"no_such_key":{"en":"Unknown"}}""");
        m.Reject("without Chinese source",check);
        m.Use(zh, en);
        int n = 0;
        var cn = new JsonObject();
        var uk = new JsonObject();
        foreach (var key in baseline.Catalog.Chinese.Keys)
            cn.Add(key,new JsonObject { ["zh-CN"] = $"词{++n:X}" });
        foreach (var key in baseline.Catalog.English.Keys)
            uk.Add(key,new JsonObject { ["en"] = $"Item {++n}" });
        m.Table(zh,cn.ToJsonString());
        m.Table(en,uk.ToJsonString());
        var changed = m.Load().Chapter;
        var all = new GlossaryIndex(changed.Catalog).Find(7,"");
        check(all.Length == cn.Count && changed.Extra.Terms["zone_tip_woods"] == (string)cn["zone_tip_woods"]!["zh-CN"]!,
            "changed bilingual catalog count and exploration tooltip");
        foreach (var item in all)
        {
            check(item.Chinese == (string)cn[item.Key]!["zh-CN"]!,item.Key + " Chinese");
            if (uk.ContainsKey(item.Key)) check(item.English == (string)uk[item.Key]!["en"]!,item.Key + " English");
            else check(item.English == null,item.Key + " untranslated");
        }
        m.Use(zh, en, "ZoneConfig", "InnConfig", "SkillConfig", "NpcSchedule", "NpcConfig","ActivityConfig","EnemyPoolConfig");
        m.Table(zh,"""
            {"cove":{"zh-CN":"先装备好盾牌。"},"rest":{"zh-CN":"先坐下吧。"},
             "blade":{"zh-CN":"挥剑迎敌。"},"lord":{"zh-CN":"龙之王"},"plains":{"zh-CN":"东林"}}
            """);
        m.Table(en,"""{"cove":{"en":"Equip a shield first."}}""");
        m.Table("ZoneConfig","""{"zone_woods":{"tipKey":"cove"}}""");
        m.Table("InnConfig","""{"inn_boar_rest":{"greetingKeyNormal":"rest"}}""");
        m.Table("SkillConfig","""{"skill_power_strike":{"descKey":"blade"}}""");
        m.Table("EnemyPoolConfig","""{"woods":{"nameKey":"plains"}}""");
        m.Table("NpcConfig","""{"npc_netharion":{"titleKey":"lord"}}""");
        m.Table("NpcSchedule","""{"schedule_hans":{"alwaysPresent":"0"},"schedule_elder":{"alwaysPresent":0},"schedule_martha":{"alwaysPresent":0}}""");
        m.Table("ActivityConfig","""
            {"act_shop_potion":{"name":"药铺","shopCategory":"armor","costAP":2,"costPatience":3},
             "act_explore_woods":{"costPatience":"2"},"act_work_blacksmith":{"costPatience":1},
             "act_study_combat":{"costPatience":1},"act_rest_inn":{"costPatience":1}}
            """);
        var data = m.Load().Chapter;
        var game = Adventure.Begin(data,93);
        game.ReadPage(true);
        var words = data.Extra.Terms;
        var phrases = new GlossaryIndex(data.Catalog);
        check(words["zone_tip_woods"] == "先装备好盾牌。" && phrases.Find(7,"equip a shield").Single().Key == "cove" &&
            game.SkillText(Move.Skill) == "挥剑迎敌。" && words["inn_greeting_normal"] == "先坐下吧。" &&
            words["npc_title_netharion"] == "龙之王" && words["pool_name_woods"] == "东林", "custom text references");
        check(!game.Residents.Any(r => r.Key is "elder_allen" or "hans" or "martha") && game.TalkReason("hans") != "",
            "resident schedules gate the social board");
        var shop = data.Extra.Store.Single(x => x.Name == "药铺");
        check(shop.Shelf == "armor" && game.CanVisit(shop) && game.Patience == 3, "market redirect does not take patience");
        game.Do(Errand.Smith);
        check(!game.CanVisit(shop) && game.Patience == 2 && game.CanGo(game.Area), "work, market and travel affordability");
        game.Do(Errand.Study);
        check(game.Patience == 1 && !game.CanGo(game.Area) && game.TravelNote(game.Area).Contains("耐心"), "study spends patience");
        game.Do(Errand.Inn);
        check(game.Patience == 0 && !game.Can(Errand.Study) && !game.Can(Errand.Smith), "inn spends patience");
        var depart = Adventure.Begin(data,93);
        depart.ReadPage(true);
        depart.Depart();
        depart.Save(path);
        check(Adventure.Load(data,path).Patience == 1, "departure patience retained");
        Console.WriteLine("PASS all 397 Chinese + 155 English entries edited, dynamic terms, residents, shops and activity patience");
    }
}
