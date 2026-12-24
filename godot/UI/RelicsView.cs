using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Relics()
    {
        Refresh("Relics", "Academy", .80f, .95f, .35f);

        var relics = _game.Treasures;
        int foundCount = 0;
        for (int i = 0; i < relics.Length; i++)
            if (relics[i].Found) foundCount++;

        // 顶部标题与收集进度
        Type("圣物殿堂", 48, 24, 320, 50, 38, Cream, H.Left, true);
        Type("旅途中寻得的圣物与遗珍陈列于此，未寻获者留有线索。", 50, 76, 760, 28, 18, Amber);

        Box(960, 30, 432, 60, .88f);
        Type("圣物收集", 980, 38, 120, 26, 17, Amber, H.Left, true);
        Type($"{foundCount} / {relics.Length}", 1260, 38, 112, 26, 17, Mint, H.Right, true);
        Gauge(980, 68, 392, 10, foundCount, relics.Length, Mint);

        Line(48, 110, 1344);

        // 固定 8 个圣物：2 列 x 4 行
        const float cardW = 660, cardH = 132, stepX = 684, stepY = 146;
        for (int i = 0; i < relics.Length; i++)
        {
            var relic = relics[i];
            bool found = relic.Found;
            float x = 48 + (i % 2) * stepX;
            float y = 126 + (i / 2) * stepY;

            Box(x, y, cardW, cardH, found ? .94f : .62f, found);
            Rect(x + 2, y + 12, found ? 5 : 4, cardH - 24, found ? Mint : new Color(Fog, .3f));

            Type($"{i + 1:00}", x + 20, y + 14, 42, 30, 18, found ? Amber : new Color(Fog, .52f), H.Left, true);
            Type(relic.Name, x + 66, y + 12, 310, 34, 22, found ? Cream : new Color(Fog, .72f), H.Left, true);
            Type(relic.Status, x + 388, y + 14, 250, 30, 18, found ? Mint : Amber, H.Right, found);

            Rect(x + 20, y + 52, cardW - 40, 1, new Color(found ? Amber : Fog, found ? .34f : .18f));
            Type(relic.Hint, x + 20, y + 60, cardW - 40, 62, 18, found ? Cream : Fog, H.Left, false, true);
        }

        // 底部导航
        Line(48, 712, 1344);
        Type($"已寻获 {foundCount} / {relics.Length} 件圣物     ·     按 Esc 返回女神圣殿",
            48, 728, 1080, 50, 18, Fog);
        Btn("Back", "返回圣殿", 1188, 726, 204, 54, Chapel, true, 20, true, Key.Escape);
    }
}
