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

        /// <summary>A quad lying flat on a surface, uv 0..1 across it, normal up. For anything that
        /// is printed on paper and put down: a slip, a receipt, a ticket.</summary>
        static MeshData FlatFace(float width, float depth, float r, float g, float b)
        {
            var m = new MeshData();
            var n = new Vec3(0, 1, 0);
            float hw = width * 0.5f, hd = depth * 0.5f;
            int a = m.AddVertex(new Vec3(-hw, 0, -hd), n, 0f, 1f, r, g, b);
            int b2 = m.AddVertex(new Vec3(hw, 0, -hd), n, 1f, 1f, r, g, b);
            int c = m.AddVertex(new Vec3(hw, 0, hd), n, 1f, 0f, r, g, b);
            int d = m.AddVertex(new Vec3(-hw, 0, hd), n, 0f, 0f, r, g, b);
            m.AddQuad(a, d, c, b2);   // wound so the normal is +Y, matching the shading normal
            return m;
        }

        /// <summary>A single quad with uv 0..1 across it, for a sign face or a poster: the one case where a
        /// texture must fit the surface exactly rather than tile at a real-world size.</summary>
        static MeshData Face(float width, float height, float r, float g, float b, bool metreUv = false)
        {
            var m = new MeshData();
            var n = new Vec3(0, 0, -1);
            float hw = width * 0.5f, hh = height * 0.5f;
            // u runs 1 -> 0 as x goes -hw -> +hw: the camera looks along +Z, so world +X is on the left
            // of the frame, and getting this backwards is what makes an Arabic sign read mirrored
            float u0 = metreUv ? -hw : 1f, u1 = metreUv ? hw : 0f;
            float v0 = metreUv ? -hh : 1f, v1 = metreUv ? hh : 0f;
            int a = m.AddVertex(new Vec3(-hw, -hh, 0), n, u0, v0, r, g, b);
            int b2 = m.AddVertex(new Vec3(hw, -hh, 0), n, u1, v0, r, g, b);
            int c = m.AddVertex(new Vec3(hw, hh, 0), n, u1, v1, r, g, b);
            int d = m.AddVertex(new Vec3(-hw, hh, 0), n, u0, v1, r, g, b);
            m.AddQuad(a, d, c, b2);
            return m;
        }

        static MeshData Box(Vec3 size, float edge, int grid = 4)
        {
            return Weld.Cleanup(Weld.Smooth(Boxes.RoundedBox(size, edge, grid), 40f));
        }

        /// <summary>The stall with nobody at the counter.</summary>
        public static List<Part> Build()
        {
            return Build(-1, false);
        }

        /// <summary>The same stall, with a customer at the counter when one is there. `variant`
        /// picks which person he is, so the counter never wears the same silhouette twice; `holdNote`
        /// puts the banknote in his hand for the moment he pays.</summary>
        public static List<Part> Build(int variant, bool holdNote)
        {
            return Build(variant, holdNote, -1);
        }

        /// <summary>The same stall with the queue: `waitingVariant` puts the next customer back down
        /// the pavement, so a frame shows a queue and not a single man at a counter.</summary>
        public static List<Part> Build(int variant, bool holdNote, int waitingVariant)
        {
            parts = new List<Part>();

            // ---- street
            Add("subfloor", "groundDark", Box(new Vec3(24f, 0.06f, 24f), 0.004f), new Vec3(0f, -0.045f, 0f));
            Add("pavement", "concrete", Ground(24f, 40, 0.6f), Vec3.Zero);
            Add("kerb", "concrete", Box(new Vec3(6f, 0.14f, 0.26f), 0.012f), new Vec3(0f, 0.07f, -2.4f));
            Add("wallBack", "concrete2", Box(new Vec3(9.0f, 3.2f, 0.25f), 0.010f), new Vec3(0f, 1.6f, 3.4f));
            Add("wallSide", "concrete3", Box(new Vec3(0.25f, 3.0f, 6.0f), 0.010f), new Vec3(3.6f, 1.5f, 0.6f));
            Add("wallFar", "concrete", Box(new Vec3(0.25f, 3.4f, 7.0f), 0.010f), new Vec3(-4.2f, 1.7f, 0.4f));
            Add("plinthBack", "concrete3", Box(new Vec3(9.0f, 0.45f, 0.30f), 0.010f), new Vec3(0f, 0.22f, 3.36f));
            Add("plinthSide", "concrete2", Box(new Vec3(0.30f, 0.45f, 6.0f), 0.010f), new Vec3(3.56f, 0.22f, 0.6f));
            Add("downpipe", "steelDark", CylinderAt(0.045f, 2.6f, 3.42f, 0f, 1.9f), Vec3.Zero);
            Add("cable", "steelDark", Box(new Vec3(8.6f, 0.022f, 0.022f), 0.004f, 2), new Vec3(0f, 2.62f, 3.24f));

            // ---- the stall box
            Add("counter", "paintGreen", Box(new Vec3(2.00f, 0.90f, 0.62f), 0.010f), new Vec3(0f, 0.45f, 0f));
            Add("worktop", "steel", Box(new Vec3(2.10f, 0.05f, 0.72f), 0.006f), new Vec3(0f, 0.925f, 0f));

            // front: one painted material, with a kick plate and wear at the bottom where crates hit it
            Add("frontPanel", "paintGreen", Face(1.98f, 0.86f, 1f, 1f, 1f, true), new Vec3(0f, 0.45f, -0.335f));
            Add("trimL", "steelDark", Box(new Vec3(0.03f, 0.88f, 0.03f), 0.006f), new Vec3(-0.99f, 0.45f, -0.330f));
            Add("trimR", "steelDark", Box(new Vec3(0.03f, 0.88f, 0.03f), 0.006f), new Vec3(0.99f, 0.45f, -0.330f));
            Add("kick", "steelDark", Box(new Vec3(1.98f, 0.10f, 0.03f), 0.006f), new Vec3(0f, 0.06f, -0.332f));

            // side walls with corner posts, so the opening is a frame rather than a hole
            Add("wallL", "paintGreen", Box(new Vec3(0.10f, 2.10f, 1.40f), 0.008f), new Vec3(-1.02f, 1.05f, 0.36f));
            Add("wallR", "paintGreen", Box(new Vec3(0.10f, 2.10f, 1.40f), 0.008f), new Vec3(1.02f, 1.05f, 0.36f));
            Add("wallB", "paintCream", Box(new Vec3(2.04f, 2.10f, 0.05f), 0.008f), new Vec3(0f, 1.05f, 1.02f));
            Add("postL", "steelDark", Box(new Vec3(0.07f, 2.10f, 0.07f), 0.006f), new Vec3(-1.00f, 1.05f, -0.44f));
            Add("postR", "steelDark", Box(new Vec3(0.07f, 2.10f, 0.07f), 0.006f), new Vec3(1.00f, 1.05f, -0.44f));
            Add("roof", "steel", Box(new Vec3(2.30f, 0.08f, 1.80f), 0.010f), new Vec3(0f, 2.14f, 0.20f));
            Add("sign", "paintCream", Box(new Vec3(2.30f, 0.32f, 0.06f), 0.010f), new Vec3(0f, 2.02f, -0.80f));
            Add("signFace", "sign", Face(2.20f, 0.28f, 1f, 1f, 1f), new Vec3(0f, 2.02f, -0.832f));

            // warm strip lights: a kiosk at night is a pool of light, not a lit stage
            Add("lampL", "lamp", Box(new Vec3(0.62f, 0.05f, 0.10f), 0.006f, 3), new Vec3(-0.72f, 1.86f, -0.55f));
            Add("lampR", "lamp", Box(new Vec3(0.62f, 0.05f, 0.10f), 0.006f, 3), new Vec3(0.72f, 1.86f, -0.55f));

            // ---- interior: the part he will look straight into
            // back shelf with jars, tins and the tea corner
            Add("shelfA", "steelDark", Box(new Vec3(1.90f, 0.03f, 0.28f), 0.006f), new Vec3(0f, 1.55f, 0.86f));
            Add("shelfB", "steelDark", Box(new Vec3(1.90f, 0.03f, 0.28f), 0.006f), new Vec3(0f, 1.18f, 0.86f));
            for (int i = 0; i < 6; i++)
            {
                Add("tin" + i, i % 2 == 0 ? "tinRed" : "tinGold",
                    CylinderAt(0.045f, 0.13f, -0.80f + i * 0.32f, 1.57f, 0.86f), Vec3.Zero);
            }
            for (int i = 0; i < 4; i++)
                Add("jarShelf" + i, i == 3 ? "glassGreen" : "glass",
                    CylinderAt(0.048f, 0.19f, -0.72f + i * 0.42f, 1.20f, 0.86f), Vec3.Zero);

            // tea corner: kettle and stacked glasses on the worktop
            Add("kettle", "steel", CylinderAt(0.075f, 0.16f, -0.86f, 0.95f, 0.10f), Vec3.Zero);
            for (int i = 0; i < 3; i++)
                Add("glass" + i, "glass", CylinderAt(0.032f, 0.075f, -0.62f + i * 0.09f, 0.95f, -0.02f), Vec3.Zero);

            // fryer: body, oil vat, basket, and a basket handle so it reads as a fryer
            Add("fryer", "steelDark", Box(new Vec3(0.46f, 0.30f, 0.38f), 0.010f), new Vec3(-0.58f, 1.10f, 0.02f));
            Add("fryerVat", "oil", Box(new Vec3(0.36f, 0.09f, 0.30f), 0.008f), new Vec3(-0.58f, 1.24f, 0.02f));
            Add("fryerBasket", "steel", Box(new Vec3(0.30f, 0.10f, 0.24f), 0.006f), new Vec3(-0.58f, 1.30f, 0.02f));
            Add("fryerHandle", "steel", Box(new Vec3(0.04f, 0.04f, 0.30f), 0.006f), new Vec3(-0.58f, 1.34f, -0.18f));

            // six pieces in the basket. They are real geometry so the press has something to act on:
            // the same six are re-coloured raw -> golden -> black by the loop's doneness, and they
            // travel with the basket when it comes out of the oil.
            for (int i = 0; i < 6; i++)
                Add("fryerItem" + i, "foodRaw",
                    Sphere(0.031f + (i % 3) * 0.0015f),
                    new Vec3(-0.58f + (i % 3 - 1) * 0.082f, 1.352f, 0.02f + (i / 3 - 0.5f) * 0.085f),
                    i * 37f);

            // trays with food, each one a different thing so the row is not a copy
            Tray("tray0", 0.10f, -0.08f);
            Tray("tray1", 0.56f, -0.08f);
            Tray("tray2", 0.10f, 0.26f);
            for (int i = 0; i < 3; i++)
                Add("loaf" + i, "foodBread", Loaf(0.26f), new Vec3(0.02f + i * 0.09f, 0.99f, -0.08f), 62f + i * 7f);
            Add("ful", "foodDark", Box(new Vec3(0.30f, 0.055f, 0.20f), 0.012f), new Vec3(0.56f, 0.99f, -0.08f));
            for (int i = 0; i < 5; i++)
                Add("tameya" + i, "foodFried", Sphere(0.032f), new Vec3(0.42f + (i % 3) * 0.07f, 1.00f, 0.20f + (i / 3) * 0.07f), 0f);
            Add("salad", "foodGreen", Box(new Vec3(0.26f, 0.05f, 0.18f), 0.010f), new Vec3(0.14f, 0.99f, 0.26f));

            // bread rack beside the counter
            Add("rackPost0", "steelDark", Box(new Vec3(0.04f, 1.30f, 0.04f), 0.005f), new Vec3(-1.24f, 0.65f, 0.30f));
            Add("rackPost1", "steelDark", Box(new Vec3(0.04f, 1.30f, 0.04f), 0.005f), new Vec3(-1.24f, 0.65f, 0.78f));
            Add("rackShelf0", "steelDark", Box(new Vec3(0.42f, 0.025f, 0.46f), 0.005f), new Vec3(-1.24f, 0.62f, 0.54f));
            Add("rackShelf1", "steelDark", Box(new Vec3(0.42f, 0.025f, 0.46f), 0.005f), new Vec3(-1.24f, 1.02f, 0.54f));
            for (int i = 0; i < 4; i++)
                Add("rackLoaf" + i, "foodBread", Loaf(0.24f), new Vec3(-1.30f + (i % 2) * 0.12f, 0.66f + (i / 2) * 0.40f, 0.40f), 88f);

            // fridge, till and cups
            Add("fridge", "paintCream", Box(new Vec3(0.54f, 1.34f, 0.56f), 0.010f), new Vec3(1.42f, 0.67f, 0.56f));
            Add("fridgeFrameT", "steelDark", Box(new Vec3(0.50f, 0.03f, 0.04f), 0.005f), new Vec3(1.42f, 1.30f, 0.275f));
            Add("fridgeFrameB", "steelDark", Box(new Vec3(0.50f, 0.03f, 0.04f), 0.005f), new Vec3(1.42f, 0.06f, 0.275f));
            Add("fridgeFrameL", "steelDark", Box(new Vec3(0.03f, 1.22f, 0.04f), 0.005f), new Vec3(1.18f, 0.68f, 0.275f));
            Add("fridgeFrameR", "steelDark", Box(new Vec3(0.03f, 1.22f, 0.04f), 0.005f), new Vec3(1.66f, 0.68f, 0.275f));
            Add("fridgeDoor", "paintCream", Box(new Vec3(0.46f, 1.18f, 0.02f), 0.006f), new Vec3(1.42f, 0.68f, 0.295f));
            Add("fridgeHandle", "steel", Box(new Vec3(0.035f, 0.40f, 0.035f), 0.005f), new Vec3(1.62f, 0.72f, 0.255f));
            Add("fridgeWin", "glass", Face(0.22f, 0.34f, 1f, 1f, 1f), new Vec3(1.30f, 0.86f, 0.288f));
            Add("till", "steelDark", Box(new Vec3(0.26f, 0.16f, 0.24f), 0.008f), new Vec3(0.86f, 1.03f, 0.18f));
            Add("tillScreen", "screen", Face(0.20f, 0.12f, 1f, 1f, 1f), new Vec3(0.86f, 1.12f, 0.055f));
            for (int i = 0; i < 4; i++)
                Add("cup" + i, "paper", CylinderAt(0.035f, 0.10f, 1.02f, 0.95f + i * 0.10f, 0.30f), Vec3.Zero);

            // price board on the back wall
            // hung in front of the shelves rather than on the back wall: nothing may stand in front of a price board
            // Price board OUTSIDE the opening, hung from the header under the name sign and facing the
            // street. Inside the stall there is no room for it: the roof is at 2.10 m, the vendor is
            // 1.74 m, and any board that clears his head has to go above the roof. Here nothing can
            // stand in front of it, because the counter is behind it and the street is in front, and
            // the interior light spills up onto its underside.
            Add("ticketSlip", "ticketPaper", FlatFace(0.32f, 0.18f, 1f, 1f, 1f), new Vec3(-0.18f, 0.952f, -0.14f), 10f);
            Add("priceBoard", "menu", Face(0.95f, 0.70f, 1f, 1f, 1f), new Vec3(0.62f, 1.495f, -0.845f));
            // the board's back, seen from inside the stall: a plain painted panel, not the menu read
            // through the paper backwards. The player stands behind the counter and sees this side.
            Add("priceBoardBack", "paintGreen", Face(0.95f, 0.70f, 1f, 1f, 1f), new Vec3(0.62f, 1.495f, -0.838f), 180f);
            Add("boardHangL", "steelDark", Box(new Vec3(0.015f, 0.14f, 0.015f), 0.004f, 2), new Vec3(0.22f, 1.915f, -0.845f));
            Add("boardHangR", "steelDark", Box(new Vec3(0.015f, 0.14f, 0.015f), 0.004f, 2), new Vec3(1.02f, 1.915f, -0.845f));

            // ---- outside
            Add("gas", "paintRed", Cylinder(0.13f, 0.55f, true), new Vec3(1.32f, 0f, -0.30f));
            Add("crate0", "wood", Box(new Vec3(0.50f, 0.50f, 0.50f), 0.010f, 6), new Vec3(-1.52f, 0.25f, -0.70f), 8f);
            Add("crate1", "wood", Box(new Vec3(0.50f, 0.50f, 0.50f), 0.010f, 6), new Vec3(-1.55f, 0.76f, -0.66f), -6f);
            Add("bin", "steelDark", CylinderAt(0.18f, 0.52f, 1.62f, 0f, -0.95f), Vec3.Zero);

            Ao.Bake(parts, 0.50f, 0.22f);
            parts.AddRange(People.Build());
            if (variant >= 0)
                People.AddCustomer(parts, variant, new Vec3(-0.62f, 0f, -1.95f), 8f, holdNote);
            if (waitingVariant >= 0)
                People.AddCustomer(parts, waitingVariant, new Vec3(0.33f, 0f, -3.10f), 8f, false, "customerB");

            return parts;
        }

        static void Tray(string name, float x, float z)
        {
            Add(name + "Base", "steel", Box(new Vec3(0.42f, 0.020f, 0.30f), 0.005f), new Vec3(x, 0.958f, z));
            Add(name + "RimA", "steel", Box(new Vec3(0.42f, 0.030f, 0.020f), 0.005f), new Vec3(x, 0.975f, z - 0.14f));
            Add(name + "RimB", "steel", Box(new Vec3(0.42f, 0.030f, 0.020f), 0.005f), new Vec3(x, 0.975f, z + 0.14f));
            Add(name + "RimC", "steel", Box(new Vec3(0.020f, 0.030f, 0.30f), 0.005f), new Vec3(x - 0.20f, 0.975f, z));
            Add(name + "RimD", "steel", Box(new Vec3(0.020f, 0.030f, 0.30f), 0.005f), new Vec3(x + 0.20f, 0.975f, z));
        }

        static MeshData CylinderAt(float radius, float height, float x, float y, float z)
        {
            var m = Cylinder(radius, height, false);
            m.Transform(new Vec3(x, y, z), 0f);
            return m;
        }

        static MeshData Loaf(float length)
        {
            var path = new List<Vec3>();
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                path.Add(new Vec3(0f, 0.028f + 0.012f * (float)Math.Sin(t * Math.PI), -length * 0.5f + length * t));
            }
            var rad = new List<float> { length * 0.10f, length * 0.15f, length * 0.17f, length * 0.17f, length * 0.16f, length * 0.14f, length * 0.09f };
            var m = MeshBuilder.Sweep(path, rad, 14, 0.62f, 0.62f, 0.45f, 0.26f, t => 0.05f * (float)Math.Sin(t * 2.3f));
            return Weld.Cleanup(Weld.Smooth(m, 40f));
        }

        static MeshData Sphere(float radius)
        {
            var profile = new List<Vec2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = (float)(Math.PI * i / 6.0);
                profile.Add(new Vec2(radius * (float)Math.Sin(a) + 0.001f, radius * (float)(1 - Math.Cos(a))));
            }
            return Weld.Cleanup(Weld.Smooth(MeshBuilder.Lathe(profile, 12, 0.55f, 0.40f, 0.22f), 40f));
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
