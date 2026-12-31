using System;

namespace Koshk.Core
{
    /// <summary>Minimal vector type so the geometry core has no UnityEngine dependency.
    /// The Unity adapter converts these to Vector3; the offline renderer reads them directly.</summary>
    public struct Vec3
    {
        public float x, y, z;
        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vec3 Zero => new Vec3(0, 0, 0);
        public static Vec3 Up => new Vec3(0, 1, 0);
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.x * s, a.y * s, a.z * s);
        public static Vec3 operator *(float s, Vec3 a) => a * s;
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.x, -a.y, -a.z);
        public static float Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public float Length => (float)Math.Sqrt(x * x + y * y + z * z);
        public Vec3 Normalized { get { float l = Length; return l > 1e-9f ? this * (1f / l) : new Vec3(0, 1, 0); } }
        public static Vec3 Lerp(Vec3 a, Vec3 b, float t) => a + (b - a) * t;
        public override string ToString() => string.Format("({0:0.###},{1:0.###},{2:0.###})", x, y, z);
    }
}
