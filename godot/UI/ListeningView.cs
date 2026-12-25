using System;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void ListeningView()
    {
        Refresh("Listening", "Home", .80f, .95f, .45f);

        int total = ListenItems.Length;
        int pages = (total + ListenRows - 1) / ListenRows;
        int start = _listenPage * ListenRows;
        int end = start + ListenRows < total ? start + ListenRows : total;
        int nextTab = (_listenTab + 1) % ListenTabs.Length;

        // 顶部标题与全局状态
        Emblem(68, 52, 16);
        Type("声音试听", 96, 24, 260, 50, 38, Cream, H.Left, true);
        Type($"{ListenTabs[_listenTab]}   ·   共 {total} 项",
            98, 74, 580, 26, 17, Amber);

        if (_quiet)
        {
            Box(1112, 32, 280, 44, .85f);
            Rect(1114, 40, 4, 28, Coral);
            Type("全局静音中 · 请于设置调整", 1130, 38, 250, 32, 16, Coral, H.Left, true);
        }
        else
        {
            Type("Tab 切换分类   ·   1-8 试听", 1040, 44, 352, 28, 16, Fog, H.Right);
        }

        Divider(48, 108, 1344);

        // 六个分类页签（Tab 绑定到下一分类，仅注册一次）
        for (int i = 0; i < ListenTabs.Length; i++)
        {
            int tabIndex = i;
            float tx = 48 + i * 226;
            bool active = i == _listenTab;
            Key[] tabKeys = i == nextTab ? [Key.Tab] : [];
            Btn($"Group{i}", ListenTabs[i], tx, 122, 214, 44, () => BrowseSounds(tabIndex, 0), active, 18, true, tabKeys);
            if (active) Rect(tx + 14, 168, 186, 2, Amber);
        }

        // 左侧：本页曲目列表（每页 8 条）
        Box(48, 184, 748, 508, .91f, true);
        Corners(56, 192, 732, 492, 20);
        Rect(68, 206, 4, 22, Amber);
        Type($"{ListenTabs[_listenTab]}目录", 82, 200, 320, 32, 21, Cream, H.Left, true);
        Type($"第 {start + 1} – {end} 项", 580, 204, 192, 26, 16, Amber, H.Right);
        Line(68, 238, 708);

        Key[] rowKeys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8];
        for (int idx = start; idx < end; idx++)
        {
            int row = idx - start;
            var item = ListenItems[idx];
            float rowY = 248 + row * 53;
            bool current = _listened is not null && _listened.Key == item.Key;
            string title = IsExternal(item.Key)
                ? $"[{row + 1}]  {item.Name}  ·  外部"
                : $"[{row + 1}]  {item.Name}";

            if (current) Rect(60, rowY + 8, 4, 30, Mint);
            Btn($"Sample{idx}", title, 68, rowY, 708, 46, () => ListenTo(item), current, 18, true, rowKeys[row]);
        }

        // 右侧：曲目详情与播放控制
        var selected = _listened;
        bool hasSelection = selected is not null;

        Box(820, 184, 572, 508, .91f, false);
        Corners(828, 192, 556, 492, 20);
        Rect(844, 206, 4, 22, Amber);
        Type("声音详情", 858, 200, 220, 32, 21, Cream, H.Left, true);
        Type(hasSelection ? "已选择" : "待选择", 1220, 204, 148, 26, 16, hasSelection ? Mint : Fog, H.Right);
        Line(844, 238, 524);

        if (selected is not null)
        {
            string channelName = selected.Channel switch
            {
                0 => "音效",
                1 => "配乐",
                2 => "环境",
                _ => throw new ArgumentOutOfRangeException(nameof(selected.Channel))
            };
            string kind = selected.Channel == 0 ? "单次" : "场景";
            bool external = IsExternal(selected.Key);
            int volume = _volumes[selected.Channel];
            bool muted = _quiet || volume == 0;

            Type(selected.Name, 848, 252, 516, 40, 28, Cream, H.Left, true);

            Rect(848, 302, 516, 36, new Color(Ink, .62f));
            Type("标识", 860, 306, 54, 28, 15, Amber, H.Left, true);
            Type(selected.Key, 918, 306, 434, 28, 17, Fog);

            // 来源与类型
            Rect(848, 354, 250, 64, new Color(Ink, .52f));
            Rect(848, 364, 3, 44, external ? Lilac : Amber);
            Type("来源", 864, 362, 220, 22, 14, Fog);
            Type(external ? "外部" : "内置", 864, 386, 220, 26, 20, external ? Lilac : Cream, H.Left, true);

            Rect(1114, 354, 250, 64, new Color(Ink, .52f));
            Rect(1114, 364, 3, 44, Amber);
            Type("类型", 1130, 362, 220, 22, 14, Fog);
            Type(kind, 1130, 386, 220, 26, 20, Cream, H.Left, true);

            // 声道与当前声道音量
            Rect(848, 430, 250, 64, new Color(Ink, .52f));
            Rect(848, 440, 3, 44, Amber);
            Type("声道", 864, 438, 220, 22, 14, Fog);
            Type(channelName, 864, 462, 220, 26, 20, Cream, H.Left, true);

            Rect(1114, 430, 250, 64, new Color(Ink, .52f));
            Rect(1114, 440, 3, 44, muted ? Coral : Mint);
            Type("声道音量", 1130, 438, 220, 22, 14, Fog);
            Type($"{volume}%", 1130, 462, 220, 26, 20, muted ? Coral : Mint, H.Left, true);

            if (muted)
            {
                string muteNote = _quiet && volume == 0
                    ? $"当前已开启全局静音，且{channelName}声道音量为 0。\n如需听音，请返回设置手动调整。"
                    : _quiet
                        ? "当前已开启全局静音，试听不会出声。\n如需听音，请返回设置手动调整。"
                        : $"当前{channelName}声道音量为 0，试听不会出声。\n如需听音，请返回设置手动调整。";
                Rect(848, 510, 516, 76, new Color(Ink, .65f));
                Rect(848, 510, 4, 76, Coral);
                Type(muteNote, 864, 518, 488, 60, 16, Coral, H.Left, false, true);
            }
            else
            {
                Rect(848, 510, 516, 76, new Color(Ink, .52f));
                Rect(848, 520, 3, 56, Mint);
                Type("输出峰值", 864, 518, 220, 24, 15, Fog);
                _outputDb = Type("", 1148, 518, 200, 24, 15, Mint, H.Right);
                _outputLevel = Gauge(864, 554, 484, 14, 0, 100, Mint);
            }
        }
        else
        {
            Emblem(1106, 336, 26);
            Center("选择一项声音", 848, 382, 516, 36, 24, Cream, true);
            Type("点击左侧列表或按数字键 1 - 8 即可直接试听。\n按 Tab 切换分类，方向键翻页。",
                872, 428, 468, 60, 17, Fog, H.Center, false, true);

            if (_quiet)
            {
                Rect(848, 510, 516, 68, new Color(Ink, .65f));
                Rect(848, 510, 4, 68, Coral);
                Type("当前已开启全局静音，试听不会出声。\n如需听音，请返回设置手动调整。",
                    864, 518, 488, 52, 16, Coral, H.Left, false, true);
            }
        }

        Line(844, 602, 524);
        Btn("StopSound", "停止  [Space]", 848, 616, 250, 50, StopListening, false, 18, true, Key.Space);
        Btn("ReplaySound", "重听  [Enter]", 1114, 616, 250, 50,
            () => ListenTo(selected!), hasSelection, 18, hasSelection, Key.Enter);

        // 底部翻页与返回
        Line(48, 708, 1344);
        Btn("PrevPage", "上一页  ←", 48, 722, 180, 54, () => BrowseSounds(_listenTab, _listenPage - 1), false, 19, _listenPage > 0, Key.Left);
        Center($"第 {_listenPage + 1} / {pages} 页", 244, 722, 180, 54, 18, Amber);
        Btn("NextPage", "下一页  →", 440, 722, 180, 54, () => BrowseSounds(_listenTab, _listenPage + 1), false, 19, _listenPage + 1 < pages, Key.Right);
        Btn("Back", "返 回", 1188, 722, 204, 54, EndListening, true, 20, true, Key.Escape);
    }
}
