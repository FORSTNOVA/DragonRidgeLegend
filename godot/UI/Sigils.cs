using Godot;
using System;

namespace DragonRidge;

internal static class Sigils
{
    public static void Paint(CanvasItem pen, string icon, Vector2 center, float size, Color color)
    {
        pen.DrawSetTransform(center, 0, Vector2.One * (size / 16));
        void Path(params Vector2[] points) => pen.DrawPolyline(points, color, 1.9f, true);
        void Fill(params Vector2[] points) => pen.DrawColoredPolygon(points, new Color(color, .22f));
        void Slash()
        {
            Fill(new(-8, 4), new(9, -13), new(15, -15), new(13, -9), new(-4, 8));
            Path(new(-8, 4), new(9, -13), new(15, -15), new(13, -9), new(-4, 8));
            Path(new(-12, 0), new(0, 12));
            Path(new(-6, 6), new(-14, 14));
            pen.DrawCircle(new(-13, 13), 2.5f, color);
        }
        switch (icon)
        {
            case "strike": Slash(); break;
            case "skill":
                Slash();
                Path(new(-11,-4),new(-8,-9),new(-3,-11),new(-8,-12),new(-10,-17),new(-11,-12),new(-16,-10),new(-11,-9),new(-11,-4));
                Path(new(5,6),new(10,4),new(14,0)); break;
            case "shield":
                Fill(new(0,-15),new(13,-9),new(10,6),new(0,15),new(-10,6),new(-13,-9));
                Path(new(0,-15),new(13,-9),new(11,3),new(7,10),new(0,15),new(-7,10),new(-11,3),new(-13,-9),new(0,-15));
                Path(new(0,-9),new(0,9)); Path(new(-6,-3),new(6,-3)); break;
            case "potion":
                Fill(new(-10,1),new(10,1),new(10,9),new(5,14),new(-5,14),new(-10,9));
                Path(new(-5,-14),new(5,-14),new(5,-10),new(-5,-10),new(-5,-14));
                Path(new(-4,-10),new(-4,-5),new(-11,1),new(-11,9),new(-6,14),new(6,14),new(11,9),new(11,1),new(4,-5),new(4,-10));
                Path(new(-10,2),new(-4,0),new(4,3),new(10,1)); break;
            case "flee":
                Path(new(-3,14),new(-13,14),new(-13,-14),new(-2,-14));
                Path(new(-5,0),new(15,0),new(7,-8)); Path(new(15,0),new(7,8)); break;
            case "study":
                Path(new(0,12),new(-6,9),new(-15,9),new(-15,-12),new(-6,-12),new(0,-9),new(6,-12),new(15,-12),new(15,9),new(6,9),new(0,12),new(0,-9));
                Path(new(-11,-5),new(-5,-4)); Path(new(11,-5),new(5,-4)); break;
            case "smith":
                Fill(new(-12,-6),new(-3,-15),new(10,-3),new(2,5));
                Path(new(-12,-6),new(-3,-15),new(10,-3),new(2,5),new(-12,-6));
                Path(new(-4,1),new(-14,12),new(-11,15),new(0,3));
                Path(new(7,4),new(12,9)); Path(new(11,1),new(17,2)); break;
            case "inn":
                Path(new(-16,0),new(0,-14),new(16,0));
                Path(new(-11,-4),new(-11,13),new(11,13),new(11,-4));
                Path(new(-4,13),new(-4,1),new(4,1),new(4,13)); break;
            case "trees":
                Path(new(-15,10),new(-8,-9),new(-2,10),new(-15,10)); Path(new(-9,10),new(-9,15));
                Path(new(-3,0),new(5,-16),new(16,9),new(0,9)); Path(new(5,9),new(5,15)); break;
            case "gold":
                pen.DrawCircle(Vector2.Zero, 13, new Color(color,.23f));
                pen.DrawArc(Vector2.Zero, 13, 0, Mathf.Tau, 36, color,2,true);
                Path(new(0,-8),new(5,0),new(0,8),new(-5,0),new(0,-8)); break;
            default: throw new ArgumentException("Unknown crest " + icon);
        }
        pen.DrawSetTransform(Vector2.Zero);
    }
}
