using Godot;
using System.Collections.Generic;

namespace DragonRidge;

public partial class Main
{
    private bool _devtools;
    private readonly Queue<string> _transcript = new();

    private void ShowConsole() => ConsoleView(_transcript.Count == 0 ? Adventure.CommandHelp : string.Join("\n\n", _transcript));
    private void CloseConsole() => ShowStage();

    private void SubmitCommand(string raw)
    {
        var stage = Hero.Stage;
        var result = _game.DeveloperCommand(raw);
        _transcript.Enqueue($"> {raw}\n{result.Text}");
        if (_transcript.Count > 20) _transcript.Dequeue();
        switch (result.Action)
        {
            case DebugAction.Message: ShowConsole(); break;
            case DebugAction.Save:
                if (!Commit()) return;
                if (Hero.Stage == stage)
                    ShowConsole();
                else ShowStage();
                break;
            case DebugAction.Scene:
                ReadMemory(_game.EpisodeFor(result.Text), 0, ShowConsole);
                break;
            case DebugAction.Showdown:
                Confirm("进入终局测试", "在开发目录新建章节试玩，原章节自动档将备份。", "开始决战",
                    () => LaunchChapter(ChapterRoute.Showdown, _trialSave), ShowConsole);
                break;
        }
    }
}
