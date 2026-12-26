using System.Linq;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void RecordsView(bool fromGame, int page = 0, int sheet = 0)
    {
        Refresh("Collection", "Home", .8f, .94f, .4f);

        var awards = _data.Awards;
        var endings = _data.Endings;
        const int perPage = 13;
        int sheets = (awards.Length + perPage - 1) / perPage;

        // 顶部标题、模式与页签
        Type("旅途纪要", 48, 24, 300, 50, 38, Cream, H.Left, true);
        Type($"{ModeTitle}   ·   累计击杀  {_book.Kills}", 50, 76, 460, 28, 18, Amber);

        if (fromGame)
            Btn("Prizes", Hero.Stage == Stage.Village ? "成就奖赏" : "回城领奖", 342, 34, 154, 52,
                PrizeView, Hero.Stage == Stage.Village, 18, Hero.Stage == Stage.Village, Key.R);
        else if (!_data.CustomMain) Btn("Mode", "切换旅程", 342, 34, 154, 52, () => CycleCabinet(true), false, 18, true, Key.Tab);
        Btn("Badges", $"成 就  {_book.Earned.Count}/{awards.Length}", 530, 34, 176, 52,
            () => RecordsView(fromGame, 0), page == 0, 19, true);
        Btn("Gallery", $"结局画廊  {_book.Endings.Count}/{endings.Length}", 722, 34, 206, 52,
            () => RecordsView(fromGame, 1), page == 1, 19, true);

        // 右上收集进度条
        Box(960, 30, 432, 60, .88f);
        if (page == 0)
        {
            Type("成就进度", 980, 38, 120, 24, 17, Amber, H.Left, true);
            Type($"{_book.Earned.Count} / {awards.Length}", 1260, 38, 112, 24, 17, Mint, H.Right, true);
            Gauge(980, 68, 392, 10, _book.Earned.Count, awards.Length, Mint);
        }
        else
        {
            Type("画廊收录", 980, 38, 120, 24, 17, Amber, H.Left, true);
            Type($"{_book.Endings.Count} / {endings.Length}", 1260, 38, 112, 24, 17, Amber, H.Right, true);
            Gauge(980, 68, 392, 10, _book.Endings.Count, endings.Length, Amber);
        }

        Line(48, 110, 1344);

        if (page == 0)
        {
            // 成就总览：3 列分页展示，每页 13 项
            const float cardW = 434, cardH = 104, stepX = 455, stepY = 118;
            int start = sheet * perPage;
            int end = Mathf.Min(start + perPage, awards.Length);
            for (int i = start; i < end; i++)
            {
                var award = awards[i];
                bool earned = _book.Earned.Contains(award.Key);
                bool hidden = !earned && _data.Extra.Hidden.Contains(award.Key);
                int slot = i - start;
                float x = 48 + (slot % 3) * stepX;
                float y = 124 + (slot / 3) * stepY;

                Box(x, y, cardW, cardH, earned ? .94f : .58f, earned);
                Rect(x + 2, y + 10, earned ? 5 : 4, cardH - 20, earned ? Mint : new Color(Fog, .28f));

                Type($"{i + 1:00}", x + 18, y + 12, 44, 28, 17, earned ? Amber : new Color(Fog, .5f), H.Left, true);
                Type(hidden ? "隐藏成就" : award.Name, x + 64, y + 10, 232, 32, 21, earned ? Cream : new Color(Fog, .68f), H.Left, true);
                Type(earned ? "已达成" : "未达成", x + 304, y + 12, 112, 28, 17,
                    earned ? Mint : new Color(Fog, .55f), H.Right, earned);

                Rect(x + 18, y + 46, cardW - 36, 1, new Color(earned ? Amber : Fog, earned ? .36f : .18f));
                Type(hidden ? "达成后揭晓" : award.Description, x + 18, y + 54, cardW - 36, 42, 17,
                    earned ? Cream : new Color(Fog, .62f), H.Left, false, true);
            }

            // 末行右侧统计铭牌
            Box(503, 596, 889, 104, .82f);
            Corners(510, 603, 875, 90, 18);
            Type($"{ModeTitle}  ·  纪要统计", 532, 610, 340, 32, 21, Amber, H.Left, true);
            Type($"累计击杀  {_book.Kills}     ·     已达成成就  {_book.Earned.Count}/{awards.Length}     ·     已收录结局  {_book.Endings.Count}/{endings.Length}",
                872, 612, 492, 28, 17, Cream, H.Right);
            Rect(532, 648, 832, 1, new Color(Amber, .25f));
            Type("各模式成就与结局画廊独立记录，切换上方「结局画廊」可浏览并重温已达成的结局。",
                532, 658, 832, 30, 17, Fog);
        }
        else
        {
            // 结局画廊：3 列 x 2 行卡片
            const float cardW = 432, cardH = 278, stepX = 456, stepY = 298;
            for (int i = 0; i < endings.Length; i++)
            {
                var ending = endings[i];
                bool unlocked = _book.Endings.Contains(ending.Key);
                float x = 48 + (i % 3) * stepX;
                float y = 124 + (i / 3) * stepY;

                var card = Btn($"Replay_{ending.Key}", "", x, y, cardW, cardH,
                    () => ReplayEnding(ending, () => RecordsView(fromGame, 1)), unlocked, 18, unlocked);
                var inner = Surface(card, 0, 0, cardW, cardH);

                if (unlocked)
                {
                    var art = ReadAsset<Texture2D>($"res://Art/{ending.Art}.png");
                    Image(inner, art, 12, 12, 408, 160).StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
                    Put(inner, new ColorRect { Color = new Color(Ink, .74f) }, 12, 12, 408, 30);
                    Type($"结局 {i + 1:00}", 22, 14, 110, 26, 17, Amber, H.Left, true, false, inner);
                    Type(ending.Tag, 98, 14, 312, 26, 16, Mint, H.Right, false, false, inner);
                    Type(ending.Title, 16, 182, 400, 34, 22, Cream, H.Left, true, false, inner);
                    Type("点击重温结局  ›", 16, 224, 400, 30, 17, Amber, H.Left, false, false, inner);
                }
                else
                {
                    Put(inner, new ColorRect { Color = new Color(Ink, .74f) }, 12, 12, 408, 160);
                    Type($"结局 {i + 1:00}", 12, 54, 408, 34, 22, new Color(Fog, .58f), H.Center, true, false, inner);
                    Type("尚 未 解 锁", 12, 96, 408, 30, 17, new Color(Fog, .48f), H.Center, false, false, inner);
                    Type("解锁线索", 16, 178, 120, 26, 17, Amber, H.Left, true, false, inner);
                    Type(ending.Hint, 16, 206, 400, 60, 17, Fog, H.Left, false, true, inner);
                }
            }
        }

        // 底部导航
        Line(48, 714, 1344);
        bool paged = page == 0 && sheets > 1;
        Type(page == 0
                ? $"当前模式    {ModeTitle}     ·     已达成 {_book.Earned.Count} / {awards.Length} 项成就"
                : "点击已解锁的结局卡片可重温完整结局，返回后保留在结局画廊页。",
            48, 728, paged ? 652 : 1080, 52, 18, Fog);
        if (paged)
        {
            Btn("PrevPage", "上一页", 720, 726, 156, 54,
                () => RecordsView(fromGame, 0, sheet - 1), false, 18, sheet > 0, Key.Left);
            Type($"第 {sheet + 1} / {sheets} 页", 884, 738, 120, 32, 18, Cream, H.Center, true);
            Btn("NextPage", "下一页", 1012, 726, 156, 54,
                () => RecordsView(fromGame, 0, sheet + 1), false, 18, sheet + 1 < sheets, Key.Right);
        }
        Btn("Back", "返回菜单", 1188, 726, 204, 54, fromGame ? () => Options(true) : TitleScreen, true, 20, true, Key.Escape);
    }
}
