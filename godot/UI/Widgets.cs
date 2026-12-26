using Godot;
using System;
using System.Collections.Generic;
using static DragonRidge.FantasySkin;
using H = Godot.HorizontalAlignment;
using V = Godot.VerticalAlignment;

namespace DragonRidge;

public partial class Main
{
    private static readonly Color Cream = new("fff2d6"), Amber = new("f4d28c"), Mint = new("8be5c7"),
        Fog = new("bdceca"), Ink = new("07191e"), Coral = new("ffab8d"), Lilac = new("d9bdff");

    private static T Put<T>(Control owner, T child, float x, float y, float width, float height) where T : Control
    {
        child.Position = new(x, y);
        child.Size = new(width, height);
        child.MouseFilter = MouseFilterEnum.Ignore;
        owner.AddChild(child);
        return child;
    }

    private void ScrollableText(string name, string text, float x, float y, float width, float height, int size, bool follow)
    {
        var label = Put(_page, new RichTextLabel
        {
            Name = name,
            BbcodeEnabled = false,
            Text = text,
            FitContent = false,
            ClipContents = true,
            SelectionEnabled = true,
            ScrollActive = true,
            ScrollFollowing = follow,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        }, x, y, width, height);
        label.MouseFilter = MouseFilterEnum.Stop;
        label.AddThemeFontOverride("normal_font", _sans);
        label.AddThemeFontSizeOverride("normal_font_size", size);
        label.AddThemeColorOverride("default_color", Cream);
    }

    private static Control Surface(Control owner, float x, float y, float w, float h) =>
        Put(owner, new Control(), x, y, w, h);

    private static TextureRect Image(Control owner, Texture2D img, float x, float y, float w, float h) =>
        Put(owner, new TextureRect { Texture = img, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale }, x, y, w, h);

    // The viewport is rebuilt per page. Reuse immutable resources for the
    // lifetime of this scene instead of allocating a native resource per label.
    private readonly Dictionary<(int, Color, bool, bool), LabelSettings> _types = [];
    private readonly Dictionary<(float, float, bool), GradientTexture2D> _shades = [];
    private readonly Theme _regular = Buttons(false);
    private readonly Theme _primary = Buttons(true);

    private void Fade(float x, float y, float w, float h, float a, float b, bool across = false)
    {
        var key = (a,b,across);
        if (!_shades.TryGetValue(key, out var shade))
        {
            using var ramp = new Gradient { Colors = [new Color(new Color("04121e"), a), new Color(new Color("04121e"), b)] };
            shade = new GradientTexture2D
            {
                Width = across ? 256 : 1, Height = across ? 1 : 256,
                Gradient = ramp, FillTo = across ? Vector2.Right : Vector2.Down
            };
            _shades.Add(key,shade);
        }
        Image(_page, shade, x, y, w, h);
    }

    private ColorRect Rect(float x, float y, float width, float height, Color color) =>
        Put(_page, new ColorRect { Color = color }, x, y, width, height);

    private Theme? _regularCompact;
    private Theme? _primaryCompact;

