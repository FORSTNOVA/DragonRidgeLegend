using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private static readonly Key[] ChoiceKeys = { Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6 };
    private static readonly Key[] ChoicePadKeys = { Key.Kp1, Key.Kp2, Key.Kp3, Key.Kp4, Key.Kp5, Key.Kp6 };

    private void StoryChoices()
    {
        var choices = _game.StoryChoices;
        var count = choices.Length;
        var twoCols = count > 3;
        var cols = twoCols ? 2 : 1;
        var rows = (count + cols - 1) / cols;

        const float panelX = 68f;
        const float panelW = 1304f;
        const float bottomY = 485f;
        const float btnH = 92f;
        const float gapX = 16f;
        const float gapY = 12f;

        var contentH = rows * btnH + (rows - 1) * gapY;
        var panelH = 70f + contentH;
        var panelY = bottomY - panelH;

        Box(panelX, panelY, panelW, panelH, .82f);
        Type("做出抉择", panelX + 20, panelY + 10, 420, 34, 22, Amber, H.Left, true);
        Type("按数字键或点击选择", panelX + 680, panelY + 14, 604, 28, 16, Fog, H.Right);
        Line(panelX + 20, panelY + 48, panelW - 40);

        var innerX = panelX + 16f;
        var innerW = panelW - 32f;
        var startY = panelY + 56f;
        var btnW = twoCols ? (innerW - gapX) / 2f : innerW;

        for (var i = 0; i < count; i++)
        {
            var option = choices[i];
            var index = i;
            var col = twoCols ? i % 2 : 0;
            var row = twoCols ? i / 2 : i;
            var x = innerX + col * (btnW + gapX);
            var y = startY + row * (btnH + gapY);

            var btn = Btn(
                "Route" + i,
                "",
                x,
                y,
                btnW,
                btnH,
                () => Advance(() => _game.PickStoryChoice(index)),
                false,
                19,
                option.Enabled,
                ChoiceKeys[i],
                ChoicePadKeys[i]);

            var rightW = option.Enabled ? 30f : 132f;
            var num = Type($"{i + 1}", 14, 8, 40, btnH - 16, 20, option.Enabled ? Amber : Fog, H.Center, true, false, btn);
            num.MouseFilter = Control.MouseFilterEnum.Ignore;

            var text = Type(
                option.Text,
                62,
                8,
                btnW - 62f - rightW - 14f,
                btnH - 16,
                twoCols ? 18 : 20,
                option.Enabled ? Cream : Fog,
                H.Left,
                false,
                true,
                btn);
            text.VerticalAlignment = VerticalAlignment.Center;
            text.MouseFilter = Control.MouseFilterEnum.Ignore;

            var mark = option.Enabled
                ? Type("›", btnW - 40, 8, 26, btnH - 16, 24, Amber, H.Right, true, false, btn)
                : Type("条件未满", btnW - 144, 8, 130, btnH - 16, 15, Fog, H.Right, false, true, btn);
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.MouseFilter = Control.MouseFilterEnum.Ignore;
        }
    }

    private void StoryShelf(int page = 0)
    {
        const int pageSize = 6;
        var stories = _game.ManualStories;
        var total = (stories.Length + pageSize - 1) / pageSize;
        var start = page * pageSize;
        var end = System.Math.Min(start + pageSize,stories.Length);

        Modal("StoryShelf", 1100, 684);

        Type("模组故事", 216, 94, 460, 48, 32, Amber, H.Left, true);
        Type($"共 {stories.Length} 篇    /    第 {page + 1} 页，共 {total} 页", 690, 102, 534, 38, 18, Fog, H.Right);
        Type("可随时开启的模组故事", 216, 146, 800, 30, 17, Fog);
        Line(216, 184, 1008);

        for (var i = start; i < end; i++)
        {
            var story = stories[i];
            var id = story.Id;
            var row = i - start;
            var y = 200f + row * 72f;

            var btn = Btn(
                "Book" + row,
                "",
                216,
                y,
                1008,
                62,
                () => Advance(() => _game.StartStory(id)),
                false,
                19,
                story.Enabled, ChoiceKeys[row], ChoicePadKeys[row]);

            var indexLabel = Type($"{i + 1:00}", 18, 4, 44, 54, 16, story.Enabled ? Amber : Fog, H.Center, false, false, btn);
            indexLabel.MouseFilter = Control.MouseFilterEnum.Ignore;

            var titleLabel = Type(story.Title, 72, 4, 500, 54, 19, story.Enabled ? Cream : Fog, H.Left, false, true, btn);
            titleLabel.VerticalAlignment = VerticalAlignment.Center;
            titleLabel.MouseFilter = Control.MouseFilterEnum.Ignore;

            var repeatLabel = Type(
                story.Repeat ? "可重复" : "限一次",
                584,
                4,
                136,
                54,
                16,
                story.Repeat ? Mint : Fog,
                H.Center,
                false,
                false,
                btn);
            repeatLabel.MouseFilter = Control.MouseFilterEnum.Ignore;

            var stateText = story.Enabled
                ? (story.Completed ? "已完成" : "可开启")
                : (story.Completed && !story.Repeat ? "已完成" : "条件未满");
            var stateLabel = Type(
                stateText,
                732,
                4,
                220,
                54,
                16,
                story.Enabled ? Mint : Fog,
                H.Right,
                false,
                false,
                btn);
            stateLabel.MouseFilter = Control.MouseFilterEnum.Ignore;

            if (story.Enabled)
            {
                var arrowLabel = Type("›", 960, 4, 30, 54, 24, Amber, H.Right, true, false, btn);
                arrowLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
            }
        }

        Line(216, 640, 1008);
        Btn("PrevShelf", "上一页", 216, 656, 230, 56, () => StoryShelf(page - 1), false, 19, page > 0, Key.Left);
        Btn("Back", "回到手记", 580, 656, 280, 56, Journal, true, 19, true, Key.Escape);
        Btn("NextShelf", "下一页", 994, 656, 230, 56, () => StoryShelf(page + 1), false, 19, page + 1 < total, Key.Right);
    }
}
