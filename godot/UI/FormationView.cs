using Godot;
using System;
using System.Collections.Generic;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private readonly Dictionary<int, Control> _rankActors = new();

    private void DrawFormation(EnemyView[] units)
    {
        var front = new List<EnemyView>(2);
        var back = new List<EnemyView>(4);
        foreach (var unit in units)
        {
            if (unit.Front) front.Add(unit);
            else back.Add(unit);
        }

        bool hasBoth = front.Count > 0 && back.Count > 0;
        float spriteH = hasBoth ? 110f : 130f;
        float spriteW = hasBoth ? 116f : 126f;

        if (back.Count > 0)
        {
            float tagY = hasBoth ? 212f : 224f;
            float feetY = tagY + 56f + spriteH;
            DrawFormationRow(back, false, tagY, feetY, spriteW, spriteH);
        }

        if (front.Count > 0)
        {
            float tagY = hasBoth ? 384f : 362f;
            float feetY = tagY + 56f + spriteH;
            DrawFormationRow(front, true, tagY, feetY, spriteW, spriteH);
        }

        _opponent = _rankActors[units[0].Slot];
    }

    private void DrawFormationRow(
        List<EnemyView> row,
        bool isFront,
        float tagY,
        float feetY,
        float spriteW,
        float spriteH)
    {
        int count = row.Count;
        float tagW = count switch
        {
            4 => 136f,
            3 => 150f,
            2 => 164f,
            _ => 172f
        };
        float gap = count switch
        {
            4 => 8f,
            3 => 14f,
            2 => 20f,
            _ => 0f
        };
        float totalW = count * tagW + (count - 1) * gap;
        float startX = isFront
            ? (count == 1 ? 786f : 766f)
            : count switch
            {
                4 => 1248f - totalW,
                3 => 1248f - totalW,
                2 => 1248f - totalW,
                _ => 1076f
            };

        int nameSize = count == 4 ? 12 : 13;
        Color rankColor = isFront ? Amber : Lilac;
        string rankPrefix = isFront ? "前" : "后";

        for (int i = 0; i < count; i++)
        {
            var unit = row[i];
            float tagX = startX + i * (tagW + gap);
            float cx = tagX + tagW / 2f;

            _rankActors[unit.Slot] = Actor(MonsterArt(unit.Foe), unit.Foe.Frame, cx, feetY, spriteW, spriteH);

            Box(tagX, tagY, tagW, 52f, .84f);
            Type($"{rankPrefix}{unit.Slot + 1}", tagX + 6f, tagY + 3f, 32f, 19f, 13, rankColor, H.Left, true);
            Type(unit.Foe.Name, tagX + 38f, tagY + 3f, tagW - 44f, 19f, nameSize, Cream, H.Right);
            Gauge(tagX + 6f, tagY + 24f, tagW - 12f, 6f, unit.Health, unit.Foe.Hp,
                unit.Health * 4 <= unit.Foe.Hp ? Coral : Mint);
            string hp = $"{unit.Health}/{unit.Foe.Hp}";
            if (unit.Bleed > 0) hp += $"  {_game.AilmentName}{unit.Bleed}";
            if (unit.Shatter > 0) hp += $"  破甲{unit.Shatter}";
            Center(hp, tagX + 6f, tagY + 32f, tagW - 12f, 18f, 12, Mint);
        }
    }

    private void FormationTargetView(Move move, string actor, EnemyView[] units, Action<int> select, Action cancel)
    {
        Modal("FormationTargets", 1220, 706);

        string actionName = move == Move.Strike
            ? "挥剑"
            : move == Move.Assist
                ? _game.Member(actor).Skill
                : move==Move.Custom ? _game.Art(actor).Name : _game.Describe(move).Name;

        Type("选择目标", 142, 72, 340, 44, 30, Cream, H.Left, true);
        Type($"当前招式  ·  {actionName}", 500, 78, 798, 34, 21, Amber, H.Right, true);
        Line(142, 124, 1156);

        int count = units.Length;
        bool compact = count == 4;
        float cardW = count switch
        {
            2 => 460f,
            3 => 368f,
            _ => 277f
        };
        float gap = count switch
        {
            2 => 48f,
            3 => 26f,
            _ => 16f
        };
        float totalW = count * cardW + (count - 1) * gap;
        float startX = (1440f - totalW) / 2f;
        float pad = compact ? 16f : 20f;

        for (int i = 0; i < count; i++)
        {
            int index = i;
            var unit = units[index];
            float x = startX + index * (cardW + gap);
            float innerW = cardW - pad * 2f;

            Box(x, 146, cardW, 504, .90f, true);
            Corners(x + 8, 154, cardW - 16, 488, 16);

            string rankText = unit.Front ? $"前排 {unit.Slot + 1} 号" : $"后排 {unit.Slot + 1} 号";
            float rankW = compact ? 92f : 136f;
            Type(rankText, x + pad, 160, rankW, 28, compact ? 16 : 20,
                unit.Front ? Amber : Lilac, H.Left, true);
            Type(unit.Foe.Name, x + pad + rankW + 4f, 161, innerW - rankW - 4f, 26,
                compact ? 15 : 18, Cream, H.Right);

            Rect(x + pad, 194, innerW, 148, new Color(Ink, .50f));
            Enemy(_page, unit.Foe, x + cardW / 2f, 334, innerW - 24f, 134f);

            Type("生命", x + pad, 354, 56, 24, 16, Fog);
            Type($"{unit.Health} / {unit.Foe.Hp}", x + pad + 56f, 354, innerW - 56f, 24,
                compact ? 16 : 18, Mint, H.Right, true);
            Gauge(x + pad, 384, innerW, 12, unit.Health, unit.Foe.Hp,
                unit.Health * 4 <= unit.Foe.Hp ? Coral : Mint);

            float colGap = compact ? 6f : 8f;
            float colW = (innerW - colGap * 2f) / 3f;
            float statY = 408f;
            int labelSize = compact ? 13 : 14;
            int statusSize = compact ? 15 : 17;

            float col1X = x + pad;
            Box(col1X, statY, colW, 68, .74f);
            Center("防御", col1X, statY + 8, colW, 20, labelSize, Fog);
            Center($"{unit.Defense}", col1X, statY + 32, colW, 26, compact ? 18 : 20, Cream, true);

            float col2X = col1X + colW + colGap;
            Box(col2X, statY, colW, 68, .74f);
            Center("破甲", col2X, statY + 8, colW, 20, labelSize, Fog);
            Center(unit.Shatter > 0 ? $"{unit.Shatter} 回合" : "无", col2X, statY + 32, colW, 26,
                statusSize, unit.Shatter > 0 ? Amber : Fog, unit.Shatter > 0);

            float col3X = col2X + colW + colGap;
            Box(col3X, statY, colW, 68, .74f);
            Center(_game.AilmentName, col3X, statY + 8, colW, 20, labelSize, Fog);
            Center(unit.Bleed > 0 ? $"{unit.Bleed} 回合" : "无", col3X, statY + 32, colW, 26,
                statusSize, unit.Bleed > 0 ? Coral : Fog, unit.Bleed > 0);

            Box(x + pad, 486, innerW, 64, .74f);
            Center("下回意图", x + pad, 493, innerW, 20, 14, Fog);
            Center(unit.Action, x + pad + 6f, 517, innerW - 12f, 26, compact ? 16 : 18, Amber, true);

            Btn($"Pick{index}", $"选定 {unit.Slot + 1} 号  [{index + 1}]", x + pad, 568, innerW, 56,
                () => select(index), true, compact ? 17 : 19, true, (Key)((int)Key.Key1 + index));
        }

        Line(142, 668, 1156);
        Type("按数字键或点击选敌，按 Esc 取消，不消耗回合。", 142, 688, 920, 32, 17, Fog);
        Btn("Back", "取消选敌  [Esc]", 1084, 678, 214, 54, cancel, false, 19, true, Key.Escape);
    }
}
