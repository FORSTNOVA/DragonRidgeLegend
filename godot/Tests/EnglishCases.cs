using DragonRidge;
using System.Text.Json;

static class EnglishCases
{
    public static void Verify(Chapter chapter,string path,Action<bool,string> check)
    {
        string Read(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,name+".json"));
        var english=Read("English");
        var book=new EnglishBook(english);
        var glossary=new GlossaryIndex(book.Bind(chapter.Catalog));
        check(glossary.Find(0,"").Length==397 && glossary.Find(0,"").All(e=>e.English is {Length:>0} name &&
            !EnglishBook.HasChinese(name)) && chapter.Catalog.English.Count==155 && book.NativeEntries==0,
            "English changes only the display copy of the glossary");

        // Include raw catalog fields and the shorter pages seen after pagination.
        var phrases=new HashSet<string>();
        using var original=JsonDocument.Parse(Read("Chapter"));
        void Visit(JsonElement node)
        {
            switch (node.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var field in node.EnumerateObject()) Visit(field.Value);
                    break;
                case JsonValueKind.Array:
                    foreach (var item in node.EnumerateArray()) Visit(item);
                    break;
                case JsonValueKind.String:
                    string line=node.GetString()!;
                    if (EnglishBook.HasChinese(line)) phrases.Add(line);
                    break;
            }
        }
        Visit(original.RootElement);
        foreach (string source in phrases)
        {
            var result=book.Show(source);
            check(!string.IsNullOrWhiteSpace(result) && !EnglishBook.HasChinese(result),$"Missing English for {source}");
        }
        int builtins=phrases.Count;
        string[] samples=["OriginalMod","PatrolMod","BeaconMod","TideMod","CinderMod"];
        foreach (string sample in samples)
        {
            string folder=Path.Combine(AppContext.BaseDirectory,sample);
            var pack=new TestMod(path+".language."+sample);
            phrases.Clear();
            foreach (var file in Directory.EnumerateFiles(folder,"*.json",SearchOption.AllDirectories))
            {
                string json=File.ReadAllText(file);
                pack.Write(Path.GetRelativePath(folder,file),json);
                using var table=JsonDocument.Parse(json);
                Visit(table.RootElement);
            }
            foreach (var file in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories)
                .Where(f=>Path.GetExtension(f) is ".lua" or ".js"))
                pack.Write(Path.GetRelativePath(folder,file),File.ReadAllText(file));
            var translated=new EnglishBook(english);
            translated.Bind(pack.Load().Chapter.Catalog);
            check(translated.NativeEntries==0,$"{sample} lacks English text");
            foreach (string text in phrases)
            {
                string label=translated.Show(GlossaryIndex.Plain(text));
                check(label.Length>0 && !EnglishBook.HasChinese(label),$"{sample} needs English for {text}");
            }
        }
        void Sentence(string source,string expected)
        {
            string text=book.Show(source);
            check(text==expected,$"{source} expected {expected}, got {text}");
        }
        Sentence("，艾琳娜受到 3 点灼烧伤害",", Elena takes 3 burn damage");
        Sentence("，艾琳娜受到 5 点灼烧伤害 倒下",", Elena takes 5 burn damage and falls");
        Sentence("第 1 回合","Turn 1");
        Sentence("暗影洞窟    /    暗影法师    /    1 回合","Shadow Cavern    /    Shadow Mage    /    1 turn");
        Sentence("1 页     ›","1 page     ›");
        Sentence("前往低语森林","Enter the Woods");
        Sentence("战胜 · 暗影野猪","Victory · Shadow Boar");
        Sentence("行动 3  耐心 1  4 金","AP 3  Patience 1  4 G");
        Sentence("远程 敌防御 -30% 持续 3 回合","Ranged · Enemy DEF −30% for 3 turns");
        Sentence("13/36  流血1  破甲3","13/36  Bleed 1  DEF↓3");
        Sentence("毒伤 3。1号 暗影史莱姆  ·  旋风斩造成 17 点伤害，流血 2。",
            "Poison 3. #1 Shadow Slime · Whirlwind deals 17 damage, bleeding 2.");
        Sentence("冷却 1 回合","Cooldown 1 turn");
        Sentence("第 1 年   春  ·  3 月   第 1 周","Year 1  ·  Spring  ·  Month 3  ·  Week 1");
        Sentence("使用药水，回复 12 点生命。冲锋造成 8 点伤害。","Potion restored 12 HP. Charge deals 8 damage.");
        Sentence("你从眩晕中恢复。敌人正在蓄力。","You shook off the stun. The enemy is charging up.");
        Sentence("强力一击·改造成 128 点伤害，流血 3。","Power Strike II deals 128 damage, bleeding 3.");
        Sentence("对 2 号目标施放「旋风斩」","Cast “Whirlwind” on #2");
        Sentence("命中 2 次（伤害 24）","2 hits for 24 damage");
        Sentence("耗能 20  ·  冷却 1 回合","Energy 20  ·  Cooldown 1 turn");
        Sentence("行动前扣 2 点生命    ·    本次行动将中断","Lose 2 HP before acting    ·    Action interrupted");
        Sentence("  28 金","28 G");
        Sentence("  log {0}","  log {0}");
        foreach (string bad in new[]{
            """{"甲":"{0}"}""","""{"{0}回合":"turn"}""","""{"{1}回合":"turn {1}"}""",
            """{"{0}":"{0}"}""","""{"{0:n}金":"{0:n} G"}""","""{"入口":"入口"}"""})
        {
            try { _=new EnglishBook(bad); }
            catch (InvalidDataException e)
            {
                check(e.Message.Contains("English"),"unhelpful English table error");
                continue;
            }
            throw new Exception("Accepted invalid English table "+bad);
        }
        var m=new TestMod(path+".bilingual");
        m.Use("LocalText_zh-CN","LocalText_en","Story_Bay");
        m.Table("Story_Bay","""
        {"bay":{"nameKey":"name_bay","triggerType":"manual","startNode":"mist","nodes":{
          "mist":{"type":"dialogue","speaker":"npc_hans","textKey":"story_bay","next":"leave"},
          "leave":{"type":"cutscene","textKey":"story_native","next":"end"},
          "end":{"type":"end"}}}}
        """);
        string native=string.Concat(Enumerable.Repeat("鸣钟后出发。",22));
        m.Table("LocalText_zh-CN",$$"""
        {
            "skill_name_power_strike":{"zh-CN":"升龙重斩"},
            "story_native":{"zh-CN":"{{native}}"},
            "story_bay":{"zh-CN":"雾笼孤舟。<br>等我。"},
            "name_bay":{"zh-CN":"黄金湾"}
        }
        """);
        m.Table("LocalText_en","""
        {
            "story_bay":{"en":"A lone boat drifts in fog.<br>Wait for me."},
            "name_bay":{"en":"Golden Bay"}
        }
        """);
        var shipping=m.Load();
        var localized=book.Bind(shipping.Chapter.Catalog);
        check(!localized.English.ContainsKey("skill_name_power_strike"),"stale stock skill name");
        check(book.NativeEntries==2,$"native count {book.NativeEntries} in {string.Join(',',localized.Changed)}");
        check(book.Show("升龙重斩")=="升龙重斩" && book.Show(native)==native,"preserve native labels");
        check(Mods.Passages(native).All(p=>book.Show(p)==p),"preserve paginated native text");
        Sentence("雾笼孤舟。","A lone boat drifts in fog.");
        Sentence("等我。","Wait for me.");
        Sentence("1   黄金湾","1   Golden Bay");
        Sentence("黄金湾，破甲持续 2 回合，命中 2 次（伤害 24），灼烧持续 2 回合，灼烧 5。","Golden Bay, Armor break for 2 turns, 2 hits for 24 damage, Burn for 2 turns, Burn 5.");
        Console.WriteLine($"PASS English {builtins} chapter strings, 397 glossary entries, {samples.Length} sample packs, log clauses and native mod text");
    }
}
