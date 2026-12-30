using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// Normal continuity and winding. This is the pass that decides whether a chamfer reads as a light
    /// line or as two small flat faces, so it is measured rather than eyeballed: WindingErrors must be 0
    /// and SeamJumpDegrees must be 0 for surfaces meant to read smooth.
    /// </summary>
    public static class Normals
    {
        static (int, int, int) Key(Vec3 p) => ((int)Math.Round(p.x * 20000), (int)Math.Round(p.y * 20000), (int)Math.Round(p.z * 20000));

        static Vec3 FaceNormal(MeshData m, int f)
        {
            Vec3 a = m.V[m.T[f * 3]], b = m.V[m.T[f * 3 + 1]], c = m.V[m.T[f * 3 + 2]];
            return Vec3.Cross(b - a, c - a);   // unnormalised = 2x area
        }

        /// <summary>Flips any triangle whose geometric normal disagrees with the analytic vertex normals
        /// the generator supplied. Generators get their normals right far more easily than their winding.</summary>
        public static int FixWinding(MeshData m)
        {
            int flipped = 0;
            for (int f = 0; f < m.TriangleCount; f++)
            {
                Vec3 fn = FaceNormal(m, f).Normalized;
                Vec3 vn = (m.N[m.T[f * 3]] + m.N[m.T[f * 3 + 1]] + m.N[m.T[f * 3 + 2]]).Normalized;
                if (Vec3.Dot(fn, vn) < 0f)
                {
                    int t = m.T[f * 3 + 1]; m.T[f * 3 + 1] = m.T[f * 3 + 2]; m.T[f * 3 + 2] = t;
                    flipped++;
                }
            }
            return flipped;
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

        /// <summary>Groups the faces around each welded position by the angle between them and writes one
        /// averaged normal per group. Faces within `thresholdDegrees` share a normal (smooth), faces past
        /// it keep their own (a real hard edge).</summary>
        public static void Smooth(MeshData m, float thresholdDegrees)
        {
            float cosT = (float)Math.Cos(thresholdDegrees * Math.PI / 180.0);
            int tri = m.TriangleCount;
            var vertexFaces = new List<int>[m.V.Count];
            for (int i = 0; i < vertexFaces.Length; i++) vertexFaces[i] = new List<int>();
            for (int f = 0; f < tri; f++)
                for (int k = 0; k < 3; k++) vertexFaces[m.T[f * 3 + k]].Add(f);

            var byPos = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < m.V.Count; i++)
            {
                var k = Key(m.V[i]);
                if (!byPos.TryGetValue(k, out var l)) { l = new List<int>(); byPos[k] = l; }
                l.Add(i);
            }

            var result = new Vec3[m.V.Count];
            for (int i = 0; i < m.V.Count; i++) result[i] = m.N[i];

            foreach (var kv in byPos)
            {
                var verts = kv.Value;
                var faces = new List<int>();
                foreach (int v in verts)
                    foreach (int f in vertexFaces[v])
                        if (!faces.Contains(f)) faces.Add(f);
                if (faces.Count == 0) continue;

                // greedy clustering of the faces around this position
                var groupOf = new Dictionary<int, int>();
                var groupNormals = new List<Vec3>();
                foreach (int f in faces)
                {
                    Vec3 fn = FaceNormal(m, f);
                    int best = -1; float bestDot = cosT;
                    for (int g = 0; g < groupNormals.Count; g++)
                    {
                        float d = Vec3.Dot(groupNormals[g].Normalized, fn.Normalized);
                        if (d >= bestDot) { bestDot = d; best = g; }
                    }
                    if (best < 0) { groupNormals.Add(fn); best = groupNormals.Count - 1; }
                    else groupNormals[best] = groupNormals[best] + fn;
                    groupOf[f] = best;
                }
                foreach (int v in verts)
                {
                    if (vertexFaces[v].Count == 0) continue;
                    int f0 = vertexFaces[v][0];
                    Vec3 n = groupNormals[groupOf[f0]].Normalized;
                    result[v] = n;
                }
            }
            for (int i = 0; i < m.V.Count; i++) m.N[i] = result[i];
        }

        /// <summary>Largest angle between the normals of two vertices at the same position that ended up in
        /// the same smoothing group. Must be 0: a non-zero value means a shading seam inside a surface
        /// that is meant to read smooth, which is the "two flat faces instead of a light line" fault.</summary>
        public static float SeamJumpDegrees(MeshData m)
        {
            var byPos = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < m.V.Count; i++)
            {
                var k = Key(m.V[i]);
                if (!byPos.TryGetValue(k, out var l)) { l = new List<int>(); byPos[k] = l; }
                l.Add(i);
            }
            float worst = 0f;
            foreach (var kv in byPos)
            {
                var l = kv.Value;
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        float d = Math.Max(-1f, Math.Min(1f, Vec3.Dot(m.N[l[i]].Normalized, m.N[l[j]].Normalized)));
                        float ang = (float)(Math.Acos(d) * 180.0 / Math.PI);
                        if (ang > worst) worst = ang;
                    }
            }
            return worst;
        }

        /// <summary>Worst angle between a triangle's geometric normal and its own vertices' normals. A large
        /// value on a curved surface means the normals are wrong; on a genuine hard edge it is expected.</summary>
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
