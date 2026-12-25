using DragonRidge;
using System.Text.Json.Nodes;

static class GraphCases
{
    private static void Guide(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".guide");
        var doc=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"StorySkills.md")).ReplaceLineEndings("\n");
        var files=System.Text.RegularExpressions.Regex.Matches(doc,
            @"(?ms)^### ((?:config/)?[A-Za-z0-9._-]+\.json)\n\n```json\n(.*?)\n```");
        check(files.Count==6,"six copyable JSON files in guide");
        foreach (System.Text.RegularExpressions.Match file in files)
            mod.Write(file.Groups[1].Value,file.Groups[2].Value);
        var pack=mod.Load();
        var a=Adventure.Begin(pack.Chapter,700);
        a.ReadPage(true);
        a.StartStory("@wind_trial");
        a.PickStoryChoice(1);
        check(a.ManualStories.Single().Enabled,"defer guide quest");
        a.StartStory("@wind_trial");
        a.PickStoryChoice(0);
        check(a.S.Stage==Stage.Battle && a.ShowArts && a.ArtState(a.ModArts.Single())=="","guide quest teaches Wind Splitter");
        a.Cast("wind_cut");
        a.Save(path);
        a=Adventure.Load(pack.Chapter,path);
        for (int turn=0;turn<12 && a.S.Stage==Stage.Battle;turn++)
            if (a.ArtState(a.Art("wind_cut"))=="") a.Cast("wind_cut");
            else a.Act(Move.Strike);
        check(a.S.Report is {Outcome:Outcome.Victory},"win guide battle");
        int gold=a.S.Gold;
        a.ReturnHome();
        check(a.S.Gold==gold+5 && a.Flag("wind_won") && !a.ManualStories.Single().Enabled,"guide reward exactly once");
        var book=new EnglishBook(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"English.json")));
        book.Bind(pack.Chapter.Catalog);
        check(book.Show(a.ModArts.Single().Name)=="Wind Splitter" && book.NativeEntries==0,"bilingual guide");
        Console.WriteLine("PASS all six JSON blocks from StorySkills.md, branch, lesson, battle reload, reward and English");
    }

    private static void Inline(string path,Action<bool,string> check)
    {
        var mod=new TestMod(path+".inline");
        mod.Use("Story_Drift");
        var json=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","Story_Drift.json"));
        mod.Table("Story_Drift",json);
        var data=mod.Load().Chapter;
        var a=Adventure.Begin(data,1499);
        a.ReadPage(true);
        a.StartStory("@drift");
        check(a.CurrentScene=="graph/drift/road" && !a.StoryBranch &&
            a.Pages is [{Voice:"旁白",Literal:true,Body:"低语森林里还有一盏灯。"},{Literal:true,Body:"风停了。"}],
            "empty and omitted choices advance to paged inline text");
        a.ReadPage();
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.S.Page==1 && a.Pages[1].Literal,"inline text page and language retained");
        a.ReadPage();
        check(a.CurrentScene=="graph/drift/sign" && a.Pages is [{Voice:"艾伦长老",Literal:true,Body:"Turn east at the old oak."}],
            "DialogueConfig speaker on a literal line");
        a.ReadPage();
        a.Save(path);
        a=Adventure.Load(data,path);
        check(a.S.Stage==Stage.Village && a.P.Queue.Count==0 && !a.ManualStories.Single().Enabled,
            "dialogue with no successor ends a one-time story");
        void Reject(Action<JsonObject> edit,string reason)
        {
            var graph=JsonNode.Parse(json)!;
            edit(graph["drift"]!["nodes"]!.AsObject());
            mod.Table("Story_Drift",graph.ToJsonString());
            mod.Reject(reason,check);
        }
        Reject(nodes=>
        {
            nodes.Remove("road");
            nodes.Remove("sign");
            nodes["cross"]!["next"]="entry";
        },"Automatic story cycle");
        Reject(nodes=>nodes["entry"]!["choices"]=null,"next");
        Reject(nodes=>nodes["road"]!["textKey"]="quest_name_forest_start","textKey");
        Reject(nodes=>nodes["sign"]!["text"]="","sign");
        Reject(nodes=>nodes["sign"]!["speaker"]="npc_nonexistent","speaker");
        Console.WriteLine("PASS inline cutscene, empty branches, dialogue speaker, terminal line, reload and errors");
    }

    public static void Verify(string path,Action<bool,string> check)
    {
        Guide(path,check);
        Inline(path,check);
        HookCases.Verify(path,check);
        var m=new TestMod(path+".graphs");
        m.Use("Story_Bridge","ScenarioGraph","LocalText_zh-CN","EnemyTemplateConfig","EnemyPoolConfig");
        m.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"pack","front":["shadow_slime","shadow_slime"],
            "back":["shadow_slime","shadow_slime"],"weight":1}]}}
            """);
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":1,"xp":1}}""");
        m.Table("LocalText_zh-CN","""
            {"bridge":{"zh-CN":"过桥"},"hut":{"zh-CN":"木屋"},"issue":{"zh-CN":"请过桥。<br>愿意吗？"},
             "no":{"zh-CN":"留下"},"yes":{"zh-CN":"过桥"},"key":{"zh-CN":"使用钥匙"},"back":{"zh-CN":"回来了。"}}
            """);
        const string graph="""
            {"bridge":{"storyKey":"bridge","nameKey":"bridge","chapter":3,"art":"Whisper","triggerType":"manual",
              "startNode":"offer","nodes":{
                "offer":{"type":"branch","textKey":"issue","speaker":"npc_hans","choices":[
                  {"textKey":"no","next":"miss"},{"textKey":"yes","next":"go"},
                  {"textKey":"key","next":"use","condition":"flag|found"}]},
                "use":{"type":"action","action":"set_flag|used","next":"last"},
                "miss":{"type":"action","action":"set_flag|refused","next":"done"},
                "go":{"type":"action","action":"set_flag|crossing","next":"test"},
                "test":{"type":"condition","condition":"level_at_least|1|flag|crossing","trueNode":"guard","falseNode":"miss"},
                "guard":{"type":"battle","enemyKey":"shadow_slime","next":"last","defeatNode":"lost","escapeNode":"fled"},
                "lost":{"type":"action","action":"set_flag|lost","next":"done"},
                "fled":{"type":"action","action":"set_flag|fled","next":"done"},
                "last":{"type":"end","nextStory":"after"},
                "done":{"type":"end"}
              },"midNodes":{
                "bless":{"triggerType":"flag_set|crossing","type":"action","action":"set_flag|blessed","next":"done"},
                "announce":{"triggerType":"enemy_defeated|enemy_slime","type":"cutscene","textKey":"back","next":"done"}
              }}}
            """;
        m.Table("Story_Bridge",graph);
        m.Table("ScenarioGraph","""
            {"after":{"scenarioKey":"after","triggerType":"linked","repeat":true,"startNode":"home","nameKey":"hut","nodes":{
               "home":{"type":"dialogue","speaker":"npc_hans","textKey":"back","next":"key"},
               "key":{"type":"action","action":"set_flag|found","next":"done"},"done":{"type":"end"}}},
             "locked":{"triggerType":"manual","nameKey":"hut","startNode":"door","triggerCondition":"flag|found",
               "nodes":{"door":{"type":"action","action":"set_flag|arrived","next":"end"},"end":{"type":"end"}}}}
            """);
        var data=m.Load().Chapter;
        Adventure Begin(Chapter chapter,uint seed=2026)
        {
            var game=Adventure.Begin(chapter,seed);
            game.ReadPage(true);
            return game;
        }
        Adventure RoundTrip(Adventure game)
        {
            game.Save(path);
            return Adventure.Load(game.Data,path);
        }
        static void Blocked(Action action,string reason)
        {
            try { action(); }
            catch (InvalidOperationException e) when (e.Message.Contains(reason,StringComparison.Ordinal)) { return; }
            throw new Exception("Action should be locked: "+reason);
        }
        var a=Begin(data);
        check(a.ManualStories is [{Enabled:true,Completed:false},{Enabled:false}] && a.S.Stage==Stage.Village,
            "manual and gated stories");
        Blocked(()=>a.StartStory("@locked"),"not available");
        a.StartStory("@bridge");
        check(a.Scene.Art=="Whisper" && !a.StoryBranch && a.Pages.Length==2,"paged choice");
        a.ReadPage(true);
        a=RoundTrip(a);
        check(a.StoryBranch && a.StoryChoices is [{Enabled:true},{Enabled:true},{Enabled:false}],"resume at choice");
        Blocked(()=>a.ReadPage(true),"Choose");
        Blocked(()=>a.PickStoryChoice(2),"locked");
        Blocked(()=>a.PickStoryChoice(-1),"locked");
        var refused=Adventure.Load(data,path);
        refused.PickStoryChoice(0);
        check(refused.Flag("refused") && !refused.Flag("crossing") && refused.S.Stage==Stage.Village,"decline branch");
        Blocked(()=>refused.StartStory("@bridge"),"not available");
        a.PickStoryChoice(1);
        a=RoundTrip(a);
        check(a.S.Stage==Stage.Battle && a.Foe.Key=="shadow_slime" && !a.Flag("blessed"),"story battle resume");
        for(int turn=0;turn<6 && a.S.Stage==Stage.Battle;turn++) a.Act(Move.Strike);
        a=RoundTrip(a);
        check(a.S.Report is {Outcome:Outcome.Victory},"story battle report save");
        a.ReturnHome();
        a=RoundTrip(a);
        check(a.CurrentScene=="graph/after/home" && !a.Flag("found"),"linked story before deferred hooks");
        a.ReadPage(true);
        check(a.CurrentScene=="graph/bridge/announce" && a.Flag("found"),"enemy defeated hook");
        a.ReadPage(true);
        check(a.S.Stage==Stage.Village && a.Flag("blessed") &&
            a.ManualStories is [{Enabled:false,Completed:true},{Enabled:true}],"signal after battle");
        a=RoundTrip(a);
        a.StartStory("@locked");
        check(a.Flag("arrived") && a.S.Stage==Stage.Village,"instant action ends correctly");

        var repeat=graph.Replace("\"manual\"","\"manual\",\"repeat\":true");
        m.Table("Story_Bridge",repeat);
        a=Begin(m.Load().Chapter);
        a.StartStory("@bridge");
        a.ReadPage();
        a.PickStoryChoice(1);
        for(int turn=0;turn<6 && a.S.Stage==Stage.Battle;turn++) a.Act(Move.Strike);
        a.ReturnHome();
        a.ReadPage(true);
        a.ReadPage(true);
        a.StartStory("@bridge");
        a.ReadPage();
        check(a.StoryChoices[2].Enabled,"previously locked choice unlocked on repeat");
        a.PickStoryChoice(2);
        a.ReadPage(true);
        check(a.Flag("used") && a.S.Stage==Stage.Village,"once-only triggers do not repeat");

        m.Table("Story_Bridge",graph.Replace("\"manual\"","\"zone_enter|woods|first\""));
        a=Begin(m.Load().Chapter);
        a.Depart();
        a.ReadPage(true);
        check(a.CurrentScene=="graph/bridge/offer" && a.P.Formation.Count==4,"episode queues before formation");
        a.ReadPage(true);
        a.PickStoryChoice(1);
        a=RoundTrip(a);
        check(!a.InFormation && a.S.Stage==Stage.Battle,"script fight isolated from formation");
        for(int turn=0;turn<6 && a.S.Stage==Stage.Battle;turn++) a.Act(Move.Strike);
        a.ReturnHome();
        for (int i=0;i<8 && a.S.Stage!=Stage.Battle;i++)
        {
            a=RoundTrip(a);
            if (a.S.Stage==Stage.Answer) a.Reply(0);
            else a.ReadPage(true);
        }
        a=RoundTrip(a);
        check(a.InFormation && a.FormationViews().Length==4 && a.S.Visits==2,"pending formation restored intact");

        m.Table("Story_Bridge",graph.Replace("\"manual\"","\"game_start\""));
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":200,"atk":60,"xp":1}}""");
        var tough=m.Load().Chapter;
        foreach (var escape in new[]{false,true})
        {
            bool settled=false;
            for (uint seed=1;seed<=32 && !settled;seed++)
            {
                a=Begin(tough,seed);
                a.ReadPage();
                a.PickStoryChoice(1);
                a.S.Health=1;
                for (int i=0;i<5 && a.S.Stage==Stage.Battle;i++) a.Act(escape ? Move.Escape : Move.Strike);
                if (a.S.Report!.Outcome==(escape ? Outcome.Escape : Outcome.Defeat))
                {
                    a=RoundTrip(a);
                    a.ReturnHome();
                    check(a.Flag(escape?"fled":"lost") && !a.Flag("found") &&
                        (escape ? a.S.Stage==Stage.Village : a.CurrentScene=="revival"),"battle outcome path");
                    settled=true;
                }
            }
            check(settled,"reachable outcome "+escape);
        }

        void Bad(string before,string after,string reason)
        {
            m.Table("Story_Bridge",graph.Replace(before,after));
            m.Reject(reason,check);
        }
        Bad("\"startNode\":\"offer\"","\"startNode\":\"absent\"","startNode");
        Bad("\"next\":\"use\"","\"next\":\"void\"","Missing node");
        Bad("\"shadow_slime\"","\"fake_enemy\"","Unknown enemy");
        Bad("\"nextStory\":\"after\"","\"nextStory\":\"bad\"","nextStory");
        Bad("\"flag|found\"","\"random|0.3\"","triggerCondition");
        Bad("\"manual\"","\"town_enter|none\"","triggerType");
        Bad("\"Whisper\"","\"Bogus\"","background");
        Bad("\"next\":\"test\"","\"next\":\"go\"","Unreachable");
        Bad("\"falseNode\":\"miss\"","\"falseNode\":\"go\"","Automatic story cycle");
        Bad("\"done\":{\"type\":\"end\"}","\"done\":{\"type\":\"cutscene\",\"textKey\":\"back\",\"next\":\"done\"}","exit");
        Bad("\"set_flag|refused\"","\"shell|cmd\"","story action");
        Bad("\"key\",\"next\"","\"key\",\"code\":\"x\",\"next\"","code");
    }
}
