using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void CabinetView(bool fromGame, SlotCard[] slots)
    {
        Refresh("Cabinet", "Academy", .85f, .93f, .42f);

        // 顶部标题与存档机制说明
        Type("存档柜", 48, 24, 240, 50, 38, Cream, H.Left, true);
        Type($"当前旅程  ·  {ModeTitle}", 50, 76, 420, 28, 18, Amber);

        if (!fromGame && !_data.CustomMain) Btn("Mode", "切换旅程", 297, 40, 166, 52, () => CycleCabinet(false), false, 18, true, Key.Tab);
        Box(490, 26, 902, 78, .86f);
        Type("自动槽位（0号）随旅程推进自动记录，仅可读取或移至备份，不提供手动保存。", 514, 34, 854, 28, 17, Cream);
        Type("手动槽位（1 至 4 号）在旅途中支持手动保存与覆盖，删除存档会将原档移入备份。", 514, 66, 854, 28, 17, Fog);

        Line(48, 118, 1344);

        // 5 个固定槽位，无滚屏
        const float rowH = 102, stepY = 114;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            int n = slot.Number;
            bool auto = n == 0;
            float y = 132 + i * stepY;

            Color accent = auto ? Amber : slot.Ready ? Mint : slot.Exists ? Coral : new Color(Fog, .35f);
            Box(48, y, 1344, rowH, slot.Ready ? .93f : .78f, auto || slot.Ready);
            Rect(50, y + 10, 5, rowH - 20, accent);

            // 槽位编号铭牌
            Rect(68, y + 18, 86, 66, new Color(Ink, .65f));
            Type(auto ? "AUTO" : $"0{n}", 68, y + 22, 86, 30, 20, accent, H.Center, true);
            Type(auto ? "自动槽" : "手动槽", 68, y + 54, 86, 24, 17, Fog, H.Center);

            // 槽位内容与写入时间
            Type(slot.Label, 174, y + 14, 340, 32, 22, Cream, H.Left, true);
            string state = slot.Ready ? "可读取" : slot.Exists ? "无法读取" : "空槽位";
            Color stateColor = slot.Ready ? Mint : slot.Exists ? Coral : Fog;
            Type(state, 520, y + 16, 130, 28, 17, stateColor, H.Left, true);
            Type(slot.Time, 660, y + 16, 260, 28, 17, slot.Exists ? Amber : Fog, H.Right);

            Rect(174, y + 52, 746, 1, new Color(Amber, .22f));
            Type(slot.Summary, 174, y + 58, 746, 34, 18,
                slot.Ready ? Cream : slot.Exists ? Coral : Fog);

            // 槽位操作按钮
            float btnY = y + 26;
            if (auto)
            {
                Type("自动维护", 944, btnY, 132, 50, 17, Fog, H.Center);
            }
            else
            {
                Btn($"Save_{n}", "保 存", 944, btnY, 132, 50,
                    () => WriteSlot(n), fromGame, 19, fromGame);
            }

            Btn($"Load_{n}", "读 取", 1090, btnY, 132, 50,
                () => RestoreSlot(n, fromGame), !fromGame && slot.Ready, 19, slot.Ready);
            Btn($"Delete_{n}", "删 除", 1236, btnY, 132, 50,
                () => EraseSlot(n, fromGame), false, 19, slot.Exists);
        }

        // 底部说明与返回
        Line(48, 710, 1344);
        bool canImport = !fromGame && _save == _mainSave && !_data.CustomMain;
        Type(fromGame
                ? "保存、读取与删除操作均会进入确认流程，删除后将安全移至备份。"
                : _data.CustomMain
                ? "自定义主线拥有独立剧情节点，请使用该主线的存档。原版进度可在原主线中导入。"
                : "当前位于标题菜单，可读取已有存档或将不再需要的存档移至备份。",
            48, 726, canImport ? 896 : 1080, 52, 18, Fog, wrap: true);
        if (canImport) Btn("Original", "导入原版  I", 968, 724, 204, 54, SelectOriginal, false, 20, true, Key.I);
        Btn("Back", "返回菜单", 1188, 724, 204, 54, fromGame ? () => Options(true) : TitleScreen, true, 20, true, Key.Escape);
    }
}
