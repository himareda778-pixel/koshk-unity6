using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>Pointer input, in the same maths the camera uses, with no Unity types so it can be
    /// run and measured headless. A press is only a press if a ray from the camera through the
    /// pointer actually reaches the thing that was clicked: the ray is cast against the real part
    /// bounds, and the loop is only advanced when the hit is the fryer and the phase allows it.</summary>
    public class PointerCamera
    {
        public Vec3 Pos, Target, Fwd, Right, Up;
        public float FovYDeg;
        public int W, H;

        public PointerCamera(Vec3 pos, Vec3 target, float fovYDeg, int w, int h)
        {
            Pos = pos; Target = target; FovYDeg = fovYDeg; W = w; H = h;
            Vec3 f = Target - Pos;
            float len = (float)Math.Sqrt(Vec3.Dot(f, f));
            Fwd = f * (1f / len);
            Vec3 r = Vec3.Cross(Fwd, new Vec3(0, 1, 0));
            float rl = (float)Math.Sqrt(Vec3.Dot(r, r));
            Right = r * (1f / rl);
            Up = Vec3.Cross(Right, Fwd);
        }

        float Fy => (float)Math.Tan(FovYDeg * 0.0174532925f * 0.5f);

        /// <summary>Direction of the ray through a pixel, matching the rasteriser exactly.</summary>
        public Vec3 RayDir(float px, float py)
        {
            float ndcX = (px - W * 0.5f) / (H * 0.5f) / Fy;
            float ndcY = (H * 0.5f - py) / (H * 0.5f) / Fy;
            Vec3 d = Fwd + Right * ndcX + Up * ndcY;
            float l = (float)Math.Sqrt(Vec3.Dot(d, d));
            return d * (1f / l);
        }

        /// <summary>Where a world point lands on screen. Used to aim the pointer at the fryer rather
        /// than typing a pixel by hand.</summary>
        public void Project(Vec3 p, out float px, out float py)
        {
            Vec3 d = p - Pos;
            float z = Vec3.Dot(d, Fwd);
            px = Vec3.Dot(d, Right) / z * (H * 0.5f) / Fy + W * 0.5f;
            py = H * 0.5f - Vec3.Dot(d, Up) / z * (H * 0.5f) / Fy;
        }
    }

    public struct PickHit
    {
        public string Name;
        public float Distance;
        public Vec3 Point;
        public bool Any => Name != null;
    }

    public static class Picker
    {
        /// <summary>Ray against each part's axis-aligned bounds, nearest hit wins. Bounds are taken
        /// from the mesh itself, so the clickable volume is the geometry and not a hand-placed box.</summary>
        public static PickHit Cast(List<Kiosk.Part> parts, Vec3 origin, Vec3 dir)
        {
            var best = new PickHit { Name = null, Distance = float.MaxValue };
            foreach (var part in parts)
            {
                if (part.Mesh.V.Count == 0) continue;
                Vec3 lo = part.Mesh.V[0], hi = part.Mesh.V[0];
                for (int i = 1; i < part.Mesh.V.Count; i++)
                {
                    Vec3 v = part.Mesh.V[i];
                    if (v.x < lo.x) lo.x = v.x; if (v.x > hi.x) hi.x = v.x;
                    if (v.y < lo.y) lo.y = v.y; if (v.y > hi.y) hi.y = v.y;
                    if (v.z < lo.z) lo.z = v.z; if (v.z > hi.z) hi.z = v.z;
                }
                float tmin = 0f, tmax = float.MaxValue;
                bool miss = false;
                for (int a = 0; a < 3 && !miss; a++)
                {
                    float o = a == 0 ? origin.x : a == 1 ? origin.y : origin.z;
                    float d = a == 0 ? dir.x : a == 1 ? dir.y : dir.z;
                    float l = a == 0 ? lo.x : a == 1 ? lo.y : lo.z;
                    float h = a == 0 ? hi.x : a == 1 ? hi.y : hi.z;
                    if (Math.Abs(d) < 1e-6f) { if (o < l || o > h) miss = true; continue; }
                    float t1 = (l - o) / d, t2 = (h - o) / d;
                    if (t1 > t2) { float tt = t1; t1 = t2; t2 = tt; }
                    if (t1 > tmin) tmin = t1;
                    if (t2 < tmax) tmax = t2;
                    if (tmin > tmax) miss = true;
                }
                if (miss || tmin <= 0f) continue;
                if (tmin < best.Distance)
                    best = new PickHit { Name = part.Name, Distance = tmin, Point = origin + dir * tmin };
            }
            return best;
        }

        /// <summary>Is this hit something the fryer press should answer for? The basket, the vat and
        /// the body all count; the handle too, because that is what a hand reaches for.</summary>
        public static bool IsFryer(string name)
        {
            return name == "fryer" || name == "fryerVat" || name == "fryerBasket" || name == "fryerHandle";
        }
    }

    /// <summary>The press itself. Returns a line for the event log every time, including the times it
    /// refuses, so a frame cannot show a state change that a press did not cause.</summary>
    public static class Press
    {
        public static string At(List<Kiosk.Part> parts, PointerCamera cam, float px, float py, Loop loop, List<string> log)
        {
            Vec3 dir = cam.RayDir(px, py);
            PickHit hit = Picker.Cast(parts, cam.Pos, dir);
            string line;
            if (!hit.Any)
            {
                line = string.Format("press ({0:0},{1:0}) -> nothing in the ray", px, py);
            }
            else if (!Picker.IsFryer(hit.Name))
            {
                line = string.Format("press ({0:0},{1:0}) -> hit {2} at {3:0.00} m, not the fryer: no action",
                    px, py, hit.Name, hit.Distance);
            }
            else
            {
                Phase before = loop.Phase;
                bool ok = false;
                string action;
                if (loop.Phase == Phase.ItemPicked) { ok = loop.StartFry(); action = "StartFry"; }
                else if (loop.Phase == Phase.Frying) { loop.StopFry(); ok = true; action = "StopFry"; }
                else { action = "none"; }
                line = string.Format("press ({0:0},{1:0}) -> hit {2} at {3:0.00} m -> {4} {5}: {6} -> {7}",
                    px, py, hit.Name, hit.Distance, action, ok ? "accepted" : "refused", before, loop.Phase);
            }
            log?.Add(line);
            return line;
        }
    }
}
