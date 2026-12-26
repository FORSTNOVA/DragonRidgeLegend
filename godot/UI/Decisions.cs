using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Answer()
    {
        var meeting = _game.Meeting;
        Refresh("Answer", meeting.Art, .63f, .95f, .4f);
        Type(meeting.Title, 69, 43, 685, 54, 30, Cream, H.Left, true);
        Btn("Pause", "菜单", 1234, 40, 140, 52, () => Options(true), false, 18, true, Key.Escape);
        Box(60, 515, 1320, 240, .94f);
        Corners(69, 524, 1302, 222);
        Play(_bank.Dialogue("艾琳娜"));
        Type("艾琳娜", 105, 547, 167, 50, 29, Amber, H.Left, true);
        Type(meeting.Lines[^1].Body, 269, 548, 1055, 45, 20, Cream);
        Line(108, 608, 1224);
        for (int i = 0; i < 2; i++)
        {
            int pick = i;
            Btn("Answer" + i, $"{i + 1}     {_game.Map.Replies[i]}", 104 + 628 * i, 636, 600, 76,
                () => Advance(() => _game.Reply(pick)), false, 20, true, i == 0 ? Key.Key1 : Key.Key2);
        }
    }

    private void Decision()
    {
        Refresh("Choice", "Peak", .83f, .98f);
        Center("深 渊 裂 隙", 280, 38, 880, 74, 52, Cream, true);
        Divider(570, 126, 300);
        Center("你握紧了英雄之刃。三百年的命运，此刻交到了你的手上。", 240, 142, 960, 42, 21, Cream);
        Box(270, 196, 900, 48, .82f);
        Center($"誓愿    {_game.VowName}     ·     {_game.CorruptionText}", 290, 202, 860, 36, 18,
            _game.Corrupted ? Coral : Amber);
        Btn("Pause", "菜单", 1234, 40, 140, 52, () => Options(true), false, 18, true, Key.Escape);

        void PathCard(int pos, string id, string title, string note, Key key, Color ink, string icon)
        {
            var fate = _game.FateFor(id);
            float x = 54 + 338 * pos;
            var choice = Btn("Choose_" + id, "", x, 500, 318, 232, () => Advance(() => _game.Decide(id)), false, 20, true, key);
            var inner = Surface(choice, 0, 0, 318, 232);
            inner.Draw += () =>
            {
                inner.DrawLine(new(12, 3), new(306, 3), ink, 2);
                Sigils.Paint(inner, icon, new(159, 48), 22, ink);
            };
            Type($"0{pos + 1}", 18, 14, 60, 32, 17, ink, H.Left, false, false, inner);
            if (Hero.Path.Endings.Contains(fate.Key))
                Type("已见证", 200, 14, 100, 32, 17, Mint, H.Right, false, false, inner);
            Type(title, 12, 78, 294, 48, 30, Cream, H.Center, true, false, inner);
            Type(note, 18, 134, 282, 84, 17, ink, H.Center, false, true, inner);
        }

        string purify = _game.Corrupted
            ? "暗蚀未消，将走平凡之路"
            : _game.HasTear ? "以英雄之刃与女神之泪唤醒守护者" : "唤醒奈萨里奥心中的守护者";
        string sacrifice = _game.Corrupted ? "暗蚀未消，将走平凡之路" : "以自身为代价，摧毁裂隙";
        string retire = $"依誓愿走向「{_game.FateFor("retire").Title}」";

        PathCard(0, "purification", "净 化", purify, Key.Key1, Mint, "shield");
        PathCard(1, "sacrifice", "毁 灭", sacrifice, Key.Key2, Amber, "strike");
        PathCard(2, "corruption", "吞 噬", "将暗影魔龙的力量据为己有", Key.Key3, Lilac, "skill");
        PathCard(3, "retire", "归 隐", retire, Key.Key4, Fog, "trees");
        Center("结局将记入旅途手记，之后可以重选。", 200, 748, 1040, 39, 17, Fog);
    }

    private void Finale()
    {
        var ending = _game.Ending;
        Refresh("Finale", ending.Art, .2f, .99f);
        Fade(0, 310, 1440, 500, 0, .79f);
        if (_data.CustomMain)
        {
            Type(_data.CampaignTitle, 200, 382, 1040, 50, 19, Amber, H.Center, true, true);
            Type(ending.Title, 140, 440, 1160, 94, 44, Cream, H.Center, true, true);
        }
        else
        {
            Center("龙 脊 传 说     /     终 章", 340, 385, 760, 44, 19, Amber, true);
            Center(ending.Title, 280, 438, 880, 92, 66, Cream, true);
        }
        Divider(508, 544, 424);
        Center(ending.Tag, 235, 558, 970, 56, 25, Cream, true);
        Center($"历时 {Hero.Week + 1} 周      胜利 {Hero.Wins} 场      结局 {Hero.Path.Endings.Count} / {_data.Endings.Length}",
            352, 618, 736, 42, 18, Amber);
        Btn("Title", "返回标题", 198, 692, 240, 65, TitleScreen, false, 21, true, Key.Escape);
        Btn("Revisit", _data.CustomMain ? "重温结局" : "重回抉择", 466, 692, 240, 65, () => Advance(_game.RevisitEnding), false, 21, true, Key.R);
        Btn("NewPlus", $"开启第 {_game.L.Cycle + 1} 周目", 734, 692, 240, 65, ConfirmPlus, false, 21, true, Key.N);
        Btn("Continue", "继续探索", 1002, 692, 240, 65, () => Advance(_game.ContinueAfterEnding), true, 21, true, Key.Enter);
    }
}
