using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void ReachView(Move move, string actor, Action<bool> select, Action cancel)
    {
        Modal("Reach", 800, 402);

        string moveName;
        int cost;
        if (move == Move.Custom)
        {
            var art = _game.Art(actor);
            moveName = art.Name;
            cost = art.Cost;
        }
        else
        {
            moveName = _game.Describe(move).Name;
            cost = _game.Cost(move);
        }
        double backPercent = Math.Round(_game.BackRate(move, actor) * 100d, 1);

        Type("选择目标排", 352, 224, 240, 40, 28, Cream, H.Left, true);
        Type($"{moveName}  ·  耗能 {cost}", 596, 230, 492, 32, 19, Amber, H.Right, true);
        Line(352, 274, 736);

        Box(352, 294, 356, 214, .90f, true);
        Center("前排目标", 368, 312, 324, 32, 22, Amber, true);
        Center("基础伤害 100%", 368, 354, 324, 32, 22, Mint, true);
        Center("多敌时继续选择具体目标", 368, 396, 324, 24, 15, Fog);
        Btn("ReachFront", "攻击前排  [1]", 372, 434, 316, 54, () => select(false), true, 19, true, Key.Key1);

        Box(732, 294, 356, 214, .90f, true);
        Center("后排目标", 748, 312, 324, 32, 22, Lilac, true);
        Center($"基础伤害 {backPercent:0.#}%", 748, 354, 324, 32, 22, Amber, true);
        Center("多敌时继续选择具体目标", 748, 396, 324, 24, 15, Fog);
        Btn("ReachBack", "攻击后排  [2]", 752, 434, 316, 54, () => select(true), true, 19, true, Key.Key2);

        Line(352, 526, 736);
        Type("按 1 或 2 选排。取消不消耗回合和能量。", 352, 548, 520, 30, 16, Fog);
        Btn("Back", "返回  [Esc]", 888, 538, 200, 50, cancel, false, 18, true, Key.Escape);
    }
}
