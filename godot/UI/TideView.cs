using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void CampaignInfo()
    {
        Refresh("CampaignInfo", "Whisper", .7f, .94f, .26f);

        Center("自 定 义 主 线", 420, 32, 600, 32, 18, Amber, true);
        Type(_data.CampaignTitle, 140, 72, 1160, 88, 34, Cream, H.Center, true, true);
        Divider(500, 168, 440);

        int count = _data.Endings.Length;
        Type("结局线索", 180, 192, 320, 32, 20, Amber, heading: true);
        Type($"{count}", 1180, 192, 80, 32, 20, Fog, H.Right, true);

        Box(152, 232, 1136, 464, .88f);
        for (var i = 0; i < count; i++)
        {
            var y = 248 + i * 72;
            if (i > 0) Line(184, y - 4, 1072);
            Type($"{i + 1:D2}", 184, y + 14, 60, 36, 22, Amber, H.Center, true);
            Type(_data.Endings[i].Hint, 264, y + 8, 992, 58, 20, Cream, wrap: true).VerticalAlignment = VerticalAlignment.Center;
        }

        Btn("Back", "返回标题", 580, 720, 280, 58, TitleScreen, false, 21, true, Key.Escape, Key.Enter);
    }

    private void CampaignLedger()
    {
        Type("当前目标", 742, 246, 108, 28, 16, Amber, H.Left, true);
        var objective = Type(_game.QuestPages()[_game.CurrentQuest].Name, 858, 244, 473, 34, 19, Cream, H.Left, true, true);
        objective.VerticalAlignment = Godot.VerticalAlignment.Center;
        Line(742, 286, 589);

        Type("结局线索", 742, 294, 240, 26, 16, Amber, H.Left, true);
        Type($"{Hero.Path.Endings.Count} / {_data.Endings.Length}", 1191, 294, 140, 26, 16, Fog, H.Right);

        var endings = _data.Endings;
        for (int i = 0; i < endings.Length; i++)
        {
            var ending = endings[i];
            bool found = Hero.Path.Endings.Contains(ending.Key);
            int y = 326 + 67 * i;
            if (i > 0) Line(742, y - 2, 589);
            Type($"{i + 1:00}", 742, y + 2, 42, 22, 15, found ? Mint : Fog, H.Left, true);
            Type(found ? ending.Title : "未解锁", 790, y + 1, 541, 24, 16, found ? Mint : Fog, H.Left, found);
            var hint = Type(ending.Hint, 742, y + 25, 589, 40, 15, Cream, H.Left, false, true);
            hint.VerticalAlignment = Godot.VerticalAlignment.Center;
        }
    }

    private void PatternGuide()
    {
        Refresh("PatternGuide", _game.BattleArt, .83f, .94f, .42f);

        var phases = _game.BossPlan.Phases;
        Type(_game.Foe.Name, 120, 24, 1200, 46, 34, Cream, H.Center, true);
        Divider(520, 76, 400);

        Box(80, 94, 1280, 134, .95f, true);
        Type("当前阶段", 108, 112, 160, 28, 17, Fog);
        Type($"{_game.BossPhaseNumber} / {phases.Length}", 276, 110, 140, 32, 22, Amber, H.Right, true);
        Type("当前护盾", 108, 162, 160, 28, 17, Fog);
        Type($"{_game.BossBarrier}", 276, 160, 140, 32, 22, _game.BossBarrier > 0 ? Lilac : Mint, H.Right, true);
        Rect(444, 112, 2, 98, new Color(Fog, .25f));

        Type("下一招", 472, 112, 120, 28, 17, Coral, heading: true);
        Type(_game.ActiveBossMove.Name, 596, 108, 736, 36, 24, Cream, heading: true);
        Type(_game.ActiveBossMove.Hint, 472, 152, 860, 64, 19, Amber, wrap: true);

        Type("阶段", 104, 246, 80, 26, 16, Fog);
        Type("名称", 196, 246, 244, 26, 16, Fog);
        Type("血量", 452, 246, 84, 26, 16, Fog, H.Right);
        Type("护盾", 548, 246, 84, 26, 16, Fog, H.Right);
        Type("随从", 644, 246, 84, 26, 16, Fog, H.Right);
        Type("应对建议", 756, 246, 584, 26, 16, Fog);

        for (var i = 0; i < phases.Length; i++)
        {
            var phase = phases[i];
            var num = i + 1;
            var current = num == _game.BossPhaseNumber;
            var reached = num <= _game.BossPhaseNumber;
            var y = 278 + i * 74;

            Box(80, y, 1280, 68, current ? .96f : (reached ? .88f : .72f), current);
            if (current) Rect(80, y, 6, 68, Amber);

            Type($"{num:D2}", 104, y + 18, 80, 32, 21, current ? Amber : (reached ? Mint : Fog), H.Left, true);
            Type(phase.Name, 196, y + 8, 244, 52, 19, reached ? Cream : Fog, heading: current, wrap: true).VerticalAlignment = VerticalAlignment.Center;
            Type($"{phase.HpPercent}%", 452, y + 18, 84, 32, 19, reached ? Cream : Fog, H.Right);
            Type($"{phase.Barrier}", 548, y + 18, 84, 32, 19, phase.Barrier > 0 && reached ? Lilac : Fog, H.Right);
            Type($"{phase.Guards}", 644, y + 18, 84, 32, 19, phase.Guards > 0 && reached ? Amber : Fog, H.Right);
            Type(phase.Hint, 756, y + 6, 584, 56, 18, reached ? Cream : Fog, wrap: true).VerticalAlignment = VerticalAlignment.Center;
        }

        Btn("Back", "返回战斗", 580, 734, 280, 56, Combat, false, 21, true, Key.Escape);
    }

    private void ScriptProblem(ScriptFault error)
    {
        _locked = false;
        GD.PushError($"DRL_SCRIPT_FAIL {error}");
        _plugins.Dispose();
        Refresh("ScriptProblem", "Dawn", .88f, .92f, .72f);

        Box(147, 116, 1146, 578, .97f, true);
        Center("模组脚本出错", 200, 152, 1040, 64, 37, Coral, true);
        Line(218, 236, 1004);
        ScrollableText("Diagnostic", error.Message, 222, 262, 996, 168, 19, follow: false);
        Type("本次操作未写入存档。请检查上述脚本后重新启动，或使用 -- --safe-mode 停用外部模组。",
            222, 454, 996, 84, 20, Amber, wrap: true);
        Btn("Exit", "退出游戏", 575, 572, 290, 64, QuitGame, true, 22, true, Key.Escape, Key.Enter);
    }
}
