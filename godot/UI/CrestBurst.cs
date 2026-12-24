using System;
using Godot;

namespace DragonRidge;

public partial class CrestBurst : Node2D
{
    private const float Duration = 0.75f;
    private const float PeakTime = 0.35f;

    public Move Art { get; init; }

    private float _age;

    public override void _Ready() => QueueRedraw();

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= Duration)
        {
            QueueFree();
            return;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = Math.Clamp(_age / Duration, 0f, 1f);
        float rise = Math.Clamp(_age / PeakTime, 0f, 1f);
        float easeOut = 1f - MathF.Pow(1f - rise, 3f);
        float fade = _age <= PeakTime
            ? easeOut
            : MathF.Pow(1f - Math.Clamp((_age - PeakTime) / (Duration - PeakTime), 0f, 1f), 2f);
        float peakFlash = MathF.Exp(-MathF.Pow((_age - PeakTime) / 0.14f, 2f));

        if (fade <= 0.005f) return;

        switch (Art)
        {
            case Move.Legend:
                DrawLegend(t, easeOut, fade, peakFlash);
                break;
            case Move.Awaken:
                DrawAwaken(t, easeOut, fade, peakFlash);
                break;
            case Move.Counter:
                DrawCounter(t, easeOut, fade, peakFlash);
                break;
            default: throw new InvalidOperationException($"No burst for {Art}.");
        }
    }

    // 金色日轮，剑芒交汇
    private void DrawLegend(float t, float expand, float fade, float flash)
    {
        Color goldDeep = new(0.88f, 0.64f, 0.22f, fade * 0.78f);
        Color goldWarm = new(0.98f, 0.84f, 0.48f, fade * 0.92f);
        Color goldCore = new(1.00f, 0.96f, 0.84f, Math.Clamp(fade * 0.85f + flash * 0.25f, 0f, 1f));

        float rOuter = 132f + expand * 96f;
        float rInner = 86f + expand * 52f;
        float rot = t * 0.65f;

        // 外层与内层日轮细环（中心留白）
        DrawArc(Vector2.Zero, rOuter, 0f, MathF.Tau, 72, goldWarm, 2.4f, true);
        DrawArc(Vector2.Zero, rOuter - 10f, rot, rot + MathF.Tau, 64, goldDeep, 1.3f, true);
        DrawArc(Vector2.Zero, rInner, -rot, -rot + MathF.Tau, 56, goldWarm, 1.8f, true);

        // 12 道日轮符文芒刺（长短交替）
        for (int i = 0; i < 12; i++)
        {
            float a = rot + i * (MathF.Tau / 12f);
            bool major = i % 2 == 0;
            float baseR = rInner + 6f;
            float tipR = MathF.Min(270f, rOuter + (major ? 38f : 20f) * expand);
            float halfW = major ? 6.5f : 3.6f;

            Vector2 dir = Dir(a);
            DrawDiamond(dir * baseR, dir * tipR, halfW, major ? goldWarm : goldDeep);

            // 外环刻度点
            if (major)
            {
                Vector2 dotPos = Dir(a + MathF.PI / 12f) * (rOuter + 10f);
                DrawCircle(dotPos, 2.8f * fade + 1.0f, goldCore);
            }
        }

        // 4 道交汇剑芒（从外向内切过日轮并留出中心主位）
        float[] slashAngles = [MathF.PI * 0.25f, MathF.PI * 0.75f, MathF.PI * 1.25f, MathF.PI * 1.75f];
        float sweep = Math.Clamp(expand * 1.15f, 0f, 1f);
        for (int i = 0; i < slashAngles.Length; i++)
        {
            float a = slashAngles[i] - t * 0.18f;
            Vector2 dir = Dir(a);
            float nearR = 54f + (1f - sweep) * 70f;
            float farR = MathF.Min(274f, 150f + sweep * 124f);
            float bladeW = 10f * (0.45f + 0.55f * flash);

            DrawDiamond(dir * nearR, dir * farR, bladeW, goldWarm);
            DrawDiamond(dir * (nearR + 8f), dir * (farR - 14f), bladeW * 0.42f, goldCore);
        }

        // 峰值十字圣芒细线
        if (flash > 0.05f)
        {
            Color glint = new(1.00f, 0.97f, 0.88f, flash * 0.9f);
            float len = 110f + flash * 145f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Dir(i * MathF.PI * 0.5f + rot * 0.4f);
                DrawLine(d * 62f, d * MathF.Min(272f, len), glint, 2.0f, true);
            }
        }
    }

    // 青绿羽翼展开，环形风线
    private void DrawAwaken(float t, float expand, float fade, float flash)
    {
        Color mintDeep = new(0.24f, 0.76f, 0.64f, fade * 0.76f);
        Color mintGlow = new(0.54f, 0.92f, 0.80f, fade * 0.92f);
        Color mintCore = new(0.90f, 0.99f, 0.95f, Math.Clamp(fade * 0.82f + flash * 0.25f, 0f, 1f));

        // 环形风线（三组错位弧线轻盈流转）
        float windRot = t * 2.1f;
        for (int i = 0; i < 3; i++)
        {
            float r = 104f + i * 44f + expand * 36f;
            float start = windRot * (i % 2 == 0 ? 1f : -0.85f) + i * 2.05f;
            float span = 1.55f + 0.55f * expand;
            DrawArc(Vector2.Zero, MathF.Min(268f, r), start, start + span, 36, i == 1 ? mintGlow : mintDeep, 2.2f - i * 0.3f, true);
            DrawArc(Vector2.Zero, MathF.Min(268f, r), start + MathF.PI, start + MathF.PI + span * 0.78f, 28, mintDeep, 1.4f, true);
        }

        // 左右对称展开的羽翼（每侧 5 根流线羽翎，避开中心角色）
        for (int side = -1; side <= 1; side += 2)
        {
            for (int f = 0; f < 5; f++)
            {
                float ratio = f / 4f;
                float open = Math.Clamp(expand * 1.15f - f * 0.06f, 0f, 1f);
                if (open <= 0.02f) continue;

                float baseAngle = -0.68f + ratio * 1.12f;
                float length = (128f + (1f - MathF.Abs(ratio - 0.35f)) * 96f) * open;
                float startX = side * (62f + ratio * 14f);
                float startY = -18f + ratio * 52f;

                Vector2 p0 = new(startX, startY);
                Vector2 dir = new(side * MathF.Cos(baseAngle), MathF.Sin(baseAngle));
                Vector2 p2 = p0 + dir * length;
                if (p2.Length() > 272f) p2 = p2.Normalized() * 272f;

                Vector2 perp = new(-dir.Y * side, dir.X * side);
                Vector2 p1 = (p0 + p2) * 0.5f + perp * (26f - ratio * 10f);

                // 羽轴曲线
                Vector2[] spine = SampleQuad(p0, p1, p2, 12);
                DrawPolyline(spine, mintCore, 2.0f, true);

                // 羽片轮廓（用柔和凸菱形表现羽毛质感）
                float featherW = (11f - ratio * 2.5f) * (0.5f + 0.5f * open);
                Vector2 midStart = spine[2];
                Vector2 midEnd = spine[^1];
                DrawDiamond(midStart, midEnd, featherW, f % 2 == 0 ? mintGlow : mintDeep);
            }
        }

        // 外围飘散风灵微粒（确定性轨道）
        for (int i = 0; i < 8; i++)
        {
            float a = windRot * 0.7f + i * (MathF.Tau / 8f);
            float r = 138f + (i % 2) * 34f + expand * 74f;
            Vector2 pos = Dir(a) * MathF.Min(266f, r);
            Vector2 tangent = Dir(a + MathF.PI * 0.5f);
            DrawDiamond(pos - tangent * 7f, pos + tangent * 7f, 2.8f, mintCore);
        }
    }

    // 绯红双刃弧光
    private void DrawCounter(float t, float expand, float fade, float flash)
    {
        Color crimsonDark = new(0.76f, 0.14f, 0.24f, fade * 0.82f);
        Color crimsonBright = new(1.00f, 0.36f, 0.38f, fade * 0.94f);
        Color crimsonCore = new(1.00f, 0.90f, 0.86f, Math.Clamp(fade * 0.84f + flash * 0.3f, 0f, 1f));

        // 断裂绯红符文环
        float ringR = 116f + expand * 46f;
        for (int i = 0; i < 4; i++)
        {
            float a0 = i * (MathF.PI * 0.5f) + 0.18f + t * 0.5f;
            DrawArc(Vector2.Zero, ringR, a0, a0 + 1.12f, 22, crimsonDark, 1.8f, true);
        }

        // 双刃对向新月弧光（用凸四边形片拼接，绝不自交）
        float sweep = MathF.Min(1f, expand * 1.18f);
        float arcSpan = 1.95f * sweep;
        if (arcSpan > 0.08f)
        {
            float outerR1 = 158f + expand * 88f;
            float baseA1 = -2.35f + t * 1.45f;
            DrawCrescentRibbon(outerR1, 30f * (0.55f + 0.45f * flash), baseA1, baseA1 + arcSpan, 22, crimsonBright, crimsonCore);

            float outerR2 = 142f + expand * 82f;
            float baseA2 = 0.80f - t * 1.35f;
            DrawCrescentRibbon(outerR2, 26f * (0.55f + 0.45f * flash), baseA2 - arcSpan, baseA2, 22, crimsonDark, crimsonBright);
        }

        // 交错反击刃芒与径向火星
        float slashR = MathF.Min(270f, 140f + expand * 124f);
        for (int i = 0; i < 2; i++)
        {
            float a = (i == 0 ? -0.58f : 0.58f) + (i == 0 ? 1f : -1f) * (1f - expand) * 0.25f;
            Vector2 d = Dir(a);
            DrawDiamond(d * 68f, d * slashR, 7.5f * (0.4f + 0.6f * flash), crimsonBright);
            DrawDiamond(-d * 68f, -d * slashR, 7.5f * (0.4f + 0.6f * flash), crimsonBright);
            DrawLine(d * 76f, d * (slashR - 10f), crimsonCore, 2.0f, true);
            DrawLine(-d * 76f, -d * (slashR - 10f), crimsonCore, 2.0f, true);
        }

        // 外缘锐利火星（避开中心）
        for (int i = 0; i < 10; i++)
        {
            float a = i * (MathF.Tau / 10f) + 0.31f;
            float r0 = 152f + expand * 72f;
            float r1 = MathF.Min(274f, r0 + 26f + (i % 2) * 14f);
            Vector2 d = Dir(a);
            DrawLine(d * r0, d * r1, i % 2 == 0 ? crimsonCore : crimsonBright, 2.0f, true);
        }
    }

    private void DrawDiamond(Vector2 start, Vector2 end, float halfWidth, Color color)
    {
        Vector2 delta = end - start;
        float len = delta.Length();

        Vector2 mid = (start + end) * 0.5f;
        Vector2 perp = new(-delta.Y / len, delta.X / len);
        Vector2[] poly = [start, mid + perp * halfWidth, end, mid - perp * halfWidth];
        DrawColoredPolygon(poly, color);
    }

    private void DrawCrescentRibbon(float outerR, float maxThick, float startAngle, float endAngle, int steps, Color outerColor, Color coreColor)
    {
        Vector2[] outerPts = new Vector2[steps + 1];
        Vector2[] innerPts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps;
            float a = Mathf.Lerp(startAngle, endAngle, u);
            float profile = MathF.Sin(u * MathF.PI);
            float thick = MathF.Max(0.8f, maxThick * profile);
            Vector2 d = Dir(a);
            outerPts[i] = d * outerR;
            innerPts[i] = d * (outerR - thick);
        }

        for (int i = 0; i < steps; i++)
        {
            Vector2[] quad = [outerPts[i], outerPts[i + 1], innerPts[i + 1], innerPts[i]];
            DrawColoredPolygon(quad, outerColor);
        }

        DrawPolyline(outerPts, coreColor, 2.4f, true);
    }

    private static Vector2[] SampleQuad(Vector2 p0, Vector2 p1, Vector2 p2, int segments)
    {
        Vector2[] pts = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float u = (float)i / segments;
            float inv = 1f - u;
            pts[i] = inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
        }
        return pts;
    }

    private static Vector2 Dir(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
}
