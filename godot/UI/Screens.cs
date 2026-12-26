using System;
using System.IO;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void TitleScreen()
    {
        _badge.Hide();
        _save = _mainSave;
        Refresh("Title", "Dawn", 0, .35f, .82f);
        Corners(26, 26, 1388, 758, 53);
        var saved = Path.Exists(_save);
        var lang = Btn("Language", "English  F2", 1204, 46, 176, 42, () => { SwitchLanguage(); TitleScreen(); }, false, 16, true, Key.F2);
        if (English) lang.Text = "简体中文  F2";
        Emblem(315, 102, 108);
        if (English)
        {
            var title = _data.Cover.English.Trim();
            var lines = title.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length == 1 && title.Length > 11)
            {
                var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 1)
                {
                    string bestTop = words[0], bestBot = string.Join(" ", words, 1, words.Length - 1);
                    int bestMax = int.MaxValue, bestDiff = int.MaxValue;
                    for (int i = 1; i < words.Length; i++)
                    {
                        var top = string.Join(" ", words, 0, i);
                        var bot = string.Join(" ", words, i, words.Length - i);
                        int max = Math.Max(top.Length, bot.Length);
                        int diff = Math.Abs(top.Length - bot.Length);
                        if (max < bestMax || (max == bestMax && (diff < bestDiff || (diff == bestDiff && top.Length >= bot.Length))))
                        {
                            bestTop = top;
                            bestBot = bot;
                            bestMax = max;
                            bestDiff = diff;
                        }
                    }
                    lines = [bestTop, bestBot];
                }
            }
            if (lines.Length >= 2)
            {
                var top = lines[0];
                var bot = lines.Length == 2 ? lines[1] : string.Join(" ", lines, 1, lines.Length - 1);
                int size = Math.Clamp(660 / Math.Max(top.Length, bot.Length), 26, 56);
                Center(top, 44, 166, 542, 66, size, new Color("fff0c6"), true);
                Center(bot, 44, 232, 542, 66, size, new Color("fff0c6"), true);
            }
            else
            {
                int size = Math.Clamp(660 / title.Length, 32, 68);
                Center(title, 44, 192, 542, 92, size, new Color("fff0c6"), true);
            }
        }
        else
        {
            Center(_data.Cover.Title, 44, 152, 542, 116, Math.Min(96, 520 / _data.Cover.Title.Length), new Color("fff0c6"), true);
            var latin = string.Join(" ", _data.Cover.English.ToUpperInvariant().ToCharArray());
            Center(latin, 30, 272, 570, 30, Math.Min(17, 820 / latin.Length), Amber, true);
        }
        Divider(114, 326, 402);
        if (_data.CustomMain)
            Type(_data.CampaignTitle, 35, 336, 560, 58, 19, Cream, H.Center, true, true);
        else Center(_data.Cover.Subtitle, 35, 340, 560, 38, 21, Cream, true);
        void NewRun()
        {
            if (saved)
                Confirm("新的旅程", "上一份自动存档将移至备份。\n章节试玩、同伴试玩和原版存档都会保留。", "选择难度", TrialRules, TitleScreen);
            else TrialRules();
        }
        if (saved)
        {
            Btn("Resume", "继 续 旅 程", 159, 398, 312, 54, Resume, true, 24, true, Key.Enter, Key.Space);
            Btn("New", "新 的 旅 程", 159, 462, 312, 50, NewRun, false, 21, true, Key.N);
        }
        else Btn("New", "开 始 旅 程", 159, 418, 312, 58, NewRun, true, 24, true, Key.Enter, Key.Space);
        if (_data.CustomMain)
            Btn("Chapters", "主 线 情 报", 159, saved ? 522 : 488, 312, saved ? 50 : 52, CampaignInfo, false, 21, true, Key.C);
        else Btn("Chapters", "章 节 试 玩", 159, saved ? 522 : 488, 312, saved ? 50 : 52, Chapters, false, 21, true, Key.C);
        int extraRow = saved ? 582 : 552;
        int extraH = saved ? 50 : 52;
        Btn("Slots", "手动读档", 159, extraRow, 148, extraH, () => OpenCabinet(false), false, 19, true, Key.L);
        Btn("Records", "成就画廊", 323, extraRow, 148, extraH, () => OpenCollection(false), false, 19, true, Key.V);
        int bottom = saved ? 642 : 616;
        Btn("Options", "设置", 159, bottom, 148, extraH, () => Options(false), false, 19, true, Key.O);
        Btn("Exit", "退出", 323, bottom, 148, extraH, QuitGame, false, 19, true, Key.Escape);
        Type("潮汐篇    /    " + ProjectSettings.GetSetting("application/config/version").AsString(), 57, 735, 410, 30, 17, new Color("d7cdb9"));
        if (_variant != "") Type("模组进度    /    " + _variant, 460, 735, 520, 30, 16, Mint, H.Center);
        if (_safeMode) Type("安全模式", 460, 735, 520, 30, 16, Amber, H.Center);
        if (_devtools) Type("开发档   ·   城镇和战斗按 ` 打开控制台", 914, 735, 342, 30, 16, Amber, H.Right);
        Type("F11   全屏", 1180, 735, 200, 30, 16, FantasySkin.IvoryWarm, H.Right);
    }

    private void Modal(string name, float w, float h)
    {
        Refresh(name, _backdrop);
        Rect(0, 0, 1440, 810, new Color(Ink, .52f));
        var x = (1440 - w) / 2;
        var y = (810 - h) / 2;
        Box(x, y, w, h, .97f, true);
        Corners(x + 9, y + 9, w - 18, h - 18);
    }

    private void Confirm(string heading, string question, string accept, Action yes, Action no, string cancel = "取消")
    {
        Play("sfx_ui_warning");
        Modal("Confirm", 638, 340);
        Center(heading, 431, 268, 578, 57, 36, Amber, true);
        Divider(545, 339, 350);
        Center(question, 425, 352, 590, 85, 21, Cream);
        Btn("Cancel", cancel, 475, 474, 232, 56, no, false, 21, true, Key.Escape);
        Btn("Yes", accept, 733, 474, 232, 56, yes, true, 21, true, Key.Enter);
    }

    private void Options(bool fromGame)
    {
        Modal("Options", 1040, 628);
        Center(fromGame ? "旅途小憩" : "游戏设置", 240, 114, 960, 48, 34, Amber, true);
        var lang = Btn("Language", "English  F2", 1024, 114, 176, 42, () => { SwitchLanguage(); Options(fromGame); }, false, 16, true, Key.F2);
        if (English) lang.Text = "简体中文  F2";
        Center(fromGame ? $"{ModeTitle}   ·   当前旅程已自动保存" : $"当前模式   ·   {ModeTitle}",
            240, 162, 960, 30, 18, Mint);
        Line(240, 200, 960);

        // 左栏：音频、音量条、音轨状态与画面显示
        Type("音频设置", 240, 214, 210, 36, 20, Amber, H.Left, true);
        Btn("Mute", _quiet ? "总静音  /  已开启" : "总静音  /  未开启", 464, 212, 232, 42,
            () => UpdateOptions(true, fromGame), _quiet, 17, true);

        string[] volNames = ["音效", "音乐", "环境声"];
        Color[] volColors = [Amber, Mint, Lilac];
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            int vol = _volumes[i];
            float ry = 264 + i * 54;
            Type(volNames[i], 240, ry, 76, 48, 18, Cream, H.Left, true);
            Btn($"Less{i}", "－", 316, ry, 60, 48, () => AdjustVolume(idx, -5, fromGame), false, 20, vol > 0);
            Gauge(389, ry + 18, 171, 12, vol, 100, _quiet ? Fog : volColors[i]);
            Type($"{vol}%", 566, ry, 58, 48, 17, Cream, H.Right);
            Btn($"More{i}", "＋", 636, ry, 60, 48, () => AdjustVolume(idx, 5, fromGame), false, 20, vol < 100);
        }

        Rect(240, 422, 456, 60, new Color(Ink, .52f));
        Type(_trackStatus, 252, 428, 432, 52, 17, Fog, H.Left, false, true);

        Line(240, 494, 456);
        Btn("Still", _still ? "战斗动效  /  关闭" : "战斗动效  /  开启", 240, 504, 456, 46,
            () => UpdateOptions(false, fromGame), false, 18, true);
        Btn("Display", "切换全屏  /  F11", 240, 560, 222, 48, Fullscreen, false, 18, true);
        Btn("Window", _windowLabel, 474, 560, 222, 48, () => CycleSize(fromGame), false, 18, true);

        // 中央分隔线
        Rect(718, 214, 1, 396, new Color(Amber, .28f));

        // 右栏：档案、扩展与旅途导航
        Type("档案与扩展", 740, 214, 460, 36, 20, Amber, H.Left, true);
        Btn("Slots", "存 档 柜    /    L", 740, 258, 460, 54, () => OpenCabinet(fromGame), false, 20, true, Key.L);
        Btn("Records", "成 就 与 画 廊    /    V", 740, 326, 460, 54, () => OpenCollection(fromGame), false, 20, true, Key.V);
        Btn("Addons", "模 组 与 音 轨", 740, 394, 460, 54, () => Addons(fromGame, 0), false, 20, true);

        Line(740, 468, 460);
        if (fromGame)
        {
            Btn("Home", "返 回 标 题    /    H", 740, 486, 460, 54, TitleScreen, false, 20, true, Key.H);
            Btn("Back", "继 续 旅 程", 740, 554, 460, 54, ShowStage, true, 20, true, Key.Escape, Key.Enter);
        }
        else
        {
            Type("按 L 打开存档柜，按 V 浏览成就和结局。", 740, 488, 460, 54, 17, Fog, H.Left, false, true);
            Btn("Back", "返 回 标 题", 740, 554, 460, 54, TitleScreen, true, 20, true, Key.Escape, Key.Enter);
        }

        Line(240, 628, 960);
        Center("按 Esc 或点击返回按钮退出设置界面", 240, 646, 960, 32, 17, Fog);
    }

    private void Story()
    {
        bool woods = Hero.Stage == Stage.Forest;
        bool opening = Hero.Stage == Stage.Opening;
        bool story = Hero.Stage == Stage.Story;
        var page = Hero.Page;
        var text = _game.Pages[page];
        bool last = page + 1 == _game.Pages.Length;
        string view = story ? _game.Scene.Art : woods ? "Whisper" : opening ? _data.Extra.OpeningArt[page] : "Ashford";
        bool oath = opening && view == "Oath";
        Refresh("Story", view, oath ? .42f : .72f, oath ? .4f : .72f);
        if (story) StoryPortrait(_game.Scene);
        string chapter = story ? _game.Scene.Title : woods ? _data.Extra.Terms["story_name_forest"] : opening ? _data.Extra.Terms["story_name_prologue"] : "成长的力量";
        Type((story ? "旅  途    /    " : "") + chapter, 68, 39, 850, 48, 26, Cream, H.Left, true);
        Line(68, 99, 291);
        Btn("Pause", "菜单", 1088, 41, 116, 52, () => Options(true), false, 18, true, Key.Escape);
        if (!_game.StoryBranch)
            Btn("Skip", "跳过本段", 1222, 41, 157, 52, () => Advance(() => _game.ReadPage(true)), false, 18, true, Key.S);
        string speaker = text.Voice != "旁白" || story ? text.Voice : woods ? "低语森林" : view == "Dawn" ? "龙脊峰" : "阿什福德村";
        DialogueCard(text with { Voice = speaker }, page, _game.Pages.Length, oath);
        if (_game.StoryBranch)
        {
            StoryChoices();
            return;
        }
        if (story && _data.Extra.Graphs.TryGetValue(_game.CurrentScene,out var step) && step.Duration>0)
            StoryPace(step.Duration);
        else if (!oath) Type("空格  /  回车    继续", 114, 692, 580, 44, 16, Fog);
        string instruction = !last ? "下一句" : woods ? "迎 战" : opening ? "进入村庄" : "继 续";
        if (last && story)
            instruction = _data.Extra.Graphs.ContainsKey(_game.CurrentScene) ? "继续" : _game.CurrentScene is "elena" or "cave_elena" ? "回 应" : Hero.Path.Queue.Count > 1 ? "下一段" :
                Hero.Path.Resume switch
                {
                    Stage.Battle => "迎 战", Stage.Village => "返回城镇", Stage.Finale => "尾 声",
                    Stage.Choice => "做出选择", _ => throw new InvalidOperationException("Unknown story exit.")
                };
        Btn("Next", instruction + "   ›", 1120, oath ? 697 : 685, 204, 52, () => Advance(() => _game.ReadPage()), true, 19, true, Key.Space, Key.Enter);
    }

    private void DialogueCard(Dialogue line, int page, int count, bool oath)
    {
        if (line.Voice is not ("旁白" or "低语森林" or "龙脊峰" or "阿什福德村"))
            Play(_bank.Dialogue(line.Voice));
        bool engraved = _backdrop == "Netharion";
        int inset = oath ? 121 : engraved ? 40 : 0;
        if (!engraved)
        {
            Box(61, 502 + inset, 1318, oath ? 157 : 258, .94f);
            Corners(69, 510 + inset, 1302, oath ? 141 : 242);
        }
        string label = line.Voice switch
        {
            "神秘的声音" => _data.Extra.Terms["npc_name_mystery_voice"],
            "奈萨里奥" => _data.Extra.Terms["npc_name_netharion"],
            _ => line.Voice
        };
        Type(label, 113, 525 + inset, 650, 49, 30, Amber, H.Left, true);
        Type($"{page + 1:00}   /   {count:00}", 1132, 534 + inset, 190, 36, 18, Fog, H.Right);
        Line(113, 585 + inset, oath ? 952 : 1209);
        Type(line.Body, 113, 599 + inset, oath ? 970 : 1207, oath || engraved ? 45 : 95, 23, Cream, H.Left, false, true, literal:line.Literal);
    }
}
