using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void PrizeView()
    {
        Refresh("Prizes", "Home", .85f, .94f, .55f);

        var prizes = _game.Prizes(_book);
        int earnedCount = 0;
        for (int i = 0; i < prizes.Length; i++)
            if (prizes[i].Earned) earnedCount++;

        // 顶部标题、当前称号与随身物资
        Type("成就奖赏", 48, 24, 260, 50, 38, Cream, H.Left, true);
        Type($"当前称号  {_game.Title}", 50, 76, 520, 28, 18, Amber);

        Box(808, 30, 584, 60, .88f);
        Type($"金币  {Hero.Gold}", 832, 42, 168, 36, 19, Amber, H.Left, true);
        Type($"药水  {Hero.Potions} / {_data.PotionLimit}", 1008, 42, 188, 36, 19, Mint, H.Center, true);
        Type($"已达成  {earnedCount} / {prizes.Length}", 1204, 42, 164, 36, 19, Cream, H.Right, true);

        Line(48, 110, 1344);

        // 固定 7 项奖赏按行展示
        const float rowH = 72, stepY = 82;
        for (int i = 0; i < prizes.Length; i++)
        {
            var p = prizes[i];
            float y = 122 + i * stepY;

            Box(48, y, 1344, rowH, p.Earned ? .93f : .62f, p.Enabled);
            Rect(50, y + 10, p.Earned ? 5 : 4, rowH - 20,
                p.Enabled ? Mint : p.Earned ? Amber : new Color(Fog, .3f));

            // 第一列：编号与成就名
            Type($"{i + 1:00}", 70, y + 18, 44, 36, 18, p.Earned ? Amber : new Color(Fog, .52f), H.Left, true);
            Type(p.Name, 122, y + 16, 236, 40, 21, p.Earned ? Cream : new Color(Fog, .7f), H.Left, true);

            Rect(370, y + 16, 1, 40, new Color(Amber, .2f));

            // 第二列：奖励内容
            Type(p.Gift, 392, y + 18, 576, 36, 19, p.Earned ? Cream : Fog, H.Left);

            // 第三列：达成状态
            Type(p.Earned ? "已达成" : "未达成", 984, y + 18, 148, 36, 18,
                p.Earned ? Mint : new Color(Fog, .58f), H.Center, p.Earned);

            // 第四列：领取或佩戴按钮（预留主按钮左右各 24、上下各 11 内边距）
            Btn("Prize_" + p.Key, p.Action, 1152, y + 11, 220, 50,
                () => TakePrize(p.Key), p.Enabled, 18, p.Enabled);
        }

        // 底部说明与返回
        Line(48, 710, 1344);
        Type("成就跨周目保留。每份物资在本周目可领一次，获得的称号可随时更换。", 48, 726, 1080, 50, 18, Fog);
        Btn("Back", "返回纪要", 1188, 724, 204, 54, () => RecordsView(true), true, 20, true, Key.Escape);
    }
}
