using System;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Glossary(Action back, int group = 0, string query = "", int index = 0)
    {
        Refresh("Glossary", "Home", .80f, .95f, .45f);

        string[] groups = GlossaryIndex.Groups;
        GlossaryEntry[] items = _glossary.Find(group, query);

        const int perPage = 7;
        int total = items.Length;
        int page = total == 0 ? 0 : index / perPage;
        int pages = total == 0 ? 1 : (total + perPage - 1) / perPage;
        int start = page * perPage;
        int end = start + perPage < total ? start + perPage : total;

        // 顶部标题与结果统计
        Type("冒险词典", 48, 20, 260, 48, 36, Cream, H.Left, true);
        string status = total == 0
            ? $"{groups[group]}  ·  共 0 条"
            : $"{groups[group]}  ·  共 {total} 条  ·  第 {page + 1} / {pages} 页";
        Type(status, 50, 70, 540, 26, 17, Amber);

        // 顶栏搜索框与提交/清空按钮
        StyleBoxFlat inputNormal = new()
        {
            BgColor = new Color(Ink, .92f),
            BorderColor = new Color(Amber, .55f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        StyleBoxFlat inputFocus = (StyleBoxFlat)inputNormal.Duplicate();
        inputFocus.BorderColor = Amber;
        inputFocus.BorderWidthLeft = 2;
        inputFocus.BorderWidthTop = 2;
        inputFocus.BorderWidthRight = 2;
        inputFocus.BorderWidthBottom = 2;

        ColorRect searchHost = Rect(620, 26, 532, 48, new Color(Ink, 0f));
        LineEdit input = Put(searchHost, new LineEdit
        {
            Name = "Query",
            Text = query,
            PlaceholderText = Localize("搜索键名或中英文词条"),
            CaretBlink = true,
        }, 0, 0, 532, 48);
        input.MouseFilter = Control.MouseFilterEnum.Stop;
        input.AddThemeFontOverride("font", _sans);
        input.AddThemeFontSizeOverride("font_size", 19);
        input.AddThemeColorOverride("font_color", Cream);
        input.AddThemeColorOverride("font_placeholder_color", new Color(Fog, .65f));
        input.AddThemeColorOverride("caret_color", Amber);
        input.AddThemeColorOverride("selection_color", new Color(Amber, .32f));
        input.AddThemeStyleboxOverride("normal", inputNormal);
        input.AddThemeStyleboxOverride("focus", inputFocus);
        input.TextSubmitted += text => Glossary(back, group, text, 0);

        Btn("Find", "搜索", 1164, 26, 108, 48, () => Glossary(back, group, input.Text, 0), true, 19);
        Btn("Clear", "清空", 1284, 26, 108, 48, () => Glossary(back, group, "", 0), false, 19);

        Line(48, 102, 1344);

        // 8 个分类短按钮
        for (int i = 0; i < groups.Length; i++)
        {
            int g = i;
            float gx = 48 + i * 169;
            Btn($"Group{i}", groups[i], gx, 114, 159, 42, () => Glossary(back, g, query, 0), i == group, 18);
        }

        // 中部左栏 词条列表
        Box(48, 170, 532, 528, .91f, true);
        Corners(56, 178, 516, 512, 20);

        if (total == 0)
        {
            Center("没有找到匹配的词条", 66, 372, 496, 36, 22, Amber, true);
            string emptyHint = string.IsNullOrWhiteSpace(query)
                ? "当前分类暂无可显示的词条"
                : "请尝试调整关键词或切换分类";
            Center(emptyHint, 66, 418, 496, 32, 17, Fog);
        }
        else
        {
            const float rowStep = 68;
            for (int i = start; i < end; i++)
            {
                int row = i - start;
                int itemIndex = i;
                GlossaryEntry entry = items[i];
                bool isSelected = i == index;
                float ry = 192 + row * rowStep;

                if (isSelected)
                    Rect(58, ry + 6, 4, 48, Amber);

                string name=English && entry.English is string translation ? translation : entry.Chinese;
                string summary = entry.Changed
                    ? $"{entry.Section} · 模组 · {SummarizeGlossary(name, English ? 30 : 14)}"
                    : $"{entry.Section} · {SummarizeGlossary(name, English ? 34 : 18)}";

                Button rowBtn = Btn($"Row{row}", summary, 66, ry, 496, 60,
                    () => Glossary(back, group, query, itemIndex), isSelected, 18);
                rowBtn.Alignment = H.Left;
                rowBtn.ClipText = true;
                rowBtn.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            }
        }

        // 中部右栏 词条详情
        Box(596, 170, 796, 528, .91f, true);
        Corners(604, 178, 780, 512, 20);

        if (total == 0)
        {
            Center("暂无词条详情", 620, 372, 748, 36, 24, Amber, true);
            Center("清空搜索词或选择其他分类即可重新浏览词典内容", 620, 418, 748, 32, 17, Fog);
        }
        else
        {
            GlossaryEntry current = items[index];

            ColorRect detailHost = Rect(620, 192, 748, 484, new Color(Ink, 0f));
            ScrollContainer scroll = Put(detailHost, new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                FollowFocus = true,
            }, 0, 0, 748, 484);
            scroll.MouseFilter = Control.MouseFilterEnum.Stop;

            MarginContainer margin = new()
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            margin.AddThemeConstantOverride("margin_left", 4);
            margin.AddThemeConstantOverride("margin_right", 14);
            margin.AddThemeConstantOverride("margin_top", 4);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            scroll.AddChild(margin);

            VBoxContainer content = new()
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            content.AddThemeConstantOverride("separation", 10);
            margin.AddChild(content);

            string badge = current.Changed ? $"{current.Section}  ·  模组词条" : $"{current.Section}  ·  原版词条";
            AddGlossaryLabel(content, Localize(badge), 22, current.Changed ? Mint : Amber, true, TextServer.AutowrapMode.WordSmart);
            AddGlossaryRule(content);

            AddGlossaryLabel(content, Localize("词条键名"), 15, Fog, false, TextServer.AutowrapMode.WordSmart);
            AddGlossaryLabel(content, current.Key, 17, Lilac, false, TextServer.AutowrapMode.Arbitrary);
            AddGlossaryRule(content);

            AddGlossaryLabel(content, Localize("中文原文"), 15, Fog, false, TextServer.AutowrapMode.WordSmart);
            AddGlossaryLabel(content, current.Chinese, 20, Cream, false, TextServer.AutowrapMode.WordSmart);

            if (current.English is { Length: > 0 } english)
            {
                AddGlossaryRule(content);
                AddGlossaryLabel(content, Localize("英文对照"), 15, Fog, false, TextServer.AutowrapMode.WordSmart);
                AddGlossaryLabel(content, english, 19, Fog, false, TextServer.AutowrapMode.WordSmart);
            }
        }

        // 页脚翻页与返回
        Line(48, 710, 1344);
        Btn("Prev", "上一页", 48, 724, 180, 54,
            () => Glossary(back, group, query, (page - 1) * perPage), false, 19, page > 0, Key.Pageup);
        Type(total == 0 ? "共 0 页" : $"第 {page + 1} / {pages} 页", 244, 734, 180, 34, 18, Amber, H.Center);
        Btn("Next", "下一页", 440, 724, 180, 54,
            () => Glossary(back, group, query, (page + 1) * perPage), false, 19, page + 1 < pages, Key.Pagedown);
        Type("翻页键切换页码  ·  回车提交搜索  ·  Esc 返回", 648, 736, 516, 30, 16, Fog, H.Center);
        Btn("Back", "返回", 1188, 724, 204, 54, back, true, 20, true, Key.Escape);
    }

    private void AddGlossaryLabel(VBoxContainer parent, string text, int size, Color color,
        bool heading, TextServer.AutowrapMode wrap)
    {
        Label label = new()
        {
            Text = text,
            AutowrapMode = wrap,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            LabelSettings = new LabelSettings
            {
                Font = heading ? _serif : _sans,
                FontSize = size,
                FontColor = color,
            },
        };
        parent.AddChild(label);
    }

    private static void AddGlossaryRule(VBoxContainer parent)
    {
        ColorRect rule = new()
        {
            Color = new Color(Amber, .28f),
            CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(rule);
    }

    private static string SummarizeGlossary(string text, int maxChars)
    {
        string single = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
        if (single.Length <= maxChars) return single;
        int end = char.IsHighSurrogate(single[maxChars-1]) ? maxChars-1 : maxChars;
        return single[..end] + "…";
    }
}
