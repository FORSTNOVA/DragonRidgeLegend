using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private static readonly string[] PlanNames = ["外出探险", "课程学习", "打工赚钱", "社交互动", "购物补给", "休息恢复", "特殊活动"];
    private void OpenActivity(int group)
    {
        var plans = _data.Extra.Plans.Where(p => p.Group == group).ToArray();
        if (plans.Length == 0) StandardActivity(group);
        else ExtraPlans(group, PlanNames[group], plans);
    }

    private void StandardActivity(int group)
    {
        switch (group)
        {
            case 0:
                if (!_game.HasTraveled) Destination(_game.Area, () => AgendaView());
                else World(Hero.Path.Town);
                break;
            case 1: Academy(); break;
            case 2: ActivityMenu("打工赚钱", group); break;
            case 3: Social(); break;
            case 4: ActivityMenu("购物补给", group); break;
            case 5: ActivityMenu("休息恢复", group); break;
            case 6: ActivityMenu("特殊活动", group); break;
            default: throw new ArgumentOutOfRangeException(nameof(group));
        }
    }

    private void ActivityMenu(string title, int group)
    {
        Modal("Activities", 846, 600);
        Type(title, 338, 139, 350, 50, 30, Cream, H.Left, true);
        Type($"行动  {Hero.Actions} / {Hero.Budget}     ·     {Hero.Gold} 金", 710, 143, 392, 42, 20, Amber, H.Right);
        Line(338, 204, 764);
        void Option(int index, string name, string detail, Action run, bool active = true)
        {
            float y = 225 + index * 86;
            Btn($"Activity{index}", $"{index + 1}   {name}", 338, y, 262, 66, run, false, 19,
                active, (Key)((int)Key.Key1 + index));
            Type(detail, 630, y + 6, 472, 54, 17, active ? Cream : Fog, H.Left, false, true);
        }
        void Course(int index, string id)
        {
            var course = _game.Courses.Single(c => c.Key == id);
            string reason = _game.TrainingReason(course);
            Option(index, course.Name, reason == "" ? $"行动 {course.Cost}   ·   {course.Benefit}" : reason,
                () => VisitTown(() => _game.Train(id), () => StandardActivity(group)), reason == "");
        }
        if (group == 2)
        {
            var job = _game.SmithJob;
            string gate = _game.GateReason(job.Id);
            Option(0, job.Name, gate != "" ? gate : $"行动 {job.Cost}   ·   获得 {job.Income} 金   ·   疲劳 +{job.Fatigue}",
                () => VisitTown(() => _game.Do(Errand.Smith), () => StandardActivity(group)), _game.Can(Errand.Smith));
            Course(1, "work");
        }
        else if (group == 4)
        {
            for (int i = 0; i < _data.Extra.Store.Length; i++)
            {
                var shop = _data.Extra.Store[i];
                string tab = shop.Shelf switch
                {
                    "weapon" => "Weapons", "armor" => "Armors", "potion" => "Remedies",
                    _ => throw new ArgumentOutOfRangeException(nameof(shop))
                };
                int patience = _game.Attention(shop.Id);
                string gate = _game.GateReason(shop.Id);
                string detail = gate != "" ? gate : _game.CanVisit(shop) ? shop.Text : $"需行动 {shop.Action}、耐心 {patience}";
                Option(i, shop.Name, detail, () => Armory(tab), _game.CanVisit(shop));
            }
            Type("选择分类查看货架。进店不消耗行动力或耐心。", 338, 512, 764, 44, 18, Mint);
        }
        else if (group == 5)
        {
            Course(0, "home");
            Course(1, "meditate");
            Course(2, "books");
            Option(3, "前往旅店", "住宿疗伤或花费行动力休整一天", Lodge);
        }
        else
        {
            Option(0, "天赋树", "学习天赋、重置或查看前置条件", Talents);
            Option(1, "进阶课程", "进阶训练与启发特训", () => AcademyPage(0, 1, false));
            Option(2, "考核与补考", "查看评级要求和已解锁奖励", () => AcademyPage(0, 0, true));
            Option(3, "女神殿", "查看祝福与净化", Chapel);
        }
        Line(338, 580, 764);
        Btn("Back", "返回日程表  [Esc]", 594, 607, 252, 60, () => AgendaView(), false, 19, true, Key.Escape);
    }

    private void AgendaView(int offset = 0)
    {
        Modal("Agenda", 1240, 716);

        // 顶部大标题与收益概览
        Type(_game.Date, 132, 66, 620, 44, 30, Cream, H.Left, true);
        Type($"当前第 {_game.WeekNumber} 周   ·   属性收益倍率 ×{_game.TrainingFactor:0.00}",
            768, 72, 540, 34, 19, Amber, H.Right);
        Line(132, 118, 1176);

        // 左栏上部：行动、耐心、心情、疲劳与收益倍率
        Box(132, 130, 424, 248, .88f, true);

        Type("本周行动", 152, 144, 100, 26, 16, Fog);
        Type($"{Hero.Actions} / {Hero.Budget}", 252, 144, 100, 26, 19, Amber, H.Right, true);

        Type("耐心", 372, 144, 60, 26, 16, Fog);
        Type($"{_game.Patience} / 3", 432, 144, 104, 26, 19, Mint, H.Right, true);

        Type($"心情 · {_game.MoodTier.Label}", 152, 180, 240, 24, 16, Mint);
        Type($"{Hero.Mood} / 100", 396, 180, 140, 24, 16, Cream, H.Right);
        Gauge(152, 208, 384, 12, Hero.Mood, 100, Mint);

        Type($"疲劳 · {_game.FatigueTier.Label}", 152, 232, 240, 24, 16, Coral);
        Type($"{Hero.Fatigue} / 100", 396, 232, 140, 24, 16, Cream, H.Right);
        Gauge(152, 260, 384, 12, Hero.Fatigue, 100, Coral);

        Line(152, 286, 384);
        Type("属性收益倍率", 152, 300, 220, 28, 17, Fog);
        Type($"×{_game.TrainingFactor:0.00}", 376, 296, 160, 34, 24, Amber, H.Right, true);
        Type("保持良好心情与低疲劳可提升课程收益。", 152, 336, 384, 24, 15, Fog);

        // 左栏下部：7 个活动入口按钮
        var plans = PlanNames;
        for (int i = 0; i < plans.Length; i++)
        {
            int index = i;
            bool fullRow = index == 6;
            float bx = fullRow ? 132f : (index % 2 == 0 ? 132f : 350f);
            float by = 390f + (index / 2) * 66f;
            float bw = fullRow ? 424f : 206f;

            string extra = _data.Extra.Plans.Any(p => p.Group == index) ? " +" : "";
            Btn($"Plan{index}", $"{plans[index]}{extra}  [{index + 1}]", bx, by, bw, 56,
                () => OpenActivity(index), false, 18, true, (Key)((int)Key.Key1 + index));
        }

        // 右栏：周历与考核预告
        Box(580, 130, 728, 526, .90f, true);
        Corners(588, 138, 712, 510, 16);

        int page = offset / 8 + 1;
        Type("周历与考核预告", 606, 150, 240, 32, 22, Amber, H.Left, true);
        Type($"第 {page} / 6 页", 856, 154, 212, 26, 16, Fog, H.Right);

        bool canPrev = offset > 0;
        bool canNext = offset < 40;
        Btn("Prev", "上页", 1084, 146, 96, 36, () => AgendaView(offset - 8), false, 16, canPrev, Key.Left);
        Btn("Next", "下页", 1188, 146, 96, 36, () => AgendaView(offset + 8), false, 16, canNext, Key.Right);

        Line(606, 194, 676);

        var weeks = _game.WeekList(offset);
        for (int i = 0; i < weeks.Length; i++)
        {
            var item = weeks[i];
            bool current = item.Week == _game.WeekNumber;
            float ry = 204f + i * 54f;

            Box(604, ry, 680, 46, current ? .94f : .72f, current);
            if (current) Rect(606, ry + 6, 4, 34, Amber);

            Type(current ? "本周" : $"第{item.Week}周", 616, ry + 10, 68, 26, 15,
                current ? Amber : Fog, H.Left, current);
            Type(item.Date, 688, ry + 10, 196, 26, 16,
                current ? Cream : Fog, H.Left, current);
            Type(item.Events, 888, ry + 10, 390, 26, 16,
                current ? Mint : Cream, H.Left, current);
        }

        // 底部导航与结束本周
        Line(132, 668, 1176);
        Type("数字键 1-7 快速进入活动，左右方向键翻阅周历。", 132, 688, 690, 32, 17, Fog);
        Btn("Week", "结束本周", 846, 680, 220, 54, () => WeekFrom(() => AgendaView()), true, 19, true);
        Btn("Back", "返回城镇  [Esc]", 1084, 680, 224, 54, Village, false, 19, true, Key.Escape);
    }
}
