using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Answer()
    {
        var meeting = _game.Meeting;
        Refresh("Answer", meeting.Art, .63f, .95f, .4f);
        Type(meeting.Title, 69, 43, 685, 54, 30, Cream, H.Left, true);
        Btn("Pause", "菜单", 1234, 40, 140, 52, () => Options(true), false, 18, true, Key.Escape);
        Box(60, 515, 1320, 240, .94f);
        Corners(69, 524, 1302, 222);
        Type("艾琳娜", 105, 547, 167, 50, 29, Amber, H.Left, true);
        Type(meeting.Lines[^1].Body, 269, 548, 1055, 45, 20, Cream);
        Line(108, 608, 1224);
        for (int i = 0; i < 2; i++)
        {
            int pick = i;
            Btn("Answer" + i, $"{i + 1}     {_game.Map.Replies[i]}", 104 + 628 * i, 636, 600, 76,
                () => Advance(() => _game.Reply(pick)), false, 20, true, i == 0 ? Key.Key1 : Key.Key2);
        }
    }

    private void Decision()
    {
        Refresh("Choice", "Peak", .83f, .98f);
        Center("深 渊 裂 隙", 280, 48, 880, 77, 52, Cream, true);
        Divider(570, 144, 300);
        Center("你握紧了英雄之刃。三百年的命运，此刻交到了你的手上。", 240, 166, 960, 55, 22, Cream);
        Btn("Pause", "菜单", 1234, 40, 140, 52, () => Options(true), false, 18, true, Key.Escape);

        void PathCard(int pos, string id, string title, string note, Key key, Color ink, string icon)
        {
            float x = 66 + 444 * pos;
            var choice = Btn("Choose_" + id, "", x, 523, 420, 211, () => Advance(() => _game.Decide(id)), false, 20, true, key);
            var inner = Surface(choice, 0, 0, 420, 211);
            inner.Draw += () =>
            {
                inner.DrawLine(new(12, 3), new(408, 3), ink, 2);
                Sigils.Paint(inner, icon, new(210, 51), 23, ink);
            };
            Type($"0{pos + 1}", 23, 16, 80, 36, 17, ink, H.Left, false, false, inner);
            if (Hero.Path.Endings.Contains(id))
                Type("已见证", 281, 16, 113, 36, 16, Mint, H.Right, false, false, inner);
            Type(title, 12, 81, 396, 61, 33, Cream, H.Center, true, false, inner);
            Type(note, 12, 144, 396, 42, 19, ink, H.Center, false, false, inner);
        }
        string purify = _game.Known("tear") ? "以英雄之刃与女神之泪唤醒守护者" : "唤醒奈萨里奥心中的守护者";
        PathCard(0, "purification", "净 化", purify, Key.Key1, Mint, "shield");
        PathCard(1, "sacrifice", "毁 灭", "以自身为代价，摧毁裂隙", Key.Key2, Amber, "strike");
        PathCard(2, "corruption", "吞 噬", "将暗影魔龙的力量据为己有", Key.Key3, Lilac, "skill");
        Center("结局将记入旅途手记，之后可以重选。", 200, 748, 1040, 39, 17, Fog);
    }

    private void Finale()
    {
        var ending = _game.Ending;
        Refresh("Finale", ending.Art, .2f, .99f);
        Fade(0, 310, 1440, 500, 0, .79f);
        Center("龙 脊 传 说     /     终 章", 340, 385, 760, 44, 19, Amber, true);
        Center(ending.Title, 280, 438, 880, 92, 66, Cream, true);
        Divider(508, 544, 424);
        Center(ending.Tag, 235, 558, 970, 56, 25, Cream, true);
        Center($"历时 {Hero.Week + 1} 周      胜利 {Hero.Wins} 场      结局 {Hero.Path.Endings.Count} / 3",
            352, 618, 736, 42, 18, Amber);
        Btn("Title", "返回标题", 315, 692, 246, 65, TitleScreen, false, 21, true, Key.Escape);
        Btn("Revisit", "重回抉择", 597, 692, 246, 65, () => Advance(_game.RevisitEnding), false, 21, true, Key.R);
        Btn("Continue", "继续探索", 879, 692, 246, 65, () => Advance(_game.ContinueAfterEnding), true, 21, true, Key.Enter);
    }

    private void Armory()
    {
        Modal("Armory", 966, 644);
        Type("武 器 防 具", 296, 130, 488, 56, 36, Cream, H.Left, true);
        Type($"金币   {Hero.Gold}", 754, 136, 389, 45, 23, Amber, H.Right);
        Type("购买即穿戴。更换防具只计算新装备的防御加成。", 299, 199, 819, 43, 19, Fog);
        Line(296, 262, 845);
        var blade = _game.Map.Blade;
        Type(blade.Name, 301, 279, 215, 49, 22, Amber, H.Left, true);
        Type($"攻击   +{blade.Bonus}", 525, 281, 210, 47, 19, Mint);
        Type("4 级剧情赠送", 714, 281, 176, 47, 17, Fog);
        Btn("Blade", Hero.Path.HasBlade ? "已持有" : $"购买   {blade.Price} 金", 919, 277, 220, 54,
            () => Advance(_game.BuySword), false, 18, !Hero.Path.HasBlade && Hero.Gold >= blade.Price);
        for (int i = 0; i < _game.Map.Armor.Length; i++)
        {
            var item = _game.Map.Armor[i];
            int tier = i + 1, y = 354 + 70 * i;
            bool equipped = Hero.Path.Armor == tier;
            bool available = tier > Hero.Path.Armor && Hero.Gold >= item.Price;
            Type(item.Name, 301, y, 215, 49, 22, equipped ? Mint : Cream, H.Left, true);
            Type($"防御   +{item.Bonus}", 525, y, 210, 47, 19, Mint);
            if (equipped) Type("已装备", 714, y, 165, 47, 18, Amber);
            Btn("Armor" + tier, Hero.Path.Armor >= tier ? "已达到" : $"购买   {item.Price} 金", 919, y - 3, 220, 54,
                () => Advance(() => _game.BuyArmor(tier)), available, 18, available);
        }
        Line(296, 639, 845);
        Btn("Back", "返回城镇", 592, 663, 256, 57, Village, false, 20, true, Key.Escape);
    }
}
