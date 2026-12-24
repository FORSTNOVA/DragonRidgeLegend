using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Armory()
    {
        Modal("Armory", 1180, 670);

        // 顶部标题与资产概览
        Type(_data.Schedule.Merchant, 166, 88, 220, 44, 30, Cream, H.Left, true);
        Type($"金币 {Hero.Gold}     ·     攻击 {_game.Attack}     ·     防御 {_game.Defense}",
            406, 94, 594, 34, 20, Amber, H.Right);
        Type(_game.ThisWeek("market_discount") ? "集市八折" : _game.G.Bargain ? "议价折扣生效中" : $"魅力优惠 {_game.CharmDiscount*100:0.#}%",
            1016, 96, 258, 30, 17, _game.G.Bargain ? Mint : Fog, H.Right, _game.G.Bargain);

        Line(166, 144, 1108);

        // 左栏：四阶武器
        var weapons = _game.Map.Weapons;
        Type("武器", 166, 158, 120, 32, 22, Amber, H.Left, true);
        Type($"当前：{_game.WeaponName}", 296, 162, 408, 28, 16, Mint, H.Right);

        for (int i = 0; i < weapons.Length; i++)
        {
            int tier = i + 1;
            var gear = weapons[i];
            int price = _game.GearPrice(gear);
            bool equipped = _game.WeaponTier == tier;
            bool owned = _game.WeaponTier >= tier;
            bool canBuy = !owned && Hero.Gold >= price;
            float y = 200 + i * 110;

            Box(166, y, 538, 98, equipped ? .88f : .78f, equipped);
            Type(gear.Name, 184, y + 12, 316, 30, 21, equipped ? Mint : Cream, H.Left, true);
            Type($"攻击 +{gear.Bonus}", 184, y + 50, 124, 26, 17, Amber);

            string priceNote = tier == 4
                ? "4 级自动获赠"
                : (!owned && price < gear.Price ? $"折后 {price} 金（原 {gear.Price}）" : $"{price} 金");
            Type(priceNote, 310, y + 50, 196, 26, 16, !owned && price < gear.Price ? Mint : Fog);

            string btnId = tier == 4 ? "Blade" : $"Weapon{tier}";
            string btnText = equipped ? "已装备"
                : owned ? "已有更佳"
                : Hero.Gold < price ? $"需 {price} 金"
                : $"购买 · {price} 金";

            Btn(btnId, btnText, 514, y + 23, 174, 52,
                () => Advance(() => _game.BuyWeapon(tier)),
                canBuy, 17, canBuy);
        }

        // 右栏：四阶防具
        var armors = _game.Map.Armor;
        string armorName = Hero.Path.Armor > 0 ? armors[Hero.Path.Armor - 1].Name : "无防具";
        Type("防具", 736, 158, 120, 32, 22, Amber, H.Left, true);
        Type($"当前：{armorName}", 866, 162, 408, 28, 16, Mint, H.Right);

        for (int i = 0; i < armors.Length; i++)
        {
            int tier = i + 1;
            var gear = armors[i];
            int price = _game.GearPrice(gear);
            bool equipped = Hero.Path.Armor == tier;
            bool owned = Hero.Path.Armor >= tier;
            bool canBuy = !owned && Hero.Gold >= price;
            float y = 200 + i * 110;

            Box(736, y, 538, 98, equipped ? .88f : .78f, equipped);
            Type(gear.Name, 754, y + 12, 316, 30, 21, equipped ? Mint : Cream, H.Left, true);
            Type($"防御 +{gear.Bonus}", 754, y + 50, 124, 26, 17, Amber);

            string priceNote = !owned && price < gear.Price
                ? $"折后 {price} 金（原 {gear.Price}）"
                : $"{price} 金";
            Type(priceNote, 880, y + 50, 196, 26, 16, !owned && price < gear.Price ? Mint : Fog);

            string btnText = equipped ? "已装备"
                : owned ? "已有更佳"
                : Hero.Gold < price ? $"需 {price} 金"
                : $"购买 · {price} 金";

            Btn($"Armor{tier}", btnText, 1084, y + 23, 174, 52,
                () => Advance(() => _game.BuyArmor(tier)),
                canBuy, 17, canBuy);
        }

        // 底部提示与返回村镇
        Line(166, 646, 1108);
        string tip = _game.G.Bargain
            ? "议价折扣已自动计入标价，购买后立即生效。"
            : "装备不可降级或重复购买，购买后立即生效。";
        Type(_data.Schedule.Greeting, 166, 650, 880, 31, 17, Amber);
        Type(tip, 166, 681, 880, 31, 17, Fog);

        Btn("Back", "返回村镇", 1080, 660, 194, 54, Village, true, 19, true, Key.Escape);
    }
}
