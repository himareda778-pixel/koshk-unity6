using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// One pass that does what a generator cannot: weld coincident positions, group the faces around each
    /// by the angle between them, and rebuild the mesh with one vertex per (position, group). Faces inside
    /// the threshold share a normal and read as a smooth surface; faces past it keep their own and read as
    /// a real hard edge. This is the pass that turns a chamfer into a light line instead of two flat faces.
    /// </summary>
    public static class Weld
    {
        static (int, int, int) Key(Vec3 p) => ((int)Math.Round(p.x * 20000), (int)Math.Round(p.y * 20000), (int)Math.Round(p.z * 20000));

        static Vec3 FaceNormal(MeshData m, int f)
        {
            Vec3 a = m.V[m.T[f * 3]], b = m.V[m.T[f * 3 + 1]], c = m.V[m.T[f * 3 + 2]];
            return Vec3.Cross(b - a, c - a);
        }

        public static MeshData Smooth(MeshData m, float thresholdDegrees)
        {
            float cosT = (float)Math.Cos(thresholdDegrees * Math.PI / 180.0);
            int tri = m.TriangleCount;

            var posOf = new (int, int, int)[m.V.Count];
            var byPos = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < m.V.Count; i++)
            {
                var k = Key(m.V[i]);
                posOf[i] = k;
                if (!byPos.TryGetValue(k, out var l)) { l = new List<int>(); byPos[k] = l; }
                l.Add(i);
            }

            var facesAt = new Dictionary<(int, int, int), List<int>>();
            for (int f = 0; f < tri; f++)
                for (int k = 0; k < 3; k++)
                {
                    var key = posOf[m.T[f * 3 + k]];
                    if (!facesAt.TryGetValue(key, out var l)) { l = new List<int>(); facesAt[key] = l; }
                    if (!l.Contains(f)) l.Add(f);
                }

            // cluster faces around each position, and remember the averaged normal of each cluster
            var groupOf = new Dictionary<(int, int, int, int), int>();          // (pos, face) -> group
            var groupNormal = new Dictionary<(int, int, int, int), Vec3>();     // (pos, group) -> normal
            foreach (var kv in byPos)
            {
                var key = kv.Key;
                var faces = facesAt[key];
                var sums = new List<Vec3>();
                foreach (int f in faces)
                {
                    Vec3 fn = FaceNormal(m, f);
                    int best = -1; float bestDot = cosT;
                    for (int gi = 0; gi < sums.Count; gi++)
                    {
                        float d = Vec3.Dot(sums[gi].Normalized, fn.Normalized);
                        if (d >= bestDot) { bestDot = d; best = gi; }
                    }
                    if (best < 0) { sums.Add(fn); best = sums.Count - 1; }
                    else sums[best] = sums[best] + fn;
                    groupOf[(key.Item1, key.Item2, key.Item3, f)] = best;
                }
                for (int gi = 0; gi < sums.Count; gi++) groupNormal[(key.Item1, key.Item2, key.Item3, gi)] = sums[gi].Normalized;
            }

            // rebuild with one vertex per (position, group)
            var outMesh = new MeshData();
            var index = new Dictionary<(int, int, int, int), int>();
            for (int f = 0; f < tri; f++)
            {
                for (int k = 0; k < 3; k++)
                {
                    int v = m.T[f * 3 + k];
                    var key = posOf[v];
                    int gi = groupOf[(key.Item1, key.Item2, key.Item3, f)];
                    var vk = (key.Item1, key.Item2, key.Item3, gi);
                    if (!index.TryGetValue(vk, out int nv))
                    {
                        nv = outMesh.AddVertex(m.V[v], groupNormal[vk], m.U[v], m.Vv[v], m.C[v * 3], m.C[v * 3 + 1], m.C[v * 3 + 2]);
                        index[vk] = nv;
                    }
                    outMesh.T.Add(nv);
                }
            }
            return outMesh;
        }

        /// <summary>Angle between the two faces that share the most geometry at a vertex position. Zero
        /// means the surface is smooth through that position; a large value is a real hard edge.</summary>
        public static float MaxSeamDegrees(MeshData m)
        {
            int tri = m.TriangleCount;
            var posOf = new (int, int, int)[m.V.Count];
            for (int i = 0; i < m.V.Count; i++) posOf[i] = Key(m.V[i]);
            var facesAt = new Dictionary<(int, int, int), List<int>>();
            for (int f = 0; f < tri; f++)
                for (int k = 0; k < 3; k++)
                {
                    var key = posOf[m.T[f * 3 + k]];
                    if (!facesAt.TryGetValue(key, out var l)) { l = new List<int>(); facesAt[key] = l; }
                    if (!l.Contains(f)) l.Add(f);
                }
            float worst = 0f;
            foreach (var kv in facesAt)
            {
                var faces = kv.Value;
                for (int i = 0; i < faces.Count; i++)
                    for (int j = i + 1; j < faces.Count; j++)
                    {
                        float d = Math.Max(-1f, Math.Min(1f, Vec3.Dot(FaceNormal(m, faces[i]).Normalized, FaceNormal(m, faces[j]).Normalized)));
                        float ang = (float)(Math.Acos(d) * 180.0 / Math.PI);
                        if (ang > worst) worst = ang;
                    }
            }
            return worst;
        }

        /// <summary>Fraction of triangles whose normal points away from the mesh centroid. For a closed
        /// convex object this must be 1.0; anything less means the surface is inside-out, which reads as a
        /// black object because every face is lit from behind.</summary>
        public static float OutwardFraction(MeshData m)
        {
            Vec3 c = Vec3.Zero;
            for (int i = 0; i < m.V.Count; i++) c = c + m.V[i];
            c = c * (1f / Math.Max(1, m.V.Count));
            int good = 0;
            for (int f = 0; f < m.TriangleCount; f++)
            {
                Vec3 fn = FaceNormal(m, f).Normalized;
                Vec3 mid = (m.V[m.T[f * 3]] + m.V[m.T[f * 3 + 1]] + m.V[m.T[f * 3 + 2]]) * (1f / 3f);
                if (Vec3.Dot(fn, mid - c) > 0f) good++;
            }
            return m.TriangleCount == 0 ? 1f : (float)good / m.TriangleCount;
        }

        /// <summary>Drops degenerate triangles (zero area) and any vertex they leave unused. A degenerate
        /// triangle has no meaningful normal, so it shows up as a winding error and as a shading speck;
        /// the fix is to remove it rather than to soften the check. This is the same cleanup meshoptimizer
        /// does before it simplifies anything.</summary>
        public static MeshData Cleanup(MeshData m, float minArea = 1e-8f)
        {
            var outMesh = new MeshData();
            var map = new int[m.V.Count];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            int dropped = 0;
            for (int f = 0; f < m.TriangleCount; f++)
            {
                int a = m.T[f * 3], b = m.T[f * 3 + 1], c = m.T[f * 3 + 2];
                float area = 0.5f * Vec3.Cross(m.V[b] - m.V[a], m.V[c] - m.V[a]).Length;
                if (area < minArea) { dropped++; continue; }
                for (int k = 0; k < 3; k++)
                {
                    int v = m.T[f * 3 + k];
                    if (map[v] < 0)
                        map[v] = outMesh.AddVertex(m.V[v], m.N[v], m.U[v], m.Vv[v], m.C[v * 3], m.C[v * 3 + 1], m.C[v * 3 + 2]);
                    outMesh.T.Add(map[v]);
                }
            }
            return outMesh;
        }

        public static int WindingErrors(MeshData m)
        {
            int bad = 0;
            for (int f = 0; f < m.TriangleCount; f++)
            {
                Vec3 fn = FaceNormal(m, f).Normalized;
                Vec3 vn = (m.N[m.T[f * 3]] + m.N[m.T[f * 3 + 1]] + m.N[m.T[f * 3 + 2]]).Normalized;
                if (Vec3.Dot(fn, vn) < 0f) bad++;
            }
            return bad;
        }

        /// <summary>Worst angle between a triangle's own normal and the normals its vertices carry. Small on
        /// a curved surface; on a hard edge it equals the crease angle and is correct.</summary>
        public static float MaxNormalError(MeshData m)
        {
            float worst = 0f;
            for (int f = 0; f < m.TriangleCount; f++)
            {
                Vec3 fn = FaceNormal(m, f).Normalized;
                for (int k = 0; k < 3; k++)
                {
                    float d = Math.Max(-1f, Math.Min(1f, Vec3.Dot(fn, m.N[m.T[f * 3 + k]].Normalized)));
                    float ang = (float)(Math.Acos(d) * 180.0 / Math.PI);
                    if (ang > worst) worst = ang;
                }
            }
            return worst;
        }
    }
}
