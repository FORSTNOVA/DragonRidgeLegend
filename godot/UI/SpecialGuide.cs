using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void SpecialGuide()
    {
        Refresh("SpecialGuide", _game.BattleArt, .83f, .94f, .42f);

        bool dragon = _game.DragonDuel;
        int phase = _game.BossPhaseNumber;
        int total = dragon ? 3 : 2;

        Type(_game.Foe.Name, 120, 24, 1200, 46, 34, Cream, H.Center, true);
        Line(520, 76, 400);

        Box(80, 94, 1280, 134, .95f, true);
        Type("当前阶段", 108, 112, 160, 28, 17, Fog);
        Type($"{phase} / {total}", 276, 110, 140, 32, 22, Amber, H.Right, true, literal: true);
        Type("阶段回合", 108, 162, 160, 28, 17, Fog);
        Type($"{_game.Effects.SpecialTurn}", 276, 160, 140, 32, 22, Mint, H.Right, true, literal: true);
        Rect(444, 112, 2, 98, new Color(Fog, .25f));

        Type("下一招", 472, 112, 200, 28, 17, Coral, heading: true);
        Type(_game.Telegraph, 472, 148, 860, 66, 20, Cream, wrap: true);

        void PhaseCard(int num, string title, string trigger, float y, float h, string? hint = null)
        {
            bool current = phase == num;
            bool reached = phase >= num;

            Box(80, y, 1280, h, current ? .96f : (reached ? .88f : .72f), current);
            if (current) Rect(80, y, 6, h, Amber);

            Type($"{num:D2}", 108, y + 18, 60, 32, 22, current ? Amber : (reached ? Mint : Fog), H.Left, true, literal: true);
            Type(title, 172, y + 18, 160, 32, 21, reached ? Cream : Fog, heading: current);
            Type(trigger, 108, y + 66, 224, 30, 17, current ? Coral : (reached ? Amber : Fog));
            Rect(348, y + 18, 2, h - 36, new Color(Fog, .22f));

            if (hint != null)
                Type(hint, 376, y + 12, 956, h - 24, 19, reached ? Cream : Fog, wrap: true).VerticalAlignment = VerticalAlignment.Center;
        }

        if (dragon)
        {
            PhaseCard(1, "第一阶段", "开战", 248, 122,
                "龙爪撕裂低体质前排，暗影吐息为前排叠加侵蚀。");
            PhaseCard(2, "第二阶段", "50% 生命", 384, 122,
                "飞至后排并召来两只护卫。陨落之火更易瞄准后排，暗影弹幕攻击后排，可用远程或群攻应对。");
            PhaseCard(3, "第三阶段", "26% 生命", 520, 122,
                "驱散护卫，自损 5% 最大生命并提升 30% 攻击。咆哮瞄准生命最高者，力竭时承伤提升 50%，暗影狂乱打击全队。");

            Box(80, 658, 1280, 54, .88f, false);
            Rect(80, 658, 6, 54, Coral);
            Type("跨阶段规则", 108, 672, 224, 28, 17, Coral, heading: true);
            Rect(348, 670, 2, 30, new Color(Fog, .22f));
            Type("一击跨过多道生命线时，剩余伤害会带入下一阶段。", 376, 671, 956, 30, 18, Amber);
        }
        else
        {
            PhaseCard(1, "第一阶段", "开战", 248, 132,
                "留足能量，等首领进入下一阶段、防御降低后再用战技。");

            bool p2Current = phase == 2;
            bool p2Reached = phase >= 2;
            PhaseCard(2, "第二阶段", "51% 生命", 400, 264);
            Type("降防后每回合攻击再升 10%，防御继续降低。信任可使其有 40% 概率迟疑。",
                376, 422, 956, 74, 19, p2Reached ? Cream : Fog, wrap: true);
            Type("奇数回合施放暗影爆发后自损 3%，偶数回合施放狂乱斩。",
                376, 508, 956, 66, 19, p2Reached ? Cream : Fog, wrap: true);
            Type("护盾能吸收攻击伤害。第五回合首领会在出手前自毁。",
                376, 588, 956, 54, 19, p2Current ? Coral : (p2Reached ? Amber : Fog), wrap: true);
        }

        Btn("Back", "返回战斗", 580, 734, 280, 56, Combat, false, 21, true, Key.Escape);
    }
}
