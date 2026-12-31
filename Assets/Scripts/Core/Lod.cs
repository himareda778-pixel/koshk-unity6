using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// Level-of-detail generation by vertex clustering, the cheap half of what meshoptimizer does.
    ///
    /// Why clustering and not quadric edge collapse: the meshes here are built from lofts, capsules
    /// and boxes at 6-8 mm edge lengths, and what a mid-range card pays for is draw calls and vertex
    /// count, not silhouette fidelity at 5 m. Clustering on a grid gives a predictable, measurable
    /// reduction per object, it never inverts a face, and it keeps the topology closed, which is
    /// what the winding check depends on. A quadric collapser would keep the silhouette better and
    /// would be the next step if the LODs ever show at a distance where the silhouette matters.
    ///
    /// Each cluster keeps the average UV and the average vertex colour of the vertices that fall
    /// into it, so the texture and the baked occlusion survive the reduction.
    /// </summary>
    public static class Lod
    {
        /// <summary>
        /// Collapses a mesh onto a grid of the given cell size in metres. Vertices that fall in the
        /// same cell become one vertex; triangles whose corners land in fewer than three distinct
        /// cells are dropped, which is what removes the detail the cell cannot represent.
        /// </summary>
        public static MeshData Cluster(MeshData src, float cell)
        {
            if (cell <= 0f) return src;
            var map = new Dictionary<long, int>();
            var outMesh = new MeshData();
            var accP = new List<Vec3>();
            var accN = new List<Vec3>();
            var accU = new List<Vec3>();
            var accC = new List<Vec3>();
            var count = new List<int>();
            var remap = new int[src.V.Count];

            for (int i = 0; i < src.V.Count; i++)
            {
                Vec3 p = src.V[i];
                long ix = (long)Math.Floor(p.x / cell), iy = (long)Math.Floor(p.y / cell), iz = (long)Math.Floor(p.z / cell);
                long key = (ix + 1 << 20) * 1048576L * 1048576L + (iy + 1 << 20) * 1048576L + (iz + 1 << 20);
                int idx;
                if (!map.TryGetValue(key, out idx))
                {
                    idx = accP.Count;
                    map[key] = idx;
                    accP.Add(Vec3.Zero); accN.Add(Vec3.Zero); accU.Add(Vec3.Zero); accC.Add(Vec3.Zero);
                    count.Add(0);
                }
                remap[i] = idx;
                accP[idx] = accP[idx] + p;
                accN[idx] = accN[idx] + src.N[i];
                accU[idx] = accU[idx] + new Vec3(src.U[i], src.Vv[i], 0f);
                accC[idx] = accC[idx] + new Vec3(src.C[i * 3], src.C[i * 3 + 1], src.C[i * 3 + 2]);
                count[idx] = count[idx] + 1;
            }

            for (int k = 0; k < accP.Count; k++)
            {
                float inv = 1f / Math.Max(1, count[k]);
                Vec3 n = accN[k] * inv;
                float len = (float)Math.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z);
                if (len > 1e-6f) n = n * (1f / len);
                outMesh.AddVertex(accP[k] * inv, n, accU[k].x * inv, accU[k].y * inv, accC[k].x * inv, accC[k].y * inv, accC[k].z * inv);
            }

            for (int t = 0; t + 2 < src.T.Count; t += 3)
            {
                int a = remap[src.T[t]], b = remap[src.T[t + 1]], c = remap[src.T[t + 2]];
                if (a == b || b == c || a == c) continue;   // collapsed away by the grid
                outMesh.AddTriangle(a, b, c);
            }
            return outMesh;
        }

        /// <summary>
        /// Builds the LOD chain for one part. The steps are geometric: each level halves the cell
        /// size of the one before, so the triangle count falls roughly by three quarters a level
        /// on a surface, and the last level is coarse enough to be a billboard candidate.
        /// </summary>
        public static List<MeshData> Chain(MeshData src, float finestCell, int levels)
        {
            var chain = new List<MeshData> { src };
            float cell = finestCell;
            for (int i = 0; i < levels; i++)
            {
                MeshData m = Cluster(src, cell);
                if (m.T.Count >= 3) chain.Add(m);
                cell *= 2f;
            }
            return chain;
        }

        /// <summary>One line per level for the report: verts, triangles, and the share of the
        /// source's triangles kept. Triangles are index triples, never indices.</summary>
        public static string Report(string name, List<MeshData> chain)
        {
            int t0 = Math.Max(1, chain[0].T.Count / 3);
            var sb = new System.Text.StringBuilder();
            sb.Append(name).Append(": ");
            for (int i = 0; i < chain.Count; i++)
            {
                if (i > 0) sb.Append(" -> ");
                int tris = chain[i].T.Count / 3;
                sb.Append(chain[i].V.Count).Append("v/").Append(tris).Append("t");
                if (i > 0) sb.Append(" (").Append(100 * tris / t0).Append("%)");
            }
            return sb.ToString();
        }
    }
}

namespace Koshk.Core
{
    /// <summary>
    /// Picks an LOD level for a part at a distance, the way Unity's LODGroup does it, so the tier's
    /// LOD bias changes the answer rather than only the inspector value.
    ///
    /// A renderer's screen-relative height is objectSize / (2 d tan(fov/2)). A level is used while
    /// that height is above the level's threshold, and LOD bias divides the thresholds: a bias above
    /// one keeps the finer level alive further away, which is what High does, and a bias below one
    /// drops to the coarse level sooner, which is what Low does. Thresholds are per part class
    /// because a face and a crate do not degrade at the same screen size.
    /// </summary>
    public static class LodSelector
    {
        public static readonly float[] StallThresholds = { 0.18f, 0.07f, 0.03f };
        public static readonly float[] PersonThresholds = { 0.26f, 0.11f, 0.045f };

        public static float ScreenHeight(float objectSize, float distance, float fovYDegrees)
        {
            float t = (float)Math.Tan(fovYDegrees * 0.0174532925 * 0.5);
            return objectSize / Math.Max(1e-4f, 2f * distance * t);
        }

        public static int Pick(float screenHeight, float[] thresholds, float lodBias)
        {
            float bias = Math.Max(0.05f, lodBias);
            for (int i = 0; i < thresholds.Length; i++)
                if (screenHeight >= thresholds[i] / bias) return i;
            return thresholds.Length;
        }

        /// <summary>The level a person of this height is drawn at, at a distance, for a tier.</summary>
        public static int ForPerson(float distance, float height, float fovY, float lodBias)
        {
            return Pick(ScreenHeight(height, distance, fovY), PersonThresholds, lodBias);
        }
    }
}
