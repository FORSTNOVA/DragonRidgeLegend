using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void TransferView(string file, string scope, string[] info, string[] notes, int page, SlotCard[] slots)
    {
        Refresh("Transfer", "Academy", .85f, .93f, .42f);

        // 顶部标题、导入范围与当前文件
        Type("导入原版存档", 48, 24, 340, 50, 38, Cream, H.Left, true);
        Type(scope, 50, 76, 620, 28, 18, Amber);

        Box(696, 28, 696, 74, .86f);
        Rect(698, 38, 4, 54, Amber);
        Type("当前文件", 718, 36, 120, 24, 15, Amber, H.Left, true);
        Type(file, 718, 60, 656, 34, 20, Cream, literal:true);

        Line(48, 118, 1344);

        // 左侧：档案预览（固定 7 行）
        Box(48, 132, 564, 336, .91f, true);
        Corners(48, 132, 564, 336, 20);
        Rect(66, 150, 4, 24, Amber);
        Type("档案预览", 80, 144, 220, 34, 22, Cream, H.Left, true);
        Type("原版摘要", 450, 148, 136, 28, 16, Fog, H.Right);
        Rect(68, 186, 524, 1, new Color(Amber, .28f));

        for (int i = 0; i < info.Length; i++)
        {
            float rowY = 198 + i * 36;
            if (i % 2 == 0) Rect(66, rowY, 528, 32, new Color(Ink, .38f));
            Type(info[i], 78, rowY, 508, 32, 18, Cream);
        }

        // 右侧：转换说明（每页 5 行，支持按钮与方向键翻页）
        const int perPage = 5;
        int pages = (notes.Length + perPage - 1) / perPage;
        int start = page * perPage;
        int end = start + perPage < notes.Length ? start + perPage : notes.Length;
        bool hasPrev = page > 0;
        bool hasNext = page + 1 < pages;

        Box(636, 132, 756, 336, .91f, false);
        Corners(636, 132, 756, 336, 20);
        Rect(654, 150, 4, 24, Amber);
        Type("转换说明", 668, 144, 240, 34, 22, Cream, H.Left, true);
        Type($"第 {page + 1} / {pages} 页  ·  共 {notes.Length} 条", 1040, 148, 328, 28, 16, Amber, H.Right);
        Rect(656, 186, 716, 1, new Color(Amber, .28f));

        for (int idx = start; idx < end; idx++)
        {
            int row = idx - start;
            float rowY = 198 + row * 40;
            if (row % 2 == 0) Rect(656, rowY, 716, 34, new Color(Ink, .38f));
            Type($"{idx + 1:D2}", 664, rowY, 34, 34, 15, Amber, H.Center, true);
            Type(notes[idx], 706, rowY, 658, 34, 18, Cream);
        }

        Rect(656, 402, 716, 1, new Color(Amber, .22f));
        Btn("ImportPrev", "上一页  ←", 656, 412, 164, 44, () => TransferPage(page - 1), false, 18, hasPrev, Key.Left);
        Center($"{page + 1} / {pages}", 836, 412, 356, 44, 18, Fog);
        Btn("ImportNext", "下一页  →", 1208, 412, 164, 44, () => TransferPage(page + 1), false, 18, hasNext, Key.Right);

        // 下部：选择手动槽位（1..4）
        Box(48, 476, 1344, 40, .86f);
        Rect(50, 484, 4, 24, Amber);
        Type("选择手动槽位", 66, 479, 186, 34, 24, Cream, H.Left, true);
        Type("按数字键 1 - 4 或点击下方槽位按钮确认导入目标", 268, 482, 620, 28, 17, Fog);

        Key[] slotKeys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4];
        const float cardW = 321, gap = 20;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            int n = slot.Number;
            float x = 48 + i * (cardW + gap);

            string status = !slot.Exists ? "空位" : slot.Ready ? "已有进度" : "损坏";
            string hint = !slot.Exists ? "可直接导入，不覆盖现有存档"
                : slot.Ready ? "已有进度，覆盖前将保留备份"
                : "原档已损坏，覆盖前将保留备份";
            Color accent = !slot.Exists ? Mint : slot.Ready ? Amber : Coral;

            Box(x, 524, cardW, 172, slot.Ready ? .93f : .82f, !slot.Exists || slot.Ready);
            Rect(x + 12, 526, cardW - 24, 4, accent);

            Rect(x + 16, 538, 56, 30, new Color(Ink, .72f));
            Type($"0{n}", x + 16, 538, 56, 30, 18, accent, H.Center, true);
            Type(status, x + 82, 538, 140, 30, 18, accent, H.Left, true);
            Type($"[{n}]", x + cardW - 56, 540, 40, 26, 15, Fog, H.Right);

            Rect(x + 16, 576, cardW - 32, 1, new Color(Amber, .22f));
            Type(slot.Exists ? slot.Time : "空槽位", x + 16, 582, cardW - 32, 24, 15, slot.Exists ? Amber : Fog);
            Type(hint, x + 16, 606, cardW - 32, 24, 15, slot.Exists && !slot.Ready ? Coral : Fog);

            Btn($"Import{n}", $"槽位 {n} · {status}", x + 16, 638, cardW - 32, 46,
                () => ConfirmOriginal(n), !slot.Exists, 18, true, slotKeys[n - 1]);
        }

        // 底部安全提示与操作按钮
        Line(48, 710, 1344);
        Rect(48, 734, 4, 34, Amber);
        Type("不会修改源文件及自动档。覆盖手动档前将保留备份。", 64, 726, 884, 50, 19, Amber, H.Left, true);

        Btn("Browse", "重新选文件", 968, 724, 204, 54, SelectOriginal, false, 20, true);
        Btn("Back", "返 回", 1188, 724, 204, 54, () => OpenCabinet(false), true, 20, true, Key.Escape);
    }
}
