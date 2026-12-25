using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Armory() => Armory("AllGoods", 0, 0);

    private void Armory(string tab) => Armory(tab, 0, 0);

    private void Armory(string tab, int weaponPage, int armorPage)
    {
        Modal("Armory", 1220, 716);

        // 顶部店名、金币与折扣
        Type(_data.Schedule.Merchant, 142, 66, 340, 44, 30, Cream, H.Left, true);
        Type($"金币 {Hero.Gold}   ·   攻击 {_game.Attack}   ·   防御 {_game.Defense}",
            492, 72, 470, 34, 20, Amber, H.Right);
        bool specialDiscount = _game.ThisWeek("market_discount") || _game.G.Bargain;
        string discountText = _game.ThisWeek("market_discount")
            ? "集市八折生效中"
            : _game.G.Bargain
                ? "议价折扣生效中"
                : $"魅力优惠 {_game.CharmDiscount * 100:0.#}%";
        Type(discountText, 978, 74, 320, 30, 17, specialDiscount ? Mint : Fog, H.Right, specialDiscount);

        // 页签栏
        ArmoryTab("AllGoods", "全部  [1]", 142, 118, 172, tab == "AllGoods", () => Armory("AllGoods"), Key.Key1);
        ArmoryTab("Weapons", "武器  [2]", 324, 118, 172, tab == "Weapons", () => Armory("Weapons"), Key.Key2);
        ArmoryTab("Armors", "防具  [3]", 506, 118, 172, tab == "Armors", () => Armory("Armors"), Key.Key3);
        ArmoryTab("Remedies", "药水  [4]", 688, 118, 172, tab == "Remedies", () => Armory("Remedies"), Key.Key4);
        ArmoryTab("Loadout", "我的装备  [5]", 870, 118, 184, tab == "Loadout", () => Armory("Loadout"), Key.Key5);
        Btn("Lodge", "前往旅店  [I]", 1114, 118, 184, 42, Lodge, false, 18, true, Key.I);

        Line(142, 172, 1156);

        switch (tab)
        {
            case "AllGoods":
                DrawGearCategory(true, true, weaponPage, p => Armory("AllGoods", p, armorPage));
                DrawGearCategory(false, true, armorPage, p => Armory("AllGoods", weaponPage, p));
                break;
            case "Weapons": DrawGearCategory(true, false, weaponPage, p => Armory("Weapons", p, armorPage)); break;
            case "Armors": DrawGearCategory(false, false, armorPage, p => Armory("Armors", weaponPage, p)); break;
            case "Remedies": DrawRemedies(); break;
            case "Loadout": DrawLoadout(); break;
            default: throw new ArgumentOutOfRangeException(nameof(tab));
        }

        // 商人问候与返回村镇
        Line(142, 656, 1156);
        Box(142, 666, 920, 76, .78f);
        Rect(144, 674, 4, 60, Amber);
        var host = tab == "Remedies" ? _game.Innkeeper : _game.Shopkeeper;
        string greeting = tab == "AllGoods" ? _data.Schedule.Greeting : _game.Greeting(host.Key);
        Type($"{host.Name}  ·  {greeting}", 160, 672, 888, 64, 17, Cream, H.Left, false, true);

        Btn("Back", "返回村镇  [Esc]", 1084, 676, 214, 56, Village, false, 19, true, Key.Escape);
    }

    private void ArmoryTab(string id, string label, float x, float y, float w, bool active, Action onClick, Key key)
    {
        Btn(id, label, x, y, w, 42, () => { Play("sfx_ui_tab"); onClick(); }, active, 18, true, key);
        if (active) Rect(x + 12, y + 44, w - 24, 2, Amber);
    }

    private void DrawGearCategory(bool weapon, bool compact, int page, Action<int> onPage)
    {
        int[] stock = weapon ? _game.WeaponStock : _game.ArmorStock;
        int current = weapon ? _game.WeaponBonus : _game.ArmorBonus;
        string stat = English ? (weapon ? "ATK" : "DEF") : (weapon ? "攻击" : "防御");
        string worn = weapon ? _game.WeaponName : _game.ArmorName;
        float x = compact && !weapon ? 734 : 142;
        int width = compact ? 564 : 1156;
        const int perPage = 4;
        int pages = (stock.Length + perPage - 1) / perPage;
        bool paged = pages > 1;
        string summary = $"当前  {worn}  ·  {stat} +{current}";
        if (!compact) summary += $"    总{stat} {(weapon ? _game.Attack : _game.Defense)}";

        if (!paged)
        {
            Type(weapon ? "武器" : "防具", x, 182, 100, 32, 22, Amber, H.Left, true);
            Type(summary, x + 100, 186, width - 100, 28, 17, Mint, H.Right);
        }
        else
        {
            string prefix = weapon ? "Weapon" : "Armor";
            bool hasPrev = page > 0;
            bool hasNext = page + 1 < pages;
            Key[] prevKey = compact ? [] : [Key.Left];
            Key[] nextKey = compact ? [] : [Key.Right];

            Type(weapon ? "武器" : "防具", x, 182, 64, 32, 22, Amber, H.Left, true);
            if (compact)
            {
                Type(summary, x + 62, 186, 280, 28, 16, Mint, H.Right);
                Btn(prefix + "Prev", "‹ 上页", x + 352, 179, 78, 34, () => onPage(page - 1), false, 15, hasPrev, prevKey);
                Center($"{page + 1}/{pages}", x + 430, 179, 56, 34, 16, Amber, true);
                Btn(prefix + "Next", "下页 ›", x + 486, 179, 78, 34, () => onPage(page + 1), false, 15, hasNext, nextKey);
            }
            else
            {
                Type(summary, x + 76, 186, 812, 28, 17, Mint, H.Right);
                Btn(prefix + "Prev", "← 上一页", x + 904, 179, 90, 34, () => onPage(page - 1), false, 15, hasPrev, prevKey);
                Center($"{page + 1}/{pages}", x + 998, 179, 64, 34, 16, Amber, true);
                Btn(prefix + "Next", "下一页 →", x + 1066, 179, 90, 34, () => onPage(page + 1), false, 15, hasNext, nextKey);
            }
        }

        int start = page * perPage;
        int end = Math.Min(start + perPage, stock.Length);
        for (int i = start; i < end; i++)
        {
            int row = i - start;
            int tier = stock[i];
            var gear = (weapon ? _game.Map.Weapons : _game.Map.Armor)[tier-1];
            int price = _game.GearPrice(gear);
            bool equipped = (weapon ? _game.WeaponTier : _game.P.Armor) == tier;
            int diff = gear.Bonus - current;
            bool upgrade = weapon ? _game.WeaponUpgrade(tier) : diff > 0;
            bool canBuy = upgrade && Hero.Gold >= price;
            float y = 222 + row * 106;
            Box(x, y, width, 96, equipped ? .90f : .78f, equipped);
            if (equipped) Rect(x+2, y+8, 4, 80, Mint);
            bool hasIcon = !compact && GearIcon(gear, x + 16, y + 16, 64);
            float textX = x + (hasIcon ? 92 : 18);
            bool blade = weapon && tier == _game.Map.Weapons.Length;
            Type(gear.Name, textX, y+10, hasIcon ? (blade ? 240 : 452) : 222, 30, 21, equipped ? Mint : Cream, H.Left, true);
            if (blade) Type(compact ? "4 级获赠" : "4 级获赠，遗失可购回",
                hasIcon ? x + 332 : x + 206, y+12, compact ? 140 : hasIcon ? 200 : 326, 26, 16, Lilac, H.Right);
            string prices = price < gear.Price ? $"{price} 金（原 {gear.Price}）" : $"{price} 金";
            string change = diff == 0 ? "" : $"  ({diff:+0;-0})";
            Type($"{stat} +{gear.Bonus}" + change, compact ? x+18 : 728, compact ? y+49 : y+18, compact ? 172 : 306, 28,
                17, diff > 0 ? Mint : Fog);
            Type(prices, compact ? x+192 : 728, y+49, compact ? 172 : 306, 28, 16, price < gear.Price ? Mint : Amber);
            if (!compact) Type(gear.Description, textX, y+40, hasIcon ? 452 : 526, 52, 17, Fog, wrap:true);
            string id = weapon ? blade ? "Blade" : $"Weapon{tier}" : $"Armor{tier}";
            string label = equipped ? "已装备" : !upgrade ? (diff == 0 ? "属性相同" : "已有更佳") :
                canBuy ? $"购买 · {price} 金" : $"需 {price} 金";
            Btn(id, label, x+width-190, y+22, 174, 52,
                () => Advance(() => { if (weapon) _game.BuyWeapon(tier); else _game.BuyArmor(tier); }), canBuy, 17, canBuy);
        }
    }

    private void DrawRemedies()
    {
        // 药水柜台
        Box(142, 188, 486, 452, .86f, true);
        Corners(150, 196, 470, 436, 18);
        Portrait(_game.Innkeeper, 295, 218, 180);
        Center($"{_game.Innkeeper.Name}的药水柜台", 168, 412, 434, 30, 18, Amber, true);
        Line(198, 450, 374);
        Center(_data.Schedule.PotionName, 168, 464, 434, 36, 24, Cream, true);
        Type(_data.Schedule.PotionDescription, 174, 510, 422, 114, 17, Fog, H.Center, false, true);

        // 右侧：库存、参数与连续购买
        Box(652, 188, 646, 452, .84f);
        Type("购买药水", 682, 208, 586, 34, 24, Cream, H.Left, true);
        Line(682, 250, 586);

        Type("当前持有", 682, 268, 180, 30, 18, Fog);
        Type($"{Hero.Potions} / {_data.PotionLimit} 瓶", 870, 268, 398, 30, 22, Mint, H.Right, true);
        Gauge(682, 306, 586, 14, Hero.Potions, _data.PotionLimit, Mint);

        // 三项参数卡
        Box(682, 340, 186, 90, .74f);
        Center("单价", 682, 352, 186, 24, 16, Fog);
        Center($"{_game.PotionPrice} 金", 682, 382, 186, 34, 24, Amber, true);

        Box(882, 340, 186, 90, .74f);
        Center("单次回血", 882, 352, 186, 24, 16, Fog);
        Center($"+{_game.PotionHeal}", 882, 382, 186, 34, 24, Mint, true);

        Box(1082, 340, 186, 90, .74f);
        Center("携带上限", 1082, 352, 186, 24, 16, Fog);
        Center($"{_data.PotionLimit} 瓶", 1082, 382, 186, 34, 24, Cream, true);

        Type($"当前生命 {Hero.Health} / {_game.MaxHealth}", 682, 448, 286, 28, 17, Fog);
        Type($"持有金币 {Hero.Gold} 金", 974, 448, 294, 28, 17, Amber, H.Right);

        bool canBuy = _game.Can(Errand.Shop);
        string status = canBuy ? "买完一瓶后，可以在这里继续购买。" :
            Hero.Potions >= _data.PotionLimit ? "随身药水已满。" : $"金币不足，单瓶需 {_game.PotionPrice} 金。";
        Type(status, 682, 492, 586, 32, 17, canBuy ? Mint : Coral);

        string btnText = canBuy
            ? $"购买 {_data.Schedule.PotionName} · {_game.PotionPrice} 金"
            : Hero.Potions >= _data.PotionLimit
                ? "携带已达上限"
                : $"需 {_game.PotionPrice} 金";

        Btn("Bottle", btnText, 682, 544, 586, 60,
            () => VisitTown(() => _game.Do(Errand.Shop), () => Armory("Remedies")),
            canBuy, 20, canBuy);
    }

    private void DrawLoadout()
    {
        // 装备与属性总览
        Box(142, 188, 1156, 136, .88f, true);
        Type("装备与属性", 168, 202, 260, 30, 22, Amber, H.Left, true);
        Type($"持有金币 {Hero.Gold} 金", 920, 204, 352, 28, 18, Amber, H.Right);
        Line(168, 238, 1104);

        Type("生命", 168, 250, 100, 28, 17, Fog);
        Type($"{Hero.Health} / {_game.MaxHealth}", 272, 250, 256, 28, 22, Mint, H.Right, true);
        Gauge(168, 288, 360, 14, Hero.Health, _game.MaxHealth, Mint);

        Type("最终攻击", 568, 252, 130, 28, 17, Fog);
        Type($"{_game.Attack}", 704, 246, 194, 36, 28, Cream, H.Right, true);
        Type($"武器加值 +{_game.WeaponBonus}", 568, 286, 330, 24, 16, Amber, H.Right);

        Type("最终防御", 938, 252, 130, 28, 17, Fog);
        Type($"{_game.Defense}", 1074, 246, 198, 36, 28, Cream, H.Right, true);
        Type($"防具加值 +{_game.ArmorBonus}", 938, 286, 334, 24, 16, Amber, H.Right);

        // 三件装备卡片
        Box(142, 342, 372, 298, .82f, _game.WeaponTier > 0);
        Type("已装备武器", 166, 360, 324, 28, 18, Amber, H.Left, true);
        Line(166, 394, 324);
        Type(_game.WeaponName, 166, 410, 324, 36, 24, Cream, H.Left, true);
        Type($"攻击加值 +{_game.WeaponBonus}", 166, 456, 324, 28, 19, Mint);
        string weaponDesc = _game.WeaponTier > 0
            ? _game.Map.Weapons[_game.WeaponTier - 1].Description
            : "随身携带的基础兵器，可在武器页更换更强武器。";
        Type(weaponDesc, 166, 498, 324, 126, 17, Fog, H.Left, false, true);

        Box(534, 342, 372, 298, .82f, _game.P.Armor > 0);
        Type("已装备防具", 558, 360, 324, 28, 18, Amber, H.Left, true);
        Line(558, 394, 324);
        Type(_game.ArmorName, 558, 410, 324, 36, 24, Cream, H.Left, true);
        Type($"防御加值 +{_game.ArmorBonus}", 558, 456, 324, 28, 19, Mint);
        string armorDesc = _game.P.Armor > 0
            ? _game.Map.Armor[_game.P.Armor - 1].Description
            : "尚未穿戴护具，可在防具页购置防具。";
        Type(armorDesc, 558, 498, 324, 126, 17, Fog, H.Left, false, true);

        Box(926, 342, 372, 298, .82f, Hero.Potions > 0);
        Type("随身药水", 950, 360, 324, 28, 18, Amber, H.Left, true);
        Line(950, 394, 324);
        Type(_data.Schedule.PotionName, 950, 410, 324, 36, 24, Cream, H.Left, true);
        Type($"持有 {Hero.Potions} / {_data.PotionLimit} 瓶", 950, 454, 324, 28, 19, Mint);
        Gauge(950, 490, 324, 12, Hero.Potions, _data.PotionLimit, Mint);
        Type($"单次回血 +{_game.PotionHeal}   ·   单价 {_game.PotionPrice} 金", 950, 514, 324, 26, 16, Amber);
        Type(_data.Schedule.PotionDescription, 950, 548, 324, 78, 16, Fog, H.Left, false, true);
    }
}
