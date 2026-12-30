using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// Vertex-colour ambient occlusion. A scene built at runtime cannot bake a lightmap (Lightmapping.Bake
    /// is editor-only), so the fallback the notes name is exactly this: cast a few rays per vertex against
    /// the scene's own bounds and darken where the geometry crowds. Corners that do not darken are the
    /// single biggest reason a procedural interior reads as a stage set.
    /// </summary>
    public static class Ao
    {
        struct Box { public Vec3 Min, Max; }

        static Box Bounds(MeshData m)
        {
            Vec3 lo = m.V[0], hi = m.V[0];
            for (int i = 1; i < m.V.Count; i++)
            {
                Vec3 p = m.V[i];
                if (p.x < lo.x) lo.x = p.x; if (p.y < lo.y) lo.y = p.y; if (p.z < lo.z) lo.z = p.z;
                if (p.x > hi.x) hi.x = p.x; if (p.y > hi.y) hi.y = p.y; if (p.z > hi.z) hi.z = p.z;
            }
            return new Box { Min = lo - new Vec3(0.001f, 0.001f, 0.001f), Max = hi + new Vec3(0.001f, 0.001f, 0.001f) };
        }

        static bool Hit(Box b, Vec3 o, Vec3 d, float maxT)
        {
            float tmin = 0f, tmax = maxT;
            for (int a = 0; a < 3; a++)
            {
                float oo = a == 0 ? o.x : a == 1 ? o.y : o.z;
                float dd = a == 0 ? d.x : a == 1 ? d.y : d.z;
                float lo = a == 0 ? b.Min.x : a == 1 ? b.Min.y : b.Min.z;
                float hi = a == 0 ? b.Max.x : a == 1 ? b.Max.y : b.Max.z;
                if (Math.Abs(dd) < 1e-6f) { if (oo < lo || oo > hi) return false; continue; }
                float t0 = (lo - oo) / dd, t1 = (hi - oo) / dd;
                if (t0 > t1) { float t = t0; t0 = t1; t1 = t; }
                if (t0 > tmin) tmin = t0;
                if (t1 < tmax) tmax = t1;
                if (tmin > tmax) return false;
            }
            return true;
        }

        public static float Bake(IList<Kiosk.Part> parts, float strength = 0.72f, float reach = 1.1f, int rays = 10)
        {
            var boxes = new Box[parts.Count];
            for (int i = 0; i < parts.Count; i++) boxes[i] = Bounds(parts[i].Mesh);

            var dirs = new Vec3[rays];
            for (int i = 0; i < rays; i++)
            {
                float phi = (float)(Math.Acos(1.0 - (i + 0.5) / rays));
                float theta = (float)(i * 2.399963);
                dirs[i] = new Vec3((float)(Math.Sin(phi) * Math.Cos(theta)), (float)Math.Cos(phi), (float)(Math.Sin(phi) * Math.Sin(theta)));
            }

            float darkest = 1f;
            for (int pi = 0; pi < parts.Count; pi++)
            {
                MeshData m = parts[pi].Mesh;
                for (int v = 0; v < m.V.Count; v++)
                {
                    Vec3 n = m.N[v].Normalized;
                    Vec3 up = Math.Abs(n.y) < 0.9f ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
                    Vec3 t = Vec3.Cross(up, n).Normalized;
                    Vec3 b = Vec3.Cross(n, t);
                    Vec3 o = m.V[v] + n * 0.003f;
                    int hits = 0;
                    for (int r = 0; r < rays; r++)
                    {
                        Vec3 d = dirs[r];
                        Vec3 w = (t * d.x + n * d.y + b * d.z).Normalized;
                        for (int bi = 0; bi < boxes.Length; bi++)
                        {
                            if (bi == pi) continue;
                            if (Hit(boxes[bi], o, w, reach)) { hits++; break; }
                        }
                    }
                    float ao = 1f - strength * (float)hits / rays;
                    if (ao < darkest) darkest = ao;
                    m.C[v * 3] *= ao; m.C[v * 3 + 1] *= ao; m.C[v * 3 + 2] *= ao;
                }
            }
            return darkest;
        }
    }
}
