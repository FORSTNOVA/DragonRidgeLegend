using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void RunPlan(Plan plan, Action reopen)
    {
        switch (plan.Open)
        {
            case "travel": Destination(_game.Zone(plan.Route),reopen); break;
            case "showEquipment": Armory("Loadout"); break;
            case "buyPotion": VisitTown(() => _game.Do(Errand.Shop),reopen); break;
            case null: VisitTown(() => _game.Perform(plan),reopen); break;
            default: Armory(plan.Open); break;
        }
    }

    private void ExtraPlans(int group, string title, Plan[] plans, int sheet = 0)
    {
        const int perPage = 4;
        int pages = (plans.Length + perPage - 1) / perPage;

        Modal("ExtraPlans", 1240, 716);

        Type(title, 132, 64, 480, 44, 30, Cream, H.Left, true);
        Type($"行动 {Hero.Actions} / {Hero.Budget}   ·   耐心 {_game.Patience} / 3   ·   {Hero.Gold} 金",
            620, 70, 688, 36, 19, Amber, H.Right);
        Line(132, 116, 1176);

        int start = sheet * perPage;
        for (int slot = 0; slot < perPage && start + slot < plans.Length; slot++)
        {
            int index = start + slot;
            Plan plan = plans[index];
            string cost = _game.PlanCost(plan);
            string reason = _game.PlanReason(plan);
            bool canDo = reason == "";
            float ry = 128f + slot * 116f;

            Box(132, ry, 1176, 104, canDo ? .90f : .72f, canDo);
            Rect(134, ry + 10, 4, 84, canDo ? Amber : Fog);

            Type($"{slot + 1}", 150, ry + 12, 30, 30, 18, canDo ? Amber : Fog, H.Center, true);
            Type(plan.Name, 188, ry + 10, 320, 32, 22, canDo ? Cream : Fog, H.Left, true);
            Type(cost, 516, ry + 14, 536, 26, 17, canDo ? Mint : Fog, H.Right);

            if (canDo)
            {
                Type(plan.Text, 188, ry + 48, 864, 46, 16, Cream, H.Left, false, true);
            }
            else
            {
                Type(plan.Text, 188, ry + 44, 864, 24, 15, Fog, H.Left);
                Type(reason, 188, ry + 70, 864, 24, 15, Coral, H.Left);
            }

            Btn($"PlanDo{index}", canDo ? $"执行 [{slot + 1}]" : "暂不可用",
                1072, ry + 22, 216, 60,
                () => RunPlan(plan, () => ExtraPlans(group, title, plans, sheet)),
                false, 18, canDo, (Key)((int)Key.Key1 + slot));
        }

        bool hasFeedback = Hero.Message.Length != 0;
        Box(132, 594, 1176, 60, .86f, hasFeedback);
        Rect(134, 602, 4, 44, hasFeedback ? Mint : Fog);
        Type("反馈", 152, 610, 52, 26, 16, Amber, H.Left, true);
        Type(hasFeedback ? Hero.Message : "选择一项扩展活动执行，或按 Tab 切换常规活动。",
            212, 609, 1076, 38, 16, hasFeedback ? Cream : Fog, H.Left, false, true);

        Line(132, 668, 1176);
        if (pages > 1)
        {
            Btn("PrevPlans", "上页", 132, 680, 96, 54,
                () => ExtraPlans(group, title, plans, sheet - 1), false, 17, sheet > 0, Key.Left);
            Center($"第 {sheet + 1} / {pages} 页", 236, 692, 124, 30, 17, Amber, true);
            Btn("NextPlans", "下页", 368, 680, 96, 54,
                () => ExtraPlans(group, title, plans, sheet + 1), false, 17, sheet + 1 < pages, Key.Right);
            Type("数字键 1-4 执行，左右键翻页", 482, 693, 314, 28, 16, Fog);
        }
        else
        {
            Type("数字键 1-4 执行，Tab 切换常规活动", 132, 693, 660, 28, 17, Fog);
        }

        Btn("StandardPlans", "常规活动 [Tab]", 812, 680, 248, 54,
            () => StandardActivity(group), false, 18, true, Key.Tab);
        Btn("Back", "返回日程 [Esc]", 1076, 680, 232, 54,
            () => AgendaView(), false, 18, true, Key.Escape);
    }
}