    private static Theme CompactButtons(Theme source)
    {
        var compact = (Theme)source.Duplicate(false);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            using var box = (StyleBoxFlat)source.GetStylebox(state, "Button").Duplicate();
            bool pressed = state == "pressed";
            box.ContentMarginLeft = 8f;
            box.ContentMarginRight = 8f;
            box.ContentMarginTop = pressed ? 5f : 4f;
            box.ContentMarginBottom = pressed ? 3f : 4f;
            compact.SetStylebox(state, "Button", box);
        }
        return compact;
    }

    private Theme ButtonTheme(bool main, bool compact)
    {
        if (!compact) return main ? _primary : _regular;
        return main
            ? _primaryCompact ??= CompactButtons(_primary)
            : _regularCompact ??= CompactButtons(_regular);
    }

    private string Excerpt(string raw, int zhLimit, int zhKeep, float maxWidth, int fontSize)
    {
        string text = Localize(raw).Replace("\r\n", " ").Replace('\n', ' ').Trim();
        if (!English)
            return text.Length > zhLimit ? text[..zhKeep] + "…" : text;

        if (_sans.GetStringSize(text, H.Left, -1f, fontSize).X <= maxWidth)
            return text;

        const string ellipsis = "…";
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_sans.GetStringSize(text[..mid].TrimEnd() + ellipsis, H.Left, -1f, fontSize).X <= maxWidth)
                lo = mid;
            else
                hi = mid - 1;
        }

        int cut = lo;
        if (cut > 0 && cut < text.Length && text[cut] != ' ')
        {
            int space = text.LastIndexOf(' ', cut - 1);
            if (space > cut / 2) cut = space;
        }
        return text[..cut].TrimEnd() + ellipsis;
    }

    private const int MinFontSize = 12;
    private const float LabelLineSpacing = 5f;
    private const float FitTolerance = 0.5f;
    private const float ButtonMinPadX = 24f;
    private const float ButtonMinPadY = 8f;
    private const TextServer.LineBreakFlag WrapBreakFlags =
        TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;

    private readonly record struct TextFit(int Size, bool Wrap, bool Fits);

    private static bool FitsSingleLine(Font font, string text, H align, float w, float h, int fontSize)
    {
        Vector2 measured = font.GetStringSize(text, align, -1f, fontSize);
        return measured.X <= w + FitTolerance && measured.Y <= h + FitTolerance;
    }

    private static bool FitsWrapped(Font font, string text, H align, float w, float h, int fontSize, float lineSpacing)
    {
        Vector2 measured = font.GetMultilineStringSize(text, align, w, fontSize, -1, WrapBreakFlags);
        float lineHeight = font.GetHeight(fontSize);
        int lines = (int)MathF.Round(measured.Y / lineHeight);
        float totalHeight = measured.Y + (lines - 1) * lineSpacing;
        return measured.X <= w + FitTolerance && totalHeight <= h + FitTolerance;
    }

    private static (int Size, bool Fits) FitSingleLine(Font font, string text, H align, float w, float h, int maxSize, int minSize)
    {
        if (FitsSingleLine(font, text, align, w, h, maxSize)) return (maxSize, true);
        if (maxSize <= minSize || !FitsSingleLine(font, text, align, w, h, minSize)) return (minSize, false);
        int lo = minSize, hi = maxSize - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (FitsSingleLine(font, text, align, w, h, mid)) lo = mid;
            else hi = mid - 1;
        }
        return (lo, true);
    }

    private static (int Size, bool Fits) FitWrapped(Font font, string text, H align, float w, float h, int maxSize, int minSize, float lineSpacing)
    {
        if (FitsWrapped(font, text, align, w, h, maxSize, lineSpacing)) return (maxSize, true);
        if (maxSize <= minSize || !FitsWrapped(font, text, align, w, h, minSize, lineSpacing)) return (minSize, false);
        int lo = minSize, hi = maxSize - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (FitsWrapped(font, text, align, w, h, mid, lineSpacing)) lo = mid;
            else hi = mid - 1;
        }
        return (lo, true);
    }

    private static TextFit FitText(Font font, string text, H align, float w, float h, int maxSize, bool wrap, float lineSpacing)
    {
        int minSize = Math.Min(maxSize, MinFontSize);
        bool hasNewline = text.Contains('\n');

        if (wrap)
        {
            var (fitSize, fits) = FitWrapped(font, text, align, w, h, maxSize, minSize, lineSpacing);
            return new(fitSize, true, fits);
        }

        if (!hasNewline && FitsSingleLine(font, text, align, w, h, maxSize))
            return new(maxSize, false, true);

        if (hasNewline || text.Contains(' '))
        {
            var (wrapSize, wrapFits) = FitWrapped(font, text, align, w, h, maxSize, minSize, lineSpacing);
            if (hasNewline)
                return new(wrapSize, true, wrapFits);

            var (singleSize, singleFits) = FitSingleLine(font, text, align, w, h, maxSize, minSize);
            if (wrapFits && (!singleFits || wrapSize > singleSize))
                return new(wrapSize, true, true);
            if (singleFits)
                return new(singleSize, false, true);
            return new(minSize, true, false);
        }

        var (onlySize, onlyFits) = FitSingleLine(font, text, align, w, h, maxSize, minSize);
        return new(onlySize, false, onlyFits);
    }

    private static BaseButton? FindButtonAncestor(Control? node)
    {
        for (Node? cur = node; cur != null; cur = cur.GetParent())
            if (cur is BaseButton button) return button;
        return null;
    }

    private Label Type(string value, float x, float y, float w, float h, int size, Color color,
        H align = H.Left, bool heading = false, bool wrap = false, Control? parent = null, bool outline = false, bool literal = false)
    {
        string text = literal ? value : Localize(value);
        Font font = heading ? _serif : _sans;
        int fontSize = size;
        bool useWrap = wrap;
        bool needsTooltip = false;

        if (English && text.Length>0)
        {
            var fit = FitText(font, text, align, w, h, size, wrap, LabelLineSpacing);
            fontSize = fit.Size;
            useWrap = fit.Wrap;
            int minSize = Math.Min(size, MinFontSize);
            needsTooltip = !fit.Fits || (fontSize == minSize && fontSize < size);
            if (_smoke && !fit.Fits) _englishOverflows.Add($"{_view} | {text}");
        }

        var key = (fontSize, color, heading, outline);
        if (!_types.TryGetValue(key, out var settings))
        {
            settings = new LabelSettings
            {
                Font = font, FontSize = fontSize, FontColor = color,
                LineSpacing = LabelLineSpacing, ShadowColor = new Color(.01f, .04f, .07f, heading ? .8f : .54f),
                ShadowSize = heading ? 4 : 2, ShadowOffset = new Vector2(0, heading ? 2 : 1),
                OutlineSize = outline ? 8 : 0, OutlineColor = new Color("192435")
            };
            _types.Add(key, settings);
        }

        var label = new Label
        {
            Text = text, LabelSettings = settings, HorizontalAlignment = align,
            VerticalAlignment = wrap ? V.Top : V.Center,
            AutowrapMode = useWrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off
        };
        Put(parent ?? _page, label, x, y, w, h);

        if (needsTooltip)
        {
            if (FindButtonAncestor(parent) is { } ownerButton)
                ownerButton.TooltipText = string.IsNullOrEmpty(ownerButton.TooltipText)
                    ? text
                    : $"{ownerButton.TooltipText}\n{text}";
            else
            {
                label.TooltipText = text;
                label.MouseFilter = MouseFilterEnum.Pass;
            }
        }

        return label;
    }

    private Label Center(string value, float x, float y, float w, float h, int size, Color color, bool heading = false) =>
        Type(value, x, y, w, h, size, color, H.Center, heading);

    private void ArtDraw(Action<Control> draw)
    {
        var layer = Surface(_page, 0, 0, 1440, 810);
        layer.Draw += () => draw(layer);
    }

    private void Line(float x, float y, float w) =>
        Rect(x, y, w, 1, new Color(GoldLeaf, .5f));
    private void Divider(float x, float y, float w) =>
        ArtDraw(c => Rule(c, new(x, y), new(x + w, y), GoldLeaf));
    private void Emblem(float x, float y, float size) =>
        ArtDraw(c => Crest(c, new(x, y), size, Amber));

    private void Box(float x, float y, float w, float h, float alpha = .93f, bool strong = false)
    {
        using var style = Plate(strong);
        style.BgColor = new Color(new Color("0a2128"), alpha);
        var panel = Put(_page, new Panel(), x, y, w, h);
        panel.AddThemeStyleboxOverride("panel", style);
    }

    private void Corners(float x, float y, float w, float h, float length = 32)
    {
        ArtDraw(c =>
        {
            foreach (int sx in new[] { 1, -1 })
            foreach (int sy in new[] { 1, -1 })
            {
                Vector2 p = new(sx == 1 ? x : x + w, sy == 1 ? y : y + h);
                Vector2 a = Vector2.Right * sx, b = Vector2.Down * sy;
                c.DrawPolyline([p + a * length, p, p + b * length], GoldLeaf, 1.6f, true);
                c.DrawPolyline([p + a * 8, p + (a + b) * 8, p + b * 8], Amber, 1, true);
                c.DrawColoredPolygon([p + a * 12, p + a * 18 + b * 3, p + a * 22], Amber);
                c.DrawColoredPolygon([p + b * 12, p + b * 18 + a * 3, p + b * 22], Amber);
            }
        });
    }

    private Button Btn(string id, string title, float x, float y, float width, float height, Action onClick,
        bool main = false, int size = 21, bool enabled = true, params Key[] shortcuts)
    {
        string text = Localize(title);
        bool compact = English && text.Length>0 && (width <= 152f || height <= 48f);
        Theme theme = ButtonTheme(main, compact);
        int fontSize = size;
        bool useWrap = false;
        bool needsTooltip = false;

        if (English && text.Length>0)
        {
            Vector2 stylePad = theme.GetStylebox("normal", "Button").GetMinimumSize();
            float padX = compact ? stylePad.X + 2f : MathF.Max(ButtonMinPadX, stylePad.X + 8f);
            float padY = compact ? stylePad.Y : MathF.Max(ButtonMinPadY, stylePad.Y + 4f);
            float availW = MathF.Max(1f, width - padX);
            float availH = MathF.Max(1f, height - padY);
            var fit = FitText(_sans, text, H.Center, availW, availH, size, false, 2f);
            fontSize = fit.Size;
            useWrap = fit.Wrap;
            int minSize = Math.Min(size, MinFontSize);
            needsTooltip = !fit.Fits || (fontSize == minSize && fontSize < size);
            if (_smoke && !fit.Fits) _englishOverflows.Add($"{_view} | {text}");
        }

        var b = new Button
        {
            Name = id, Text = text, Disabled = !enabled, FocusMode = FocusModeEnum.None,
            AutowrapMode = useWrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off
        };
        b.Theme = theme;
        b.MouseDefaultCursorShape = CursorShape.PointingHand;
        b.AddThemeFontOverride("font", _sans);
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.AddThemeColorOverride("font_color", main ? Cream : IvoryWarm);
        b.AddThemeColorOverride("font_disabled_color", new Color("92a5a6"));
        if (needsTooltip) b.TooltipText = text;
        if (enabled) b.MouseEntered += () =>
        {
            if (!_locked && _view != "Listening" && b.IsVisibleInTree()) Play("sfx_ui_hover");
        };
        b.Pressed += () =>
        {
            if (_locked || b.Disabled || !b.IsVisibleInTree()) return;
            if (_view != "Listening")
            {
                Play("sfx_ui_confirm");
                if (id == "Cancel") Play("sfx_ui_cancel");
                if (id == "Back") Play("sfx_ui_menu_close");
            }
            try { onClick(); }
            catch (ScriptFault error) { ScriptProblem(error); }
        };
        Put(_page, b, x, y, width, height);
        b.MouseFilter = MouseFilterEnum.Stop;
        if (!enabled) b.MouseDefaultCursorShape = CursorShape.Arrow;
        _buttons.Add(id, b);
        foreach (var key in shortcuts) _keys.Add(key, b);
        return b;
    }

    private ColorRect Gauge(float x, float y, float w, float h, int value, int max, Color color)
    {
        Rect(x - 1, y - 1, w + 2, h + 2, new Color("53615c"));
        Rect(x, y, w, h, new Color("061419"));
        float fill = w * value / max;
        var bar = Rect(x, y, fill, h, color);
        var edge = Put(bar, new ColorRect { Color = new Color(Colors.White, .21f) }, 0, 0, 0, 2);
        edge.AnchorRight = 1;
        edge.OffsetRight = 0;
        return bar;
    }

    private void Inlay(string id, string label, float x, float y, float w, float h, string icon,
        string note, Action onClick, bool primary, bool enabled, Key key, string hot = "")
    {
        var b = Btn(id, "", x, y, w, h, onClick, primary, 20, enabled, key);
        var inner = Surface(b, 0, 0, w, h);
        if (!enabled) inner.Modulate = new Color(.71f, .76f, .77f, .85f);
        float left = English ? (icon == "" ? 8f : 57f) : (icon == "" ? 0f : 43f);
        float labelRight = English ? (hot != "" ? 30f : 8f) : 0f;
        float noteRight = English ? 8f : 0f;
        if (icon != "") inner.Draw += () => Sigils.Paint(inner, icon, new(35, h / 2), 16, primary ? Amber : GoldBright);
        Type(label, left, h / 2 - 34, w - left - labelRight, 37, 23, Cream, H.Center, true, false, inner);
        Type(note, left, h / 2 + 5, w - left - noteRight, 29, 16, primary ? Mint : Fog, H.Center, false, false, inner);
        if (hot != "") Type(hot, w - 26, 4, 22, 19, 13, GoldBright, H.Center, false, false, inner);
    }

    // Atlas regions follow each silhouette. The dragon spans a wider cell than the two flanking sprites.
    private static readonly Dictionary<string, Rect2[]> Atlases = new()
    {
        ["Patrol"] = [new(39,3,845,853), new(1061,455,633,399)],
        ["Voidling"] = [new(0,175,1254,884)],
        ["Allies"] = [new(11,13,462,476), new(521,5,496,486), new(1031,9,501,478), new(1,505,494,494), new(517,503,472,501), new(1021,506,466,499)],
        ["Fighters"] = [new(5,48,598,566), new(627,84,623,488), new(18,712,605,489), new(639,716,609,477)],
        ["Foes1"] = [new(23,64,465,412), new(491,51,491,432), new(1048,30,475,457), new(12,564,485,426), new(528,624,490,367), new(1028,527,498,473)],
        ["Foes2"] = [new(28,112,468,338), new(514,38,497,415), new(1057,114,448,322), new(52,570,439,423), new(496,553,486,438), new(1002,541,527,451)],
        ["Foes3"] = [new(5,82,506,393), new(530,7,477,480), new(1021,48,512,431), new(8,545,497,451), new(516,527,502,468), new(1033,532,502,478)],
        ["Foes4"] = [new(8,36,505,441), new(513,8,510,469), new(1052,41,475,437), new(5,517,504,470), new(524,521,497,463), new(1058,555,474,425)],
        ["Foes5"] = [new(30,18,471,454), new(509,45,506,427), new(1045,25,463,444), new(5,526,510,446), new(522,540,491,425), new(1028,539,508,430)],
        ["Foes6"] = [new(32,61,482,372), new(528,74,459,358), new(1016,46,502,389), new(17,495,408,492), new(431,487,622,485), new(1061,639,460,256)]
    };

    private bool ModIcon(string path,float x,float y,float size)
    {
        if (!_art.TryGetValue(path,out var texture)) return false;
        var icon=Image(_page,texture,x,y,size,size);
        icon.StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered;
        return true;
    }

    private bool GearIcon(Equipment gear,float x,float y,float size) =>
        ModIcon("weapons/"+Mods.IconKey(gear),x,y,size);

    private string MonsterArt(Monster foe) =>
        _art.ContainsKey("enemies/"+foe.Key) ? "enemies/"+foe.Key : foe.Atlas;

    private void Enemy(Control parent, Monster foe, float center, float feet, float width, float height) =>
        Fighter(parent, MonsterArt(foe), foe.Frame, center, feet, width, height);

    private TextureRect Fighter(Control parent, string atlas, int frame, float center, float feet, float width, float maxHeight)
    {
        if (atlas=="Fighters" && frame==0)
        {
            string hero=Hero.Level switch
            {
                >=16 => "npc/npc_rio_t4", >=11 => "npc/npc_rio_t3", >=6 => "npc/npc_rio_t2", _ => "npc/npc_rio"
            };
            if (_art.ContainsKey(hero)) atlas=hero;
        }
        bool individual=atlas.Contains('/');
        var sheet = individual ? _art[atlas] : ReadAsset<Texture2D>($"res://Art/{atlas}.png");
        var region = individual ? new Rect2(Vector2.Zero,sheet.GetSize()) : Atlases[atlas][frame];
        width = Math.Min(width, maxHeight * region.Size.X / region.Size.Y);
        float height = width * region.Size.Y / region.Size.X;
        var ground = Surface(parent, center, feet - 7, 1, 1);
        ground.Draw += () =>
        {
            ground.DrawSetTransform(Vector2.Zero, 0, new(1, .13f));
            for (int i = 1; i <= 6; i++)
                ground.DrawCircle(Vector2.Zero, width * (.27f + .038f * i), new Color(.02f, .05f, .08f, .14f));
        };
        var sprite = Image(parent, new AtlasTexture { Atlas = sheet, Region = region, FilterClip = true },
            center - width / 2, feet - height, width, height);
        sprite.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        if (atlas is "Foes3" or "Foes5" or "Allies") sprite.Material = _silhouette;
        return sprite;
    }
}
