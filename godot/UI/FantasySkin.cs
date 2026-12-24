using Godot;

namespace DragonRidge;

/// <summary>
/// Hardcover gold-foil Western fantasy UI skin and procedural ornament helpers
/// for 1440x810 2D RPG screens (Title, Village Schedule, Forest Battle).
/// </summary>
public static class FantasySkin
{
    // Calm ink blue-green, antique gold leaf, warm ivory, and turquoise palette.
    public static readonly Color InkDeep = new(0.055f, 0.110f, 0.129f, 0.94f);
    public static readonly Color InkPanel = new(0.071f, 0.145f, 0.169f, 0.88f);
    public static readonly Color InkAccent = new(0.086f, 0.184f, 0.208f, 0.94f);
    public static readonly Color GoldLeaf = new(0.792f, 0.651f, 0.388f, 1.0f);
    public static readonly Color GoldBright = new(0.914f, 0.804f, 0.549f, 1.0f);
    public static readonly Color GoldMuted = new(0.545f, 0.459f, 0.306f, 1.0f);
    public static readonly Color IvoryWarm = new(0.953f, 0.918f, 0.835f, 1.0f);
    public static readonly Color IvoryDim = new(0.745f, 0.714f, 0.639f, 1.0f);
    public static readonly Color Turquoise = new(0.243f, 0.553f, 0.545f, 1.0f);
    public static readonly Color TurquoiseDeep = new(0.102f, 0.255f, 0.278f, 0.96f);

    /// <summary>
    /// Creates a chamfered bookplate-style panel StyleBoxFlat for standard or accented surfaces.
    /// </summary>
    public static StyleBoxFlat Plate(bool accent = false)
    {
        var box = new StyleBoxFlat
        {
            BgColor = accent ? InkAccent : InkPanel,
            BorderColor = accent ? GoldBright : WithAlpha(GoldLeaf, 0.74f),
            CornerDetail = 1,
            AntiAliasing = true,
            AntiAliasingSize = 0.75f,
            ShadowColor = new Color(0.015f, 0.035f, 0.045f, accent ? 0.52f : 0.42f),
            ShadowSize = accent ? 8 : 6,
            ShadowOffset = new Vector2(0.0f, 3.0f),
            ContentMarginLeft = accent ? 24.0f : 20.0f,
            ContentMarginRight = accent ? 24.0f : 20.0f,
            ContentMarginTop = accent ? 18.0f : 16.0f,
            ContentMarginBottom = accent ? 18.0f : 16.0f
        };

        box.SetCornerRadiusAll(3);
        box.SetBorderWidthAll(accent ? 2 : 1);
        if (accent)
        {
            box.BorderWidthTop = 3;
        }

        return box;
    }

