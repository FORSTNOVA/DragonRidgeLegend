using System;
using Godot;

namespace DragonRidge;

public partial class Main
{
    private PluginIdentity? _pendingPlugin;

    private void PluginConsent(PluginIdentity plugin, Action approve)
    {
        _pendingPlugin = plugin;
        bool isNode = plugin.IsNode;

        Refresh("PluginConsent", "Dawn", .84f, .93f, .65f);
        Box(130, 56, 1180, 698, .96f, true);

        Center(
            isNode ? "Electron .node 原生扩展授权" : "Windows DLL 原生模组授权",
            200, 80, 1040, 46, 32, Coral, true);
        Center(
            isNode ? "请核对扩展及其依赖的来源，逐个确认文件" : "请核对插件的来源，逐个确认文件",
            200, 128, 1040, 28, 18, Amber);
        Line(200, 166, 1040);

        Box(200, 182, 1040, 94, .45f, false);
        Type(
            isNode
                ? "此扩展通过 Electron 运行，可用你的权限读写文件、访问网络。独立进程没有安全沙箱，请只加载可信扩展。"
                : "此插件可用你的权限读写文件、访问网络。独立进程没有安全沙箱，请只加载可信插件。",
            218, 192, 1004, 74, 19, Cream, wrap: true);

        Type(isNode ? "扩展相对路径" : "模组相对路径", 200, 290, 1040, 26, 17, Amber, heading: true);
        ScrollableText("PluginPath", plugin.Id, 200, 320, 1040, 64, 19, follow: false);

        Type("SHA-256 完整校验指纹", 200, 396, 1040, 26, 17, Amber, heading: true);
        ScrollableText("Fingerprint", plugin.Sha256, 200, 426, 1040, 56, 18, follow: false);

        Type("仅允许本次运行，下次启动时会再次询问。", 200, 498, 1040, 46, 18, Mint, wrap: true);
        Type("拒绝会退出游戏。使用启动参数 -- --safe-mode 可停用所有外部模组和音轨。", 200, 548, 1040, 52, 18, Amber, wrap: true);

        Line(200, 616, 1040);
        Btn("Exit", "拒绝并退出 (Esc)", 200, 640, 360, 64, QuitGame, main: true, size: 22, enabled: true, Key.Escape);
        Btn("ApprovePlugin", "本次允许加载 (Y)", 960, 640, 280, 64, approve, main: false, size: 19, enabled: true, Key.Y);
    }
}
