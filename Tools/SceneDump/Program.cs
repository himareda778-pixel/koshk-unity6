using System;
using System.Globalization;
using System.Text;
using Koshk.Core;

static class Program
{
    static void Num(StringBuilder sb, float v) => sb.Append(v.ToString("0.#####", CultureInfo.InvariantCulture));
    static void Vec(StringBuilder sb, Vec3 v)
    { sb.Append('['); Num(sb, v.x); sb.Append(','); Num(sb, v.y); sb.Append(','); Num(sb, v.z); sb.Append(']'); }

    static void Object(StringBuilder sb, string name, string mat, MeshData m, float uvScale)
    {
        sb.Append("{\"name\":\"").Append(name).Append("\",\"mat\":\"").Append(mat).Append("\",\"uvScale\":");
        Num(sb, uvScale);
        sb.Append(",\"verts\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); Vec(sb, m.V[i]); }
        sb.Append("],\"normals\":[");
        for (int i = 0; i < m.N.Count; i++) { if (i > 0) sb.Append(','); Vec(sb, m.N[i]); }
        sb.Append("],\"uv\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); sb.Append('['); Num(sb, m.U[i]); sb.Append(','); Num(sb, m.Vv[i]); sb.Append(']'); }
        sb.Append("],\"colors\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); sb.Append('['); Num(sb, m.C[i * 3]); sb.Append(','); Num(sb, m.C[i * 3 + 1]); sb.Append(','); Num(sb, m.C[i * 3 + 2]); sb.Append(']'); }
        sb.Append("],\"tris\":[");
        for (int i = 0; i < m.T.Count; i++) { if (i > 0) sb.Append(','); sb.Append(m.T[i]); }
        sb.Append("]}");
    }

    static MeshData Ground(float size, int tiles)
    {
        // tiled so tiles behind the camera can be rejected one by one, and so the uv tiling is real
        var m = new MeshData();
        var n = new Vec3(0, 1, 0);
        float h = size * 0.5f, step = size / tiles;
        for (int i = 0; i < tiles; i++)
            for (int j = 0; j < tiles; j++)
            {
                float x0 = -h + i * step, x1 = x0 + step, z0 = -h + j * step, z1 = z0 + step;
                int a = m.AddVertex(new Vec3(x0, 0, z0), n, (float)i / tiles, (float)j / tiles, 1, 1, 1);
                int b = m.AddVertex(new Vec3(x1, 0, z0), n, (float)(i + 1) / tiles, (float)j / tiles, 1, 1, 1);
                int c = m.AddVertex(new Vec3(x1, 0, z1), n, (float)(i + 1) / tiles, (float)(j + 1) / tiles, 1, 1, 1);
                int d = m.AddVertex(new Vec3(x0, 0, z1), n, (float)i / tiles, (float)(j + 1) / tiles, 1, 1, 1);
                m.AddQuad(a, b, c, d);
            }
        return m;
    }

    static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "/tmp/scene.json";
        var sb = new StringBuilder();
        sb.Append("{\"camera\":{\"pos\":[0,1.60,-4.0],\"target\":[0,0.55,0.0],\"fovY\":34.5,\"width\":1280,\"height\":720},");
        sb.Append("\"sun\":{\"dir\":[-0.35,-0.78,0.52],\"color\":[1.0,0.94,0.82],\"intensity\":3.1},");
        sb.Append("\"sky\":{\"zenith\":[0.36,0.50,0.66],\"horizon\":[0.72,0.70,0.66],\"ground\":[0.20,0.18,0.16],\"intensity\":0.55},");
        sb.Append("\"materials\":{");
        sb.Append("\"wood\":{\"albedo\":\"/tmp/tex/wf/color.raw\",\"normal\":\"/tmp/tex/wf/normal.raw\",\"rough\":\"/tmp/tex/wf/rough.raw\",\"metallic\":0.0,\"roughBase\":0.55,\"smoothness\":0.45},");
        sb.Append("\"concrete\":{\"albedo\":\"/tmp/tex/conc/color.raw\",\"normal\":\"/tmp/tex/conc/normal.raw\",\"rough\":\"/tmp/tex/conc/rough.raw\",\"metallic\":0.0,\"roughBase\":0.62,\"smoothness\":0.38}");
        sb.Append("},\"objects\":[");
        var crate = Boxes.RoundedBox(new Vec3(0.5f, 0.5f, 0.5f), 0.010f, 6, 0.72f, 0.62f, 0.52f);
        crate = Weld.Smooth(crate, 40f);
        for (int i = 0; i < crate.V.Count; i++) crate.V[i] = crate.V[i] + new Vec3(0f, 0.25f, 0f);
        crate.ApplyHeightAo(0f, 0.5f, 0.35f);
        Object(sb, "crate", "wood", crate, 1.4f);
        sb.Append(',');
        Object(sb, "ground", "concrete", Ground(40f, 24), 9f);
        sb.Append("]}");
        System.IO.File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"wrote {outPath} crate verts={crate.VertexCount} tris={crate.TriangleCount} windingErrors={Weld.WindingErrors(crate)} outward={Weld.OutwardFraction(crate):0.00} maxNormalError={Weld.MaxNormalError(crate):0.0}deg");
    }
}
