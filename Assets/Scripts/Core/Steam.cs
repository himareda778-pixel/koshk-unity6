using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// Steam off the fryer and smoke off the grill, simulated here rather than through a particle
    /// middleware. The simulation is deterministic and engine-agnostic: given a time it returns the
    /// puffs that exist at that instant, so the rasteriser and the Unity adapter draw the same thing
    /// and a still frame is reproducible from a commit.
    ///
    /// Effekseer's runtime cannot be verified without the editor, so the switch that would route
    /// these puffs through it is not wired: this is the fallback path, and it is the path that
    /// actually ships unless the Effekseer integration is proven later.
    /// </summary>
    public static class Steam
    {
        public struct Puff
        {
            public Vec3 Pos;
            public float Size;      // metres across
            public float Alpha;     // 0..1
            public float Spin;      // radians, so the billboards are not all axis-aligned
            public int Seed;
            public Vec3 Tint;
        }

        public class Source
        {
            public Vec3 Origin;
            public float Radius = 0.05f;      // where the plume starts, in metres
            public float Rise = 0.55f;        // metres per second at birth
            public float Drift = 0.16f;       // sideways metres per second, the street's air
            public float Life = 2.2f;         // seconds
            public float Size0 = 0.05f;       // birth size
            public float Size1 = 0.42f;       // size at death
            public float Alpha0 = 0.55f;
            public float Alpha1 = 0.0f;
            public float Turbulence = 0.22f;
            public int Count = 26;            // puffs alive at any instant
            public float Period = 2.0f;       // seconds between emissions of one slot
            public Vec3 Tint = new Vec3(1f, 1f, 1f);
        }

        static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)(n * 747796405 + 2891336453);
                x = (x ^ (x >> 16)) * 2246822519u;
                x = (x ^ (x >> 13)) * 3266489917u;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Every puff alive at time t, in the order they were born.</summary>
        public static List<Puff> Sample(List<Source> sources, float t)
        {
            var outp = new List<Puff>();
            for (int s = 0; s < sources.Count; s++)
            {
                Source src = sources[s];
                for (int i = 0; i < src.Count; i++)
                {
                    int key = s * 100003 + i * 7919;
                    float birth = Hash(key) * src.Period;
                    float age = t - birth;
                    float cycle = src.Period * (1f + 0.35f * Hash(key + 1));
                    age -= (float)Math.Floor(age / cycle) * cycle;
                    if (age < 0f || age > src.Life) continue;

                    float u = age / src.Life;
                    float jx = (Hash(key + 2) - 0.5f) * 2f, jz = (Hash(key + 3) - 0.5f) * 2f;
                    float jr = Hash(key + 4);
                    Vec3 origin = src.Origin + new Vec3(jx * src.Radius, 0f, jz * src.Radius);

                    // rise slows as the puff cools, then the street's air carries it sideways
                    float rise = src.Rise * (u - 0.35f * u * u);
                    float sway = (float)Math.Sin(age * 2.4f + jr * 6.28f) * src.Turbulence * u;
                    Vec3 pos = origin + new Vec3(src.Drift * age + sway * 0.4f, rise, sway);

                    float size = src.Size0 + (src.Size1 - src.Size0) * (float)Math.Sqrt(u);
                    float alpha = src.Alpha0 + (src.Alpha1 - src.Alpha0) * (u * u * (3f - 2f * u));
                    outp.Add(new Puff
                    {
                        Pos = pos,
                        Size = size,
                        Alpha = alpha,
                        Spin = jr * 6.2831853f,
                        Seed = key,
                        Tint = src.Tint
                    });
                }
            }
            return outp;
        }

        /// <summary>The two plumes in this scene: the fryer vat and the grill tray.</summary>
        public static List<Source> Scene()
        {
            return new List<Source>
            {
                new Source { Origin = new Vec3(-0.58f, 1.32f, 0.02f), Radius = 0.10f, Rise = 0.78f, Drift = 0.20f,
                             Life = 3.0f, Size0 = 0.07f, Size1 = 0.46f, Alpha0 = 0.38f, Turbulence = 0.30f,
                             Count = 30, Period = 2.4f, Tint = new Vec3(0.95f, 0.95f, 0.96f) },
                new Source { Origin = new Vec3(-0.10f, 1.03f, -0.02f), Radius = 0.20f, Rise = 0.46f, Drift = 0.26f,
                             Life = 4.0f, Size0 = 0.10f, Size1 = 0.62f, Alpha0 = 0.34f, Turbulence = 0.36f,
                             Count = 26, Period = 3.2f, Tint = new Vec3(0.55f, 0.55f, 0.56f) },
                new Source { Origin = new Vec3(0.62f, 1.02f, 0.06f), Radius = 0.05f, Rise = 0.58f, Drift = 0.16f,
                             Life = 2.4f, Size0 = 0.05f, Size1 = 0.40f, Alpha0 = 0.26f, Turbulence = 0.22f,
                             Count = 16, Period = 2.0f, Tint = new Vec3(0.93f, 0.93f, 0.94f) },
            };
        }
    }
}
