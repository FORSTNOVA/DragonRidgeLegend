using Godot;
using System;
using System.Linq;

namespace DragonRidge;

public partial class Main
{
    private const float AtmoW = 1440f;
    private const float AtmoH = 810f;
    private readonly Vector2[] _atmoQuad = new Vector2[4];
    private readonly Color[] _atmoColors = new Color[4];
    private readonly record struct Weather(string Motif, string Season, bool Rain, bool Night, bool Outdoor);
    private Weather? _weather;

    private Weather? SceneWeather(string view, string art)
    {
        bool landscape = view is "Village" or "Map" or "Destination" or "Social" or "Battle" or "Chapel" or "Weekly";
        bool narrative = view is "Story" or "Crossroad" or "Answer" or "Choice";
        if (!landscape && !(narrative && (_game.Map.Towns.Any(t => t.Art == art) || _game.Map.Regions.Any(r => r.Art == art))))
            return null; // Menus and portrait illustrations use their gold dust layer.

        bool customTown=art.StartsWith("ModTown_",StringComparison.Ordinal);
        bool customZone=art.StartsWith("ModZone_",StringComparison.Ordinal);
        // Scripted duels can use any story illustration, including indoor scenes.
        string motif = view == "Battle" ? (_game.Foe.Boss ? "boss" : "battle") : art switch
        {
            "Ashford" => "ashford", "Boulder" or "Mine" => "boulder",
            "Luminara" or "Sanctuary" or "Shrine" or "Ruins" or "Dream" => "luminara",
            "Capital" => "capital", "Whisper" or "Wilds" => "woods",
            "Cavern" or "Crypt" => "cavern", "Plains" or "Pass" or "Road" => "plains", "Peak" => "peak",
            "Netharion" => "boss",
            _ when customTown => "ashford",
            _ when customZone => "woods",
            _ => throw new ArgumentOutOfRangeException(nameof(art),art,"Missing landscape.")
        };
        bool outside = customTown || customZone || art is "Ashford" or "Boulder" or "Luminara" or "Capital" or "Whisper" or "Wilds"
            or "Plains" or "Pass" or "Road" or "Peak" or "Ruins";
        return new(motif, _game.Season, outside && _game.Raining, outside && _game.Night, outside);
    }

