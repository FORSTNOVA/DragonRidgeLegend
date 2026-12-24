using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void ChooseWeek(int index, Action reopen)
    {
        _game.ChooseWeek(index);
        if (Commit()) Weekly(reopen);
    }

    private void LeaveWeek(Action reopen)
    {
        if (Hero.Stage == Stage.Weekly) VisitTown(_game.LeaveWeek, reopen);
        else reopen();
    }

    private void WeekEmblem(WeekEvent? item, float x, float y, float size)
    {
        string resident = item?.Key switch
        {
            "elder_training" or "allens_letter" => "elder_allen",
            "villager_gift" or "villager_panic" => "mia",
            "hans_ore" => "hans",
            "oldethan_story" => "oldethan",
            "cecilia_song" => "cecilia",
            "mordred_dream" => "mordred",
            "elena_warning" => "elena",
            "merlin_scroll" => "merlin",
            _ => ""
        };
        if (resident != "") Portrait(_data.Guild.Residents.Single(n => n.Key == resident), x, y, size);
        else
        {
            string art = item != null ? _game.WeeklyStory.Art : Hero.Week == 1 ? "Academy" : _game.Town.Art;
            var painting = Image(_page, ReadAsset<Texture2D>($"res://Art/{art}.png"), x,y,size,size);
            painting.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
            painting.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }
    }

    private void Weekly(Action reopen)
    {
        Refresh("Weekly", _game.Town.Art, .83f, .9f, .4f);

        var news = _game.Bulletin;
        var item = _game.EventOfWeek;

        // 顶部标题与菜单按钮
        Emblem(76, 56, 15);
        Type("旅途周报", 108, 26, 260, 48, 38, Cream, H.Left, true);
        Type(_game.Date, 108, 76, 540, 28, 18, Amber);
        Btn("Pause", "菜单", 1252, 34, 132, 56, () => Options(true), false, 20, true, Key.Escape);

        // 精简状态条
        Box(56, 118, 1328, 46, .82f);
        Type($"金币 {Hero.Gold}", 78, 125, 170, 32, 17, Amber);
        Type($"行动 {Hero.Actions} / {Hero.Budget}", 256, 125, 190, 32, 17, Cream, H.Center);
        Type($"心情 {Hero.Mood}", 454, 125, 150, 32, 17, Mint, H.Center);
        Type($"疲劳 {Hero.Fatigue}", 612, 125, 150, 32, 17, Hero.Fatigue >= 70 ? Coral : Fog, H.Center);
        Type($"黑暗值 {_game.G.Darkness}", 774, 125, 190, 32, 17, _game.G.Darkness > 0 ? Lilac : Fog, H.Center);
        Type($"祝福 {_game.G.Blessings}", 976, 125, 170, 32, 17, Amber, H.Center);
        Type($"古卷 {_game.G.Scrolls}", 1160, 125, 202, 32, 17, Mint, H.Right);

        // 左侧插画与纪要框
        Box(56, 186, 380, 380, .80f, true);
        WeekEmblem(item, 68, 198, 356);
        Corners(56, 186, 380, 380, 24);

        // 右侧周报正文主面板
        Box(464, 186, 920, 570, .89f);
        Corners(472, 194, 904, 554, 24);

        if (item == null)
        {
            Box(56, 582, 380, 174, .82f);
            Type(_game.Town.Name, 76, 602, 340, 34, 22, Amber, H.Left, true);
            Line(76, 644, 340);
            Type("本周未遇突发奇事，旅途平稳推进。", 76, 660, 340, 72, 17, Fog, H.Left, false, true);

            Type("本周纪事", 504, 214, 220, 28, 18, Amber, H.Left, true);
            Type(news.Headline, 504, 250, 840, 48, 34, Cream, H.Left, true);
            Divider(504, 314, 840);
            Type(news.News, 504, 342, 840, 270, 22, Cream, H.Left, false, true);

            Btn("ContinueWeek", "继续旅程", 1076, 668, 268, 58,
                () => LeaveWeek(reopen), true, 21, true, Key.Enter, Key.Space);
            return;
        }

        Box(56, 582, 380, 174, .86f);
        Type(news.Headline, 76, 596, 340, 32, 20, Amber, H.Left, true);
        Line(76, 634, 340);
        Type(news.News, 76, 644, 340, 102, 16, Cream, H.Left, false, true);

        Type(_game.Choosing ? "旅途抉择" : "本周见闻", 504, 206, 220, 26, 17, Amber, H.Left, true);
        Type(_game.WeeklyStory.Title, 504, 236, 840, 44, 32, Cream, H.Left, true);
        Divider(504, 290, 840);
        Type(string.Concat(_game.WeeklyStory.Lines.Select(l => l.Body)), 504, 308, 840, 170, 20, Cream, H.Left, false, true);
        Line(504, 492, 840);

        if (_game.Choosing)
        {
            Type("请做出选择", 504, 502, 260, 26, 17, Amber, H.Left, true);

            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                string reason = _game.ChoiceReason(i);
                bool enabled = reason == "";
                float y = 538 + i * 100;
                Key key = i == 0 ? Key.Key1 : Key.Key2;

                var btn = Btn($"Choice{i}", "", 504, y, 840, 86,
                    () => ChooseWeek(idx, reopen), enabled && i == 0, 18, enabled, key);
                var inner = Surface(btn, 0, 0, 840, 86);
                if (!enabled) inner.Modulate = new Color(.72f, .76f, .78f, .88f);

                Put(inner, new ColorRect { Color = enabled ? (i == 0 ? Amber : Mint) : new Color("53615c") }, 0, 14, 4, 58);
                Type($"{i + 1}", 20, 20, 42, 46, 22, enabled ? Amber : Fog, H.Center, true, false, inner);
                Type(item.Options[i], 74, enabled ? 24 : 12, 636, 36, 21, enabled ? Cream : Fog, H.Left, true, false, inner);

                if (enabled)
                    Type($"按 {i + 1} 键", 720, 28, 100, 30, 16, Fog, H.Right, false, false, inner);
                else
                    Type(reason, 74, 50, 740, 26, 16, Coral, H.Left, false, false, inner);
            }
        }
        else
        {
            if (news.Choice >= 0)
                Type($"已作选择：{item.Options[news.Choice]}", 504, 506, 840, 30, 18, Amber, H.Left, true);

            float outcomeY = news.Choice >= 0 ? 546 : 514;
            Type(news.Outcome, 504, outcomeY, 840, 108, 19, Mint, H.Left, false, true);

            Btn("ContinueWeek", "继续旅程", 1076, 668, 268, 58,
                () => LeaveWeek(reopen), true, 21, true, Key.Enter, Key.Space);
        }
    }
}
