using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void QuestView(int index)
    {
        var pages = _game.QuestPages();
        var current = pages[index];
        var hasNext = current.Next != -1;

        Modal("QuestView", 1060, 650);

        Type("任务册", 240, 112, 260, 48, 32, Amber, H.Left, true);
        Type($"第 {index + 1:00} 条    /    共 {pages.Length:00} 条", 700, 120, 500, 38, 19, Fog, H.Right);
        Line(240, 172, 960);

        Type(current.Name, 240, 192, 620, 50, 26, Cream, H.Left, true);
        Type(current.Active ? "当前线索" : "", 870, 200, 145, 36, 18, current.Active ? Mint : Fog, H.Right);
        Type(current.State, 1025, 200, 175, 36, 18, Amber, H.Right);

        Box(240, 258, 960, 204, .88f);
        Type("任务详情", 268, 274, 200, 30, 16, Amber, H.Left, true);
        Type(current.Brief, 268, 312, 904, 134, 21, Cream, H.Left, false, true);

        Box(240, 480, 960, 54, .82f);
        Type("线索来源", 268, 492, 110, 32, 17, Amber, H.Left, true);
        Type(current.Source, 392, 490, 780, 36, 19, Cream, H.Left);

        if (hasNext)
            Btn("Follow", $"后续任务    {pages[current.Next].Name}    [Enter]", 240, 552, 960, 56,
                () => QuestView(current.Next), true, 19, true, Key.Enter);
        else Center("暂无后续任务",240,552,960,56,18,Fog);

        Line(240, 626, 960);
        Btn("PrevQuest", "上一条", 240, 644, 240, 56, () => QuestView(index - 1), false, 19, index > 0, Key.Left);
        Btn("Back", "回到手记", 580, 644, 280, 56, Journal, true, 19, true, Key.Escape);
        Btn("NextQuest", "下一条", 960, 644, 240, 56, () => QuestView(index + 1), false, 19, index + 1 < pages.Length, Key.Right);
    }
}