    private void DrawAtmosphere(Control layer, string motif, string season, bool rain, bool night, bool outdoor, float time)
    {
        Color seasonTint = season switch
        {
            "春" => new Color(1.000f, 0.843f, 0.627f, 0.05f),
            "夏" => new Color(1.000f, 0.941f, 0.784f, 0.04f),
            "秋" => new Color(1.000f, 0.706f, 0.353f, 0.10f),
            "冬" => new Color(0.627f, 0.745f, 0.902f, 0.12f),
            _ => throw new ArgumentOutOfRangeException(nameof(season), season, "Unsupported season.")
        };

        // 1. 季节薄色调
        layer.DrawRect(new Rect2(0f, 0f, AtmoW, AtmoH), seasonTint);

        // 2. 朦胧空气透视（极轻层次，保持原画通透）
        DrawAerialHaze(layer, season, night, outdoor, time);

        // 3. 夜色或户外晴天斜射光
        if (night)
        {
            DrawNightVeil(layer, outdoor, rain, time);
        }
        else if (outdoor && !rain)
        {
            DrawSunbeams(layer, season, time);
        }

        // 4. 场景专属粒子
        switch (motif)
        {
            case "ashford":
                DrawFallingDust(layer, 14, time, 101,
                    new Color(1.00f, 0.90f, 0.70f, 1f), new Color(1.00f, 0.82f, 0.55f, 1f),
                    14f, 26f, 1.4f, 3.0f, 0.42f);
                break;
            case "boulder":
                DrawRisingSparks(layer, 16, time, 202,
                    new Color(1.00f, 0.57f, 0.22f, 1f), new Color(1.00f, 0.80f, 0.42f, 1f),
                    32f, 56f, 1.5f, 3.2f, 0.58f, 12f);
                break;
            case "luminara":
                DrawFloatingMotes(layer, 18, time, 303,
                    new Color(0.78f, 0.59f, 1.00f, 1f), new Color(0.92f, 0.82f, 1.00f, 1f),
                    1.6f, 3.4f, 0.52f, 90f, 740f);
                break;
            case "capital":
                DrawFallingDust(layer, 16, time, 404,
                    new Color(1.00f, 0.85f, 0.45f, 1f), new Color(1.00f, 0.95f, 0.76f, 1f),
                    16f, 30f, 1.4f, 2.9f, 0.48f);
                break;
            case "woods":
                DrawFloatingMotes(layer, 12, time, 505,
                    new Color(0.58f, 0.94f, 0.62f, 1f), new Color(0.86f, 1.00f, 0.75f, 1f),
                    1.8f, 3.6f, 0.60f, 220f, 760f);
                break;
            case "cavern":
                DrawFloatingMotes(layer, 20, time, 606,
                    new Color(0.55f, 0.36f, 0.90f, 1f), new Color(0.78f, 0.64f, 1.00f, 1f),
                    1.4f, 3.1f, 0.50f, 80f, 760f);
                break;
            case "plains":
                DrawWindDust(layer, 12, time, 707,
                    new Color(0.95f, 0.90f, 0.78f, 1f), new Color(1.00f, 0.96f, 0.86f, 1f));
                break;
            case "battle":
                DrawRisingSparks(layer, 14, time, 808,
                    new Color(1.00f, 0.36f, 0.16f, 1f), new Color(1.00f, 0.70f, 0.30f, 1f),
                    48f, 86f, 1.6f, 3.3f, 0.68f, 18f);
                break;
            case "boss":
                DrawRisingSparks(layer, 20, time, 909,
                    new Color(1.00f, 0.24f, 0.12f, 1f), new Color(1.00f, 0.60f, 0.20f, 1f),
                    44f, 82f, 1.8f, 3.8f, 0.72f, 22f);
                break;
            case "peak":
                DrawFallingDust(layer, 16, time, 1010,
                    new Color(0.71f, 0.77f, 0.85f, 1f), new Color(0.56f, 0.63f, 0.72f, 1f),
                    22f, 40f, 1.5f, 3.2f, 0.45f);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(motif), motif, "Unsupported motif.");
        }

