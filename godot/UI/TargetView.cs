using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void TargetView(Move move, string actor, Action<int> select, Action cancel)
    {
        Modal("Targets", 1220, 706);

        string actionName = move == Move.Strike
            ? "挥剑"
            : move == Move.Assist
                ? _game.Member(actor).Skill
                : move==Move.Custom ? _game.Art(actor).Name : _game.Describe(move).Name;

        // 顶部标题与当前招式
        Type("选择前排目标", 142, 72, 340, 44, 30, Cream, H.Left, true);
        Type($"当前招式  ·  {actionName}", 500, 78, 798, 34, 21, Amber, H.Right, true);
        Line(142, 124, 1156);

        var guards = _game.Dragon.Guards;
        int count = guards.Count;
        float cardW = count == 2 ? 460f : 368f;
        float gap = count == 2 ? 48f : 26f;
        float totalW = count * cardW + (count - 1) * gap;
        float startX = (1440f - totalW) / 2f;

        for (int i = 0; i < count; i++)
        {
            int index = i;
            var g = guards[index];
            int maxHp = _game.Rear.Hp;
            int def = _game.GuardDefense(index);
            bool vital = move == Move.Vital;
            bool inExecute = vital && _game.ExecuteAt(index);

            float x = startX + index * (cardW + gap);
            float innerW = cardW - 40f;

            Box(x, 146, cardW, 504, .90f, true);
            Corners(x + 8, 154, cardW - 16, 488, 16);

            // 编号与状态标示
            Type($"前排 {index + 1} 号", x + 20, 162, 156, 30, 21, Amber, H.Left, true);
            Type(inExecute ? "可斩杀" : _game.Rear.Name, x + 180, 164, cardW - 200, 28, 18,
                inExecute ? Coral : Cream, H.Right, inExecute);

            // 火蜥蜴立绘展示区
            Rect(x + 20, 198, innerW, 162, new Color(Ink, .50f));
            Enemy(_page, _game.Rear, x + cardW / 2f, 350, cardW - 76f, 146f);

            // 生命条与数字
            Type("生命", x + 20, 374, 80, 26, 17, Fog);
            Type($"{g.Health} / {maxHp}", x + 100, 374, cardW - 120, 26, 19, Mint, H.Right, true);
            Gauge(x + 20, 406, innerW, 14, g.Health, maxHp, inExecute ? Coral : Mint);

            // 当前防御、破甲与流血剩余回合
            float colW = (innerW - 16f) / 3f;
            float statY = 434f;

            Box(x + 20, statY, colW, 70, .74f);
            Center("当前防御", x + 20, statY + 8, colW, 22, 14, Fog);
            Center($"{def}", x + 20, statY + 34, colW, 28, 20, Cream, true);

            float col2X = x + 20 + colW + 8f;
            Box(col2X, statY, colW, 70, .74f);
            Center("破甲剩余", col2X, statY + 8, colW, 22, 14, Fog);
            Center(g.Shatter > 0 ? $"{g.Shatter} 回合" : "无", col2X, statY + 34, colW, 28, 17,
                g.Shatter > 0 ? Amber : Fog, g.Shatter > 0);

            float col3X = col2X + colW + 8f;
            Box(col3X, statY, colW, 70, .74f);
            Center(_game.AilmentName + "剩余", col3X, statY + 8, colW, 22, 14, Fog);
            Center(g.Bleed > 0 ? $"{g.Bleed} 回合" : "无", col3X, statY + 34, colW, 28, 17,
                g.Bleed > 0 ? Coral : Fog, g.Bleed > 0);

            // 斩杀提示或伤害区间预览
            if (vital)
            {
                int cut = _game.ExecuteLimit;
                string tip = inExecute
                    ? $"已入斩杀线（生命不超过 {cut}）"
                    : $"斩杀线 {cut}（距斩杀差 {g.Health - cut}）";
                Center(tip, x + 16, 518, cardW - 32, 34, 16, inExecute ? Coral : Amber, inExecute);
            }
            else if (move == Move.Strike)
            {
                int lo = _game.StrikePreview(0, index);
                int hi = _game.StrikePreview(5, index);
                Center($"预计普通命中伤害  {lo} - {hi}", x + 16, 518, cardW - 32, 34, 16, Amber);
            }
            else
            {
                Center($"对 {index + 1} 号目标施放「{actionName}」", x + 16, 518, cardW - 32, 34, 16, Fog);
            }

            // 底排选择按钮
            Btn($"Guard{index}", $"选定 {index + 1} 号  [{index + 1}]", x + 20, 568, innerW, 56,
                () => select(index), true, 19, true, (Key)((int)Key.Key1 + index));
        }

        // 底部取消按钮
        Line(142, 668, 1156);
        Type("用数字键或点击按钮选敌。按 Esc 取消，不消耗回合。", 142, 688, 920, 32, 17, Fog);
        Btn("Back", "取消选敌  [Esc]", 1084, 678, 214, 54, cancel, false, 19, true, Key.Escape);
    }
}
