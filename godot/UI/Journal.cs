using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{

    private void VisitFacility(bool palace)
    {
        _game.VisitPlace(palace);
        if (Commit()) Facility(palace);
    }

    private void InviteElena() => Advance(() => _game.ChangeParty("elena"));

    private void ReadDispatch(int index, int page)
    {
        Modal("Dispatch", 1150, 660);
        Type($"行旅日志    /    {index+1:00}", 198, 114, 962, 54, 30, Amber, H.Left, true);
        Line(200, 184, 1040);
        Type(_game.L.Events[index], 210, 201, 1020, 417, 20, Cream, H.Left, false, true);
        Btn("Back","返回日志",570,637,300,55,() => Dispatches(page),true,19,true,Key.Escape);
    }

    private void Rumors() => Rumors(0);

    private void Rumors(int page)
    {
        Modal("Rumors", 1050, 665);
        Type(_game.Town.Name + "    /    城镇见闻", 250, 111, 821, 56, 32, Cream, H.Left, true);
        Type("随着旅程推进，会有新的消息传来。", 250, 172, 837, 37, 18, Fog);
        Divider(250, 222, 936);
        if (_game.Town.Key is "boulder" or "luminara" or "capital")
            Btn("GuildHall", "冒险者公会", 739, 131, 220, 57, () => VisitFacility(false), true, 18, true, Key.G);
        if (_game.Town.Key == "capital")
            Btn("Palace", "艾尔德兰王宫", 972, 131, 220, 57, () => VisitFacility(true), false, 18, true, Key.P);
        if (!_data.CustomMain && Hero.Path.Town == 0 && Hero.Path.Endings.Count > 0)
        {
            var elder = _data.Conversations.Single(c => c.Key == "elder_allen");
            var letter = new Episode("艾伦留下的信","Home",[new Dialogue("艾伦长老", _game.NewsFrom(elder))]);
            Btn("Letter", "艾伦留下的信", 937, 130, 243, 57, () => ReadMemory(letter,0,Rumors), true, 19, true);
        }
        var notes = _game.Notes;
        const int perPage = 5;
        int start = page * perPage;
        if (notes.Length == 0)
            Center("本城暂无符合条件的见闻。", 253, 343, 934, 64, 20, Fog);
        for (int i = start; i < Math.Min(notes.Length,start+perPage); i++)
        {
            string id = notes[i].Id;
            bool read = _game.Known(id);
            var body = _game.Map.Scenes[id].Lines[0].Body;
            var title = Excerpt(body, 34, 34, 769f, 19);
            var button = Btn("Note" + i, "", 253, 245 + 78 * (i-start), 934, 64,
                () => Advance(() => _game.ReadTown(id)));
            var inner = Surface(button, 0, 0, 934, 64);
            Type(read ? "已读" : "新讯", 22, 12, 81, 40, 17, read ? Fog : Mint, H.Center, false, false, inner);
            Type(title, 115, 12, 769, 40, 19, Cream, H.Left, false, false, inner);
            Type("›", 859, 12, 48, 40, 25, Amber, H.Right, true, false, inner);
        }
        if (notes.Length > perPage)
        {
            Btn("PrevNotes","上一页",253,632,168,59,() => Rumors(page-1),false,18,page>0,Key.Left);
            Center($"{page+1} / {(notes.Length+perPage-1)/perPage}",436,632,133,59,18,Amber);
            Btn("NextNotes","下一页",1019,632,168,59,() => Rumors(page+1),false,18,
                start+perPage<notes.Length,Key.Right);
        }
        Btn("Back", "返回城镇", 593, 632, 254, 59, Village, false, 20, true, Key.Escape);
    }

    private void Journal()
    {
        Refresh("Journal", _game.Town.Art, .9f, .94f);
        Rect(0, 0, 1440, 810, new Color(Ink, .3f));
        Emblem(77, 69, 55);
        Type("旅途手记", 121, 34, 493, 65, 38, Cream, H.Left, true);
        if (_game.ManualStories.Length>0)
            Btn("Stories","模组故事    M",920,38,260,56,() => StoryShelf(),true,20,true,Key.M);
        Btn("Back", "返回城镇", 1204, 38, 178, 56, Village, false, 20, true, Key.Escape);
        Box(59, 125, 609, 622, .93f);
        Corners(68, 134, 591, 604);
        Type("行 程", 106, 166, 290, 53, 28, Amber, H.Left, true);
        Type($"{_game.Town.Name}   /   Lv. {Hero.Level}", 310, 171, 306, 43, 19, Fog, H.Right);
        Line(108, 232, 504);
        Type(_game.Guide, 108, 258, 505, 95, 23, Cream, H.Left, false, true);
        Type($"探索   {Hero.Path.Entered.Count} / {_game.Map.Regions.Length} 区域     击败   {Hero.Path.Defeated.Count} / {_data.Foes.Length} 种敌人", 108, 331, 509, 44, 20, Mint);
        Type($"胜利   {Hero.Wins} 场                  结局   {Hero.Path.Endings.Count} / {_data.Endings.Length}", 108, 379, 501, 44, 20, Mint);
        string blade = _game.WeaponName;
        string armor = Hero.Path.Armor > 0 ? _game.Map.Armor[Hero.Path.Armor - 1].Name : "布衣";
        Type($"武器   {blade}           防具   {armor}", 108, 428, 505, 44, 20, Cream);
        if (_data.CustomMain)
        {
            DrawMapTag(_page, "当前主线", 108, 480, 110, 29, Amber);
            Type(_data.CampaignTitle, 230, 476, 382, 62, 17, Cream, wrap: true);
        }
        else
        {
            void Mark(string title, int x, bool found, string clue)
            {
                DrawMapTag(_page, title, x, 477, 110, 29, found ? Amber : Fog);
                Type(found ? "已获得" : clue, x - 6, 509, 122, 28, 15, found ? Mint : Fog, H.Center);
            }
            Mark("龙鳞碎片", 108, _game.HasScale, "东部荒野  Lv.6");
            Mark("龙之契约", 238, _game.Contact, _game.Known("awaken_blade") ? "古代遗迹" : "洞窟唤醒剑");
            Mark("女神之泪", 366, _game.HasTear, _game.L.UsedTear ? "已消耗" : "龙神殿  Lv.14");
            Mark("英雄徽章", 496, _game.HasMedallion, "净化后归乡");
        }
        Line(108, 543, 504);
        Btn("History", "剧情回看", 107, 560, 240, 58, () => History(0), true, 19,
            !_data.CustomMain || Hero.Path.Read.Count > 0, Key.H);
        Btn("Notes", "城镇见闻", 369, 560, 244, 58, Rumors, false, 19, true, Key.T);
        Btn("Revisit",
            _data.CustomMain
                ? (Hero.Path.Endings.Count == 0 ? "通关后可重温结局" : "重温结局")
                : (Hero.Path.Endings.Count == 0 ? "通关后可回到最终抉择" : "回到最终抉择"),
            107, 641, 506, 57, () => Advance(_game.RevisitEnding), false, 19, Hero.Path.Endings.Count > 0, Key.R);
        Box(695, 125, 688, 622, .92f);
        Type(_data.CustomMain ? "主线记录" : "传说记录", 741, 163, 145, 53, 28, Amber, H.Left, true);
        Btn("Quests", "任务册    Q", 895, 158, 190, 55, () => QuestView(_game.CurrentQuest), false, 19, true, Key.Q);
        Btn("Log", "行旅日志    K", 1103, 158, 226, 55, () => Dispatches(), false, 19, true, Key.K);
        Line(742, 232, 589);
        if (_data.CustomMain)
            CampaignLedger();
        else
        {
            var list = _game.Map.Quests;
            for (int i = 0; i < list.Length; i++)
            {
                var q = list[i];
                bool done = _game.Reached(q);
                int y = 244 + 43 * i;
                Type($"{i + 1:00}", 743, y, 73, 38, 15, done ? Mint : Fog);
                Type(q.Name, 817, y, 341, 38, 19, done ? Cream : Fog);
                Type(done ? "已达成" : "未达成", 1163, y, 163, 38, 17, done ? Mint : Fog, H.Right);
            }
        }
    }

    private List<Episode> Memories()
    {
        var result = new List<Episode>();
        if (!_data.CustomMain)
        {
            result.Add(new(_data.Extra.Terms["story_name_prologue"], "Oath", _data.Opening));
            if (Hero.Path.Entered.Contains("woods")) result.Add(new(_data.Extra.Terms["story_name_forest"], "Whisper", _data.Forest));
            if (Hero.Level >= 2) result.Add(new("成长的力量", "Ashford", _data.Growth));
            result.AddRange(_game.GrowthRecaps());
        }
        foreach (string id in Hero.Path.Read)
        {
            var scene = _game.EpisodeFor(id);
            if (_game.L.Choices.ContainsKey(id))
                scene = scene with { Lines = [.. scene.Lines, new("你的选择", _game.ChoiceText(id))] };
            result.Add(scene);
        }
        result.Reverse();
        return result;
    }

    private void History(int page)
    {
        Modal("History", 1052, 690);
        var log = Memories();
        const int size = 8;
        int total = (log.Count + size - 1) / size;
        Type("剧情回看", 252, 101, 398, 61, 33, Cream, H.Left, true);
        Type($"共 {log.Count} 段    /    第 {page + 1} 页，共 {total} 页", 655, 110, 531, 41, 18, Fog, H.Right);
        int row = 0;
        foreach (var entry in log.Skip(page * size).Take(size))
        {
            var button = Btn("Memory" + row, "", 252, 182 + row * 57, 933, 50, () => Playback(entry, 0, page));
            Type(entry.Title, 24, 3, 290, 44, 19, Cream, H.Left, false, false, button);
            string excerpt = Excerpt(entry.Lines[0].Body, 27, 26, 455f, 16);
            Type(excerpt, 320, 3, 455, 44, 16, Fog, H.Left, false, false, button);
            Type($"{entry.Lines.Length} 页     ›", 782, 3, 122, 44, 17, Amber, H.Right, false, false, button);
            row++;
        }
        Btn("Prev", "上一页", 252, 660, 231, 55, () => History(page - 1), false, 19, page > 0, Key.Left);
        Btn("Back", "回到手记", 583, 660, 273, 55, Journal, true, 19, true, Key.Escape);
        Btn("Next", "下一页", 955, 660, 230, 55, () => History(page + 1), false, 19, page + 1 < total, Key.Right);
    }

    private void Playback(Episode entry, int page, int list) => ReadMemory(entry, page, () => History(list));
    private void ReadMemory(Episode entry, int page, Action close)
    {
        Refresh("Playback", entry.Art, .8f, .84f);
        StoryPortrait(entry);
        var line = entry.Lines[page];
        Type("回看    /    " + entry.Title, 68, 39, 900, 50, 26, Cream, H.Left, true);
        Btn("Back", "退出回看", 1206, 42, 169, 52, close, false, 18, true, Key.Escape);
        DialogueCard(line, page, entry.Lines.Length, false);
        bool last = page + 1 == entry.Lines.Length;
        Btn("Prev", "上一句", 113, 688, 188, 48, () => ReadMemory(entry, page - 1, close), false, 18, page > 0, Key.Left);
        Btn("Next", last ? "回到列表" : "下一句", 1120, 688, 204, 48,
            () => { if (last) close(); else ReadMemory(entry, page + 1, close); }, true, 18, true, Key.Space, Key.Enter, Key.Right);
    }
}
