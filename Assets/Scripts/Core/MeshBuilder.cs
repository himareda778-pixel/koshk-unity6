using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// Mesh generators. The rule that decides whether an object reads as a real thing or as a box is
    /// normal continuity, not polygon count: a surface meant to look smooth shares its vertices, a
    /// hard edge exists only where the face angle passes a threshold. Every generator here shares
    /// vertices along the direction that should read smooth and duplicates only at genuine seams.
    /// </summary>
    public static class MeshBuilder
    {
        public const float HardEdgeDegrees = 40f;

        /// <summary>Surface of revolution. The seam column is duplicated so UVs stay continuous while
        /// the normals stay analytically continuous across it (a shared normal, not a hard edge).</summary>
        public static MeshData Lathe(IList<Vec2> profile, int segments, float r = 0.82f, float g = 0.8f, float b = 0.76f)
        {
            var m = new MeshData();
            int rows = profile.Count;
            int cols = segments + 1;
            for (int i = 0; i < rows; i++)
            {
                Vec2 p = profile[i];
                // analytic profile normal: rotate the 2D tangent by 90 degrees
                Vec2 prev = profile[Math.Max(0, i - 1)], next = profile[Math.Min(rows - 1, i + 1)];
                Vec2 tan = new Vec2(next.x - prev.x, next.y - prev.y).Normalized;
                Vec2 nrm = new Vec2(tan.y, -tan.x);
                for (int j = 0; j <= segments; j++)
                {
                    float a = (float)(j % segments) / segments * 6.2831853f;
                    float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                    var pos = new Vec3(p.x * ca, p.y, p.x * sa);
                    var n = new Vec3(nrm.x * ca, nrm.y, nrm.x * sa).Normalized;
                    m.AddVertex(pos, n, (float)j / segments * 6.2831853f * Math.Max(0.001f, p.x), p.y, r, g, b);
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = i * cols + j, bb = a + 1, c = (i + 1) * cols + j, d = c + 1;
                    m.AddQuad(a, c, d, bb);
                }
            return m;
        }

        /// <summary>Sweep a cross-section along a path with a per-point radius, using a parallel-transport
        /// frame so the tube does not twist. Bread, bags and cloth shells all come out of this.</summary>
        public static MeshData Sweep(IList<Vec3> path, IList<float> radius, int segments, float flatten,
                                     float r = 0.7f, float g = 0.55f, float b = 0.35f, Func<float, float> noise = null)
        {
            var m = new MeshData();
            int rows = path.Count, cols = segments + 1;
            var frames = new Vec3[rows];
            Vec3 prevUp = Vec3.Up;
            for (int i = 0; i < rows; i++)
            {
                Vec3 dir = (path[Math.Min(rows - 1, i + 1)] - path[Math.Max(0, i - 1)]).Normalized;
                Vec3 right = Vec3.Cross(prevUp, dir).Normalized;
                if (right.Length < 1e-4f) right = Vec3.Cross(new Vec3(1, 0, 0), dir).Normalized;
                prevUp = Vec3.Cross(dir, right).Normalized;
                frames[i] = right;
            }
            for (int i = 0; i < rows; i++)
            {
                Vec3 dir = (path[Math.Min(rows - 1, i + 1)] - path[Math.Max(0, i - 1)]).Normalized;
                Vec3 right = frames[i];
                Vec3 up = Vec3.Cross(dir, right).Normalized;
                float t = (float)i / (rows - 1);
                for (int j = 0; j <= segments; j++)
                {
                    float a = (float)(j % segments) / segments * 6.2831853f;
                    float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                    float rad = radius[i] * (noise == null ? 1f : 1f + noise(t * 6f + j * 0.7f));
                    Vec3 off = right * (ca * rad) + up * (sa * rad * flatten);
                    Vec3 n = (right * ca + up * (sa / Math.Max(0.05f, flatten))).Normalized;
                    m.AddVertex(path[i] + off, n, (float)j / segments * 6.2831853f * Math.Max(0.001f, rad), path[i].z, r, g, b);
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = i * cols + j, bb = a + 1, c = (i + 1) * cols + j, d = c + 1;
                    m.AddQuad(a, c, d, bb);
                }
            return m;
        }

        /// <summary>
        /// Box with a rounded edge. The edge is the whole point: at 4 m on a 1280 frame one pixel is
        /// 3.6 mm, so a chamfer under about 7 mm is under two pixels and does not read as a light line.
        /// Segments are chosen so each step stays under the hard-edge threshold, which is what makes the
        /// highlight run along the edge instead of breaking into flat facets.
        /// </summary>
        public static MeshData RoundedBox(Vec3 size, float edge, int segments, float r = 0.6f, float g = 0.5f, float b = 0.4f)
        {
            var m = new MeshData();
            float hx = size.x * 0.5f - edge, hy = size.y * 0.5f - edge, hz = size.z * 0.5f - edge;
            if (hx < 0.001f) hx = 0.001f;
            if (hy < 0.001f) hy = 0.001f;
            if (hz < 0.001f) hz = 0.001f;
            int n = segments;
            // 8 corner patches, each a spherical octant of radius edge around (+-hx, +-hy, +-hz)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        int start = m.VertexCount;
                        for (int i = 0; i <= n; i++)
                            for (int j = 0; j <= n; j++)
                            {
                                double phi = Math.PI * 0.5 * i / n, theta = Math.PI * 0.5 * j / n;
                                var dir = new Vec3((float)(Math.Cos(phi) * Math.Cos(theta)) * sx,
                                                   (float)(Math.Sin(theta)) * sy,
                                                   (float)(Math.Cos(phi) * Math.Sin(theta)) * sz).Normalized;
                                var pos = new Vec3(sx * hx, sy * hy, sz * hz) + dir * edge;
                                m.AddVertex(pos, dir, (float)i / n, (float)j / n, r, g, b);
                            }
                        for (int i = 0; i < n; i++)
                            for (int j = 0; j < n; j++)
                            {
                                int a = start + i * (n + 1) + j, bb = a + 1, c = a + (n + 1), d = c + 1;
                                if (sx * sy * sz > 0) m.AddQuad(a, bb, d, c); else m.AddQuad(a, c, d, bb);
                            }
                    }
            // 12 edge cylinders and 6 faces: build as a single "extruded rounded rectangle" per axis.
            // For clarity and robustness the flat faces are added as inset quads; the gap between a face
            // and the corner patches is filled by the edge strips below.
            for (int axis = 0; axis < 3; axis++)
            {
                for (int s1 = -1; s1 <= 1; s1 += 2)
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                        AddEdgeStrip(m, axis, s1, s2, hx, hy, hz, edge, n, r, g, b);
            }
            AddFace(m, 0, 1, hx, hy, hz, r, g, b);
            AddFace(m, 0, -1, hx, hy, hz, r, g, b);
            AddFace(m, 1, 1, hx, hy, hz, r, g, b);
            AddFace(m, 1, -1, hx, hy, hz, r, g, b);
            AddFace(m, 2, 1, hx, hy, hz, r, g, b);
            AddFace(m, 2, -1, hx, hy, hz, r, g, b);
            return m;
        }

        static void AddFace(MeshData m, int axis, int sign, float hx, float hy, float hz, float r, float g, float b)
        {
            Vec3 n = axis == 0 ? new Vec3(sign, 0, 0) : axis == 1 ? new Vec3(0, sign, 0) : new Vec3(0, 0, sign);
            Vec3 c = n * (axis == 0 ? hx : axis == 1 ? hy : hz);
            Vec3 u = axis == 0 ? new Vec3(0, 0, hz) : new Vec3(hx, 0, 0);
            Vec3 v = axis == 0 ? new Vec3(0, hy, 0) : axis == 1 ? new Vec3(0, 0, hz) : new Vec3(0, hy, 0);
            int a = m.AddVertex(c - u - v, n, 0, 0, r, g, b);
            int bb = m.AddVertex(c + u - v, n, 1, 0, r, g, b);
            int cc = m.AddVertex(c + u + v, n, 1, 1, r, g, b);
            int d = m.AddVertex(c - u + v, n, 0, 1, r, g, b);
            if (sign > 0) m.AddQuad(a, d, cc, bb); else m.AddQuad(a, bb, cc, d);
        }

        static void AddEdgeStrip(MeshData m, int axis, int s1, int s2, float hx, float hy, float hz, float edge, int n,
                                 float r, float g, float b)
        {
            // axis = the direction the edge runs; the strip is a quarter cylinder of radius `edge`.
            Vec3 along = axis == 0 ? new Vec3(1, 0, 0) : axis == 1 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            Vec3 a1 = axis == 0 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
            Vec3 a2 = axis == 0 ? new Vec3(0, 0, 1) : axis == 1 ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0);
            float hAlong = axis == 0 ? hx : axis == 1 ? hy : hz;
            float h1 = axis == 0 ? hy : axis == 1 ? hx : hx;
            float h2 = axis == 0 ? hz : axis == 1 ? hz : hy;
            int start = m.VertexCount;
            for (int i = 0; i <= n; i++)
                for (int e = 0; e <= 1; e++)
                {
                    double ang = Math.PI * 0.5 * i / n;
                    Vec3 dir = (a1 * ((float)Math.Cos(ang) * s1) + a2 * ((float)Math.Sin(ang) * s2)).Normalized;
                    Vec3 baseP = along * (e == 0 ? -hAlong : hAlong) + a1 * (s1 * h1) + a2 * (s2 * h2);
                    m.AddVertex(baseP + dir * edge, dir, (float)i / n, e, r, g, b);
                }
            for (int i = 0; i < n; i++)
            {
                int a = start + i * 2, bb = a + 1, c = a + 2, d = a + 3;
                m.AddQuad(a, c, d, bb);
            }
        }

        /// <summary>
        /// Area-weighted normals with hard edges only past an angle threshold: vertices at the same
        /// position are welded for normal computation, then split back apart wherever the faces around
        /// them form a sharp crease. This is the difference between a chamfer that catches a light line
        /// and a chamfer that reads as two small flat faces.
        /// </summary>
        public static void SmoothNormals(MeshData m, float thresholdDegrees)
        {
            float cosT = (float)Math.Cos(thresholdDegrees * Math.PI / 180.0);
            int tri = m.TriangleCount;
            var faceN = new Vec3[tri];
            for (int f = 0; f < tri; f++)
            {
                Vec3 p0 = m.V[m.T[f * 3]], p1 = m.V[m.T[f * 3 + 1]], p2 = m.V[m.T[f * 3 + 2]];
                faceN[f] = Vec3.Cross(p1 - p0, p2 - p0); // unnormalised: length is twice the area
            }
            // weld positions
            var posKey = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < m.V.Count; i++)
            {
                var k = ((int)Math.Round(m.V[i].x * 10000), (int)Math.Round(m.V[i].y * 10000), (int)Math.Round(m.V[i].z * 10000));
                if (!posKey.TryGetValue(k, out var list)) { list = new List<int>(); posKey[k] = list; }
                list.Add(i);
            }
            var newN = new Vec3[m.V.Count];
            for (int i = 0; i < m.V.Count; i++) newN[i] = m.N[i];
            // faces touching each position
            var posFaces = new Dictionary<(int, int, int), List<int>>();
            for (int f = 0; f < tri; f++)
                for (int k = 0; k < 3; k++)
                {
                    Vec3 p = m.V[m.T[f * 3 + k]];
                    var key = ((int)Math.Round(p.x * 10000), (int)Math.Round(p.y * 10000), (int)Math.Round(p.z * 10000));
                    if (!posFaces.TryGetValue(key, out var l)) { l = new List<int>(); posFaces[key] = l; }
                    if (!l.Contains(f)) l.Add(f);
                }
            foreach (var kv in posKey)
            {
                var faces = posFaces[kv.Key];
                var summed = new Vec3[faces.Count];
                for (int i = 0; i < faces.Count; i++)
                {
                    Vec3 acc = Vec3.Zero;
                    Vec3 fn = faceN[faces[i]].Normalized;
                    for (int j = 0; j < faces.Count; j++)
                        if (Vec3.Dot(fn, faceN[faces[j]].Normalized) >= cosT - 1e-4f) acc = acc + faceN[faces[j]];
                    summed[i] = acc.Normalized;
                }
                // one smoothed normal per distinct group; assign the group average to every vertex in it
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    Vec3 vn = Vec3.Zero;
                    for (int f = 0; f < faces.Count; f++) vn = vn + summed[f];
                    // choose the group whose face this vertex actually belongs to
                    Vec3 best = Vec3.Zero; float bestDot = -2f;
                    for (int f = 0; f < faces.Count; f++)
                    {
                        int t = faces[f];
                        if (m.T[t * 3] != kv.Value[i] && m.T[t * 3 + 1] != kv.Value[i] && m.T[t * 3 + 2] != kv.Value[i]) continue;
                        float d = Vec3.Dot(faceN[t].Normalized, m.N[kv.Value[i]]);
                        if (d > bestDot) { bestDot = d; best = summed[f]; }
                    }
                    if (best.Length > 0.5f) newN[kv.Value[i]] = best;
                }
            }
            for (int i = 0; i < m.V.Count; i++) m.N[i] = newN[i];
        }

        /// <summary>Largest angle in degrees between normals of any two triangles sharing a vertex
        /// position. Used as the pass/fail number for normal continuity.</summary>
        public static float MaxNormalJumpDegrees(MeshData m)
        {
            var byPos = new Dictionary<(int, int, int), List<int>>();
            int tri = m.TriangleCount;
            var fn = new Vec3[tri];
            for (int f = 0; f < tri; f++)
                fn[f] = Vec3.Cross(m.V[m.T[f * 3 + 1]] - m.V[m.T[f * 3]], m.V[m.T[f * 3 + 2]] - m.V[m.T[f * 3]]).Normalized;
            for (int f = 0; f < tri; f++)
                for (int k = 0; k < 3; k++)
                {
                    Vec3 p = m.V[m.T[f * 3 + k]];
                    var key = ((int)Math.Round(p.x * 10000), (int)Math.Round(p.y * 10000), (int)Math.Round(p.z * 10000));
                    if (!byPos.TryGetValue(key, out var l)) { l = new List<int>(); byPos[key] = l; }
                    if (!l.Contains(f)) l.Add(f);
                }
            float worst = 0f;
            foreach (var kv in byPos)
            {
                var l = kv.Value;
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        float d = Vec3.Dot(fn[l[i]], fn[l[j]]);
                        float ang = (float)(Math.Acos(Math.Max(-1, Math.Min(1, d))) * 180.0 / Math.PI);
                        if (ang > worst) worst = ang;
                    }
            }
            return worst;
        }
    }

    public struct Vec2
    {
        public float x, y;
        public Vec2(float x, float y) { this.x = x; this.y = y; }
        public Vec2 Normalized { get { float l = (float)Math.Sqrt(x * x + y * y); return l > 1e-9f ? new Vec2(x / l, y / l) : new Vec2(1, 0); } }
    }
}
