using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Peek()
    {
        _game.Peek();
        if (Commit()) Intel();
    }

    private void TurnDetail(int index, int page)
    {
        Modal("TurnDetail", 1120, 664);
        Center("回合详情", 200, 106, 1040, 60, 32, Amber, true);
        Line(202, 182, 1036);
        Type(_game.L.Turns[index], 216, 212, 1008, 422, 21, Cream, H.Left, false, true);
        Btn("Back", "返回战报", 584, 635, 272, 56, () => Intel(page), true, 19, true, Key.Escape);
    }

    private void Intel(int page = 0)
    {
        Modal("Intel", 1230, 690);

        bool finished = Hero.Stage == Stage.Report;
        Type("战况情报", 148, 84, 300, 44, 32, Amber, H.Left, true);
        Type($"生命 {Hero.Health}/{_game.MaxHealth}     攻击 {_game.Attack}     防御 {_game.Defense}     药水 {Hero.Potions}",
            560, 92, 732, 32, 18, Cream, H.Right);
        Line(148, 138, 1144);

        // 智力与魅力属性说明卡片
        Rect(148, 148, 556, 68, new Color(Ink, .56f));
        Rect(148, 148, 4, 68, Mint);
        Type($"智力   {_game.Stat(3):0}", 168, 154, 150, 28, 20, Mint, H.Left, true);
        Type("30 洞察前排  ·  60 兼察前后排", 322, 156, 366, 26, 17, Fog, H.Right);
        Type("高智力可在战中揭示敌方阵势与破绽。", 168, 186, 520, 26, 17, Cream);

        Rect(736, 148, 556, 68, new Color(Ink, .56f));
        Rect(736, 148, 4, 68, Lilac);
        Type($"魅力   {_game.Stat(4):0}", 756, 154, 150, 28, 20, Lilac, H.Left, true);
        Type($"药水保留概率  {_game.PreserveChance * 100:0.#}%", 916, 156, 360, 26, 17, Amber, H.Right, true);
        Type("魅力达 40 时，濒危同伴受击减伤 30%。", 756, 186, 520, 26, 17, Cream);

        // 中上部战术洞察与行动预测面板
        Rect(148, 232, 1144, 148, new Color(Ink, .48f));
        Rect(148, 232, 4, 148, Amber);

        Type("阵势洞察", 168, 244, 110, 30, 18, Amber, H.Left, true);
        Type(_game.Insight, 288, 244, 754, 56, 17, Cream, H.Left, false, true);

        Rect(168, 304, 874, 1, new Color(Amber, .2f));

        Type("行动预测", 168, 314, 110, 30, 18, Mint, H.Left, true);
        Type(_game.Prediction, 288, 314, 754, 58, 17, _game.CanPeek ? Fog : Cream, H.Left, false, true);

        Btn("Peek", "洞察先机  Space", 1064, 274, 208, 60, Peek, _game.CanPeek, 18, _game.CanPeek, Key.Space);

        // 下部回合战报（最新优先，每页 4 行，不修改原列表）
        var turns = _game.L.Turns;
        int count = turns.Count;
        const int perPage = 4;
        int pages = count == 0 ? 1 : (count + perPage - 1) / perPage;
        int start = page * perPage;

        Type("回合战报", 148, 398, 180, 30, 20, Amber, H.Left, true);
        Type(count == 0 ? "暂无记录" : $"共 {count} 条记录  ·  最新优先  ·  第 {page + 1} / {pages} 页",
            740, 400, 552, 28, 17, Fog, H.Right);

        Rect(148, 434, 1144, 208, new Color(Ink, .54f));
        if (count == 0)
        {
            Type("本场尚无战报。行动后会记录每一回合的详情。", 172, 518, 1096, 36, 18, Fog, H.Center);
        }
        else
        {
            for (int row = 0; row < perPage && start + row < count; row++)
            {
                int idx = count - 1 - (start + row);
                float ry = 446 + row * 48;
                var item = Btn("Turn" + row, "", 160, ry, 1120, 40, () => TurnDetail(idx, page));
                string line = Localize(turns[idx]);
                int limit=English ? 100 : 55;
                Type(line.Length > limit+1 ? line[..limit] + "…" : line, 12, 3, 1000, 34, 17,
                    row == 0 && page == 0 ? Cream : Fog, H.Left, false, false, item);
                Type("详情   ›", 1010, 3, 92, 34, 16, Amber, H.Right, false, false, item);
            }
        }

        // 底部翻页与返回战斗
        Line(148, 656, 1144);
        Btn("Prev", "上一页  ←", 148, 672, 176, 52, () => Intel(page - 1), false, 18, page > 0, Key.Left);
        Type($"第 {page + 1} / {pages} 页", 336, 682, 160, 32, 18, Amber, H.Center);
        Btn("Next", "下一页  →", 508, 672, 176, 52, () => Intel(page + 1), false, 18, page + 1 < pages, Key.Right);
        if (!finished && _game.CustomBoss)
            Btn("PatternGuide", "首领战术", 842, 672, 216, 52, PatternGuide, false, 18, true, Key.B);
        else if (!finished && _game.HasSpecialGuide)
            Btn("SpecialGuide", "首领战术", 842, 672, 216, 52, SpecialGuide, false, 18, true, Key.B);
        else if (!finished && (_game.DragonDuel || _game.Foe.Key=="fire_lizard"))
            Btn("BossGuide", "魔龙战术", 842, 672, 216, 52, BossGuide, false, 18, true, Key.B);
        Btn("Back", finished ? "返回结算" : "返回战斗", 1088, 672, 204, 52, finished ? Settlement : Combat, true, 20, true, Key.Escape);
    }
}
