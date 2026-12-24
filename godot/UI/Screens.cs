using System;
using System.IO;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void TitleScreen()
    {
        _save = _mainSave;
        Refresh("Title", "Dawn", 0, .35f, .82f);
        Corners(26, 26, 1388, 758, 53);
        var saved = File.Exists(_save);
        Emblem(315, 122, 115);
        Center("龙脊传说", 44, 178, 542, 124, 99, new Color("fff0c6"), true);
        Center("D R A G O N    R I D G E    L E G E N D", 30, 303, 570, 32, 17, Amber, true);
        Divider(114, 365, 402);
        Center("黎 明 守 夜     ·     龙 之 契 约", 35, 381, 560, 42, 21, Cream, true);
        void NewRun()
        {
            if (saved)
                Confirm("新的旅程", "出发后将覆盖当前旅程。\n章节试玩、同伴试玩和原版存档都会保留。", "重新出发", Begin, TitleScreen);
            else Begin();
        }
        if (saved)
        {
            Btn("Resume", "继 续 旅 程", 159, 450, 312, 58, Resume, true, 24, true, Key.Enter, Key.Space);
            Btn("New", "新 的 旅 程", 159, 519, 312, 55, NewRun, false, 21, true, Key.N);
        }
        else Btn("New", "开 始 旅 程", 159, 470, 312, 64, NewRun, true, 24, true, Key.Enter, Key.Space);
        Btn("Chapters", "章 节 试 玩", 159, saved ? 585 : 549, 312, saved ? 55 : 60, Chapters, false, 21, true, Key.C);
        int bottom = saved ? 651 : 624;
        Btn("Options", "设置", 159, bottom, 148, 54, () => Options(false), false, 19, true, Key.O);
        Btn("Exit", "退出", 323, bottom, 148, 54, QuitGame, false, 19, true, Key.Escape);
        Type("同行篇    /    0.3.0", 57, 735, 410, 30, 16, new Color("d7cdb9"));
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
        Modal("Confirm", 638, 340);
        Center(heading, 431, 268, 578, 57, 36, Amber, true);
        Divider(545, 339, 350);
        Center(question, 425, 352, 590, 85, 21, Cream);
        Btn("Cancel", cancel, 475, 474, 232, 56, no, false, 21, true, Key.Escape);
        Btn("Yes", accept, 733, 474, 232, 56, yes, true, 21, true, Key.Enter);
    }

    private void Options(bool fromGame)
    {
        Modal("Options", 590, 592);
        Emblem(720, 182, 76);
        Center(fromGame ? "旅途小憩" : "游戏设置", 475, 231, 490, 53, 36, Amber, true);
        Divider(510, 303, 420);
        Btn("Mute", _quiet ? "音效    /    关闭" : "音效    /    开启", 510, 334, 420, 56, () => UpdateOptions(true, fromGame));
        Btn("Still", _still ? "战斗动效    /    关闭" : "战斗动效    /    开启", 510, 405, 420, 56, () => UpdateOptions(false, fromGame));
        Btn("Display", "切换全屏    /    F11", 510, 476, 420, 56, Fullscreen);
        if (fromGame)
        {
            Center(_save == _partySave ? "同伴试玩    ·    已独立保存" :
                _save == _trialSave ? "章节试玩    ·    已独立保存" : "当前旅程已自动保存", 495, 546, 450, 38, 18, Mint);
            Btn("Home", "返回标题", 510, 596, 202, 57, TitleScreen, false, 20, true, Key.H);
            Btn("Back", "继续旅程", 728, 596, 202, 57, ShowStage, true, 20, true, Key.Escape, Key.Enter);
        }
        else Btn("Back", "返 回 标 题", 510, 584, 420, 58, TitleScreen, true, 21, true, Key.Escape, Key.Enter);
    }

    private void Story()
    {
        bool woods = Hero.Stage == Stage.Forest;
        bool opening = Hero.Stage == Stage.Opening;
        bool story = Hero.Stage == Stage.Story;
        var page = Hero.Page;
        var text = _game.Pages[page];
        bool last = page + 1 == _game.Pages.Length;
        bool oath = opening && page is >= 4 and <= 6;
        string view = story ? _game.Scene.Art : woods ? "Whisper" : oath ? "Oath" : opening && page is 2 or 3 ? "Dawn" : "Ashford";
        Refresh("Story", view, oath ? .42f : .72f, oath ? .4f : .72f);
        if (story) StoryPortrait(_game.Scene);
        string chapter = story ? _game.Scene.Title : woods ? "初入低语森林" : opening ? "黎明守夜" : "成长的力量";
        Type((story ? "旅  途" : "序  章") + "    /    " + chapter, 68, 39, 850, 48, 26, Cream, H.Left, true);
        Line(68, 99, 291);
        Btn("Pause", "菜单", 1088, 41, 116, 52, () => Options(true), false, 18, true, Key.Escape);
        Btn("Skip", "跳过本段", 1222, 41, 157, 52, () => Advance(() => _game.ReadPage(true)), false, 18, true, Key.S);
        string speaker = text.Voice != "旁白" || story ? text.Voice : woods ? "低语森林" : view == "Dawn" ? "龙脊峰" : "阿什福德村";
        DialogueCard(text with { Voice = speaker }, page, _game.Pages.Length, oath);
        if (!oath) Type("空格  /  回车    继续", 114, 692, 580, 44, 16, Fog);
        string instruction = !last ? "下一句" : woods ? "迎 战" : opening ? "进入村庄" : "继 续";
        if (last && story)
            instruction = _game.CurrentScene is "elena" or "cave_elena" ? "回 应" : Hero.Path.Queue.Count > 1 ? "下一段" :
                Hero.Path.Resume switch
                {
                    Stage.Battle => "迎 战", Stage.Village => "返回城镇", Stage.Finale => "尾 声",
                    Stage.Choice => "做出选择", _ => throw new InvalidOperationException("Unknown story exit.")
                };
        Btn("Next", instruction + "   ›", 1120, oath ? 697 : 685, 204, 52, () => Advance(() => _game.ReadPage()), true, 19, true, Key.Space, Key.Enter);
    }

    private void DialogueCard(Dialogue line, int page, int count, bool oath)
    {
        bool engraved = _backdrop == "Netharion";
        int inset = oath ? 121 : engraved ? 40 : 0;
        if (!engraved)
        {
            Box(61, 502 + inset, 1318, oath ? 157 : 258, .94f);
            Corners(69, 510 + inset, 1302, oath ? 141 : 242);
        }
        Type(line.Voice, 113, 525 + inset, 650, 49, 30, Amber, H.Left, true);
        Type($"{page + 1:00}   /   {count:00}", 1132, 534 + inset, 190, 36, 18, Fog, H.Right);
        Line(113, 585 + inset, oath ? 952 : 1209);
        Type(line.Body, 113, 599 + inset, oath ? 970 : 1207, oath || engraved ? 45 : 95, 23, Cream, H.Left, false, true);
    }
}
