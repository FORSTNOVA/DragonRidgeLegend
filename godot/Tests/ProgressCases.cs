using DragonRidge;
using System.Text.Json.Nodes;

static class ProgressCases
{
    public static void Verify(string path, Action<bool,string> check)
    {
        var m = new TestMod(path+".calendar");
        m.Use("AchievementReward","CalendarEvents","AchievementConfig","TitleConfig","LevelCurve","LocalText_zh-CN");
        var awards = new JsonObject();
        var names = new JsonObject();
        void Add(string key,string condition,string param)
        {
            names[key+"_name"] = new JsonObject { ["zh-CN"]="山路见闻" };
            awards["mod_"+key] = new JsonObject
            {
                ["key"]=key, ["nameKey"]=key+"_name", ["descKey"]="achieve_desc_first_kill",
                ["conditionType"]=condition, ["conditionParam"]=param, ["hidden"]=key == "asmith"
            };
        }
        Add("asmith","npc_affinity","npc_hans|1");
        Add("finish","ending_achieved","purification");
        Add("first_test","exam_passed","D");
        Add("one","attr_threshold","STR|6");
        Add("all","attr_all_threshold","5");
        Add("best","attr_max_threshold","7");
        Add("wood","story_flag","forest_entered");
        Add("armed","own_item","wooden_sword");
        awards["achieve_mid_level"]=new JsonObject { ["conditionType"]="attr_threshold",["conditionParam"]="CHA|6",["hidden"]="1" };
        m.Table("AchievementConfig",awards.ToJsonString());
        m.Table("LocalText_zh-CN",names.ToJsonString());
        m.Table("AchievementReward","""
            {"honor":{"achieveKey":"mod_asmith","rewardType":"title","rewardKey":"title_night"},
             "sword":{"achieveKey":"mod_all","rewardType":"item","rewardKey":"weapon_1"},
             "coat":{"achieveKey":"mod_armed","rewardType":"item","rewardKey":"armor_leather_vest"},
             "stock":{"achieveKey":"mod_one","rewardType":"item","rewardKey":"consumable_potion","rewardAmount":2},
             "reward_first_kill":{"rewardType":"title","rewardKey":"title_night"},
             "reward_all_skills":{"rewardType":"gold","rewardAmount":43}}
            """);
        m.Table("TitleConfig","""
            {"7":{"zh-CN":"远行者"},"8":{"key":"title_night","zh-CN":"守夜人","desc":"篝火还很明亮。"}}
            """);
        m.Table("LevelCurve","""{"1":{"titleKey":"title_night"}}""");
        m.Table("CalendarEvents","""
            {"event_summer_festival":{"trigger":{"week":2},"conditionFlag":"forest_entered"},
             "festival":{"key":"oak","nameKey":"event_name_birthday","category":"personal","trigger":{"season":"spring","probability":1}},
             "rare":{"key":"rare","nameKey":"event_name_birthday","trigger":{"week":1,"probability":0.5}},
             "never":{"key":"never","nameKey":"event_name_birthday","trigger":{"totalWeeks":1,"probability":0}}}
            """);
        var data=m.Load().Chapter;
        var book=new RecordBook();
        var game=Adventure.Begin(data,727);
        game.ReadPage(true);
        check(data.Awards.Length==21 && data.Prizes.Length==11 && data.Awards.Single(a=>a.Key=="best").Id=="mod_best","new award identity");
        check(game.Title=="守夜人" && data.Levels.Skip(6).Take(4).All(v=>v.Title=="远行者") &&
            data.Prizes[0].Title=="守夜人" && data.Prizes[6] is { Kind:"gold",Amount:43 },"title and variable prize links");
        check(game.Prizes(book).Single(p=>p.Key=="asmith") is {Name:"隐藏成就",Enabled:false,Gift:"达成后揭晓"} &&
            data.Extra.Hidden.Contains("mid_level"), "both hidden representations and no preview");
        check(game.Occasions(0).Any(e=>e.Key=="oak") && game.Occasions(11).Any(e=>e.Key=="oak") &&
            !game.Occasions(12).Any(e=>e.Key=="oak") && !game.Occasions(0).Any(e=>e.Key=="never") &&
            !game.Occasions(13).Any(e=>e.Key=="summer_festival"), "season ranges and zero chance and flag gate");
        int[] Calendar(Adventure a) => Enumerable.Range(0,96).Where(i=>a.Occasions(i).Any(e=>e.Key=="rare")).ToArray();
        int[] preview=Calendar(game);
        check(preview.All(i=>i%4==0) && preview.SequenceEqual(Calendar(game)),"calendar preview stable");
        book.Capture(game);
        check(book.Earned.SetEquals(["all"]),"only the six-attribute condition is met");
        int gold=game.S.Gold;
        game.TakePrize(book,"all");
        book.Capture(game);
        game.TakePrize(book,"armed");
        check(game.WeaponTier==1 && game.P.Armor==1 && game.S.Gold==gold && !game.Prizes(book).Single(p=>p.Key=="armed").Enabled,
            "weapon and armor reward actually equipped without payment, no duplicates");
        game.Relation("hans").Closeness=10;
        game.S.Strength=6;
        game.G.Charm=7;
        game.P.Entered.Add("woods");
        book.Capture(game);
        check(book.Earned.SetEquals(["all","armed","asmith","one","best","wood","mid_level"]) &&
            game.Occasions(13).Any(e=>e.Key=="summer_festival"), "affinity, flags, stats and season change");
        int potions=game.S.Potions;
        game.TakePrize(book,"one");
        game.TakePrize(book,"asmith");
        check(game.L.Honor=="asmith" && game.S.Potions==potions+2,"custom title and stack reward");
        game.Save(path+".prizes");
        book.Save(path+".album");
        game=Adventure.Load(data,path+".prizes");
        book=RecordBook.Load(path+".album",data);
        check(preview.SequenceEqual(Calendar(game)) && game.L.Collected.SetEquals(["all","one","armed"]) &&
            game.Title=="守夜人" && !book.Capture(game),"mod calendar, equipment, prize and gallery persistence");
        game.G.Passed.Add("D");
        game.P.Endings.Add("purification");
        check(book.Capture(game) && book.Earned.IsSupersetOf(["finish","first_test"]),"exam and ending conditions");

        void Reject(string table,string row,string message)
        {
            m.Use(table);
            m.Table(table,row);
            m.Reject(message,check);
        }
        Reject("CalendarEvents","""{"event_birthday":{"trigger":{"probability":2}}}""","probability");
        Reject("CalendarEvents","""{"event_birthday":{"conditionFlag":"undefined"}}""","undefined");
        Reject("CalendarEvents","""{"event_birthday":{"trigger":{"day":1}}}""","day");
        Reject("AchievementConfig","""{"achieve_first_kill":{"hidden":"perhaps"}}""","hidden");
        Reject("AchievementConfig","""{"achieve_first_kill":{"conditionType":"exam_passed","conditionParam":"Q"}}""","exam_passed");
        Reject("AchievementConfig","""{"achieve_first_kill":{"conditionType":"npc_affinity","conditionParam":"ghost|1"}}""","ghost");
        Reject("AchievementConfig","""{"achieve_first_kill":{"conditionType":"attr_threshold","conditionParam":"XYZ|1"}}""","XYZ");
        Reject("AchievementReward","""{"reward_first_kill":{"rewardType":"item","rewardKey":"phantom"}}""","phantom");
        Reject("AchievementReward","""{"reward_first_kill":{"achieveKey":"not_here"}}""","not_here");
        Reject("TitleConfig","""{"extra":{"key":"title_mist","zh-CN":"晨星"}}""","Unreferenced title");
        Console.WriteLine("PASS mod achievement gates, titles, prize equipment, persistence and calendar previews");
    }
}
