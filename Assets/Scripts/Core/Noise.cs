using System;

namespace Koshk.Core
{
    /// <summary>
    /// Deterministic noise for variation between copies of the same thing.
    ///
    /// FastNoise2 itself is a C++ library and is not available in this build environment, so this is
    /// a small pure-C# implementation of the same family of noise the design asks for: gradient
    /// (Perlin-style) noise, cellular noise, fractal sums and domain warp, seeded so the same seed
    /// gives the same street on every machine and in every run. It is not FastNoise2 and I am not
    /// calling it that; what it gives is the property the scene needs, which is that two crates, two
    /// tiles and two customers are not identical, and that the difference is stable.
    ///
    /// Everything here is allocation-free and safe to call per vertex.
    /// </summary>
    public static class Noise
    {
        static float Fade(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU;
            x ^= x >> 15; x *= 0x846ca68bU;
            x ^= x >> 16;
            return x;
        }

        static float Grad(int ix, int iy, int seed, float dx, float dy)
        {
            uint h = Hash((uint)(ix * 374761393 + iy * 668265263 + seed * 1442695041));
            // eight directions, so the lattice does not show as a grid of diagonal streaks
            float a = (h & 7) * 0.7853982f;
            return (float)Math.Cos(a) * dx + (float)Math.Sin(a) * dy;
        }

        /// <summary>Gradient noise in [-1,1].</summary>
        public static float Perlin(float x, float y, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            float u = Fade(fx), v = Fade(fy);
            float n00 = Grad(ix, iy, seed, fx, fy);
            float n10 = Grad(ix + 1, iy, seed, fx - 1f, fy);
            float n01 = Grad(ix, iy + 1, seed, fx, fy - 1f);
            float n11 = Grad(ix + 1, iy + 1, seed, fx - 1f, fy - 1f);
            return Lerp(Lerp(n00, n10, u), Lerp(n01, n11, u), v) * 1.4f;
        }

        /// <summary>Fractal sum: octaves of gradient noise, each half the amplitude and twice the
        /// frequency. This is what gives a surface both its slow blotches and its fine grain.</summary>
        public static float Fbm(float x, float y, int octaves, int seed, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, tot = 0f, fx = x, fy = y;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(fx, fy, seed + i * 101) * amp;
                tot += amp;
                amp *= gain;
                fx *= lacunarity; fy *= lacunarity;
            }
            return sum / Math.Max(1e-6f, tot);
        }

        /// <summary>Cellular (Worley) distance, for cracks, tiles and the grain of a stone: returns
        /// the distance to the nearest feature point, in cell units.</summary>
        public static float Cellular(float x, float y, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float best = 9f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int cx = ix + i, cy = iy + j;
                    uint h = Hash((uint)(cx * 73856093 ^ cy * 19349663 ^ seed * 83492791));
                    float px = cx + (h & 0xffff) / 65535f;
                    float py = cy + ((h >> 16) & 0xffff) / 65535f;
                    float dx = px - x, dy = py - y;
                    float d = dx * dx + dy * dy;
                    if (d < best) best = d;
                }
            return (float)Math.Sqrt(best);
        }

        /// <summary>A stable 0..1 value for a named thing: the same seed and name always give the
        /// same number, which is how a copy keeps its look across runs without being stored.</summary>
        public static float For(string name, int seed, int index = 0)
        {
            uint h = (uint)seed;
            for (int i = 0; i < name.Length; i++) h = Hash(h ^ name[i]);
            h = Hash(h ^ (uint)index);
            return (h & 0xffffff) / 16777215f;
        }

        /// <summary>A value in a range, from the stable hash. The workhorse for "this copy is a
        /// little darker, a little smaller, a little dirtier than that one".</summary>
        public static float Range(string name, int seed, float lo, float hi, int index = 0)
        {
            return lo + (hi - lo) * For(name, seed, index);
        }
    }
}
