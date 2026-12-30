using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// A box whose edges are rounded, built as the Minkowski sum of an inner box and a sphere: each point
    /// of a cube grid is pushed out to the nearest point of the rounded surface, so the surface is exact
    /// and the winding is right by construction. A box that reads as a box at 4 m is the single most
    /// common failure in a procedural scene, and the edge is what fixes it: at 3.61 mm per pixel a 10 mm
    /// edge is 2.8 px and reads as a light line, while a 5 mm edge is 1.4 px and reads as nothing.
    /// </summary>
    public static class Boxes
    {
        // face axis, sign, and the two in-plane directions ordered so cross(du, dv) points outward
        static readonly int[][] Faces = {
            new[]{0, 1}, new[]{0,-1}, new[]{1, 1}, new[]{1,-1}, new[]{2, 1}, new[]{2,-1}
        };

        static void Frame(int axis, int sign, out Vec3 n, out Vec3 du, out Vec3 dv)
        {
            if (axis == 0 && sign > 0) { n = new Vec3(1,0,0); du = new Vec3(0,1,0); dv = new Vec3(0,0,1); return; }
            if (axis == 0)             { n = new Vec3(-1,0,0); du = new Vec3(0,0,1); dv = new Vec3(0,1,0); return; }
            if (axis == 1 && sign > 0) { n = new Vec3(0,1,0); du = new Vec3(0,0,1); dv = new Vec3(1,0,0); return; }
            if (axis == 1)             { n = new Vec3(0,-1,0); du = new Vec3(1,0,0); dv = new Vec3(0,0,1); return; }
            if (sign > 0)              { n = new Vec3(0,0,1); du = new Vec3(1,0,0); dv = new Vec3(0,1,0); return; }
            n = new Vec3(0,0,-1); du = new Vec3(0,1,0); dv = new Vec3(1,0,0);
        }

        public static MeshData RoundedBox(Vec3 size, float edge, int grid, float r = 0.6f, float g = 0.5f, float b = 0.4f)
        {
            var m = new MeshData();
            Vec3 half = new Vec3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f);
            float maxEdge = Math.Min(half.x, Math.Min(half.y, half.z)) * 0.999f;
            if (edge > maxEdge) edge = maxEdge;
            Vec3 inner = new Vec3(half.x - edge, half.y - edge, half.z - edge);

            // grid coordinates clustered towards the border, where the curvature is
            var t = new float[grid + 1];
            for (int i = 0; i <= grid; i++) t[i] = 0.5f - 0.5f * (float)Math.Cos(Math.PI * i / grid);

            foreach (var f in Faces)
            {
                Frame(f[0], f[1], out Vec3 n, out Vec3 du, out Vec3 dv);
                int start = m.VertexCount;
                for (int i = 0; i <= grid; i++)
                    for (int j = 0; j <= grid; j++)
                    {
                        float a = (t[i] * 2f - 1f), c = (t[j] * 2f - 1f);
                        Vec3 q = n * (f[0] == 0 ? half.x : f[0] == 1 ? half.y : half.z)
                               + du * (a * (f[0] == 0 ? half.y : f[0] == 1 ? half.z : half.x))
                               + dv * (c * (f[0] == 0 ? half.z : f[0] == 1 ? half.x : half.y));
                        Vec3 clamped = new Vec3(Clamp(q.x, -inner.x, inner.x), Clamp(q.y, -inner.y, inner.y), Clamp(q.z, -inner.z, inner.z));
                        Vec3 d = q - clamped;
                        Vec3 dir = d.Length > 1e-6f ? d.Normalized : n;
                        // UVs in metres from the world position on the face, so a 0.5 m face and a
                        // 2 m face show the same texture density; the material's tile size divides it
                        float uu = f[0] == 0 ? q.z : q.x;
                        float vv = f[0] == 0 ? q.y : (f[0] == 1 ? q.z : q.y);
                        m.AddVertex(clamped + dir * edge, dir, uu, vv, r, g, b);
                    }
                for (int i = 0; i < grid; i++)
                    for (int j = 0; j < grid; j++)
                    {
                        int a = start + i * (grid + 1) + j, b2 = a + 1, c2 = a + (grid + 1), d2 = c2 + 1;
                        m.AddQuad(a, c2, d2, b2);
                    }
            }
            return m;
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
