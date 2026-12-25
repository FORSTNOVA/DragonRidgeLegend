using DragonRidge;

static class PlotCases
{
    public static void Verify(Chapter baseline, string path, Action<bool,string> check)
    {
        var m = new TestMod(path+".novel");
        m.Use("Story_Prophecy","DialogueConfig","LocalText_zh-CN","Story_Forest","Scenario_Elena","Story_Epilogue");
        m.Table("Story_Prophecy","""
            {"story_prologue":{"startNode":"preface","nodes":{
               "preface":{"type":"cutscene","textKey":"mist","next":"node_intro_3"},
               "node_intro_4":{"next":"addition"},
               "addition":{"type":"dialogue","speaker":"npc_martha","textKey":"at_inn","next":"node_elder_gives_sword"}
            }}}
            """);
        m.Table("LocalText_zh-CN","""
            {"mist":{"zh-CN":"雾起。<br>黎明未至。"},"kitchen":{"zh-CN":"喝点热汤吧。<br>路上小心。"},
             "end_tag":{"zh-CN":"他把旧剑放在柜台上。"},"wind":{"zh-CN":"风过林梢。"}}
            """);
        m.Table("DialogueConfig","""
            {"at_inn":{"dialogueKey":"at_inn","speakerKey":"npc_martha","textKey":"kitchen","responses":""},
             "forest_wind":{"speakerKey":"npc_hans","textKey":"wind"}}
            """);
        m.Table("Story_Forest","""
            {"story_forest":{"nodes":{"node_forest_entry":{"next":"node_action_unlock"}},"midNodes":{
              "node_level_2":{"trueNode":"news"},
              "news":{"type":"dialogue","speaker":"npc_hans","textKey":"forest_wind","next":"node_level2_narrative"}
            }}}
            """);
        m.Table("Scenario_Elena","""
            {"scenario_elena":{"nodes":{"node_leo_response":{"choices":[
               {"next":"node_elena_challenge"},{"next":"node_elena_friendly"}]}}}}
            """);
        m.Table("Story_Epilogue","""
            {"story_epilogue":{"nodes":{"node_hero_medallion":{"next":"sword"},
               "sword":{"type":"dialogue","speaker":"narrator","textKey":"end_tag","next":"node_final_scene"}}}}
            """);
        var data = m.Load().Chapter;
        check(data.Opening.Length == 10 && data.Opening[0].Body == "雾起。" && data.Opening[2] == baseline.Opening[2] &&
              data.Opening[5].Body == "路上小心。" && data.Extra.OpeningArt[6] == "Oath" &&
              data.Opening[6] == baseline.Opening[4], "modded preface and borrowed scenery");
        check(data.World.Scenes["polite"].Lines.SequenceEqual(baseline.World.Scenes["challenge"].Lines) &&
              data.World.Scenes["challenge"].Lines.SequenceEqual(baseline.World.Scenes["polite"].Lines),
              "two Elena references resolve simultaneously");
        check(data.World.Scenes["home"].Lines[4].Body == "他把旧剑放在柜台上。" &&
              data.World.Scenes["home"].Lines[5] == baseline.World.Scenes["home"].Lines[4],
              "epilogue after medallion action");
        var a = Adventure.Begin(data,700);
        for (int i=0;i<5;i++) a.ReadPage();
        a.Save(path);
        var loaded = Adventure.Load(m.Load().Chapter,path);
        check(loaded.S.Page == 5 && loaded.Pages[5].Body == "路上小心。","inserted page roundtrip");
        loaded.ReadPage(true);
        loaded.Depart();
        check(loaded.Pages.Length == 1, "shorter forest route");
        loaded.ReadPage();
        check(loaded.S.Stage == Stage.Battle && loaded.Foe.Key == "forest_boar","forest action retained");
        a.ReadPage(true);
        a.DeveloperCommand("level 2");
        check(a.S.Stage == Stage.Growth && a.Pages.Length == 4 && a.Pages[0].Body == "风过林梢。", "conditional mid-node");
        m.Use("Story_Forest");
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"node_forest_entry":{"next":"node_forest_entry"}}}}""");
        m.Reject("cycle",check);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"node_first_battle_hint":{"next":"node_end"}}}}""");
        m.Reject("action",check);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"node_forest_entry":{"speaker":"npc_ghost"}}}}""");
        m.Reject("speaker",check);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"aside":{"type":"cutscene","textKey":"game_title","next":"node_action_unlock"}}}}""");
        m.Reject("unreachable",check);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"extra":{"type":"action","action":"set_flag|cleared","next":"node_end"}}}}""");
        m.Reject("unreachable",check);
        m.Table("Story_Forest","""{"story_forest":{"nodes":{"node_action_unlock":{"action":"set_flag|cleared"}}}}""");
        m.Reject("structural",check);
        Console.WriteLine("PASS graph start, redirects, speakers, inserted scenes, two branches, post-action, reload and invalid links");
    }
}
