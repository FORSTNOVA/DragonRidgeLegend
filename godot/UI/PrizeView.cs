using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void PrizeView() => PrizePage(0);

    private void PrizePage(int sheet)
    {
        Refresh("Prizes", "Home", .85f, .94f, .55f);

        var prizes = _game.Prizes(_book);
        int earnedCount = 0;
        for (int i = 0; i < prizes.Length; i++)
            if (prizes[i].Earned) earnedCount++;

        const int perPage = 7;
        int sheets = (prizes.Length + perPage - 1) / perPage;

        // 顶部标题、当前称号与随身物资
        Type("成就奖赏", 48, 24, 260, 50, 38, Cream, H.Left, true);
        Type($"当前称号  {_game.Title}", 50, 76, 520, 28, 18, Amber);

        Box(808, 30, 584, 60, .88f);
        Type($"金币  {Hero.Gold}", 832, 42, 168, 36, 19, Amber, H.Left, true);
        Type($"药水  {Hero.Potions} / {_data.PotionLimit}", 1008, 42, 188, 36, 19, Mint, H.Center, true);
        Type($"已达成  {earnedCount} / {prizes.Length}", 1204, 42, 164, 36, 19, Cream, H.Right, true);

        Line(48, 110, 1344);

        // 每页 7 项奖赏按行展示
        const float rowH = 72, stepY = 82;
        int start = sheet * perPage;
        int end = Mathf.Min(start + perPage, prizes.Length);
        for (int i = start; i < end; i++)
        {
            var p = prizes[i];
            float y = 122 + (i - start) * stepY;

            Box(48, y, 1344, rowH, p.Earned ? .93f : .62f, p.Enabled);
            Rect(50, y + 10, p.Earned ? 5 : 4, rowH - 20,
                p.Enabled ? Mint : p.Earned ? Amber : new Color(Fog, .3f));

            // 第一列：编号与成就名
            Type($"{i + 1:00}", 70, y + 18, 48, 36, 18, p.Earned ? Amber : new Color(Fog, .52f), H.Left, true);
            Type(p.Name, 126, y + 16, 232, 40, 21, p.Earned ? Cream : new Color(Fog, .7f), H.Left, true);

            Rect(370, y + 16, 1, 40, new Color(Amber, .2f));

            // 第二列：奖励内容
            Type(p.Gift, 392, y + 18, 576, 36, 19, p.Earned ? Cream : Fog, H.Left);

            // 第三列：达成状态
            Type(p.Earned ? "已达成" : "未达成", 984, y + 18, 148, 36, 18,
                p.Earned ? Mint : new Color(Fog, .58f), H.Center, p.Earned);

            // 第四列：领取或佩戴按钮（预留主按钮左右各 24、上下各 11 内边距）
            Btn("Prize_" + p.Key, p.Action, 1152, y + 11, 220, 50,
                () => TakePrize(p.Key, sheet), p.Enabled, 18, p.Enabled);
        }

        // 底部说明、翻页与返回
        Line(48, 710, 1344);
        bool paged = sheets > 1;
        Type("成就跨周目保留。每份物资在本周目可领一次，获得的称号可随时更换。",
            48, 726, paged ? 652 : 1080, 50, 18, Fog);
        if (paged)
        {
            Btn("PrevPage", "上一页", 720, 724, 156, 54,
                () => PrizePage(sheet - 1), false, 18, sheet > 0, Key.Left);
            Type($"第 {sheet + 1} / {sheets} 页", 884, 736, 120, 32, 18, Cream, H.Center, true);
            Btn("NextPage", "下一页", 1012, 724, 156, 54,
                () => PrizePage(sheet + 1), false, 18, sheet + 1 < sheets, Key.Right);
        }
        Btn("Back", "返回纪要", 1188, 724, 204, 54, () => RecordsView(true), true, 20, true, Key.Escape);
    }
}
