using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void BossGuide()
    {
        Refresh("BossGuide", "Netharion", .81f, .9f, .2f);

        int phase = _game.Effects.Phase;

        // 顶部标题与当前阶段提示
        Type("魔龙战术", 48, 24, 340, 50, 38, Cream, H.Left, true);
        Type($"暗影魔龙阶段解析   ·   当前处于第 {phase} 阶段", 50, 76, 620, 28, 18, Amber);
        Line(48, 110, 1344);

        string[] tipTags = ["要点 一", "要点 二", "要点 三"];

        void PhaseCard(int num, string title, Color accent, string[] tips)
        {
            float x = 48 + (num - 1) * 456;
            const float y = 128, cardW = 432, cardH = 566;
            bool active = phase == num;

            Box(x, y, cardW, cardH, active ? .95f : .76f, active);
            if (active) Corners(x + 8, y + 8, cardW - 16, cardH - 16, 20);
            Rect(x + 2, y + 2, cardW - 4, active ? 5 : 3, active ? accent : new Color(accent, .45f));

            Type($"0{num}", x + 26, y + 22, 64, 34, 22, active ? accent : new Color(accent, .7f), H.Left, true);
            Type(active ? "当前阶段" : $"第 {num} 阶段", x + 240, y + 24, 166, 30, 17,
                active ? Mint : Fog, H.Right, active);
            Type(title, x + 24, y + 66, cardW - 48, 44, 28, active ? Cream : new Color(Cream, .88f), H.Left, true);
            Rect(x + 26, y + 122, cardW - 52, 1, new Color(active ? accent : Fog, active ? .55f : .25f));

            for (int t = 0; t < tips.Length; t++)
            {
                float ty = y + 142 + t * 138;
                Rect(x + 24, ty, cardW - 48, 124, new Color(Ink, active ? .55f : .42f));
                Rect(x + 24, ty, 3, 124, active ? accent : new Color(Fog, .4f));
                Type(tipTags[t], x + 40, ty + 10, 120, 26, 17, active ? Amber : Fog, H.Left, true);
                Type(tips[t], x + 40, ty + 38, cardW - 80, 80, 18,
                    active ? Cream : new Color(Cream, .82f), H.Left, false, true);
            }
        }

        PhaseCard(1, "『龙爪与吐息』", Mint, [
            "每三回合从龙爪撕裂开始，随后两次暗影吐息攻击前排。",
            "侵蚀持续三回合，每层易伤 10%，最多叠加三层。",
            _game.FlyingFormation ? "半数战斗开场有一只火蜥蜴。半血飞升时再召来两只。" : "魔龙生命降至半血后将会飞升，转入第二阶段。"
        ]);

        PhaseCard(2, "『龙翼蔽天』", Amber, [
            _game.FlyingFormation ? "火蜥蜴挡住近战。用旋风斩、远程同伴或传说一击直击后排。" :
                "优先打倒火蜥蜴。两只蜥蜴存活时，可用全体技能或穿透攻击后排。",
            _game.FlyingFormation ? "飞升后每轮轮流补足两只、一只火蜥蜴。" :
                "魔龙落地后交替发动陨落之火与暗影弹幕。",
            "灼烧每回合损失 5% 生命，建议及时补血。"
        ]);

        PhaseCard(3, "『燃血龙怒』", Coral, [
            "魔龙燃烧 5% 生命并强化攻击，终焉咆哮瞄准剩余生命最高者。",
            "咆哮之后魔龙力竭一回合，防御减半且承伤增加 50%。",
            "暗影狂乱命中全队并令主角恐惧，意志越高越有机会抵抗。"
        ]);

        // 底部返回战况情报
        Line(48, 710, 1344);
        Type("按 Esc 或点击右侧按钮返回战况情报", 48, 728, 1080, 48, 18, Fog);
        Btn("Back", "返回情报", 1188, 724, 204, 54, () => Intel(), true, 20, true, Key.Escape);
    }
}
