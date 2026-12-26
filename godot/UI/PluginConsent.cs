using System;
using Godot;

namespace DragonRidge;

public partial class Main
{
    private PluginIdentity? _pendingPlugin;

    private void PluginConsent(PluginIdentity plugin, Action approve)
    {
        _pendingPlugin = plugin;
        Refresh("PluginConsent", "Dawn", .84f, .93f, .65f);
        Box(130, 72, 1180, 666, .96f, true);
        Center("外部原生模组授权", 200, 106, 1040, 56, 34, Coral, true);
        Line(200, 178, 1040);
        Type(
            "即将加载 Windows 原生 DLL 模组。此类文件能以当前用户权限读写本地文件并访问网络，独立进程无法阻止恶意行为，请仅信任来源可核实的文件。",
            200, 198, 1040, 74, 20, Cream, wrap: true);
        Type("模组相对路径与 SHA-256 校验指纹", 200, 286, 1040, 30, 18, Amber);
        ScrollableText("PluginPath", plugin.Id, 200, 324, 1040, 66, 19, follow: false);
        ScrollableText("Fingerprint", plugin.Sha256, 200, 398, 1040, 58, 18, follow: false);
        Type("本次授权仅在当前启动期间有效，下次启动将重新确认。", 200, 476, 1040, 34, 19, Mint, wrap: true);
        Type("若不信任此模组，请退出游戏，或使用启动参数 -- --safe-mode 跳过加载外部模组。", 200, 518, 1040, 56, 19, Amber, wrap: true);
        Line(200, 596, 1040);
        Btn("Exit", "退出游戏 (Esc)", 200, 626, 360, 64, QuitGame, main: true, size: 22, enabled: true, Key.Escape);
        Btn("ApprovePlugin", "本次允许加载 (Y)", 960, 626, 280, 64, approve, main: false, size: 19, enabled: true, Key.Y);
    }
}
