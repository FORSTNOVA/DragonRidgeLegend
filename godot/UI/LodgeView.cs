using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Lodge()
    {
        Modal("Lodge", 1220, 706);

        // 顶部旅馆标题与关键状态
        Type(_data.Schedule.InnName, 142, 72, 420, 44, 30, Cream, H.Left, true);
        Type($"金币 {Hero.Gold}   ·   生命 {Hero.Health}/{_game.MaxHealth}   ·   行动力 {Hero.Actions}",
            580, 78, 718, 34, 20, Amber, H.Right);
        Line(142, 124, 1156);

        // 旅店主人及问候
        Box(142, 136, 686, 128, .86f, true);
        Portrait(_game.Innkeeper, 158, 148, 104);
        Type(_game.Innkeeper.Name, 278, 146, 462, 26, 19, Amber, H.Left, true);
        Type(_data.Extra.Terms[Hero.Health * 2 < _game.MaxHealth ? "inn_greeting_low_hp" : "inn_greeting_normal"], 278, 176, 534, 80, 17, Cream, H.Left, false, true);

        // 右上：角色状态面板
        Box(846, 136, 452, 128, .84f);
        Type("生命", 866, 148, 80, 24, 16, Fog);
        Type($"{Hero.Health} / {_game.MaxHealth}", 950, 148, 328, 24, 18, Mint, H.Right, true);
        Gauge(866, 176, 412, 12, Hero.Health, _game.MaxHealth, Mint);

        Center("金币", 866, 198, 103, 22, 15, Fog);
        Center($"{Hero.Gold}", 866, 222, 103, 28, 20, Amber, true);

        Center("疲劳", 969, 198, 103, 22, 15, Fog);
        Center($"{Hero.Fatigue}", 969, 222, 103, 28, 20, Coral, true);

        Center("心情", 1072, 198, 103, 22, 15, Fog);
        Center($"{Hero.Mood}", 1072, 222, 103, 28, 20, Mint, true);

        Center("行动力", 1175, 198, 103, 22, 15, Fog);
        Center($"{Hero.Actions}", 1175, 222, 103, 28, 20, Cream, true);

        // 左卡：日程休息
        bool canRest = _game.Can(Errand.Inn);

        Box(142, 282, 564, 372, .90f, true);
        Corners(150, 290, 548, 356, 18);
        Type("日程休息", 172, 304, 240, 38, 26, Cream, H.Left, true);
        Type("消耗行动 · 满血可选", 416, 312, 260, 26, 16, Mint, H.Right);
        Line(172, 350, 504);

        Box(172, 366, 504, 48, .72f);
        Type("消耗", 188, 376, 80, 28, 17, Fog);
        Type($"{_game.InnRest.Cost} 行动   ·   {_game.InnRest.Gold} 金", 274, 376, 386, 28, 19, Amber, H.Right, true);

        Type("· 生命恢复至全满，满血时也可安排。", 172, 430, 504, 28, 17, Cream);
        Type($"· 疲劳 {_game.InnRest.Fatigue:+0;-0;0}   ·   心情 {_game.InnRest.Mood:+0;-0;0}", 172, 466, 504, 28, 17, Mint);
        Type("· 计入本周日程，适合同时恢复体力与状态。", 172, 502, 504, 28, 16, Fog);

        string restNote = canRest ? "休息后也有机会入梦。" :
            Hero.Actions < _game.InnRest.Cost ? $"行动不足，需要 {_game.InnRest.Cost} 点。" : $"金币不足，需要 {_game.InnRest.Gold} 金。";
        Type(restNote, 172, 540, 504, 28, 17, canRest ? Mint : Coral);

        Btn("RestDay", $"日程休息  [1] · {_game.InnRest.Gold} 金", 172, 580, 504, 54,
            () => Advance(() => _game.Do(Errand.Inn)),
            canRest, 19, canRest, Key.Key1);

        // 右卡：过夜疗伤
        bool canLodge = _game.Can(Errand.Lodge);

        Box(734, 282, 564, 372, .90f, true);
        Corners(742, 290, 548, 356, 18);
        Type("过夜疗伤", 764, 304, 240, 38, 26, Cream, H.Left, true);
        Type("不耗行动 · 仅伤时可选", 1008, 312, 260, 26, 16, Lilac, H.Right);
        Line(764, 350, 504);

        Box(764, 366, 504, 48, .72f);
        Type("消耗", 780, 376, 80, 28, 17, Fog);
        Type($"0 行动   ·   {_game.InnPrice} 金", 866, 376, 386, 28, 19, Amber, H.Right, true);

        Type("· 过夜疗伤并恢复生命，满血时无法选择。", 764, 430, 504, 28, 17, Cream);
        Type("· 不消耗行动力，不改变疲劳与心情。", 764, 466, 504, 28, 17, Fog);
        Type("· 过夜期间有概率入梦。", 764, 502, 504, 28, 16, Lilac);

        string lodgeNote = canLodge ? $"这次能恢复 {_game.MaxHealth-Hero.Health} 点生命。" :
            Hero.Health == _game.MaxHealth ? "生命已满，无需疗伤。" : $"金币不足，需要 {_game.InnPrice} 金。";
        Type(lodgeNote, 764, 540, 504, 28, 17, canLodge ? Mint : Coral);

        Btn("Night", $"过夜疗伤  [2] · {_game.InnPrice} 金", 764, 580, 504, 54,
            () => Advance(() => _game.Do(Errand.Lodge)),
            canLodge, 19, canLodge, Key.Key2);

        // 底部导航
        Line(142, 668, 1156);
        Type("过夜房费随等级变化，已计入魅力与集市优惠。", 142, 688, 690, 32, 17, Fog);
        Btn("GoShop", "前往商店", 854, 678, 210, 54, Armory, false, 19, true);
        Btn("Back", "返回村镇  [Esc]", 1084, 678, 214, 54, Village, false, 19, true, Key.Escape);
    }
}
