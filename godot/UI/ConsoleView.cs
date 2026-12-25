using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void ConsoleView(string transcript)
    {
        Modal("DevConsole", 1220, 706);

        // 顶部标题与存档说明
        Type("开发控制台", 142, 72, 300, 40, 28, Cream, H.Left, true);
        Type("开发档与普通存档分开保存", 680, 78, 618, 30, 18, Amber, H.Right, true);
        Line(142, 120, 1156);

        // 左上：可选择、可滚动、非 BBCode 的日志输出区
        Box(142, 134, 812, 514, .92f, true);
        var log = Put(_page, new RichTextLabel
        {
            Name = "Transcript",
            BbcodeEnabled = false,
            Text = Localize(transcript),
            SelectionEnabled = true,
            ScrollActive = true,
            ScrollFollowing = true,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        }, 158, 148, 780, 486);
        log.MouseFilter = MouseFilterEnum.Stop;
        log.AddThemeFontOverride("normal_font", _sans);
        log.AddThemeFontSizeOverride("normal_font_size", 18);
        log.AddThemeColorOverride("default_color", Cream);

        // 右侧：常用指令速查
        Box(974, 134, 324, 514, .84f);
        Type("指令速查", 994, 148, 284, 32, 21, Amber, H.Left, true);
        Line(994, 186, 284);

        (string Cmd, string Note)[] cheats =
        [
            ("help", "查看指令列表"),
            ("stats", "查看角色属性"),
            ("flags", "查看剧情标记"),
            ("gold 100", "调整持有金币"),
            ("level 5", "提升角色等级"),
            ("heal", "恢复生命"),
            ("fatigue 0", "设定疲劳数值"),
            ("mood 90", "设定心情数值"),
            ("battle woods", "前往指定区域"),
            ("events", "查看行动记录"),
            ("endgame", "进入终局测试")
        ];

        for (int i = 0; i < cheats.Length; i++)
        {
            float y = 198f + i * 34f;
            Type(cheats[i].Cmd, 994, y, 132, 26, 16, Mint);
            Type(cheats[i].Note, 1128, y, 150, 26, 15, Fog, H.Right);
        }

        Line(994, 582, 284);
        Type("开发档与普通存档分开保存，测试数据不影响正式存档。", 994, 590, 284, 50, 15, Amber, H.Left, false, true);

        // 底部指令输入与操作按钮
        Line(142, 658, 1156);
        var input = Put(_page, new LineEdit
        {
            Name = "CommandInput",
            PlaceholderText = Localize("输入开发指令，按回车或点击执行"),
            MaxLength = 96
        }, 142, 676, 796, 54);
        input.MouseFilter = MouseFilterEnum.Stop;
        input.AddThemeFontOverride("font", _sans);
        input.AddThemeFontSizeOverride("font_size", 20);
        input.AddThemeColorOverride("font_color", Cream);
        input.AddThemeColorOverride("font_placeholder_color", Fog);
        input.TextSubmitted += SubmitCommand;
        input.GrabFocus();

        Btn("Run", "执行", 954, 676, 154, 54, () => SubmitCommand(input.Text), true, 19, true);
        Btn("Back", "关闭  [Esc]", 1124, 676, 174, 54, CloseConsole, false, 19, true, Key.Escape);
    }
}
