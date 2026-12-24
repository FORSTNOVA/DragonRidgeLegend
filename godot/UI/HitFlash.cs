using Godot;

namespace DragonRidge;

/// <summary>A cut and a short spray of sparks in world coordinates.</summary>
public partial class HitFlash : Node2D
{
    public bool LeftToRight { get; init; }
    public bool Heavy { get; init; }
    private float _age;

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= .34f) QueueFree();
        else QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _age / .34f;
        float dir = LeftToRight ? 1 : -1;
        Color shine = new(1, .95f, .71f, 1 - t);
        Color edge = new(1, Heavy ? .40f : .73f, .21f, .75f * (1 - t));
        var tip = new Vector2(dir * 144, -119) * (Heavy ? 1.14f : 1);
        var normal = tip.Orthogonal().Normalized() * (1 - t);
        DrawColoredPolygon([-tip, normal * 19, tip, -normal * 13], edge);
        DrawColoredPolygon([-tip, normal * 7, tip, -normal * 7], shine);
        for (int i = 0; i < 22; i++)
        {
            var vector = Vector2.Right.Rotated(i * 2.4f);
            Vector2 point = vector * (19 + t * (82 + i * 41 % 135)) + Vector2.Down * (46 * t * t);
            DrawLine(point, point + vector * (1 - t) * (16 + i % 23), i % 2 == 0 ? shine : edge, 3, true);
        }
    }
}
