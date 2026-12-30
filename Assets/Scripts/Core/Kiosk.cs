using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// The kiosk itself, built from the same primitives everything else uses. Every surface gets a real
    /// material with a tile size in metres, so nothing in the scene is ever a flat colour fill.
    /// Dimensions are the real ones for a Cairo street food stall: 2.0 m of counter, a 2.15 m roof, and a
    /// worktop at 0.95 m.
    /// </summary>
    public static class Kiosk
    {
        public class Part
        {
            public string Name;
            public string Mat;
            public MeshData Mesh;
        }

        static List<Part> parts;

        static void Add(string name, string mat, MeshData m, Vec3 pos, float yaw = 0f)
        {
            m.Transform(pos, yaw);
            parts.Add(new Part { Name = name, Mat = mat, Mesh = m });
        }

        /// <summary>A single quad with uv 0..1 across it, for a sign face or a poster: the one case where a
        /// texture must fit the surface exactly rather than tile at a real-world size.</summary>
        static MeshData Face(float width, float height, float r, float g, float b)
        {
            var m = new MeshData();
            var n = new Vec3(0, 0, -1);
            float hw = width * 0.5f, hh = height * 0.5f;
            // u runs 1 -> 0 as x goes -hw -> +hw: the camera looks along +Z, so world +X is on the left
            // of the frame, and getting this backwards is what makes an Arabic sign read mirrored
            int a = m.AddVertex(new Vec3(-hw, -hh, 0), n, 1, 1, r, g, b);
            int b2 = m.AddVertex(new Vec3(hw, -hh, 0), n, 0, 1, r, g, b);
            int c = m.AddVertex(new Vec3(hw, hh, 0), n, 0, 0, r, g, b);
            int d = m.AddVertex(new Vec3(-hw, hh, 0), n, 1, 0, r, g, b);
            m.AddQuad(a, d, c, b2);
            return m;
        }

        static MeshData Box(Vec3 size, float edge, int grid = 4)
        {
            return Weld.Cleanup(Weld.Smooth(Boxes.RoundedBox(size, edge, grid), 40f));
        }

        public static List<Part> Build()
        {
            parts = new List<Part>();

            // pavement: tiled slabs with real joints, so the ground is not a sweep
            Add("pavement", "concrete", Ground(24f, 40, 0.6f), Vec3.Zero);

            // kerb along the street edge
            Add("kerb", "concrete", Box(new Vec3(6f, 0.14f, 0.26f), 0.012f), new Vec3(0f, 0.07f, -2.4f));

            // counter body and worktop
            Add("counter", "wood", Box(new Vec3(2.00f, 0.90f, 0.62f), 0.010f), new Vec3(0f, 0.45f, 0f));
            Add("worktop", "steel", Box(new Vec3(2.10f, 0.05f, 0.72f), 0.006f), new Vec3(0f, 0.925f, 0f));

            // front boards: separate boards, not a printed panel
            for (int i = 0; i < 5; i++)
                Add("board" + i, "woodDark", Box(new Vec3(0.365f, 0.86f, 0.022f), 0.008f, 3),
                    new Vec3(-0.76f + i * 0.38f, 0.45f, -0.325f));

            // walls and roof
            Add("wallL", "paint", Box(new Vec3(0.05f, 2.10f, 1.50f), 0.008f), new Vec3(-1.02f, 1.05f, 0.30f));
            Add("wallR", "paint", Box(new Vec3(0.05f, 2.10f, 1.50f), 0.008f), new Vec3(1.02f, 1.05f, 0.30f));
            Add("wallB", "paint", Box(new Vec3(2.04f, 2.10f, 0.05f), 0.008f), new Vec3(0f, 1.05f, 1.02f));
            Add("roof", "steel", Box(new Vec3(2.30f, 0.08f, 1.80f), 0.010f), new Vec3(0f, 2.14f, 0.20f));
            // sign fascia on the front edge of the roof, not a plate floating above it
            Add("sign", "paint", Box(new Vec3(2.30f, 0.32f, 0.06f), 0.010f), new Vec3(0f, 2.02f, -0.80f));
            Add("signFace", "sign", Face(2.20f, 0.28f, 1f, 1f, 1f), new Vec3(0f, 2.02f, -0.832f));
            // warm strip lights under the fascia: an evening stall is lit from inside, not by the sun
            Add("lampL", "lamp", Box(new Vec3(0.62f, 0.05f, 0.10f), 0.006f, 3), new Vec3(-0.62f, 1.72f, -0.55f));
            Add("lampR", "lamp", Box(new Vec3(0.62f, 0.05f, 0.10f), 0.006f, 3), new Vec3(0.62f, 1.72f, -0.55f));

            // fryer on the worktop: a vat sunk into a steel body
            Add("fryer", "steel", Box(new Vec3(0.46f, 0.30f, 0.38f), 0.010f), new Vec3(-0.58f, 1.10f, 0.02f));
            Add("fryerVat", "steelDark", Box(new Vec3(0.34f, 0.10f, 0.28f), 0.008f), new Vec3(-0.58f, 1.24f, 0.02f));

            // trays on the worktop
            for (int i = 0; i < 2; i++)
                Add("tray" + i, "steel", Box(new Vec3(0.40f, 0.035f, 0.30f), 0.006f), new Vec3(0.10f + i * 0.44f, 0.965f, -0.05f));

            // pickle jars
            var jar = Jar();
            for (int i = 0; i < 3; i++)
            {
                var j = Jar();
                Add("jar" + i, i == 1 ? "glassGreen" : "glass", j, new Vec3(0.30f + i * 0.20f, 1.02f, 0.24f));
            }

            // gas cylinder beside the counter
            Add("gas", "paintRed", Cylinder(0.13f, 0.55f, true), new Vec3(1.32f, 0f, -0.30f));

            // street walls so the horizon is not an empty line
            Add("wallBack", "concrete", Box(new Vec3(9.0f, 3.2f, 0.25f), 0.010f), new Vec3(0f, 1.6f, 3.4f));
            Add("wallSide", "concrete", Box(new Vec3(0.25f, 3.0f, 6.0f), 0.010f), new Vec3(3.6f, 1.5f, 0.6f));

            // crates stacked at the side
            Add("crate0", "wood", Box(new Vec3(0.50f, 0.50f, 0.50f), 0.010f, 6), new Vec3(-1.45f, 0.25f, -0.55f), 8f);
            Add("crate1", "wood", Box(new Vec3(0.50f, 0.50f, 0.50f), 0.010f, 6), new Vec3(-1.48f, 0.76f, -0.52f), -6f);

            return parts;
        }

        static MeshData Ground(float size, int tiles, float joint)
        {
            var m = new MeshData();
            var n = new Vec3(0, 1, 0);
            float h = size * 0.5f, step = size / tiles;
            for (int i = 0; i < tiles; i++)
                for (int j = 0; j < tiles; j++)
                {
                    float x0 = -h + i * step, x1 = x0 + step, z0 = -h + j * step, z1 = z0 + step;
                    // a 6 mm gap between slabs: the joint reads at 4 m as a dark line
                    float g = 0.003f;
                    int a = m.AddVertex(new Vec3(x0 + g, 0, z0 + g), n, x0, z0, 1, 1, 1);
                    int b = m.AddVertex(new Vec3(x1 - g, 0, z0 + g), n, x1, z0, 1, 1, 1);
                    int c = m.AddVertex(new Vec3(x1 - g, 0, z1 - g), n, x1, z1, 1, 1, 1);
                    int d = m.AddVertex(new Vec3(x0 + g, 0, z1 - g), n, x0, z1, 1, 1, 1);
                    m.AddQuad(a, d, c, b);
                }
            return m;
        }

        static MeshData Jar()
        {
            var profile = new List<Vec2>
            {
                new Vec2(0.004f, 0.000f), new Vec2(0.045f, 0.000f), new Vec2(0.048f, 0.010f),
                new Vec2(0.048f, 0.130f), new Vec2(0.044f, 0.150f), new Vec2(0.030f, 0.160f),
                new Vec2(0.031f, 0.175f), new Vec2(0.031f, 0.185f)
            };
            return Weld.Cleanup(Weld.Smooth(MeshBuilder.Lathe(profile, 20, 0.62f, 0.72f, 0.55f), 40f));
        }

        static MeshData Cylinder(float radius, float height, bool dome)
        {
            var profile = new List<Vec2> { new Vec2(0.004f, 0f), new Vec2(radius, 0f) };
            profile.Add(new Vec2(radius, height * 0.55f));
            if (dome)
            {
                for (int i = 1; i <= 5; i++)
                {
                    float a = (float)(i / 5.0 * Math.PI / 2);
                    profile.Add(new Vec2(radius * (float)Math.Cos(a), height * 0.55f + height * 0.35f * (float)Math.Sin(a)));
                }
                profile.Add(new Vec2(0.035f, height * 0.90f));
            }
            else profile.Add(new Vec2(radius, height));
            return Weld.Cleanup(Weld.Smooth(MeshBuilder.Lathe(profile, 20, 0.72f, 0.20f, 0.14f), 40f));
        }
    }
}
