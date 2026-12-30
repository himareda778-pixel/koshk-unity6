using System;
using System.Collections.Generic;
using Koshk.Core;

static class Program
{
    static void Report(string name, MeshData m)
    {
        Console.WriteLine($"{name,-8} verts={m.VertexCount,5} tris={m.TriangleCount,5} windingErrors={Weld.WindingErrors(m),3} outward={Weld.OutwardFraction(m),4:0.00} maxNormalError={Weld.MaxNormalError(m),6:0.0}deg maxFaceAngle={Weld.MaxSeamDegrees(m),6:0.0}deg");
    }

    static void Main()
    {
        float pxPerM = 1280f / (2f * 4f * (float)Math.Tan(60f * Math.PI / 360f));
        Console.WriteLine($"pixel budget at 4 m, 1280 px, 60 deg: {1000f / pxPerM:0.00} mm per pixel");

        var crate = Weld.Smooth(Boxes.RoundedBox(new Vec3(0.5f, 0.5f, 0.5f), 0.010f, 6, 0.55f, 0.42f, 0.28f), 40f);
        Report("crate", crate);
        Console.WriteLine($"         edge 10 mm = {0.010f * pxPerM:0.0} px at 4 m");

        var crateSharp = Weld.Smooth(Boxes.RoundedBox(new Vec3(0.5f, 0.5f, 0.5f), 0.002f, 6), 40f);
        Report("sharp", crateSharp);
        Console.WriteLine($"         edge 2 mm = {0.002f * pxPerM:0.0} px at 4 m (should read as a cube)");

        var profile = new List<Vec2> {
            new Vec2(0.000f, 0.000f), new Vec2(0.035f, 0.000f), new Vec2(0.038f, 0.020f),
            new Vec2(0.038f, 0.120f), new Vec2(0.030f, 0.160f), new Vec2(0.017f, 0.180f),
            new Vec2(0.020f, 0.210f), new Vec2(0.019f, 0.230f)
        };
        Report("bottle", Weld.Smooth(MeshBuilder.Lathe(profile, 24, 0.30f, 0.42f, 0.22f), 40f));

        var path = new List<Vec3>();
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f;
            path.Add(new Vec3(0f, 0.03f + 0.012f * (float)Math.Sin(t * Math.PI), -0.15f + 0.30f * t));
        }
        var rad = new List<float> { 0.030f, 0.045f, 0.052f, 0.052f, 0.050f, 0.044f, 0.028f };
        var loaf = Weld.Smooth(MeshBuilder.Sweep(path, rad, 16, 0.62f, 0.62f, 0.45f, 0.26f, t => 0.06f * (float)Math.Sin(t * 2.3f)), 40f);
        Report("loaf", loaf);
        Console.WriteLine($"         loaf 30 cm at 4 m = {0.30f * pxPerM:0} px wide");
    }
}