    /// <summary>
    /// Applies hardcover gold-foil button styles, typography colors, and pointing-hand cursor.
    /// </summary>
    public static void Dress(Button b, bool primary)
    {
        b.Flat = false;
        b.MouseDefaultCursorShape = Control.CursorShape.PointingHand;

        if (primary)
        {
            b.AddThemeStyleboxOverride("normal", MakeButtonBox(
                bg: TurquoiseDeep,
                border: GoldLeaf,
                borderWidth: 2,
                padX: 24.0f,
                padTop: 11.0f,
                padBottom: 11.0f,
                shadowSize: 4));

            b.AddThemeStyleboxOverride("hover", MakeButtonBox(
                bg: new Color(0.133f, 0.329f, 0.353f, 0.98f),
                border: GoldBright,
                borderWidth: 2,
                padX: 24.0f,
                padTop: 11.0f,
                padBottom: 11.0f,
                shadowSize: 5));

            b.AddThemeStyleboxOverride("pressed", MakeButtonBox(
                bg: new Color(0.067f, 0.173f, 0.192f, 0.98f),
                border: GoldMuted,
                borderWidth: 2,
                padX: 24.0f,
                padTop: 12.0f,
                padBottom: 10.0f,
                shadowSize: 1));

            b.AddThemeStyleboxOverride("disabled", MakeButtonBox(
                bg: new Color(0.094f, 0.145f, 0.161f, 0.64f),
                border: WithAlpha(GoldMuted, 0.42f),
                borderWidth: 1,
                padX: 24.0f,
                padTop: 11.0f,
                padBottom: 11.0f,
                shadowSize: 0));

            b.AddThemeStyleboxOverride("focus", MakeFocusBox(GoldBright));

            b.AddThemeColorOverride("font_color", IvoryWarm);
            b.AddThemeColorOverride("font_hover_color", new Color(1.0f, 0.976f, 0.914f, 1.0f));
            b.AddThemeColorOverride("font_pressed_color", GoldBright);
            b.AddThemeColorOverride("font_hover_pressed_color", GoldBright);
            b.AddThemeColorOverride("font_focus_color", IvoryWarm);
            b.AddThemeColorOverride("font_disabled_color", WithAlpha(IvoryDim, 0.55f));
        }
        else
        {
            b.AddThemeStyleboxOverride("normal", MakeButtonBox(
                bg: new Color(0.059f, 0.118f, 0.137f, 0.84f),
                border: WithAlpha(GoldLeaf, 0.65f),
                borderWidth: 1,
                padX: 20.0f,
                padTop: 10.0f,
                padBottom: 10.0f,
                shadowSize: 2));

            b.AddThemeStyleboxOverride("hover", MakeButtonBox(
                bg: new Color(0.090f, 0.188f, 0.216f, 0.92f),
                border: WithAlpha(GoldBright, 0.90f),
                borderWidth: 1,
                padX: 20.0f,
                padTop: 10.0f,
                padBottom: 10.0f,
                shadowSize: 3));

            b.AddThemeStyleboxOverride("pressed", MakeButtonBox(
                bg: new Color(0.043f, 0.086f, 0.102f, 0.96f),
                border: WithAlpha(Turquoise, 0.88f),
                borderWidth: 1,
                padX: 20.0f,
                padTop: 11.0f,
                padBottom: 9.0f,
                shadowSize: 0));

            b.AddThemeStyleboxOverride("disabled", MakeButtonBox(
                bg: new Color(0.055f, 0.094f, 0.110f, 0.48f),
                border: WithAlpha(GoldMuted, 0.30f),
                borderWidth: 1,
                padX: 20.0f,
                padTop: 10.0f,
                padBottom: 10.0f,
                shadowSize: 0));

            b.AddThemeStyleboxOverride("focus", MakeFocusBox(WithAlpha(Turquoise, 0.92f)));

            b.AddThemeColorOverride("font_color", IvoryDim);
            b.AddThemeColorOverride("font_hover_color", IvoryWarm);
            b.AddThemeColorOverride("font_pressed_color", new Color(0.796f, 0.882f, 0.855f, 1.0f));
            b.AddThemeColorOverride("font_hover_pressed_color", new Color(0.796f, 0.882f, 0.855f, 1.0f));
            b.AddThemeColorOverride("font_focus_color", IvoryWarm);
            b.AddThemeColorOverride("font_disabled_color", WithAlpha(IvoryDim, 0.45f));
        }
    }

    /// <summary>
    /// Draws a symmetrical gold-foil double-hairline divider with a central diamond starburst
    /// and flanking diamond accents. Works at any orientation.
    /// </summary>
    public static void Rule(CanvasItem c, Vector2 from, Vector2 to, Color ink)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        Vector2 dir = delta / length;
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 mid = (from + to) * 0.5f;

        float centerGap = Mathf.Min(length * 0.16f, 18.0f);
        float wingSpan = length * 0.5f - centerGap;
        Color fineInk = WithAlpha(ink, 0.42f);
        Color accentInk = WithAlpha(ink, 0.78f);

