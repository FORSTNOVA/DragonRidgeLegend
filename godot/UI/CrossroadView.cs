using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Crossroad()
    {
        var scene = _game.Scene;
        var options = _game.Paths;

        Refresh("Crossroad", scene.Art, .2f, .9f);

        // 顶部大衬线标题与右上菜单（不可跳过或返回）
        Type("命 运 抉 择", 68, 34, 220, 28, 18, Amber, H.Left, true);
        Type(scene.Title, 68, 64, 1080, 58, 40, Cream, H.Left, true);
        Line(68, 128, 340);

        Btn("Pause", "菜单", 1256, 40, 116, 52, () => Options(true), false, 18, true, Key.Escape);

        // 下半部视觉小说叙事与抉择面板
        Box(68, 382, 1304, 394, .93f, true);
        Corners(76, 390, 1288, 378, 26);

        Type(scene.Lines[0].Body, 116, 410, 1208, 108, 23, Cream, H.Left, false, true);
        Divider(116, 532, 1208);

        int count = options.Length;
        const float gap = 24;
        float cardW = count == 1 ? 680 : count == 2 ? 560 : 386;
        float totalW = count * cardW + (count - 1) * gap;
        float startX = 116 + (1208 - totalW) / 2;
        const float cardY = 556, cardH = 164;

        Key[] hotkeys = [Key.Key1, Key.Key2, Key.Key3];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var opt = options[i];
            float x = startX + i * (cardW + gap);

            var btn = Btn($"Path{i}", "", x, cardY, cardW, cardH,
                () => Advance(() => _game.TakePath(index)), i == 0, 20, true, hotkeys[i]);
            var inner = Surface(btn, 0, 0, cardW, cardH);

            Type($"0{i + 1}", 18, 14, 52, 28, 18, Amber, H.Left, true, false, inner);
            Type($"按 {i + 1} 键", cardW - 96, 14, 78, 26, 17, Fog, H.Right, false, false, inner);
            Put(inner, new ColorRect { Color = new Color(Amber, .28f) }, 18, 46, cardW - 36, 1);

            Type(opt.Label, 18, 56, cardW - 36, 36, 22, Cream, H.Left, true, false, inner);
            Type(opt.Note, 18, 98, cardW - 36, 54, 17, Fog, H.Left, false, true, inner);
        }

        string hint = count == 1 ? "按 1 键或点击做出抉择" : $"按 1 ~ {count} 键或点击做出抉择";
        Type(hint, 116, 732, 1208, 30, 17, Amber, H.Center);
    }
}
