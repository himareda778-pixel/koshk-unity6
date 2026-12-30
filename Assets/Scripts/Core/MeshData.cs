using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>Geometry container shared by every generator. Positions, normals, uvs, per-vertex
    /// colour (used for baked-in AO and grime, which is what stands in for a lightmap in a scene
    /// built at runtime) and triangle indices.</summary>
    public class MeshData
    {
        public readonly List<Vec3> V = new List<Vec3>();
        public readonly List<Vec3> N = new List<Vec3>();
        public readonly List<float> U = new List<float>();
        public readonly List<float> Vv = new List<float>();
        public readonly List<float> C = new List<float>();   // rgb per vertex, 0..1
        public readonly List<int> T = new List<int>();

        public int VertexCount => V.Count;
        public int TriangleCount => T.Count / 3;

        public int AddVertex(Vec3 p, Vec3 n, float u, float v, float r, float g, float b)
        {
            V.Add(p); N.Add(n); U.Add(u); Vv.Add(v); C.Add(r); C.Add(g); C.Add(b);
            return V.Count - 1;
        }

        public void AddTriangle(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        public void AddQuad(int a, int b, int c, int d)
        {
            T.Add(a); T.Add(b); T.Add(c);
            T.Add(a); T.Add(c); T.Add(d);
        }

        /// <summary>Appends another mesh, offsetting indices.</summary>
        public void Append(MeshData other)
        {
            int off = V.Count;
            V.AddRange(other.V); N.AddRange(other.N);
            U.AddRange(other.U); Vv.AddRange(other.Vv); C.AddRange(other.C);
            for (int i = 0; i < other.T.Count; i++) T.Add(other.T[i] + off);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>Vertex colour as a cheap AO/grime term: darken by height above the floor and by
        /// how enclosed the point is. Runtime scenes cannot bake a lightmap, so this is the AO.</summary>
        /// <summary>Moves and turns the mesh in place. Yaw only: everything in this scene is placed on
        /// the ground plane, and a full matrix would invite the negative scales that mirror text.</summary>
        public void Transform(Vec3 translate, float yawDegrees)
        {
            float a = yawDegrees * 0.0174532925f;
            float c = (float)System.Math.Cos(a), s = (float)System.Math.Sin(a);
            for (int i = 0; i < V.Count; i++)
            {
                Vec3 p = V[i];
                V[i] = new Vec3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c) + translate;
                Vec3 n = N[i];
                N[i] = new Vec3(n.x * c + n.z * s, n.y, -n.x * s + n.z * c);
            }
        }

        public void ApplyHeightAo(float floorY, float topY, float strength)
        {
            for (int i = 0; i < V.Count; i++)
            {
                float t = (V[i].y - floorY) / Math.Max(0.001f, topY - floorY);
                float k = 1f - strength * (1f - Clamp01(t));
                C[i * 3] *= k; C[i * 3 + 1] *= k; C[i * 3 + 2] *= k;
            }
        }
    }
}
