using System;
using Godot;

namespace DragonRidge;

public enum FlareKind { Power, Whirlwind, Cry, Break, Vital, Rally, Guard, Restore, Blessing, Poison, Burn }

public partial class AbilityFlare : Node2D
{
    private const float Duration = 0.34f, Peak = 0.08f;
    private readonly Vector2[] _quad = new Vector2[4];
    private readonly Vector2[] _hex = new Vector2[7];
    private float _elapsed;

    public FlareKind Kind { get; init; }
    public bool Upgraded { get; init; }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= Duration) QueueFree();
        else QueueRedraw();
    }

    public override void _Draw()
    {
        float t = Math.Clamp(_elapsed / Duration, 0f, 1f);
        float e = 1f - MathF.Pow(1f - t, 2.5f);
        float a = _elapsed < Peak
            ? MathF.Pow(Math.Clamp(_elapsed / Peak, 0f, 1f), 0.55f)
            : SmoothDown((_elapsed - Peak) / (Duration - Peak));
        if (a <= 0.002f) return;

        switch (Kind)
        {
            case FlareKind.Power: DrawPower(e, a); break;
            case FlareKind.Whirlwind: DrawWhirlwind(e, a); break;
            case FlareKind.Cry: DrawCry(e, a); break;
            case FlareKind.Break: DrawBreak(e, a); break;
            case FlareKind.Vital: DrawVital(e, a); break;
            case FlareKind.Rally: DrawRally(e, a); break;
            case FlareKind.Guard: DrawGuard(e, a); break;
            case FlareKind.Restore: DrawRestore(e, a); break;
            case FlareKind.Blessing: DrawBlessing(e, a); break;
            case FlareKind.Poison: DrawPoison(e, a); break;
            case FlareKind.Burn: DrawBurn(e, a); break;
            default: throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null);
        }
    }

    private static float SmoothDown(float u) { float c = 1f - Math.Clamp(u, 0f, 1f); return c * c * (3f - 2f * c); }
    private static Vector2 Dir(float ang) => new(MathF.Cos(ang), MathF.Sin(ang));
    private void Ring(Vector2 c, float r, Color col, float w, int pts = 40) => DrawArc(c, r, 0f, MathF.Tau, pts, col, w, true);

    private void Shard(Vector2 c, float len, float hw, float ang, Color col)
    {
        Vector2 f = Dir(ang), n = new(-f.Y, f.X);
        _quad[0] = c + f * len; _quad[1] = c + n * hw; _quad[2] = c - f * (len * 0.45f); _quad[3] = c - n * hw;
        DrawColoredPolygon(_quad, col);
    }

    private void Hex(Vector2 c, float r, Color col, float w)
    {
        for (int i = 0; i <= 6; i++) _hex[i] = c + Dir(i * MathF.Tau / 6f - MathF.PI / 6f) * r;
        DrawPolyline(_hex, col, w, true);
    }

    private void DrawPower(float e, float a)
    {
        int n = Upgraded ? 10 : 6;
        float r = 36f + e * (Upgraded ? 96f : 78f);
        Ring(Vector2.Zero, r, new(1f, 0.72f, 0.22f, a * 0.75f), Upgraded ? 4.2f : 3f);
        Ring(Vector2.Zero, r * 0.88f, new(1f, 0.94f, 0.72f, a * 0.65f), 1.6f, 36);
        if (Upgraded) Ring(Vector2.Zero, 48f + e * 94f, new(1f, 0.54f, 0.16f, a * 0.48f), 2.4f, 44);
        for (int i = 0; i < n; i++)
        {
            float ang = i * MathF.Tau / n + 0.22f;
            Vector2 p = Dir(ang) * (34f + e * (Upgraded ? 98f : 80f) + (i % 2) * 12f);
            Shard(p, Upgraded ? 22f : 16f, Upgraded ? 5.8f : 4.2f, ang, new(1f, 0.76f, 0.28f, a * 0.86f));
            Shard(p, Upgraded ? 13f : 9f, 2.2f, ang, new(1f, 0.96f, 0.82f, a * 0.92f));
        }
    }

    private void DrawWhirlwind(float e, float a)
    {
        int layers = Upgraded ? 5 : 3;
        float spin = -0.9f + e * 3.8f;
        DrawSetTransform(Vector2.Zero, -0.30f, new(1.16f, 0.56f));
        for (int i = 0; i < layers; i++)
        {
            float r = 56f + i * (Upgraded ? 16f : 20f) + e * 18f, s = spin + i * 1.15f, sp = (Upgraded ? 2.65f : 2.05f) - i * 0.16f;
            Color rim = i % 2 == 0 ? new(0.76f, 0.92f, 1f, a * 0.85f) : new(1f, 0.86f, 0.56f, a * 0.78f);
            DrawArc(Vector2.Zero, r, s, s + sp, 28, rim, (Upgraded ? 5.2f : 3.8f) - i * 0.5f, true);
            DrawArc(Vector2.Zero, r - 4f, s + 0.15f, s + sp - 0.1f, 24, new(1f, 0.98f, 0.92f, a * 0.70f), 1.6f, true);
        }
        DrawSetTransform(Vector2.Zero);
        if (!Upgraded) return;
        for (int i = 0; i < 6; i++)
        {
            float ang = spin + i * MathF.Tau / 6f;
            Shard(new(MathF.Cos(ang) * 124f, MathF.Sin(ang) * 62f), 12f, 2.6f, ang + 1.4f, new(1f, 0.94f, 0.72f, a * 0.80f));
        }
    }

    private void DrawCry(float e, float a)
    {
        int waves = Upgraded ? 5 : 3, ticks = Upgraded ? 12 : 8;
        for (int i = 0; i < waves; i++)
        {
            float r = 30f + Math.Clamp(e * 1.25f - i * 0.14f, 0f, 1f) * (Upgraded ? 112f : 96f), wa = a * (1f - i * 0.14f);
            Ring(Vector2.Zero, r, new(1f, 0.58f, 0.18f, wa * 0.76f), (Upgraded ? 4f : 3f) - i * 0.4f, 44);
            Ring(Vector2.Zero, r - 3f, new(1f, 0.88f, 0.60f, wa * 0.52f), 1.4f);
        }
        for (int i = 0; i < ticks; i++)
        {
            Vector2 d = Dir(i * MathF.Tau / ticks);
            float r0 = 42f + e * 64f;
            DrawLine(d * r0, d * (r0 + (Upgraded ? 28f : 18f)), new(1f, 0.82f, 0.44f, a * 0.70f), 2.2f, true);
        }
    }

    private void DrawBreak(float e, float a)
    {
        for (int i = 0; i < 4; i++)
            DrawArc(Vector2.Zero, 44f + e * 62f, i * MathF.Tau / 4f + 0.18f, i * MathF.Tau / 4f + 1.1f, 16, new(0.68f, 0.86f, 1f, a * 0.72f), 2.8f, true);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * MathF.Tau / 8f + 0.35f, rot = ang + e * (i % 2 == 0 ? 1.8f : -1.8f);
            Vector2 p = Dir(ang) * (36f + e * (76f + (i % 3) * 14f));
            Shard(p, 15f, 6f, rot, new(0.56f, 0.76f, 0.96f, a * 0.85f));
            Shard(p, 9f, 2.8f, rot, new(0.92f, 0.97f, 1f, a * 0.88f));
        }
    }

    private void DrawVital(float e, float a)
    {
        float r = 136f - e * 96f;
        Color crim = new(0.96f, 0.18f, 0.28f, a * 0.88f), glint = new(1f, 0.84f, 0.86f, a * 0.85f);
        Ring(Vector2.Zero, r, crim, 3.2f, 44);
        Ring(Vector2.Zero, r * 0.72f, glint, 1.4f, 36);
        for (int i = 0; i < 4; i++)
        {
            Vector2 d = Dir(i * MathF.PI / 2f);
            DrawLine(d * (r - 16f), d * (r + 22f), crim, 3.4f, true);
            DrawLine(d * (r - 12f), d * (r + 14f), glint, 1.4f, true);
        }
    }

    private void DrawRally(float e, float a)
    {
        Color gold = new(1f, 0.82f, 0.30f, a * 0.86f), pale = new(1f, 0.96f, 0.80f, a * 0.78f);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 56f, y = 44f - e * 76f - (i == 0 ? 34f : 0f);
            DrawLine(new(x, y + 44f), new(x, y), gold, 3f, true);
            DrawLine(new(x - 16f, y + 18f), new(x, y), gold, 3.2f, true);
            DrawLine(new(x + 16f, y + 18f), new(x, y), gold, 3.2f, true);
            Shard(new(x, y - 4f), 11f, 4f, -MathF.PI / 2f, pale);
        }
        DrawArc(Vector2.Zero, 56f + e * 54f, -MathF.PI * 0.82f, -MathF.PI * 0.18f, 24, pale, 2f, true);
    }

    private void DrawGuard(float e, float a)
    {
        float r = 54f + e * 22f;
        Hex(Vector2.Zero, r, new(0.36f, 0.76f, 1f, a * 0.84f), 3.2f);
        Hex(Vector2.Zero, r * 0.86f, new(0.84f, 0.96f, 1f, a * 0.76f), 1.4f);
        for (int i = 0; i < 6; i++)
            Hex(Dir(i * MathF.Tau / 6f) * (r * 1.18f), r * 0.44f, new(0.42f, 0.82f, 1f, a * 0.56f), 2f);
    }

    private void DrawRestore(float e, float a)
    {
        Color mint = new(0.42f, 0.94f, 0.64f, a * 0.88f), glow = new(0.54f, 1f, 0.72f, a * 0.24f);
        Ring(Vector2.Zero, 46f + e * 56f, new(0.42f, 0.94f, 0.64f, a * 0.45f), 2f, 36);
        for (int i = 0; i < 7; i++)
        {
            float ang = i * MathF.Tau / 7f + 0.4f, r = 9f + (i % 3) * 3f;
            Vector2 c = new(MathF.Cos(ang) * (54f + (i % 3) * 26f), 52f + MathF.Sin(ang) * 34f - e * (74f + (i % 2) * 32f));
            DrawCircle(c, r * 0.9f, glow);
            DrawLine(new(c.X - r, c.Y), new(c.X + r, c.Y), mint, 2.4f, true);
            DrawLine(new(c.X, c.Y - r), new(c.X, c.Y + r), mint, 2.4f, true);
        }
    }

    private void DrawBlessing(float e, float a)
    {
        for (int i = -1; i <= 1; i++)
        {
            float w = i == 0 ? 18f : 12f;
            DrawRect(new(i * 44f - w * 0.5f, -138f, w, 240f), new(1f, 0.88f, 0.46f, a * (i == 0 ? 0.14f : 0.18f)));
        }
        Ring(new(0f, -72f), 58f + e * 32f, new(1f, 0.92f, 0.62f, a * 0.72f), 2.4f, 36);
        for (int i = 0; i < 9; i++)
            Shard(new(((i * 37) % 190) - 95f, 84f - ((i * 29) % 110) - e * 96f), 8f + (i % 3) * 2f, 3f, -MathF.PI / 2f, new(1f, 0.95f, 0.74f, a * 0.82f));
    }

    private void DrawPoison(float e, float a)
    {
        for (int i = 0; i < 9; i++)
        {
            float ang = i * MathF.Tau / 9f + 0.3f, r = 7f + (i % 4) * 3.5f;
            Vector2 c = new(MathF.Cos(ang) * (46f + (i % 3) * 26f) + MathF.Sin(e * 6f + i) * 8f, 58f + MathF.Sin(ang) * 32f - e * (76f + (i % 3) * 26f));
            DrawCircle(c, r, new(0.56f, 0.24f, 0.86f, a * 0.24f));
            Ring(c, r, new(0.78f, 0.46f, 1f, a * 0.84f), 2f, 18);
            DrawCircle(c + new Vector2(-r * 0.32f, -r * 0.32f), r * 0.22f, new(0.95f, 0.88f, 1f, a * 0.78f));
        }
    }

    private void DrawBurn(float e, float a)
    {
        Ring(Vector2.Zero, 42f + e * 56f, new(1f, 0.38f, 0.14f, a * 0.48f), 2.4f, 36);
        for (int i = 0; i < 10; i++)
        {
            float ang = i * MathF.Tau / 10f + 0.2f;
            Vector2 p = new(MathF.Cos(ang) * (44f + (i % 3) * 26f) + MathF.Sin(e * 7f + i) * 10f, 56f + MathF.Sin(ang) * 30f - e * (84f + (i % 3) * 26f));
            DrawLine(p, p + new Vector2(0f, 16f), new(1f, 0.36f, 0.12f, a * 0.56f), 2.2f, true);
            DrawCircle(p, 5.5f + (i % 3) * 1.6f, new(1f, 0.42f, 0.12f, a * 0.30f));
            Shard(p, 9f + (i % 2) * 3f, 3.2f, -MathF.PI / 2f, new(1f, 0.84f, 0.34f, a * 0.90f));
        }
    }
}
