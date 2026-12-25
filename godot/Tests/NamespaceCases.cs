using DragonRidge;
using System.Text.Json.Nodes;

static class NamespaceCases
{
    public static void Verify(string path, Action<bool,string> check)
    {
        // Expected slot IDs come from the published 0.7 loader with complete
        // rows, including unmodified nested fields, in a one-file package.
        var tables = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")))!["Tables"]!;
        var m = new TestMod(path+".slots");
        Chapter Compare(string table, string id, string field, JsonNode value, string variant)
        {
            m.Use(table);
            JsonNode row = tables[table]![id]!["Source"]!.DeepClone();
            if (field.Length == 0) row = value;
            else
            {
                var keys = field.Split('.');
                var parent = row;
                foreach (string key in keys[..^1]) parent = parent[key]!;
                parent[keys[^1]] = value;
            }
            m.Table(table,new JsonObject { [id]=row }.ToJsonString());
            var pack = m.Load();
            check(pack.Variant == variant,$"0.7 slot {table}/{id}/{field} expected {variant}, got {pack.Variant}");
            return pack.Chapter;
        }

        Compare("TownConfig","capital","name","新","9506D8B5FAAF3760");
        Compare("TownConfig","ashford","minLevel",2,"8EE85D339E1B95E2");
        Compare("TownNarrative","_global_completed","","新","CE5A6C947C374C8C");
        var elena = Compare("Scenario_Elena","scenario_elena","nodes.node_elena_meet.textKey",
            "hero_name_rio","783BA5FF1C65BCF4");
        check(elena.World.Scenes["elena"].Lines[0].Voice == "艾琳娜","story text retains speaker");
        var hans = Compare("Story_Cavern","story_cavern","midNodes.node_hans_surprise.textKey",
            "hero_name_rio","2E7AA5A969EF8B57");
        check(hans.Conversations[1].Lines["hero_level_4"] == "里奥" &&
            hans.Guild.Greetings["hans"][3].Body == "里奥" && hans.World.Scenes["level_4"].Lines[2].Body == "里奥",
            "shared dialogue updates the scene and both greetings");

        var rank = Compare("LevelCurve","9","titleKey","hero_name_rio","63D9D08A419E10F8");
        check(rank.Levels[8].Title == "里奥" && rank.Levels[7].Title == "传说英雄","one level title override");
        var title = Compare("TitleConfig","7","zh-CN","新","F451A0043232BB78");
        check(title.Levels[6..10].All(r => r.Title == "新") && title.Prizes.Single(p => p.Key == "all_skills").Title == "新",
            "definition renames every use of the same title");
        var prize = Compare("AchievementReward","reward_first_boss","rewardKey","hero_name_rio","98E077D49A35BC98");
        check(prize.Prizes.Single(p => p.Key == "first_boss").Title == "里奥" && prize.Levels[5].Title == "屠龙者",
            "reward points to its own title");

        m.Use("LevelCurve");
        m.Table("LevelCurve","""{"7":{"titleKey":"hero_name_rio"},"9":{"titleKey":"npc_name_hans"}}""");
        var separate = m.Load();
        m.Table("LevelCurve","""{"9":{"titleKey":"npc_name_hans"}}""");
        check(separate.Chapter.Levels[6].Title == "里奥" && separate.Chapter.Levels[8].Title == "铁匠汉斯" &&
            separate.Variant != m.Load().Variant,"distinct titles on a shared source do not erase the first edit");
    }
}
