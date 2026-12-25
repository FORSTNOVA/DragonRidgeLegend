using Godot;
using static DragonRidge.FantasySkin;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void WayInfo(int selected, WayTown current, int available, int total)
    {
        bool hasServices = current.Services.Length > 0;

        const float boxX = 36;
        const float boxW = 564;
        const float bottomY = 648;
        const float textX = 52;
        const float textW = 536;

        float boxH = 190 + (hasServices ? 32 : 0);
        float boxY = bottomY - boxH;

        Rect(boxX, boxY, boxW, boxH, new Color(new Color("061419"), .54f));
        Rect(boxX, boxY, 3, boxH, new Color(current.Unlocked ? GoldLeaf : Coral, .78f));
        Rect(boxX, boxY, boxW, 1, new Color(GoldLeaf, .28f));
        Rect(boxX, bottomY - 1, boxW, 1, new Color(GoldLeaf, .28f));

        float y = boxY + 14;

        string stateText = current.Unlocked
            ? (current.ByFlag ? "剧情提前开放" : "已开放行程")
            : "尚未解锁";
        Color stateColor = current.Unlocked
            ? (current.ByFlag ? GoldBright : Mint)
            : Coral;
        Type($"第{selected + 1}站  ·  {stateText}", textX, y, textW, 22, 14, stateColor);
        y += 24;

        Type(current.Name, textX, y, textW, 48, 38, Cream, H.Left, true);
        y += 54;

        Divider(textX, y, 360);
        y += 12;

        string unlockText = current.Unlocked
            ? (current.ByFlag
                ? $"常规开放等级 Lv.{current.MinLevel}  ·  可探索区域 {available}/{total}"
                : $"解锁条件 Lv.{current.MinLevel}  ·  可探索区域 {available}/{total}")
            : $"解锁条件 Lv.{current.MinLevel}  ·  当前仅可预览风貌";
        Type(unlockText, textX, y, textW, 24, 15, current.Unlocked ? Amber : Coral);
        y += 24;

        y += 6;
        Label desc = Type(current.Description, textX, y, textW, 44, 15, Cream, H.Left, false, true);
        desc.VerticalAlignment = VerticalAlignment.Top;
        y += 44;

        if (hasServices)
        {
            y += 8;
            Rect(textX, y + 2, 44, 20, new Color(GoldLeaf, .22f));
            Rect(textX, y + 2, 44, 1, new Color(GoldLeaf, .55f));
            Rect(textX, y + 21, 44, 1, new Color(GoldLeaf, .55f));
            Type("设施", textX, y + 1, 44, 22, 12, GoldBright, H.Center);
            Type(current.Services, textX + 54, y, textW - 54, 24, 14, new Color(Cream, .88f));
        }
    }
}
