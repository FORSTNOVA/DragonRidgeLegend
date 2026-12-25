using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Academy() => AcademyPage(0, 0, false);

    private void AcademyPage(int stat, int page, bool exams)
    {
        Refresh("Academy", "Academy", .87f, .96f, .6f);

        // 顶部徽章、标题与周次状态
        Emblem(72, 54, 15);
        Type("辉石学院", 104, 24, 240, 50, 38, Cream, H.Left, true);

        string sub = $"{Localize(_game.Date)}  ·  已过 {Hero.Week} 周";
        if (_game.Festival != "") sub += $"  ·  {_game.Festival}";
        if (_game.TrainingBonus > 0) sub += $"  ·  训练加成 +{_game.TrainingBonus}%";
        Type(sub, 104, 76, 626, 28, 17, _game.TrainingBonus > 0 ? Mint : Amber);

        Box(742, 28, 496, 62, .89f);
        Type($"金币 {Hero.Gold}", 760, 39, 128, 40, 18, Amber);
        Type($"行动 {Hero.Actions}/{Hero.Budget}", 888, 39, 122, 40, 18, Cream, H.Center);
        Type($"心情 {Hero.Mood}", 1014, 39, 104, 40, 18, Mint, H.Center);
        Type($"疲劳 {Hero.Fatigue}", 1120, 39, 104, 40, 18, Hero.Fatigue >= 70 ? Coral : Fog, H.Right);
        Btn("Week", "结束本周", 1252, 28, 140, 62, () => WeekFrom(() => AcademyPage(stat, page, exams)), false, 18, true);

        // 六项基础属性用于考核，选中的属性另列天赋加成后的实效。
        Box(48, 118, 376, 582, .91f);
        Corners(55, 125, 362, 568, 20);
        Type("基础属性", 70, 130, 160, 30, 22, Amber, H.Left, true);
        Type($"特训 {_game.G.Boosts} / 3", 236, 132, 166, 26, 16, _game.G.Boosts < 3 ? Mint : Fog, H.Right);

        for (int i = 0; i < _game.StatNames.Length; i++)
        {
            int idx = i;
            int col = i % 2;
            int row = i / 2;
            float x = 70 + col * 172;
            float y = 170 + row * 92;
            double val = _game.BaseStat(i);

            var card = Btn($"Stat{i}", "", x, y, 160, 82, () => AcademyPage(idx, page, exams), i == stat, 18, true);
            var inner = Surface(card, 0, 0, 160, 82);

            Type(_game.StatNames[i], 14, 12, 74, 30, 20, Cream, H.Left, true, false, inner);
            Type($"{val:0.#}", 88, 12, 58, 30, 22, i == stat ? Amber : Mint, H.Right, true, false, inner);

            float fillW = (float)(132.0 * val / 100.0);
            Put(inner, new ColorRect { Color = new Color("061419") }, 14, 54, 132, 8);
            Put(inner, new ColorRect { Color = i == stat ? Amber : new Color("52c4a1") }, 14, 54, fillW, 8);
        }

        Line(70, 452, 332);
        Type($"{_game.StatNames[stat]}   {_game.Stat(stat):0.#}", 70, 462, 180, 28, 20, Amber, H.Left, true);
        Type($"天赋 +{_game.Stat(stat) - _game.BaseStat(stat):0}", 254, 464, 148, 26, 16, Fog, H.Right);
        Type(_game.StatEffect(stat), 70, 494, 332, 48, 17, Cream, H.Left, false, true);

        Line(70, 550, 332);
        Type("启发特训", 70, 560, 110, 26, 18, Amber, H.Left, true);
        Type("200 金 · 行动 2 · +8~12", 182, 560, 220, 26, 16, Fog, H.Right);

        string boostReason = _game.BaseStat(stat) >= 100 ? "基础属性已满" : _game.BoostReason;
        bool canBoost = boostReason == "";
        Btn("Boost", canBoost ? $"特训 {_game.StatNames[stat]}" : boostReason,
            70, 594, 332, 52,
            () => VisitTown(() => _game.Boost(stat), () => AcademyPage(stat, page, exams)),
            canBoost, 18, canBoost);

        Type($"战技评定 {_game.G.CombatScore}   ·   魔法评定 {_game.G.MagicScore}",
            70, 656, 332, 28, 16, Fog, H.Center);

        // 右侧顶部标签栏：课程分页（14 门分两页）与五阶考核标签
        Btn("CoursePage0", "基础课程 (1-7)", 444, 118, 220, 50,
            () => AcademyPage(stat, 0, false), !exams && page == 0, 18, true);
        Btn("CoursePage1", "进阶课程 (8-14)", 678, 118, 220, 50,
            () => AcademyPage(stat, 1, false), !exams && page == 1, 18, true);
        Btn("ExamTab", "五阶考核与补考", 912, 118, 240, 50,
            () => AcademyPage(stat, page, true), exams, 18, true);

        Type($"已通过考核  {_game.G.Passed.Count} / {_game.Exams.Length}",
            1164, 128, 228, 32, 17, Mint, H.Right);

        // 右侧内容区
        Box(444, 182, 948, 518, .90f);
        Corners(451, 189, 934, 504, 20);

        if (!exams)
        {
            var courses = _game.Courses;
            int start = page * 7;
            int end = Math.Min(start + 7, courses.Length);

            for (int i = start; i < end; i++)
            {
                var course = courses[i];
                int slot = i - start;
                int col = slot % 2;
                int row = slot / 2;
                float x = 468 + col * 459;
                float y = 202 + row * 122;

                string reason = _game.TrainingReason(course);
                bool enabled = reason == "";

                var btn = Btn($"Train_{course.Key}", "", x, y, 441, 110,
                    () => VisitTown(() => _game.Train(course.Key), () => AcademyPage(stat, page, false)),
                    false, 18, enabled);
                var inner = Surface(btn, 0, 0, 441, 110);
                if (!enabled) inner.Modulate = new Color(.72f, .76f, .78f, .86f);

                Type(course.Name, 18, 10, 210, 30, 21, Cream, H.Left, true, false, inner);
                string costText = course.Gold > 0
                    ? $"行动 {course.Cost}  ·  {course.Gold} 金"
                    : $"行动 {course.Cost}  ·  免费";
                Type(costText, 230, 12, 193, 28, 16, Amber, H.Right, false, false, inner);

                Type(course.Benefit, 18, 44, 405, 26, 17, Mint, H.Left, false, false, inner);

                string stateText = !enabled ? reason : course.Key == "home" ? "可休息" :
                    $"属性收益 ×{_game.CourseFactor(course.Key):0.##}";
                Type(stateText, 18, 74, 405, 26, 16, enabled ? Fog : Coral, H.Left, false, false, inner);
            }

            // 第 8 格空位展示当前学院训练提示
            Box(927, 568, 441, 110, .74f);
            Type(page == 0 ? "常规进修说明" : "高阶研习说明", 947, 580, 220, 28, 18, Amber, H.Left, true);
            string tip = _game.Festival != ""
                ? $"本周见闻 · {_game.Festival}。训练加成来自已通过的考核，心情和疲劳也会影响效果。"
                : "考核只看基础属性。每通过一阶，训练效果提高 10%。错过后可免费补考。";
            Type(tip, 947, 612, 401, 56, 16, Fog, H.Left, false, true);
        }
        else
        {
            var examList = _game.Exams;
            for (int i = 0; i < examList.Length; i++)
            {
                var exam = examList[i];
                float y = 202 + i * 96;
                bool passed = _game.G.Passed.Contains(exam.Grade);
                bool canResit = _game.CanResit(exam);
                bool thisWeek = exam.Week == _game.WeekNumber;

                Box(468, y, 900, 86, thisWeek ? .86f : .74f, thisWeek || passed);

                Type($"{exam.Grade} 阶", 486, y + 10, 92, 38, 28, passed ? Mint : Amber, H.Left, true);
                Type($"第 {exam.Week} 周", 486, y + 50, 92, 24, 16, thisWeek ? Amber : Fog);

                Type($"{exam.Count} 项属性达到 {exam.Threshold}（当前 {_game.Qualified(exam)} 项）",
                    590, y + 14, 380, 28, 18, Cream);
                Type($"通过奖励：{exam.Reward}", 590, y + 48, 380, 26, 16, Amber);

                string state = _game.ExamState(exam);
                Color stateColor = passed ? Mint : canResit ? Amber : Fog;
                Type(passed ? "训练 +10%" : state, 976, y + 24, 166, 38, 19, stateColor, H.Center, true);

                Btn($"Re_{exam.Grade}", passed ? "已通过" : canResit ? "免费补考" : "暂不可补考",
                    1154, y + 18, 196, 50,
                    () => VisitTown(() => _game.Resit(exam.Grade), () => AcademyPage(stat, page, true)),
                    canResit, 18, canResit);
            }
        }

        // 底部：操作反馈栏与页面导航
        Box(48, 718, 694, 66, .86f);
        Type(Hero.Message, 68, 725, 654, 52, 17, Cream, H.Left, false, true);
        Btn("Passives", "战斗被动", 760, 722, 198, 58, () => Passives(() => AcademyPage(stat,page,exams)), false, 20, true);

        Btn("ToTalents", "天赋树", 974, 722, 198, 58, Talents, false, 20, true);
        Btn("Back", "返回村镇", 1188, 722, 204, 58, Village, true, 20, true, Key.Escape);
    }
}
