using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Chapel()
    {
        Refresh("Chapel", "Sanctuary", .12f, .48f);

        // 左侧宽 600 留给金色女神像明亮露出，仅在左下角放置铭文与金币信息
        Box(36, 656, 528, 118, .84f);
        Corners(43, 663, 514, 104, 18);
        Type("圣 殿 祈 愿", 60, 668, 220, 34, 24, Amber, H.Left, true);
        Type($"持有金币   {Hero.Gold}", 300, 670, 240, 32, 20, Cream, H.Right, true);
        Line(60, 708, 480);
        Type("金色神像静默垂视，庇佑立誓前行的旅人。", 60, 720, 480, 36, 17, Fog);

        // 右侧圣殿仪式菜单面板
        Box(636, 28, 764, 754, .92f, true);
        Corners(644, 36, 748, 738, 24);

        Type("女神圣殿", 668, 46, 300, 46, 34, Cream, H.Left, true);
        if (_data.CustomMain) Type(_data.CampaignTitle, 980, 56, 388, 32, 19, Amber, H.Right, true);
        else Type($"誓愿  ·  {_game.VowName}", 980, 56, 388, 32, 19, Amber, H.Right, true);
        Line(668, 102, 700);

        // 状态概览：祝福与暗蚀
        Rect(668, 116, 340, 122, new Color(Ink, .58f));
        Rect(668, 116, 4, 122, Mint);
        Type("女神祝福", 686, 124, 140, 28, 18, Mint, H.Left, true);
        Type($"{_game.G.Blessings} / 99 场", 830, 124, 162, 28, 18, Cream, H.Right, true);
        Gauge(686, 158, 306, 8, _game.G.Blessings, 99, Mint);
        Type("10 金币延长一场，攻击 +10%，场数可叠加，上限 99。", 686, 174, 306, 56, 17, Fog, H.Left, false, true);

        Color darkColor = _game.Scars > 0 ? Coral : Mint;
        Rect(1028, 116, 340, 122, new Color(Ink, .58f));
        Rect(1028, 116, 4, 122, darkColor);
        Type("暗蚀状态", 1046, 124, 140, 28, 18, darkColor, H.Left, true);
        Type($"暗纹 {_game.Scars} · 黑暗 {_game.G.Darkness}", 1190, 124, 162, 28, 18, Cream, H.Right, true);
        Type(_game.CorruptionText, 1046, 162, 306, 64, 17, _game.Scars > 0 ? Coral : Fog, H.Left, false, true);

        // 操作反馈（最多 50 字，自动换行）
        Rect(668, 250, 700, 78, new Color(Ink, .48f));
        Rect(668, 250, 3, 78, Amber);
        Type(Hero.Message, 684, 258, 672, 62, 17, Cream, H.Left, false, true);

        // 圣殿交互列表
        bool canCleanse = _game.CleanseReason == "";
        bool canDream = _game.DreamReason == "";

        // 1. 祈祷祝福
        Type("祈祷祝福", 668, 346, 180, 28, 20, Cream, H.Left, true);
        Type(_game.CanPray
                ? "胜利后消耗一场，战败后祝福消散。"
                : "当前金币不足或祝福场数已达上限。",
            668, 376, 464, 44, 17, _game.CanPray ? Fog : Coral, H.Left, false, true);
        Btn("Pray", "祈祷  ·  10 金币", 1148, 356, 220, 54,
            () => VisitTown(_game.Pray, () =>
            {
                Chapel();
                Play("sfx_heal");
                if (!_still) Flare(FlareKind.Blessing,new Vector2(401,212));
            }), _game.CanPray, 19, _game.CanPray);
        Rect(668, 424, 700, 1, new Color(Amber, .2f));

        if (_data.CustomMain)
        {
            Box(668, 430, 700, 162, .92f);
            Type("当前主线", 694, 446, 140, 28, 17, Amber, H.Left, true);
            Type(_data.CampaignTitle, 842, 446, 500, 28, 17, Fog, H.Right, true);
            Line(694, 482, 648);
            Type(_game.Guide, 694, 492, 648, 88, 17, Cream, H.Left, false, true);
        }
        else
        {
            // 2. 净化暗蚀
            Type("净化暗蚀", 668, 430, 180, 28, 20, Cream, H.Left, true);
            Type(canCleanse ? "可使用女神之泪解除当前暗蚀，恢复清明。" : _game.CleanseReason,
                668, 460, 464, 44, 17, canCleanse ? Mint : Coral, H.Left, false, true);
            Btn("Cleanse", "净 化 暗 蚀", 1148, 440, 220, 54,
                ConfirmCleanse, canCleanse, 19, canCleanse);
            Rect(668, 508, 700, 1, new Color(Amber, .2f));

            // 3. 重定誓愿
            Type("重定誓愿", 668, 514, 180, 28, 20, Cream, H.Left, true);
            Type(_game.CanReviseVow
                    ? $"已立下{_game.VowName}，可在圣殿重新确立。"
                    : Hero.Level < 3 ? "升至 3 级时立下最初的誓愿。" : "通关后可再次立誓，改变归隐的去向。",
                668, 544, 464, 44, 17, _game.CanReviseVow ? Fog : new Color(Fog, .68f), H.Left, false, true);
            Btn("Vow", "重 定 誓 愿", 1148, 524, 220, 54,
                () => VisitTown(_game.ReviseVow, Chapel), false, 19, _game.CanReviseVow);
            Rect(668, 592, 700, 1, new Color(Amber, .2f));
        }

        // 4. 前往梦境
        Type("沉入梦境", 668, 598, 180, 28, 20, Lilac, H.Left, true);
        Type(canDream ? "循神像微光步入梦境，开启隐藏试炼。" : _game.DreamReason,
            668, 628, 464, 44, 17, canDream ? Lilac : Coral, H.Left, false, true);
        Btn("Dream", "前 往 梦 境", 1148, 608, 220, 54,
            VisitDream, false, 19, canDream);

        // 底部圣物与返回
        Line(668, 686, 700);
        if (_data.CustomMain) Btn("Journal", "旅途手记", 668, 702, 336, 54, Journal, false, 20, true, Key.J);
        else Btn("Relics", "圣 物 殿 堂", 668, 702, 336, 54, Relics, false, 20, true);
        Btn("Back", "返 回 村 镇", 1032, 702, 336, 54, Village, true, 20, true, Key.Escape);
    }
}
