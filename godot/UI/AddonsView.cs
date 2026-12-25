using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Addons(bool fromGame, int page)
    {
        Refresh("Addons", "Home", .80f, .95f, .45f);

        const int perPage = 10;
        int total = _extensionLines.Length;
        int pages = (total + perPage - 1) / perPage;
        int start = page * perPage;
        int end = start + perPage < total ? start + perPage : total;

        // 顶部标题与页码信息
        Type("模组与音轨", 48, 24, 340, 50, 38, Cream, H.Left, true);
        Type($"已载入条目  {total}     ·     第 {page + 1} / {pages} 页", 50, 76, 560, 28, 18, Amber);
        Line(48, 110, 1344);

        // 扩展说明与冲突列表面板
        Box(48, 124, 1344, 472, .91f, true);
        Corners(56, 132, 1328, 456, 22);

        const float rowStep = 43;
        for (int i = start; i < end; i++)
        {
            int row = i - start;
            float ry = 144 + row * rowStep;
            if (row % 2 == 0)
                Rect(70, ry - 2, 1300, 38, new Color(Ink, .36f));

            Type($"{i + 1:00}", 78, ry, 48, 34, 17, Amber, H.Left, true);
            Type(_extensionLines[i], 136, ry, 1220, 34, 18, Cream);
        }

        // 底部扩展放置与安全模式提示
        Box(48, 608, 1344, 88, .85f);
        Rect(50, 616, 4, 72, Amber);
        Type("将模组放入游戏目录下的 Mods 文件夹，音轨放入 Soundtrack 文件夹，重启游戏后加载。",
            72, 618, 1296, 32, 17, Cream);
        Type("使用启动参数 -- --safe-mode 进入安全模式，停用所有外部扩展。",
            72, 654, 1296, 32, 17, Fog);

        // 翻页与返回
        Line(48, 708, 1344);
        Btn("PrevPage", "上一页", 48, 722, 180, 54, () => Addons(fromGame, page - 1), false, 19, page > 0);
        Type($"第 {page + 1} / {pages} 页", 244, 732, 180, 34, 18, Amber, H.Center);
        Btn("NextPage", "下一页", 440, 722, 180, 54, () => Addons(fromGame, page + 1), false, 19, page + 1 < pages);
        Btn("Glossary", "冒险词典  ·  G", 692, 722, 232, 54, () => Glossary(() => Addons(fromGame, page)), false, 19, true, Key.G);
        Btn("Listen", "声音试听  ·  T", 940, 722, 232, 54, () => BeginListening(fromGame, page), false, 19, true, Key.T);
        Btn("Back", "返回菜单", 1188, 722, 204, 54, () => Options(fromGame), true, 20, true, Key.Escape);
    }
}
