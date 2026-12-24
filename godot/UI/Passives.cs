using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Passives(Action back)
    {
        Modal("Passives", 1100, 660);
        Corners(184, 89, 1072, 632, 24);

        var list = _game.Data.Guild.Passives.Values;
        int unlocked = 0;
        foreach (var p in list)
            if (Hero.Level >= p.Level) unlocked++;

        // 顶部徽章、标题与等级副标题
        Emblem(230, 126, 14);
        Type("战斗被动", 258, 102, 240, 44, 34, Cream, H.Left, true);
        Type($"已生效 {unlocked} / 6", 980, 112, 250, 32, 19, Mint, H.Right, true);
        Type($"当前等级 Lv. {Hero.Level}   ·   达到解锁等级后自动生效", 258, 148, 720, 26, 17, Amber);

        Divider(210, 184, 1020);

        // 六项战斗被动（2×3 卡片排版）
        int index = 0;
        foreach (var p in list)
        {
            bool active = Hero.Level >= p.Level;
            int col = index % 2;
            int row = index / 2;
            float cx = 210 + col * 522;
            float cy = 202 + row * 144;
            index++;

            Box(cx, cy, 498, 126, active ? .88f : .70f, active);
            Rect(cx, cy + 14, 4, 98, active ? Mint : new Color("53615c"));

            Type(p.Name, cx + 22, cy + 14, 176, 32, 22, active ? Cream : Fog, H.Left, true);
            Type($"Lv. {p.Level} 解锁", cx + 202, cy + 18, 140, 26, 16, active ? Amber : Fog);
            Type(active ? "已生效" : "未解锁", cx + 356, cy + 16, 120, 28, 17, active ? Mint : Coral, H.Right, true);

            Line(cx + 22, cy + 54, 454);
            Type(p.Description, cx + 22, cy + 64, 454, 50, 17, active ? Cream : Fog, H.Left, false, true);
        }

        // 底部战斗实时状态（仅战斗中显示）与返回按钮
        Line(210, 634, 1020);
        if (Hero.Stage == Stage.Battle)
        {
            int saves = _game.SecondChances - _game.Team.DeathSaves;
            Box(210, 648, 560, 56, .84f);
            Type($"实时护盾   {_game.Team.Shield}", 234, 656, 236, 40, 20, Mint, H.Left, true);
            Type($"本场免死剩余   {saves} 次", 484, 656, 262, 40, 20, saves > 0 ? Amber : Coral, H.Right, true);
        }

        Btn("Back", "返 回", 1036, 648, 194, 56, back, true, 20, true, Key.Escape);
    }
}