        // 5. 户外天气：雨丝或寒冬飘雪（室内不下雨）
        if (outdoor && rain)
        {
            DrawRain(layer, time);
        }
        else if (outdoor && season == "冬")
        {
            DrawSnow(layer, time);
        }
    }

    private static float AtmoHash(int seed)
    {
        float s = Mathf.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
        return s - Mathf.Floor(s);
    }

    private static float EdgeFade(float x, float y)
    {
        float dx = Mathf.Min(x + 20f, AtmoW + 20f - x);
        float dy = Mathf.Min(y + 20f, AtmoH + 20f - y);
        return Mathf.Clamp(Mathf.Min(dx, dy) / 72f, 0f, 1f);
    }

    private void DrawAerialHaze(Control layer, string season, bool night, bool outdoor, float time)
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(time * 0.22f);
        Color haze = night
            ? new Color(0.45f, 0.56f, 0.78f, 1f)
            : season == "冬"
                ? new Color(0.82f, 0.89f, 0.98f, 1f)
                : season == "秋"
                    ? new Color(1.00f, 0.84f, 0.64f, 1f)
                    : new Color(0.96f, 0.93f, 0.86f, 1f);

        float scale = (outdoor ? 1.0f : 0.55f) * pulse;
        GradientBand(layer, 290, 402, haze, 0, .05f * scale);
        GradientBand(layer, 402, 526, haze, .05f * scale, 0);
    }

    private void GradientBand(Control layer, float top, float bottom, Color shade, float start, float end)
    {
        _atmoQuad[0] = new(0,top);
        _atmoQuad[1] = new(AtmoW,top);
        _atmoQuad[2] = new(AtmoW,bottom);
        _atmoQuad[3] = new(0,bottom);
        GradientQuad(layer,shade,start,end);
    }

    private void GradientQuad(Control layer, Color shade, float start, float end)
    {
        _atmoColors[0] = _atmoColors[1] = new(shade,start);
        _atmoColors[2] = _atmoColors[3] = new(shade,end);
        layer.DrawPolygon(_atmoQuad,_atmoColors);
    }

    private void DrawNightVeil(Control layer, bool outdoor, bool rain, float time)
    {
        float baseAlpha = outdoor ? 0.18f : 0.11f;
        layer.DrawRect(new Rect2(0f, 0f, AtmoW, AtmoH), new Color(0.05f, 0.09f, 0.21f, baseAlpha));
        GradientBand(layer,0,330,new Color(.04f,.07f,.18f),outdoor ? .11f : .05f,0);

        if (outdoor && !rain)
        {
            float shimmer = 0.88f + 0.12f * Mathf.Sin(time * 0.30f);
            Vector2 moonPos = new(1190f, 128f);
            layer.DrawCircle(moonPos, 210f, new Color(0.68f, 0.80f, 1.00f, 0.025f * shimmer));
            layer.DrawCircle(moonPos, 115f, new Color(0.76f, 0.86f, 1.00f, 0.035f * shimmer));
        }
    }

    private void DrawSunbeams(Control layer, string season, float time)
    {
        Color beamColor = season switch
        {
            "春" => new Color(1.00f, 0.92f, 0.74f, 1f),
            "夏" => new Color(1.00f, 0.96f, 0.84f, 1f),
            "秋" => new Color(1.00f, 0.82f, 0.56f, 1f),
            "冬" => new Color(0.86f, 0.92f, 1.00f, 1f),
            _ => throw new ArgumentOutOfRangeException(nameof(season), season, "Unsupported season.")
        };

        for (int b = 0; b < 4; b++)
        {
            float baseX = 110f + b * 270f + Mathf.Sin(time * 0.18f + b * 1.3f) * 14f;
            float topW = 86f + (b % 2) * 34f;
            float botW = topW * 1.85f;
            float slant = 250f + b * 22f;
            float length = 540f + (b % 2) * 90f;
            float breathe = 0.76f + 0.24f * Mathf.Sin(time * 0.34f + b * 1.7f);

            _atmoQuad[0] = new(baseX,0);
            _atmoQuad[1] = new(baseX + topW,0);
            _atmoQuad[2] = new(baseX + slant + botW,length);
            _atmoQuad[3] = new(baseX + slant,length);
            GradientQuad(layer,beamColor,.042f * breathe,0);
        }
    }

    private static void DrawFallingDust(Control layer, int count, float time, int salt,
        Color coreColor, Color haloColor, float minSpeed, float maxSpeed, float minRadius, float maxRadius, float maxAlpha)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(salt + i * 13 + 1);
            float h2 = AtmoHash(salt + i * 13 + 2);
            float h3 = AtmoHash(salt + i * 13 + 3);
            float h4 = AtmoHash(salt + i * 13 + 4);
            float h5 = AtmoHash(salt + i * 13 + 5);

            float speed = Mathf.Lerp(minSpeed, maxSpeed, h3);
            float radius = Mathf.Lerp(minRadius, maxRadius, h4);
            float y = Mathf.PosMod(h2 * (AtmoH + 60f) + time * speed, AtmoH + 60f) - 30f;
            float sway = Mathf.Sin(time * (0.65f + h5 * 0.7f) + h1 * Mathf.Tau) * (16f + h4 * 20f);
            float x = Mathf.PosMod(h1 * AtmoW + sway, AtmoW);

            float twinkle = 0.62f + 0.38f * Mathf.Sin(time * (1.2f + h3 * 1.4f) + h5 * Mathf.Tau);
            float alpha = maxAlpha * twinkle * EdgeFade(x, y);
            Vector2 pos = new(x, y);

            layer.DrawCircle(pos, radius * 2.5f, new Color(haloColor.R, haloColor.G, haloColor.B, alpha * 0.28f));
            layer.DrawCircle(pos, radius, new Color(coreColor.R, coreColor.G, coreColor.B, alpha));
        }
    }

    private static void DrawRisingSparks(Control layer, int count, float time, int salt,
        Color haloColor, Color coreColor, float minSpeed, float maxSpeed, float minRadius, float maxRadius, float maxAlpha, float trailLen)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(salt + i * 17 + 1);
            float h2 = AtmoHash(salt + i * 17 + 2);
            float h3 = AtmoHash(salt + i * 17 + 3);
            float h4 = AtmoHash(salt + i * 17 + 4);
            float h5 = AtmoHash(salt + i * 17 + 5);

            float speed = Mathf.Lerp(minSpeed, maxSpeed, h3);
            float radius = Mathf.Lerp(minRadius, maxRadius, h4);
            float travel = Mathf.PosMod(h2 * (AtmoH + 80f) + time * speed, AtmoH + 80f);
            float y = AtmoH + 30f - travel;
            float drift = Mathf.Sin(time * (1.1f + h5 * 1.1f) + h1 * Mathf.Tau) * (18f + h3 * 24f);
            float x = Mathf.PosMod(h1 * AtmoW + drift + travel * 0.08f, AtmoW);

            float heightFade = Mathf.Clamp((y + 20f) / 280f, 0f, 1f);
            float flicker = 0.55f + 0.45f * Mathf.Sin(time * (3.2f + h4 * 3.0f) + h5 * Mathf.Tau);
            float alpha = maxAlpha * flicker * heightFade * EdgeFade(x, y);
            Vector2 pos = new(x, y);
            Vector2 tail = new(x - 2.5f, y + trailLen * (0.6f + 0.4f * h3));

            layer.DrawLine(pos, tail, new Color(haloColor.R, haloColor.G, haloColor.B, alpha * 0.40f), radius * 0.9f, true);
            layer.DrawCircle(pos, radius * 2.6f, new Color(haloColor.R, haloColor.G, haloColor.B, alpha * 0.26f));
            layer.DrawCircle(pos, radius, new Color(coreColor.R, coreColor.G, coreColor.B, alpha));
        }
    }

    private static void DrawFloatingMotes(Control layer, int count, float time, int salt,
        Color haloColor, Color coreColor, float minRadius, float maxRadius, float maxAlpha, float minY, float maxY)
    {
        float spanY = maxY - minY;
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(salt + i * 19 + 1);
            float h2 = AtmoHash(salt + i * 19 + 2);
            float h3 = AtmoHash(salt + i * 19 + 3);
            float h4 = AtmoHash(salt + i * 19 + 4);
            float h5 = AtmoHash(salt + i * 19 + 5);

            float baseX = 48f + h1 * (AtmoW - 96f);
            float baseY = minY + h2 * spanY;
            float x = baseX + Mathf.Sin(time * (0.35f + h3 * 0.45f) + h5 * Mathf.Tau) * (24f + h4 * 32f);
            float y = baseY + Mathf.Cos(time * (0.42f + h4 * 0.40f) + h1 * Mathf.Tau) * (14f + h3 * 22f);

            float radius = Mathf.Lerp(minRadius, maxRadius, h4);
            float pulse = 0.40f + 0.60f * (0.5f + 0.5f * Mathf.Sin(time * (1.1f + h3 * 1.4f) + h2 * Mathf.Tau));
            float alpha = maxAlpha * pulse * EdgeFade(x, y);
            Vector2 pos = new(x, y);

            layer.DrawCircle(pos, radius * 3.0f, new Color(haloColor.R, haloColor.G, haloColor.B, alpha * 0.22f));
            layer.DrawCircle(pos, radius, new Color(coreColor.R, coreColor.G, coreColor.B, alpha));
        }
    }

    private static void DrawWindDust(Control layer, int count, float time, int salt, Color haloColor, Color coreColor)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(salt + i * 23 + 1);
            float h2 = AtmoHash(salt + i * 23 + 2);
            float h3 = AtmoHash(salt + i * 23 + 3);
            float h4 = AtmoHash(salt + i * 23 + 4);
            float h5 = AtmoHash(salt + i * 23 + 5);

            float speed = 64f + h3 * 72f;
            float x = Mathf.PosMod(h1 * (AtmoW + 120f) + time * speed, AtmoW + 120f) - 60f;
            float baseY = 140f + h2 * 560f;
            float y = baseY + Mathf.Sin(time * (0.9f + h4 * 0.8f) + h5 * Mathf.Tau) * (12f + h3 * 16f);

            float streak = 18f + h4 * 26f;
            float alpha = (0.24f + 0.22f * h5) * EdgeFade(x, y);
            Vector2 head = new(x, y);
            Vector2 tail = new(x - streak, y + 3f);

            layer.DrawLine(head, tail, new Color(haloColor.R, haloColor.G, haloColor.B, alpha * 0.55f), 1.3f, true);
            layer.DrawCircle(head, 1.3f + h4 * 1.1f, new Color(coreColor.R, coreColor.G, coreColor.B, alpha));
        }
    }

    private static void DrawSnow(Control layer, float time)
    {
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(1111 + i * 29 + 1);
            float h2 = AtmoHash(1111 + i * 29 + 2);
            float h3 = AtmoHash(1111 + i * 29 + 3);
            float h4 = AtmoHash(1111 + i * 29 + 4);
            float h5 = AtmoHash(1111 + i * 29 + 5);

            float speed = 22f + h3 * 24f;
            float y = Mathf.PosMod(h2 * (AtmoH + 60f) + time * speed, AtmoH + 60f) - 30f;
            float sway = Mathf.Sin(time * (0.55f + h5 * 0.55f) + h1 * Mathf.Tau) * (22f + h4 * 24f);
            float x = Mathf.PosMod(h1 * AtmoW + sway + time * 6f, AtmoW);

            float radius = 1.6f + h4 * 1.8f;
            float alpha = (0.42f + 0.28f * h3) * EdgeFade(x, y);
            Vector2 pos = new(x, y);

            layer.DrawCircle(pos, radius * 2.1f, new Color(0.84f, 0.92f, 1.00f, alpha * 0.24f));
            layer.DrawCircle(pos, radius, new Color(0.95f, 0.98f, 1.00f, alpha));
        }
    }

    private static void DrawRain(Control layer, float time)
    {
        layer.DrawRect(new Rect2(0f, 0f, AtmoW, AtmoH), new Color(0.16f, 0.24f, 0.34f, 0.05f));

        const int count = 38;
        for (int i = 0; i < count; i++)
        {
            float h1 = AtmoHash(1212 + i * 31 + 1);
            float h2 = AtmoHash(1212 + i * 31 + 2);
            float h3 = AtmoHash(1212 + i * 31 + 3);
            float h4 = AtmoHash(1212 + i * 31 + 4);

            float vy = 560f + h3 * 220f;
            float vx = -95f - h4 * 35f;
            float y = Mathf.PosMod(h2 * (AtmoH + 90f) + time * vy, AtmoH + 90f) - 45f;
            float x = Mathf.PosMod(h1 * AtmoW + time * vx, AtmoW);
            float len = 26f + h4 * 22f;
            float alpha = (0.16f + 0.14f * h3) * EdgeFade(x, y);

            Vector2 head = new(x, y);
            Vector2 tail = new(x - vx / vy * len, y - len);
            layer.DrawLine(head, tail, new Color(0.78f, 0.87f, 0.96f, alpha), 1.0f + h4 * 0.4f, true);
        }
    }
}
