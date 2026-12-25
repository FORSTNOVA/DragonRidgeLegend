using Godot;
using System;
using static DragonRidge.FantasySkin;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Talents() => TalentsPage(0);

    private void TalentsPage(int selected)
    {
        Refresh("Talents", "Academy", .88f, .97f, .58f);

        var tree = _game.Tree;
        var cur = tree[selected];
        int[] branchStats = [0, 1, 2, 5];

        // 顶部徽章、标题与总览
        Emblem(72, 52, 15);
        Type("学院天赋树", 104, 22, 280, 50, 38, Cream, H.Left, true);
        Type($"已点亮 {_game.G.Talents.Count} / {tree.Length}   ·   等级 Lv. {Hero.Level}   ·   金币 {Hero.Gold}   ·   第 {_game.WeekNumber} 周",
            104, 74, 760, 28, 17, Amber);

        // 左侧星图底板（半透明衬托金线与 19 个天赋节点）
        Box(48, 112, 868, 588, .82f);
        Corners(55, 119, 854, 574, 22);

        Type("四系专精", 114, 124, 444, 26, 18, Amber, H.Center, true);
        Type("跨系秘传与终极", 602, 124, 294, 26, 18, Amber, H.Center, true);

        // 计算 19 节点坐标：0..11 四系三阶，12..17 2x3 跨系，18 终极
        var pos = new Vector2[tree.Length];
        var size = new Vector2[tree.Length];

        for (int row = 0; row < 4; row++)
        {
            float y = 164 + row * 130;
            Type(_game.StatNames[branchStats[row]], 58, y + 24, 48, 30, 18, Amber, H.Center, true);
            for (int col = 0; col < 3; col++)
            {
                int idx = row * 3 + col;
                pos[idx] = new Vector2(114 + col * 154, y);
                size[idx] = new Vector2(132, 78);
            }
        }

        for (int i = 0; i < 6; i++)
        {
            int idx = 12 + i;
            int col = i % 2;
            int row = i / 2;
            pos[idx] = new Vector2(602 + col * 156, 168 + row * 124);
            size[idx] = new Vector2(138, 78);
        }

        pos[18] = new Vector2(648, 558);
        size[18] = new Vector2(202, 86);

        // 金线串联分支、跨系与终极节点
        ArtDraw(c =>
        {
            Color dimLine = new Color(GoldLeaf, .42f);
            Color litLine = Amber;

            // 四系横向连线
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 2; col++)
                {
                    int a = row * 3 + col;
                    int b = a + 1;
                    bool lit = _game.G.Talents.Contains(tree[a].Key);
                    Vector2 p1 = new(pos[a].X + size[a].X, pos[a].Y + size[a].Y / 2);
                    Vector2 p2 = new(pos[b].X, pos[b].Y + size[b].Y / 2);
                    c.DrawLine(p1, p2, lit ? litLine : dimLine, lit ? 2.4f : 1.6f, true);
                }
            }

            // 四系末端汇入跨系纵轴
            float spineX = 578f;
            float topY = pos[2].Y + size[2].Y / 2;
            float botY = pos[11].Y + size[11].Y / 2;
            c.DrawLine(new(spineX, topY), new(spineX, botY), dimLine, 1.6f, true);

            for (int row = 0; row < 4; row++)
            {
                int tail = row * 3 + 2;
                bool lit = _game.G.Talents.Contains(tree[tail].Key);
                float cy = pos[tail].Y + size[tail].Y / 2;
                c.DrawLine(new(pos[tail].X + size[tail].X, cy), new(spineX, cy), lit ? litLine : dimLine, lit ? 2.2f : 1.5f, true);
            }

            for (int row = 0; row < 3; row++)
            {
                int leftCross = 12 + row * 2;
                float cy = pos[leftCross].Y + size[leftCross].Y / 2;
                c.DrawLine(new(spineX, cy), new(pos[leftCross].X, cy), dimLine, 1.6f, true);
            }

            // 跨系节点通往终极节点
            Vector2 ultTop = new(pos[18].X + size[18].X / 2, pos[18].Y);
            float midY = 526f;
            bool ultLit = _game.G.Talents.Contains(tree[18].Key);
            for (int col = 0; col < 2; col++)
            {
                int botCross = 16 + col;
                bool lit = _game.G.Talents.Contains(tree[botCross].Key);
                Vector2 start = new(pos[botCross].X + size[botCross].X / 2, pos[botCross].Y + size[botCross].Y);
                c.DrawLine(start, new(start.X, midY), lit ? litLine : dimLine, lit ? 2.2f : 1.6f, true);
            }
            c.DrawLine(new(pos[16].X + size[16].X / 2, midY), new(pos[17].X + size[17].X / 2, midY), dimLine, 1.6f, true);
            c.DrawLine(new(ultTop.X, midY), ultTop, ultLit ? litLine : dimLine, ultLit ? 2.6f : 1.8f, true);
        });

        // 19 个天赋节点按钮
        for (int i = 0; i < tree.Length; i++)
        {
            int idx = i;
            var t = tree[i];
            bool learned = _game.G.Talents.Contains(t.Key);
            bool canLearn = _game.LearnReason(t) == "";
            bool isSelected = i == selected;
            float w = size[i].X;
            float h = size[i].Y;

            var btn = Btn($"Node_{t.Key}", "", pos[i].X, pos[i].Y, w, h,
                () => TalentsPage(idx), isSelected, 17, true);
            var inner = Surface(btn, 0, 0, w, h);

            if (!learned && !canLearn && !isSelected)
                inner.Modulate = new Color(.70f, .75f, .77f, .86f);

            if (learned)
                Put(inner, new ColorRect { Color = Mint }, 10, 0, w - 20, 3);
            else if (canLearn)
                Put(inner, new ColorRect { Color = Amber }, 10, 0, w - 20, 3);

            Type(t.Name, 6, i == 18 ? 12 : 10, w - 12, 30, i == 18 ? 20 : 18,
                learned ? Mint : Cream, H.Center, true, false, inner);

            string subLabel = learned ? "已点亮" : canLearn ? $"{t.Cost} 金 · 可学" : $"{t.Cost} 金";
            Color subColor = learned ? Mint : canLearn ? Amber : Fog;
            Type(subLabel, 6, i == 18 ? 48 : 44, w - 12, 24, 16, subColor, H.Center, false, false, inner);
        }

        // 右侧：选中天赋详情、点亮与一次性重置
        bool curLearned = _game.G.Talents.Contains(cur.Key);
        string curReason = _game.LearnReason(cur);
        bool curCanLearn = curReason == "";

        Box(936, 112, 456, 588, .92f);
        Corners(943, 119, 442, 574, 22);

        string category = selected < 12
            ? $"{_game.StatNames[branchStats[selected / 3]]}系 · 第 {selected % 3 + 1} 阶"
            : selected < 18 ? "跨系秘传" : "终极天赋";
        Type(category, 964, 132, 220, 28, 17, Amber, H.Left, true);
        Type(curLearned ? "已点亮" : curCanLearn ? "可点亮" : "未满足条件",
            1190, 132, 174, 28, 17, curLearned ? Mint : curCanLearn ? Amber : Coral, H.Right, true);

        Type(cur.Name, 964, 166, 400, 42, 32, Cream, H.Left, true);
        Line(964, 216, 400);

        Type($"费用  {cur.Cost} 金", 964, 228, 194, 30, 19, Hero.Gold >= cur.Cost ? Amber : Coral);
        Type($"等级需求  Lv. {cur.Level}", 1164, 228, 200, 30, 19, Hero.Level >= cur.Level ? Mint : Coral, H.Right);

        Type("前置条件", 964, 272, 400, 26, 17, Amber, H.Left, true);
        string reqText = "基础属性    " + cur.Requirement;
        Type(reqText, 964, 302, 400, 44, 17, Cream, H.Left, false, true);

        Type("天赋效果", 964, 354, 400, 26, 17, Amber, H.Left, true);
        Type(cur.Effect, 964, 384, 400, 66, 18, Mint, H.Left, false, true);

        Line(964, 458, 400);
        string statusDesc = curLearned
            ? "该天赋已点亮并持续生效。"
            : curCanLearn ? "所有条件已满足，可立即点亮。" : $"尚未满足：{curReason}";
        Type(statusDesc, 964, 470, 400, 46, 17, curLearned ? Mint : curCanLearn ? Amber : Coral, H.Left, false, true);

        Btn("Learn", curLearned ? "已点亮" : curCanLearn ? $"点亮天赋  ·  {cur.Cost} 金" : curReason,
            964, 526, 400, 54,
            () => VisitTown(() => _game.Learn(cur.Key), () => TalentsPage(selected)),
            curCanLearn, 19, curCanLearn);

        string resetLabel = _game.G.ResetUsed
            ? "天赋重置已使用"
            : _game.CanReset ? $"重置天赋树（返还 {_game.ResetGold} 金）" : "第 10 周后可重置（限一次）";
        Btn("ResetTree", resetLabel, 964, 594, 400, 48,
            () => Confirm("重置天赋树",
                $"清空全部天赋并返还一半花费，共 {_game.ResetGold} 金。\n整场冒险仅可重置一次，确定要重置吗？",
                "确认重置",
                () => VisitTown(_game.ResetTalents, () => TalentsPage(selected)),
                () => TalentsPage(selected)),
            false, 17, _game.CanReset);

        Type($"剩余金币 {Hero.Gold}   ·   已点亮 {_game.G.Talents.Count} / {tree.Length}",
            964, 654, 400, 28, 16, Fog, H.Center);

        // 底部：操作反馈栏与返回学院按钮
        Box(48, 718, 1120, 66, .86f);
        Type(Hero.Message, 68, 725, 1080, 52, 17, Cream, H.Left, false, true);

        Btn("Back", "返回学院", 1188, 722, 204, 58, Academy, true, 20, true, Key.Escape);
    }
}
