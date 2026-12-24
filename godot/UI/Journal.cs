using Godot;
using System.Collections.Generic;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Rumors()
    {
        Modal("Rumors", 1050, 665);
        Type(_game.Town.Name + "    /    城镇见闻", 250, 111, 821, 56, 32, Cream, H.Left, true);
        Type("随着旅程推进，会有新的消息传来。", 250, 172, 837, 37, 18, Fog);
        Divider(250, 222, 936);
        var notes = _game.Notes;
        for (int i = 0; i < notes.Length; i++)
        {
            string id = notes[i].Id;
            bool read = _game.Known(id);
            var body = _game.Map.Scenes[id].Lines[0].Body;
            var title = body.Length > 34 ? body[..34] + "…" : body;
            var button = Btn("Note" + i, "", 253, 245 + 78 * i, 934, 64,
                () => Advance(() => _game.ReadTown(id)));
            var inner = Surface(button, 0, 0, 934, 64);
            Type(read ? "已读" : "新讯", 22, 12, 81, 40, 17, read ? Fog : Mint, H.Center, false, false, inner);
            Type(title, 115, 12, 769, 40, 19, Cream, H.Left, false, false, inner);
            Type("›", 859, 12, 48, 40, 25, Amber, H.Right, true, false, inner);
        }
        Btn("Back", "返回城镇", 593, 632, 254, 59, Village, false, 20, true, Key.Escape);
    }

    private void Journal()
    {
        Refresh("Journal", _game.Town.Art, .9f, .94f);
        Rect(0, 0, 1440, 810, new Color(Ink, .3f));
        Emblem(77, 69, 55);
        Type("旅途手记", 121, 34, 493, 65, 38, Cream, H.Left, true);
        Btn("Back", "返回城镇", 1204, 38, 178, 56, Village, false, 20, true, Key.Escape);
        Box(59, 125, 609, 622, .93f);
        Corners(68, 134, 591, 604);
        Type("行 程", 106, 166, 290, 53, 28, Amber, H.Left, true);
        Type($"{_game.Town.Name}   /   Lv. {Hero.Level}", 310, 171, 306, 43, 19, Fog, H.Right);
        Line(108, 232, 504);
        Type(_game.Guide, 108, 258, 505, 95, 23, Cream, H.Left, false, true);
        Type($"探索   {Hero.Path.Entered.Count} / {_game.Map.Regions.Length} 区域     击败   {Hero.Path.Defeated.Count} / {_data.Foes.Length} 种敌人", 108, 331, 509, 44, 20, Mint);
        Type($"胜利   {Hero.Wins} 场                  结局   {Hero.Path.Endings.Count} / 3", 108, 379, 501, 44, 20, Mint);
        string blade = Hero.Path.HasBlade ? _game.Map.Blade.Name : "练习剑";
        string armor = Hero.Path.Armor > 0 ? _game.Map.Armor[Hero.Path.Armor - 1].Name : "布衣";
        Type($"武器   {blade}           防具   {armor}", 108, 428, 505, 44, 20, Cream);
        void Mark(string title, int x, bool found, string clue)
        {
            DrawMapTag(_page, title, x, 477, 110, 29, found ? Amber : Fog);
            Type(found ? "已获得" : clue, x - 6, 509, 122, 28, 15, found ? Mint : Fog, H.Center);
        }
        Mark("龙鳞碎片", 108, _game.Known("scale"), "东部荒野  Lv.6");
        Mark("龙之契约", 238, _game.Contact, "古代遗迹");
        Mark("女神之泪", 366, _game.Known("tear"), "龙神殿  Lv.14");
        Mark("英雄徽章", 496, _game.HasMedallion, "净化后归乡");
        Line(108, 543, 504);
        Btn("History", "剧情回看", 107, 560, 240, 58, () => History(0), true, 19, true, Key.H);
        Btn("Notes", "城镇见闻", 369, 560, 244, 58, Rumors, false, 19, true, Key.T);
        Btn("Revisit", Hero.Path.Endings.Count == 0 ? "通关后可回到最终抉择" : "回到最终抉择", 107, 641, 506, 57,
            () => Advance(_game.RevisitEnding), false, 19, Hero.Path.Endings.Count > 0, Key.R);
        Box(695, 125, 688, 622, .92f);
        Type("传 说 记 录", 741, 163, 395, 53, 28, Amber, H.Left, true);
        Type("主线里程碑", 1030, 170, 303, 44, 18, Fog, H.Right);
        Line(742, 232, 589);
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

    private List<Episode> Memories()
    {
        var result = new List<Episode> { new("黎明守夜", "Oath", _data.Opening) };
        if (Hero.Path.Entered.Contains("woods")) result.Add(new("初入低语森林", "Whisper", _data.Forest));
        if (Hero.Level >= 2) result.Add(new("成长的力量", "Ashford", _data.Growth));
        result.AddRange(_game.GrowthRecaps());
        foreach (string id in Hero.Path.Read) result.Add(_game.EpisodeFor(id));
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
            string excerpt = entry.Lines[0].Body.Replace('\n', ' ');
            if (excerpt.Length > 27) excerpt = excerpt[..26] + "…";
            Type(excerpt, 320, 3, 455, 44, 16, Fog, H.Left, false, false, button);
            Type($"{entry.Lines.Length} 页     ›", 782, 3, 122, 44, 17, Amber, H.Right, false, false, button);
            row++;
        }
        Btn("Prev", "上一页", 252, 660, 231, 55, () => History(page - 1), false, 19, page > 0, Key.Left);
        Btn("Back", "回到手记", 583, 660, 273, 55, Journal, true, 19, true, Key.Escape);
        Btn("Next", "下一页", 955, 660, 230, 55, () => History(page + 1), false, 19, page + 1 < total, Key.Right);
    }

    private void Playback(Episode entry, int page, int list)
    {
        Refresh("Playback", entry.Art, .8f, .84f);
        var line = entry.Lines[page];
        Type("回看    /    " + entry.Title, 68, 39, 900, 50, 26, Cream, H.Left, true);
        Btn("Back", "退出回看", 1206, 42, 169, 52, () => History(list), false, 18, true, Key.Escape);
        DialogueCard(line, page, entry.Lines.Length, false);
        bool last = page + 1 == entry.Lines.Length;
        Btn("Prev", "上一句", 113, 688, 188, 48, () => Playback(entry, page - 1, list), false, 18, page > 0, Key.Left);
        Btn("Next", last ? "回到列表" : "下一句", 1120, 688, 204, 48,
            () => { if (last) History(list); else Playback(entry, page + 1, list); }, true, 18, true, Key.Space, Key.Enter, Key.Right);
    }
}