        if (wingSpan > 2.0f)
        {
            float capInset = Mathf.Min(3.0f, wingSpan * 0.25f);
            Vector2 leftOuter = from + dir * capInset;
            Vector2 leftInner = mid - dir * centerGap;
            Vector2 rightInner = mid + dir * centerGap;
            Vector2 rightOuter = to - dir * capInset;

            // Main rule lines
            c.DrawLine(leftOuter, leftInner, ink, 1.25f, true);
            c.DrawLine(rightInner, rightOuter, ink, 1.25f, true);

            // Symmetrical double-hairline echoes along the inner portion of each wing
            if (wingSpan >= 20.0f)
            {
                float echoInset = wingSpan * 0.24f;
                Vector2 offset = perp * 2.6f;

                Vector2 lEchoA = leftOuter + dir * echoInset;
                Vector2 lEchoB = leftInner - dir * 3.0f;
                Vector2 rEchoA = rightInner + dir * 3.0f;
                Vector2 rEchoB = rightOuter - dir * echoInset;

                c.DrawLine(lEchoA + offset, lEchoB + offset, fineInk, 0.85f, true);
                c.DrawLine(lEchoA - offset, lEchoB - offset, fineInk, 0.85f, true);
                c.DrawLine(rEchoA + offset, rEchoB + offset, fineInk, 0.85f, true);
                c.DrawLine(rEchoA - offset, rEchoB - offset, fineInk, 0.85f, true);
            }

            // End-cap diamond finials
            DrawDiamond(c, from + dir * 2.0f, dir, perp, 2.2f, 1.6f, accentInk);
            DrawDiamond(c, to - dir * 2.0f, dir, perp, 2.2f, 1.6f, accentInk);

            // Flanking dot-diamonds outside the central motif
            if (wingSpan >= 26.0f)
            {
                float dotDist = centerGap + 6.5f;
                DrawDiamond(c, mid - dir * dotDist, dir, perp, 2.1f, 2.1f, accentInk);
                DrawDiamond(c, mid + dir * dotDist, dir, perp, 2.1f, 2.1f, accentInk);
            }
        }

        // Central diamond lozenge and axial starburst ticks
        float dl = Mathf.Min(centerGap * 0.62f, 9.5f);
        float dw = dl * 0.56f;

        Vector2[] outerDiamond =
        {
            mid - dir * dl,
            mid - perp * dw,
            mid + dir * dl,
            mid + perp * dw,
            mid - dir * dl
        };
        c.DrawPolyline(outerDiamond, ink, 1.2f, true);
        DrawDiamond(c, mid, dir, perp, dl * 0.46f, dw * 0.46f, ink);

        float tick = Mathf.Min(dl * 0.34f, 3.2f);
        c.DrawLine(mid - perp * (dw + 1.0f), mid - perp * (dw + 1.0f + tick), accentInk, 1.0f, true);
        c.DrawLine(mid + perp * (dw + 1.0f), mid + perp * (dw + 1.0f + tick), accentInk, 1.0f, true);
    }

    /// <summary>
    /// Draws a symmetrical procedural Dragon Ridge crest (central sword, outspread dragon wings,
    /// crowning north star, and double partial arcs) fitting cleanly within size x size.
    /// </summary>
    public static void Crest(CanvasItem c, Vector2 center, float size, Color ink)
    {
        float r = size * 0.5f;
        float wMain = Mathf.Clamp(size * 0.015f, 1.0f, 2.8f);
        float wFine = Mathf.Clamp(size * 0.009f, 0.8f, 1.7f);

        Color fillSoft = WithAlpha(ink, 0.16f);
        Color fillBlade = WithAlpha(ink, 0.24f);
        Color inkMid = WithAlpha(ink, 0.72f);
        Color inkFine = WithAlpha(ink, 0.48f);

        // 1. Partial double circular arcs (open at top for the North Star and bottom for the blade tip)
        const int arcSteps = 28;
        float outerR = r * 0.82f;
        float innerR = r * 0.74f;
        float lowerR = r * 0.56f;

        // Right and left outer arcs
        c.DrawArc(center, outerR, Mathf.DegToRad(-58.0f), Mathf.DegToRad(62.0f), arcSteps, inkMid, wMain * 0.9f, true);
        c.DrawArc(center, outerR, Mathf.DegToRad(118.0f), Mathf.DegToRad(238.0f), arcSteps, inkMid, wMain * 0.9f, true);

        // Right and left inner double-hairline arcs
        c.DrawArc(center, innerR, Mathf.DegToRad(-50.0f), Mathf.DegToRad(54.0f), arcSteps, inkFine, wFine, true);
        c.DrawArc(center, innerR, Mathf.DegToRad(126.0f), Mathf.DegToRad(230.0f), arcSteps, inkFine, wFine, true);

        // Lower framing arcs flanking the sword blade
        c.DrawArc(center, lowerR, Mathf.DegToRad(36.0f), Mathf.DegToRad(74.0f), 14, inkFine, wFine, true);
        c.DrawArc(center, lowerR, Mathf.DegToRad(106.0f), Mathf.DegToRad(144.0f), 14, inkFine, wFine, true);

        // Symmetrical diamond pips terminating the outer arcs
        DrawArcEndPip(c, center, outerR, -58.0f, r * 0.032f, ink);
        DrawArcEndPip(c, center, outerR, 62.0f, r * 0.032f, ink);
        DrawArcEndPip(c, center, outerR, 118.0f, r * 0.032f, ink);
        DrawArcEndPip(c, center, outerR, 238.0f, r * 0.032f, ink);

        // 2. Outspread dragon wings (exact bilateral mirror)
        Vector2[] rightWing =
        {
            new(0.10f, 0.06f),
            new(0.44f, -0.34f),
            new(0.48f, -0.44f),
            new(0.52f, -0.32f),
            new(0.96f, -0.18f),
            new(0.76f, -0.02f),
            new(0.84f, 0.14f),
            new(0.62f, 0.14f),
            new(0.64f, 0.34f),
            new(0.42f, 0.28f),
            new(0.38f, 0.46f),
            new(0.14f, 0.26f)
        };

        DrawMirroredWing(c, center, r, rightWing, fillSoft, ink, inkMid, wMain, wFine);

        // 3. Central ceremonial longsword (strictly symmetrical around center.X)
        Vector2[] blade =
        {
            P(center, r, -0.064f, -0.10f),
            P(center, r, 0.064f, -0.10f),
            P(center, r, 0.042f, 0.72f),
            P(center, r, 0.0f, 0.95f),
            P(center, r, -0.042f, 0.72f)
        };
        c.DrawColoredPolygon(blade, fillBlade);
        c.DrawPolyline(CloseLoop(blade), ink, wMain, true);

        // Central fuller ridge and fine bevel highlight
        c.DrawLine(P(center, r, 0.0f, -0.08f), P(center, r, 0.0f, 0.87f), ink, wFine, true);
        DrawMirroredLine(c, center, r, new Vector2(0.032f, -0.06f), new Vector2(0.020f, 0.66f), inkFine, wFine * 0.85f);

        // Flared Gothic crossguard
        Vector2[] guard =
        {
            P(center, r, -0.26f, -0.19f),
            P(center, r, -0.08f, -0.165f),
            P(center, r, 0.0f, -0.20f),
            P(center, r, 0.08f, -0.165f),
            P(center, r, 0.26f, -0.19f),
            P(center, r, 0.12f, -0.115f),
            P(center, r, 0.0f, -0.08f),
            P(center, r, -0.12f, -0.115f)
        };
        c.DrawColoredPolygon(guard, fillBlade);
        c.DrawPolyline(CloseLoop(guard), ink, wMain, true);

        // Crossguard center diamond boss
        DrawAxisDiamond(c, P(center, r, 0.0f, -0.14f), r * 0.045f, r * 0.045f, ink);

        // Sword grip with subtle gold-wire wrap ticks
        Vector2[] grip =
        {
            P(center, r, -0.032f, -0.35f),
            P(center, r, 0.032f, -0.35f),
            P(center, r, 0.026f, -0.18f),
            P(center, r, -0.026f, -0.18f)
        };
        c.DrawColoredPolygon(grip, fillSoft);
        c.DrawPolyline(CloseLoop(grip), ink, wFine, true);
        c.DrawLine(P(center, r, -0.030f, -0.30f), P(center, r, 0.030f, -0.30f), inkMid, wFine, true);
        c.DrawLine(P(center, r, -0.028f, -0.24f), P(center, r, 0.028f, -0.24f), inkMid, wFine, true);

        // Faceted diamond pommel
        Vector2 pommelCenter = P(center, r, 0.0f, -0.415f);
        DrawAxisDiamond(c, pommelCenter, r * 0.062f, r * 0.068f, fillBlade);
        Vector2[] pommelOutline =
        {
            P(center, r, 0.0f, -0.483f),
            P(center, r, 0.062f, -0.415f),
            P(center, r, 0.0f, -0.347f),
            P(center, r, -0.062f, -0.415f),
            P(center, r, 0.0f, -0.483f)
        };
        c.DrawPolyline(pommelOutline, ink, wMain * 0.9f, true);

        // 4. Crowning North Star (8-ray heraldic star with flanking starlets)
        const float starY = -0.74f;
        Vector2 starCenter = P(center, r, 0.0f, starY);

        // Diagonal secondary rays
        const float diag = 0.095f;
        DrawMirroredLine(c, center, r, new Vector2(0.0f, starY), new Vector2(diag, starY - diag), inkMid, wFine);
        DrawMirroredLine(c, center, r, new Vector2(0.0f, starY), new Vector2(diag, starY + diag), inkMid, wFine);

        // Primary 4-point concave diamond star
        Vector2[] northStar =
        {
            P(center, r, 0.0f, starY - 0.22f),
            P(center, r, 0.034f, starY - 0.034f),
            P(center, r, 0.175f, starY),
            P(center, r, 0.034f, starY + 0.034f),
            P(center, r, 0.0f, starY + 0.19f),
            P(center, r, -0.034f, starY + 0.034f),
            P(center, r, -0.175f, starY),
            P(center, r, -0.034f, starY - 0.034f)
        };
        c.DrawColoredPolygon(northStar, ink);

        // Tiny flanking diamond starlets bridging the North Star and outer arc tips
        DrawAxisDiamond(c, P(center, r, -0.31f, starY + 0.02f), r * 0.026f, r * 0.026f, inkMid);
        DrawAxisDiamond(c, P(center, r, 0.31f, starY + 0.02f), r * 0.026f, r * 0.026f, inkMid);
        DrawAxisDiamond(c, starCenter, r * 0.020f, r * 0.020f, IvoryWarm);
    }

    private static StyleBoxFlat MakeButtonBox(
        Color bg,
        Color border,
        int borderWidth,
        float padX,
        float padTop,
        float padBottom,
        int shadowSize)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            CornerDetail = 1,
            AntiAliasing = true,
            AntiAliasingSize = 0.75f,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padTop,
            ContentMarginBottom = padBottom,
            ShadowColor = new Color(0.015f, 0.035f, 0.045f, shadowSize > 0 ? 0.38f : 0.0f),
            ShadowSize = shadowSize,
            ShadowOffset = new Vector2(0.0f, shadowSize > 0 ? 2.0f : 0.0f)
        };
        box.SetCornerRadiusAll(2);
        box.SetBorderWidthAll(borderWidth);
        return box;
    }

    private static StyleBoxFlat MakeFocusBox(Color border)
    {
        var box = new StyleBoxFlat
        {
            DrawCenter = false,
            BorderColor = border,
            CornerDetail = 1,
            AntiAliasing = true,
            AntiAliasingSize = 0.75f
        };
        box.SetCornerRadiusAll(3);
        box.SetBorderWidthAll(1);
        box.SetExpandMarginAll(3.0f);
        return box;
    }

    private static void DrawMirroredWing(
        CanvasItem c,
        Vector2 center,
        float r,
        Vector2[] rightLocal,
        Color fill,
        Color outline,
        Color ribColor,
        float wMain,
        float wFine)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var pts = new Vector2[rightLocal.Length];
            for (int i = 0; i < rightLocal.Length; i++)
            {
                pts[i] = new Vector2(center.X + rightLocal[i].X * r * side, center.Y + rightLocal[i].Y * r);
            }

            c.DrawColoredPolygon(pts, fill);
            c.DrawPolyline(CloseLoop(pts), outline, wMain, true);

            // Wing joint and radiating bone ribs
            Vector2 joint = new(center.X + 0.46f * r * side, center.Y - 0.30f * r);
            c.DrawLine(joint, new Vector2(center.X + 0.84f * r * side, center.Y + 0.14f * r), ribColor, wFine, true);
            c.DrawLine(joint, new Vector2(center.X + 0.64f * r * side, center.Y + 0.34f * r), ribColor, wFine, true);
            c.DrawLine(joint, new Vector2(center.X + 0.38f * r * side, center.Y + 0.46f * r), ribColor, wFine, true);

            // Fine double-line inner leading bone
            c.DrawLine(
                new Vector2(center.X + 0.17f * r * side, center.Y + 0.04f * r),
                new Vector2(center.X + 0.45f * r * side, center.Y - 0.25f * r),
                ribColor,
                wFine * 0.9f,
                true);
        }
    }

    private static void DrawMirroredLine(
        CanvasItem c,
        Vector2 center,
        float r,
        Vector2 aLocal,
        Vector2 bLocal,
        Color color,
        float width)
    {
        c.DrawLine(
            new Vector2(center.X + aLocal.X * r, center.Y + aLocal.Y * r),
            new Vector2(center.X + bLocal.X * r, center.Y + bLocal.Y * r),
            color,
            width,
            true);

        c.DrawLine(
            new Vector2(center.X - aLocal.X * r, center.Y + aLocal.Y * r),
            new Vector2(center.X - bLocal.X * r, center.Y + bLocal.Y * r),
            color,
            width,
            true);
    }

    private static void DrawArcEndPip(CanvasItem c, Vector2 center, float radius, float angleDeg, float pipSize, Color color)
    {
        float rad = Mathf.DegToRad(angleDeg);
        Vector2 pos = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
        DrawAxisDiamond(c, pos, pipSize, pipSize, color);
    }

    private static void DrawDiamond(
        CanvasItem c,
        Vector2 center,
        Vector2 dir,
        Vector2 perp,
        float halfLen,
        float halfWidth,
        Color color)
    {
        Vector2[] pts =
        {
            center - dir * halfLen,
            center - perp * halfWidth,
            center + dir * halfLen,
            center + perp * halfWidth
        };
        c.DrawColoredPolygon(pts, color);
    }

    private static void DrawAxisDiamond(CanvasItem c, Vector2 center, float halfW, float halfH, Color color)
    {
        Vector2[] pts =
        {
            new(center.X, center.Y - halfH),
            new(center.X + halfW, center.Y),
            new(center.X, center.Y + halfH),
            new(center.X - halfW, center.Y)
        };
        c.DrawColoredPolygon(pts, color);
    }

    private static Vector2 P(Vector2 center, float r, float x, float y) =>
        new(center.X + x * r, center.Y + y * r);

    private static Vector2[] CloseLoop(Vector2[] pts)
    {
        var loop = new Vector2[pts.Length + 1];
        for (int i = 0; i < pts.Length; i++)
        {
            loop[i] = pts[i];
        }

        loop[pts.Length] = pts[0];
        return loop;
    }

    private static Color WithAlpha(Color color, float alphaScale) =>
        new(color.R, color.G, color.B, color.A * alphaScale);
}
