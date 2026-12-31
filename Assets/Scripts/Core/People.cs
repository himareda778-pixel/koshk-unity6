using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// The people in the street: static posed bodies, not skinned ones.
    ///
    /// A rigged body at 4 m needs a correct skeleton, correct weights and correct joint
    /// behaviour; get any of those wrong and the elbow pinches and the knee collapses into a
    /// point, which is exactly what a viewer notices first. A posed mesh has none of those
    /// failure modes: the joints are welded spheres and capsules that share a radius, so they
    /// stay round from every angle. The cost is that a figure cannot animate, which is fine for
    /// a customer waiting at a counter and a passer-by caught mid-stride.
    ///
    /// Bodies are built from a small skeleton of joint positions and then varied by body shape,
    /// not by colour: height, shoulder width, belly, limb thickness. Two figures of different
    /// build read as two people in silhouette, which is the only test that matters at this
    /// distance.
    /// </summary>
    public static class People
    {
        // ---------------------------------------------------------------- primitives

        static void Basis(Vec3 axis, out Vec3 e1, out Vec3 e2)
        {
            Vec3 n = axis.Normalized;
            Vec3 up = Math.Abs(n.y) > 0.9f ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
            e1 = new Vec3(n.y * up.z - n.z * up.y, n.z * up.x - n.x * up.z, n.x * up.y - n.y * up.x).Normalized;
            e2 = new Vec3(n.y * e1.z - n.z * e1.y, n.z * e1.x - n.x * e1.z, n.x * e1.y - n.y * e1.x).Normalized;
        }

        /// <summary>A tapered capsule from a to b. Caps and shaft share the same normal field, so the
        /// surface is smooth across the join and the silhouette stays round at any angle.</summary>
        public static MeshData Capsule(Vec3 a, Vec3 b, float ra, float rb, int seg, int capRings,
                                       float r, float g, float bl)
        {
            var m = new MeshData();
            Vec3 axis = b - a;
            float len = axis.Length;
            if (len < 1e-5f) return m;
            Vec3 n = axis.Normalized;
            Basis(n, out Vec3 e1, out Vec3 e2);

            var rings = new List<int[]>();     // per ring: indices, or a single pole index as length 1
            var pole = new List<int>();
            float vAcc = 0f;

            // start cap
            for (int k = 0; k <= capRings; k++)
            {
                float th = -1.5707964f + 1.5707964f * (k / (float)capRings);
                float sin = (float)Math.Sin(th), cos = (float)Math.Cos(th);
                Vec3 c = a + n * (ra * sin);
                float R = ra * cos;
                if (R < 1e-4f) { rings.Add(new[] { m.AddVertex(c, -n, 0f, vAcc, r, g, bl) }); continue; }
                rings.Add(Ring(m, c, e1, e2, n, R, seg, sin, cos, ref vAcc, r, g, bl));
            }
            // shaft
            int shaft = Math.Max(2, (int)Math.Round(len / 0.05f));
            for (int k = 1; k <= shaft; k++)
            {
                float t = k / (float)shaft;
                Vec3 c = a + axis * t;
                float R = ra + (rb - ra) * t;
                rings.Add(Ring(m, c, e1, e2, n, R, seg, 0f, 1f, ref vAcc, r, g, bl));
            }
            // end cap
            for (int k = 1; k <= capRings; k++)
            {
                float th = 1.5707964f * (k / (float)capRings);
                float sin = (float)Math.Sin(th), cos = (float)Math.Cos(th);
                Vec3 c = b + n * (rb * sin);
                float R = rb * cos;
                if (R < 1e-4f) { rings.Add(new[] { m.AddVertex(c, n, 0f, vAcc, r, g, bl) }); continue; }
                rings.Add(Ring(m, c, e1, e2, n, R, seg, sin, cos, ref vAcc, r, g, bl));
            }

            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int[] lo = rings[k], hi = rings[k + 1];
                if (lo.Length == 1 && hi.Length > 1)
                    for (int j = 0; j < seg; j++)
                        m.AddTriangle(lo[0], hi[(j + 1) % seg], hi[j]);
                else if (lo.Length > 1 && hi.Length == 1)
                    for (int j = 0; j < seg; j++)
                        m.AddTriangle(lo[j], lo[(j + 1) % seg], hi[0]);
                else if (lo.Length > 1 && hi.Length > 1)
                    for (int j = 0; j < seg; j++)
                        m.AddQuad(lo[j], lo[(j + 1) % seg], hi[(j + 1) % seg], hi[j]);
            }
            return m;
        }

        static int[] Ring(MeshData m, Vec3 c, Vec3 e1, Vec3 e2, Vec3 n, float R, int seg,
                          float sinT, float cosT, ref float vAcc, float r, float g, float bl)
        {
            var idx = new int[seg];
            for (int j = 0; j < seg; j++)
            {
                float ph = 6.2831853f * j / seg;
                Vec3 radial = e1 * (float)Math.Cos(ph) + e2 * (float)Math.Sin(ph);
                Vec3 p = c + radial * R;
                Vec3 nn = radial * cosT + n * sinT;
                float u = ph * R;                    // metres around, so cloth tiles at a real size
                idx[j] = m.AddVertex(p, nn.Normalized, u, vAcc, r, g, bl);
            }
            vAcc += 6.2831853f * R / seg;            // one ring's worth of arc is close enough for cloth
            return idx;
        }

        public static MeshData Ellipsoid(Vec3 c, Vec3 rad, int seg, int rings, float r, float g, float bl)
        {
            var m = new MeshData();
            var grid = new int[rings + 1][];
            for (int i = 0; i <= rings; i++)
            {
                float phi = -1.5707964f + 3.1415927f * i / rings;   // -90..90
                float sp = (float)Math.Sin(phi), cp = (float)Math.Cos(phi);
                if (cp < 1e-3f) { grid[i] = new[] { m.AddVertex(c + new Vec3(0, rad.y * sp, 0), new Vec3(0, sp < 0 ? -1 : 1, 0), 0f, 0f, r, g, bl) }; continue; }
                grid[i] = new int[seg];
                for (int j = 0; j < seg; j++)
                {
                    float th = 6.2831853f * j / seg;
                    float ct = (float)Math.Cos(th), st = (float)Math.Sin(th);
                    Vec3 p = c + new Vec3(rad.x * cp * ct, rad.y * sp, rad.z * cp * st);
                    Vec3 nn = new Vec3(cp * ct / (rad.x * rad.x), sp / (rad.y * rad.y), cp * st / (rad.z * rad.z)).Normalized;
                    grid[i][j] = m.AddVertex(p, nn, th * rad.x, phi * rad.y, r, g, bl);
                }
            }
            for (int i = 0; i + 1 <= rings; i++)
            {
                int[] lo = grid[i], hi = grid[i + 1];
                if (lo.Length == 1)
                    for (int j = 0; j < seg; j++) m.AddTriangle(lo[0], hi[j], hi[(j + 1) % seg]);
                else if (hi.Length == 1)
                    for (int j = 0; j < seg; j++) m.AddTriangle(lo[j], hi[0], lo[(j + 1) % seg]);
                else
                    for (int j = 0; j < seg; j++)
                        m.AddQuad(lo[j], hi[j], hi[(j + 1) % seg], lo[(j + 1) % seg]);
            }
            return m;
        }

        static MeshData Shoe(Vec3 heel, Vec3 toe, float width, float height, float r, float g, float bl)
        {
            float len = (toe - heel).Length;
            var m = Boxes.RoundedBox(new Vec3(width, height, len), height * 0.42f, 3, r, g, bl);
            float yaw = (float)(Math.Atan2(toe.x - heel.x, toe.z - heel.z) * 57.29578);
            m.Transform(Vec3.Zero, yaw);
            Vec3 mid = (heel + toe) * 0.5f;
            m.Transform(new Vec3(mid.x, height * 0.5f, mid.z), 0f);
            return m;
        }

        // ---------------------------------------------------------------- rig

        public class Figure
        {
            public float Height = 1.72f;
            public float Shoulder = 0.42f;
            public float Belly = 0.00f;
            public float ArmR = 0.048f;
            public float LegR = 0.062f;
            public float HeadR = 0.075f;
        }

        public class Pose
        {
            public float LegSwingL, LegSwingR;    // radians, + swings the foot forward (+Z)
            public float ArmSwingL, ArmSwingR;
            public float Lean;                    // forward lean of the upper body, radians
            public float HeadTurn;                // radians, + turns to the figure's left
            public bool HandsOnCounter;
            public bool HandsOnWork;     // both hands forward on the worktop, for the vendor inside
            public bool HoldNote;        // right hand out toward the counter, holding a banknote
            public float ArmIn = 0.056f;    // how far the elbow comes in toward the body
            public float WristIn = 0.012f;  // and the wrist, so a hanging arm follows the torso
            public bool LongSleeves;     // a galabeya sleeve down to the wrist, not a bare arm
        }

        static Vec3 RotX(Vec3 pivot, Vec3 p, float a)
        {
            Vec3 d = p - pivot;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return pivot + new Vec3(d.x, d.y * c - d.z * s, d.y * s + d.z * c);
        }

        public struct Station { public float y, rx, rz, cx, cz; }

        /// <summary>A tube through a list of elliptical cross sections, used for the trunk. A body built
        /// from two ellipsoids reads as two balloons; a loft reads as a torso, because the waist is
        /// narrower than the hips and the chest, so the silhouette is one continuous curve.</summary>
        static MeshData Loft(List<Station> st, int seg, float r, float g, float bl)
        {
            var m = new MeshData();
            int n = st.Count;
            var rings = new int[n][];
            for (int i = 0; i < n; i++)
            {
                rings[i] = new int[seg];
                for (int j = 0; j < seg; j++)
                {
                    float th = 6.2831853f * j / seg;
                    float ct = (float)Math.Cos(th), s = (float)Math.Sin(th);
                    rings[i][j] = m.AddVertex(
                        new Vec3(st[i].cx + st[i].rx * ct, st[i].y, st[i].cz + st[i].rz * s),
                        new Vec3(0, 1, 0), th * st[i].rx, st[i].y, r, g, bl);
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < seg; j++)
                {
                    int ip = i + 1 < n ? i + 1 : i, im = i > 0 ? i - 1 : i;
                    Vec3 du = m.V[rings[i][(j + 1) % seg]] - m.V[rings[i][(j + seg - 1) % seg]];
                    Vec3 dv = m.V[rings[ip][j]] - m.V[rings[im][j]];
                    // dv x du, not du x dv: with the ring wound counter-clockwise in x/z and dv up
                    // the body, du x dv points at the axis, which shaded every torso and head from
                    // the inside and left the flat capsule limbs looking like white sleeves on a
                    // dark trunk. The cross order is the whole bug.
                    Vec3 nn = Vec3.Cross(dv, du);
                    m.N[rings[i][j]] = nn.Length > 1e-6f ? nn.Normalized : new Vec3(0, 1, 0);
                }
            for (int i = 0; i + 1 < n; i++)
                for (int j = 0; j < seg; j++)
                    m.AddQuad(rings[i][j], rings[i + 1][j], rings[i + 1][(j + 1) % seg], rings[i][(j + 1) % seg]);   // outward, to match the corrected normals
            Cap(m, rings[0], st[0], -1, r, g, bl);
            Cap(m, rings[n - 1], st[n - 1], 1, r, g, bl);
            return m;
        }

        /// <summary>Closes an end with a flat disc. The rim is duplicated with the disc's own normal, so the
        /// cap shades flat against the curved trunk instead of smearing the last ring's normals into it.</summary>
        static void Cap(MeshData m, int[] ring, Station s, int dir, float r, float g, float bl)
        {
            int seg = ring.Length;
            Vec3 nrm = new Vec3(0, dir, 0);
            var rim = new int[seg];
            for (int j = 0; j < seg; j++) rim[j] = m.AddVertex(m.V[ring[j]], nrm, m.U[ring[j]], m.Vv[ring[j]], r, g, bl);
            int c = m.AddVertex(new Vec3(s.cx, s.y, s.cz), nrm, 0f, s.y, r, g, bl);
            for (int j = 0; j < seg; j++)
            {
                if (dir > 0) m.AddTriangle(rim[j], c, rim[(j + 1) % seg]);
                else m.AddTriangle(rim[j], rim[(j + 1) % seg], c);
            }
        }

        /// <summary>Hair as a shell over the skull: full coverage from the hairline over the crown and
        /// down to the nape, and open at the front so the face stays clear. A cap sitting on the crown
        /// reads as a hairpiece, which is worse than no hair at all.</summary>
        static MeshData Hair(Vec3 baseC, float hr, float H, float r, float g, float bl)
        {
            float hh = 2.52f * hr;
            float y0 = H - hh;
            var m = new MeshData();

            // crown: an ellipsoid cap over the cranium, from the hairline up. An ellipsoid is the
            // primitive whose shading is already proven by the head itself; a loft over a short,
            // strongly tapering span shades like a flat lid no matter how the rings are placed.
            // Centre pulled back and down so the front of the cap stops at the hairline (0.78hh) and
            // leaves the brow ridge clear: at brow height its front reach is 0.77hr against the brow's
            // 0.90hr. Top sits 0.21hr above the skull, side clearance 0.07hr, back 0.06hr.
            m.Append(Ellipsoid(new Vec3(baseC.x, y0 + 0.84f * hh, baseC.z - 0.06f * hr),
                               new Vec3(1.02f * hr, 0.56f * hr, 1.02f * hr), 24, 12, r, g, bl));

            // nape: the back half only, from the hairline down to the neck
            var nape = new List<Station>
            {
                new Station { y = y0 + 0.720f * hh, rx = 1.04f * hr, rz = 1.07f * hr },
                new Station { y = y0 + 0.560f * hh, rx = 1.05f * hr, rz = 1.08f * hr },
                new Station { y = y0 + 0.400f * hh, rx = 1.00f * hr, rz = 1.04f * hr },
                new Station { y = y0 + 0.240f * hh, rx = 0.86f * hr, rz = 0.90f * hr },
                new Station { y = y0 + 0.150f * hh, rx = 0.66f * hr, rz = 0.70f * hr },
            };
            for (int i = 0; i < nape.Count; i++) { Station s = nape[i]; s.cx = baseC.x; s.cz = baseC.z; nape[i] = s; }
            int seg = 13;
            float a0 = 3.05f, a1 = 6.15f;      // the back half: 175 deg to 352 deg, face left clear
            var rings = new int[nape.Count][];
            for (int i = 0; i < nape.Count; i++)
            {
                rings[i] = new int[seg];
                for (int j = 0; j < seg; j++)
                {
                    float th = a0 + (a1 - a0) * j / (seg - 1);
                    float ct = (float)Math.Cos(th), sn = (float)Math.Sin(th);
                    rings[i][j] = m.AddVertex(new Vec3(nape[i].cx + nape[i].rx * ct, nape[i].y, nape[i].cz + nape[i].rz * sn),
                                              new Vec3(ct, 0, sn), th * nape[i].rx, nape[i].y, r, g, bl);
                }
            }
            for (int i = 0; i + 1 < nape.Count; i++)
                for (int j = 0; j + 1 < seg; j++)
                    m.AddQuad(rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]);
            return m;
        }

        /// <summary>A hand at 5 m is a shape, not fingers: a palm, a thumb set off to one side and a
        /// single mass for the curled fingers. Three parts read as a hand; one ellipsoid reads as a stump.</summary>
        static MeshData Hand(Vec3 wrist, Vec3 dir, float armR, Vec3 outward, float sr, float sg, float sb)
        {
            var m = new MeshData();
            Vec3 palmC = wrist + dir * (armR * 1.10f);
            m.Append(Ellipsoid(palmC, new Vec3(armR * 0.66f, armR * 1.25f, armR * 0.42f), 8, 6, sr, sg, sb));
            Vec3 side = outward - dir * Vec3.Dot(outward, dir);
            if (side.Length < 1e-4f) side = Vec3.Cross(dir, new Vec3(0, 0, 1));
            side = side.Normalized;
            Vec3 thumbRoot = wrist + dir * (armR * 0.60f) + side * (armR * 0.55f);
            m.Append(Capsule(thumbRoot, thumbRoot + dir * (armR * 0.95f) + side * (armR * 0.30f),
                             armR * 0.30f, armR * 0.26f, 7, 3, sr, sg, sb));
            m.Append(Ellipsoid(palmC + dir * (armR * 0.95f), new Vec3(armR * 0.58f, armR * 0.46f, armR * 0.40f), 8, 5, sr, sg, sb));
            return m;
        }

        /// <summary>
        /// A head, built as a loft so it has a jaw and a crown rather than being an ovoid, with the
        /// marks that make a face read at 5 m: a brow ridge, two eye sockets in its shadow, a nose that
        /// catches light on one side, a mouth line and a shadow under the lower lip. At this distance a
        /// face is arrangement, not detail: the marks are geometry with a darker vertex colour, so they
        /// survive being four pixels wide. Brow and eyes must not merge into one bar, or the head reads
        /// as a mask; the brow sits above the sockets with a clear gap.
        /// </summary>
        static MeshData Head(Vec3 baseC, float hr, float H, float sr, float sg, float sb)
        {
            float hh = 2.52f * hr;
            float y0 = H - hh;
            var st = new List<Station>
            {
                new Station { y = y0 + 0.00f * hh, rx = 0.40f * hr, rz = 0.44f * hr },
                new Station { y = y0 + 0.14f * hh, rx = 0.60f * hr, rz = 0.70f * hr },
                new Station { y = y0 + 0.30f * hh, rx = 0.80f * hr, rz = 0.87f * hr },
                new Station { y = y0 + 0.46f * hh, rx = 0.92f * hr, rz = 0.96f * hr },
                new Station { y = y0 + 0.62f * hh, rx = 0.95f * hr, rz = 0.99f * hr },
                new Station { y = y0 + 0.78f * hh, rx = 0.89f * hr, rz = 0.93f * hr },
                new Station { y = y0 + 0.90f * hh, rx = 0.70f * hr, rz = 0.74f * hr },
                new Station { y = y0 + 0.98f * hh, rx = 0.34f * hr, rz = 0.36f * hr },
            };
            for (int i = 0; i < st.Count; i++)
            {
                Station s = st[i];
                s.cx = baseC.x;
                s.cz = baseC.z;
                st[i] = s;
            }
            var m = Loft(st, 20, sr, sg, sb);

            // the face surface at a height: interpolate the same profile the loft uses, or the marks
            // end up buried inside the skull and the face disappears
            float Front(float u)
            {
                for (int i = 0; i + 1 < st.Count; i++)
                {
                    float a = (st[i].y - y0) / hh, b = (st[i + 1].y - y0) / hh;
                    if (u >= a && u <= b)
                    {
                        float f = (u - a) / Math.Max(1e-5f, b - a);
                        return baseC.z + (st[i].rz + (st[i + 1].rz - st[i].rz) * f);
                    }
                }
                return baseC.z + 0.9f * hr;
            }
            float dark = 0.085f;

            // brow ridge, then the sockets a clear gap below it
            m.Append(Capsule(new Vec3(baseC.x - 0.40f * hr, y0 + 0.680f * hh, Front(0.68f) - 0.062f * hr),
                             new Vec3(baseC.x + 0.40f * hr, y0 + 0.680f * hh, Front(0.68f) - 0.062f * hr),
                             0.055f * hr, 0.055f * hr, 8, 3, sr * 0.86f, sg * 0.83f, sb * 0.81f));
            for (int s = -1; s <= 1; s += 2)
            {
                // eye: shallow, narrow, and softer than a socket cut. A deep dark pocket reads as a
                // mask at 6 m, which is exactly where the vendor stands.
                m.Append(Ellipsoid(new Vec3(baseC.x + s * 0.33f * hr, y0 + 0.575f * hh, Front(0.575f) - 0.006f * hr),
                                   new Vec3(0.125f * hr, 0.062f * hr, 0.022f * hr), 10, 6, dark, dark * 0.92f, dark * 0.88f));
                // ears, so the head has a silhouette from the side
                m.Append(Ellipsoid(new Vec3(baseC.x + s * 0.93f * hr, y0 + 0.520f * hh, baseC.z - 0.02f * hr),
                                   new Vec3(0.10f * hr, 0.20f * hr, 0.13f * hr), 8, 5, sr * 0.97f, sg * 0.93f, sb * 0.90f));
            }
            // nose: one lit plane, one shaded, and a soft tip
            m.Append(Capsule(new Vec3(baseC.x, y0 + 0.600f * hh, Front(0.60f) - 0.040f * hr),
                             new Vec3(baseC.x, y0 + 0.430f * hh, Front(0.43f) + 0.100f * hr),
                             0.080f * hr, 0.120f * hr, 8, 3, sr * 1.05f, sg * 1.03f, sb * 1.01f));
            // mouth line, and the shadow under the lower lip
            m.Append(Capsule(new Vec3(baseC.x - 0.30f * hr, y0 + 0.300f * hh, Front(0.30f) - 0.012f * hr),
                             new Vec3(baseC.x + 0.30f * hr, y0 + 0.300f * hh, Front(0.30f) - 0.012f * hr),
                             0.032f * hr, 0.032f * hr, 8, 3, dark * 2.0f, dark * 1.5f, dark * 1.3f));
            m.Append(Ellipsoid(new Vec3(baseC.x, y0 + 0.225f * hh, Front(0.225f) - 0.020f * hr),
                               new Vec3(0.22f * hr, 0.055f * hr, 0.030f * hr), 8, 4, sr * 0.55f, sg * 0.52f, sb * 0.50f));
            return m;
        }

        /// <summary>One figure, as parts: skin, cloth, hair, shoes. Joints are placed first, then the
        /// trunk is lofted through them and the limbs are capsules whose end radius matches the joint
        /// they leave, so nothing floats and no joint pinches.</summary>
        public static void Add(List<Kiosk.Part> parts, string name, Figure b, Pose pose, Vec3 pos, float yaw,
                               float[] shirt, float[] trousers, float[] skin, string clothMat = "cloth")
        {
            float H = b.Height;
            float hipY = 0.520f * H;
            float shoulderY = 0.815f * H;
            float headY = 0.930f * H;
            float shX = b.Shoulder * 0.5f;
            float hipX = 0.092f + b.Belly * 0.2f;

            Vec3 hip = new Vec3(0, hipY, 0);
            float lean = pose.Lean;

            Vec3 shL = RotX(hip, new Vec3(-shX, shoulderY, 0), lean);
            Vec3 shR = RotX(hip, new Vec3(shX, shoulderY, 0), lean);
            Vec3 head = RotX(hip, new Vec3(0, headY, 0), lean);

            float upper = 0.180f * H, fore = 0.160f * H;
            Vec3 elbL = RotX(shL, shL + new Vec3(-pose.ArmIn, -upper, 0.020f), pose.ArmSwingL);
            Vec3 elbR = RotX(shR, shR + new Vec3(pose.ArmIn, -upper, 0.020f), pose.ArmSwingR);
            Vec3 wrL = RotX(elbL, elbL + new Vec3(-pose.WristIn, -fore, 0.012f), pose.ArmSwingL * 0.5f);
            Vec3 wrR = RotX(elbR, elbR + new Vec3(pose.WristIn, -fore, 0.012f), pose.ArmSwingR * 0.5f);
            if (pose.HandsOnWork)
            {
                // the vendor's own worktop, local +z is forward: elbows in, forearms angled down to
                // the worktop at 0.95 m, hands a hand's width apart so they read as two hands
                elbL = new Vec3(-shX * 0.86f, shoulderY - 0.21f, 0.14f);
                elbR = new Vec3(shX * 0.84f, shoulderY - 0.22f, 0.13f);
                wrL = new Vec3(-shX * 0.42f, 0.985f, 0.40f);
                wrR = new Vec3(shX * 0.40f, 0.985f, 0.39f);
            }
            if (pose.HandsOnCounter)
            {
                elbL = new Vec3(-shX * 0.95f, shoulderY - 0.24f, 0.06f);
                elbR = new Vec3(shX * 0.90f, shoulderY - 0.25f, 0.08f);
                wrL = new Vec3(-shX * 0.62f, 0.955f, 0.34f);
                wrR = new Vec3(shX * 0.48f, 0.955f, 0.36f);
            }

            float thigh = 0.245f * H, shin = 0.235f * H;
            Vec3 hipL = hip + new Vec3(-hipX, -0.01f, 0), hipR = hip + new Vec3(hipX, -0.01f, 0);
            Vec3 kneeL = RotX(hipL, hipL + new Vec3(-0.008f, -thigh, 0.006f), pose.LegSwingL);
            Vec3 kneeR = RotX(hipR, hipR + new Vec3(0.008f, -thigh, 0.006f), pose.LegSwingR);
            Vec3 ankL = RotX(kneeL, kneeL + new Vec3(0, -shin, 0.004f), -Math.Abs(pose.LegSwingL) * 0.5f);
            Vec3 ankR = RotX(kneeR, kneeR + new Vec3(0, -shin, 0.004f), -Math.Abs(pose.LegSwingR) * 0.5f);

            float sr = skin[0], sg = skin[1], sb = skin[2];
            float cr = shirt[0], cg = shirt[1], cb = shirt[2];
            float tr = trousers[0], tg = trousers[1], tb = trousers[2];

            float belly = b.Belly;
            float neckY = shoulderY + 0.035f;

            // ---- trunk: hips, waist, ribs, chest, shoulders, in one continuous surface
            var trunk = new List<Station>
            {
                new Station { y = hipY - 0.105f, rx = 0.128f + belly * 0.5f, rz = 0.092f + belly * 0.5f },
                new Station { y = hipY - 0.055f, rx = 0.148f + belly * 0.6f, rz = 0.100f + belly * 0.5f },
                new Station { y = hipY + 0.030f, rx = 0.158f + belly * 0.9f, rz = 0.104f + belly * 0.7f },
                new Station { y = hipY + 0.140f, rx = 0.140f + belly * 1.2f, rz = 0.098f + belly * 1.0f },
                new Station { y = hipY + 0.250f, rx = 0.163f + belly * 0.8f, rz = 0.108f + belly * 0.6f },
                new Station { y = shoulderY - 0.115f, rx = shX * 0.90f, rz = 0.110f },
                new Station { y = shoulderY - 0.055f, rx = shX * 0.97f, rz = 0.106f },
                new Station { y = shoulderY - 0.005f, rx = shX * 0.92f, rz = 0.100f },
                new Station { y = shoulderY + 0.040f, rx = shX * 0.56f, rz = 0.084f },
                new Station { y = shoulderY + 0.078f, rx = 0.042f, rz = 0.040f },
            };
            for (int i = 0; i < trunk.Count; i++)
            {
                Station s = trunk[i];
                s.cx = 0f;
                s.cz = (float)Math.Sin(lean) * (s.y - hipY) * 0.55f;
                s.y = s.y + (float)Math.Cos(lean) * 0f;
                trunk[i] = s;
            }

            // ---- cloth: trunk, sleeves, trousers
            var clothMesh = new MeshData();
            clothMesh.Append(Loft(trunk, 22, cr, cg, cb));
            clothMesh.Append(Capsule(shL - (elbL - shL) * 0.06f, shL + (elbL - shL) * 0.42f, b.ArmR * 1.22f, b.ArmR * 1.05f, 12, 3, cr, cg, cb));
            clothMesh.Append(Capsule(shR - (elbR - shR) * 0.06f, shR + (elbR - shR) * 0.42f, b.ArmR * 1.22f, b.ArmR * 1.05f, 12, 3, cr, cg, cb));
            clothMesh.Append(Capsule(shL + (elbL - shL) * 0.395f, shL + (elbL - shL) * 0.425f, b.ArmR * 1.07f, b.ArmR * 1.07f, 12, 2, cr * 0.94f, cg * 0.94f, cb * 0.94f));
            clothMesh.Append(Capsule(shR + (elbR - shR) * 0.395f, shR + (elbR - shR) * 0.425f, b.ArmR * 1.07f, b.ArmR * 1.07f, 12, 2, cr * 0.94f, cg * 0.94f, cb * 0.94f));
            clothMesh.Append(Capsule(hipL, kneeL, b.LegR * 1.34f, b.LegR * 1.02f, 10, 3, tr, tg, tb));
            clothMesh.Append(Capsule(hipR, kneeR, b.LegR * 1.34f, b.LegR * 1.02f, 10, 3, tr, tg, tb));
            clothMesh.Append(Capsule(kneeL, ankL, b.LegR * 1.02f, b.LegR * 0.74f, 10, 3, tr, tg, tb));
            clothMesh.Append(Capsule(kneeR, ankR, b.LegR * 1.02f, b.LegR * 0.74f, 10, 3, tr, tg, tb));

            if (pose.LongSleeves)
            {
                // the sleeve runs to the wrist, so the arm is cloth, not a bare capsule with a
                // ball at the shoulder: a galabeya reads as a person at this distance, a bare arm
                // with a visible joint does not
                clothMesh.Append(Capsule(wrL, shL + (elbL - shL) * 0.38f, b.ArmR * 0.74f, b.ArmR * 1.06f, 12, 3, cr, cg, cb));
                clothMesh.Append(Capsule(wrR, shR + (elbR - shR) * 0.38f, b.ArmR * 0.74f, b.ArmR * 1.06f, 12, 3, cr, cg, cb));
            }

            // ---- skin: head, neck, forearms, hands
            float hr = b.HeadR;
            var skinMesh = new MeshData();
            skinMesh.Append(Head(new Vec3(head.x, 0f, head.z + 0.004f), hr, H, sr, sg, sb));
            skinMesh.Append(Capsule(new Vec3(head.x, shoulderY + 0.010f, head.z + 0.012f),
                                    new Vec3(head.x, H - hr * 1.95f, head.z + 0.004f), hr * 0.54f, hr * 0.50f, 10, 3, sr, sg, sb));
            float armSkin = pose.LongSleeves ? 0.80f : 1.00f;   // cloth covers the arm, so the skin
                                                               // inside it must not poke through
            skinMesh.Append(Capsule(shL + (elbL - shL) * 0.36f, elbL, b.ArmR * 1.00f * armSkin, b.ArmR * 0.90f * armSkin, 10, 3, sr, sg, sb));
            skinMesh.Append(Capsule(elbL, wrL, b.ArmR * 0.92f * armSkin, b.ArmR * 0.66f, 10, 3, sr, sg, sb));
            skinMesh.Append(Capsule(shR + (elbR - shR) * 0.36f, elbR, b.ArmR * 1.00f * armSkin, b.ArmR * 0.90f * armSkin, 10, 3, sr, sg, sb));
            skinMesh.Append(Capsule(elbR, wrR, b.ArmR * 0.92f * armSkin, b.ArmR * 0.66f, 10, 3, sr, sg, sb));
            Vec3 handL = wrL + (wrL - elbL).Normalized * 0.052f;
            Vec3 handR = wrR + (wrR - elbR).Normalized * 0.052f;
            skinMesh.Append(Hand(handL, (handL - elbL).Normalized, b.ArmR, new Vec3(-1, 0, 0), sr, sg, sb));
            skinMesh.Append(Hand(handR, (handR - elbR).Normalized, b.ArmR, new Vec3(1, 0, 0), sr, sg, sb));

            // ---- hair: covers the crown and the back of the skull, leaves the face clear
            var hairMesh = new MeshData();
            hairMesh.Append(Hair(new Vec3(head.x, 0f, head.z + 0.004f), hr, H, 0.088f, 0.072f, 0.058f));

            if (pose.HoldNote)
            {
                // the note sits in the right hand, held out toward the counter: flat, edge-on to the
                // street, so it reads as paper and not as a card
                Vec3 noteC = handR + new Vec3(0.004f, 0.016f, 0.052f);
                var note = Boxes.RoundedBox(new Vec3(0.165f, 0.005f, 0.082f), 0.0015f, 2, 0.92f, 0.84f, 0.52f);
                for (int i = 0; i < note.V.Count; i++) note.V[i] = note.V[i] + noteC;
                AddPart(parts, name + "_note", "money", note, pos, yaw);
            }

            // ---- shoes
            var shoeL = Shoe(ankL + new Vec3(0, -0.035f, -0.02f), ankL + new Vec3(-0.024f, -0.035f, 0.215f), 0.105f, 0.078f, 0.10f, 0.095f, 0.10f);
            var shoeR = Shoe(ankR + new Vec3(0, -0.035f, -0.02f), ankR + new Vec3(0.024f, -0.035f, 0.215f), 0.108f, 0.078f, 0.10f, 0.095f, 0.10f);

            AddPart(parts, name + "_skin", "skin", skinMesh, pos, yaw);
            AddPart(parts, name + "_cloth", clothMat, clothMesh, pos, yaw);
            AddPart(parts, name + "_hair", "hair", hairMesh, pos, yaw);
            AddPart(parts, name + "_shoeL", "leather", shoeL, pos, yaw);
            AddPart(parts, name + "_shoeR", "leather", shoeR, pos, yaw);
        }

        static void AddPart(List<Kiosk.Part> parts, string name, string mat, MeshData m, Vec3 pos, float yaw)
        {
            m.Transform(pos, yaw);
            parts.Add(new Kiosk.Part { Name = name, Mat = mat, Mesh = m });
        }

        /// <summary>A customer standing at the counter. Variants differ in build, shirt and skin, so
        /// the person at the counter is never the same silhouette twice.</summary>
        public static void AddCustomer(List<Kiosk.Part> parts, int variant, Vec3 pos, float yaw, bool holdNote,
                                       string namePrefix = "customer")
        {
            Figure fig; float[] shirt, trousers, skin;
            switch (((variant % 3) + 3) % 3)
            {
                case 0:
                    fig = new Figure { Height = 1.79f, Shoulder = 0.392f, Belly = 0.005f, ArmR = 0.045f, LegR = 0.058f, HeadR = 0.096f };
                    shirt = new[] { 0.46f, 0.24f, 0.20f }; trousers = new[] { 0.20f, 0.22f, 0.28f }; skin = new[] { 0.78f, 0.64f, 0.50f };
                    break;
                case 1:
                    fig = new Figure { Height = 1.66f, Shoulder = 0.424f, Belly = 0.045f, ArmR = 0.052f, LegR = 0.072f, HeadR = 0.099f };
                    shirt = new[] { 0.20f, 0.28f, 0.44f }; trousers = new[] { 0.28f, 0.27f, 0.26f }; skin = new[] { 0.66f, 0.50f, 0.38f };
                    break;
                default:
                    fig = new Figure { Height = 1.58f, Shoulder = 0.344f, Belly = 0.000f, ArmR = 0.040f, LegR = 0.053f, HeadR = 0.090f };
                    shirt = new[] { 0.34f, 0.36f, 0.24f }; trousers = new[] { 0.20f, 0.21f, 0.24f }; skin = new[] { 0.84f, 0.72f, 0.60f };
                    break;
            }
            var pose = new Pose
            {
                Lean = 0.02f, ArmIn = 0.086f, WristIn = 0.034f, ArmSwingL = -0.02f,
                ArmSwingR = holdNote ? -0.95f : 0.02f,   // arms hang; the right arm comes up to pay
                LegSwingL = -0.04f, LegSwingR = 0.05f, HeadTurn = 0.16f, HoldNote = holdNote,
                LongSleeves = true,
            };
            Add(parts, namePrefix, fig, pose, pos, yaw, shirt, trousers, skin, "galabeya");
        }

        /// <summary>Four figures: two at the counter, two crossing the street.</summary>
        public static List<Kiosk.Part> Build()
        {
            var parts = new List<Koshk.Core.Kiosk.Part>();

            var tall = new Figure { Height = 1.84f, Shoulder = 0.385f, Belly = -0.01f, ArmR = 0.044f, LegR = 0.056f, HeadR = 0.098f };
            var stocky = new Figure { Height = 1.63f, Shoulder = 0.470f, Belly = 0.055f, ArmR = 0.058f, LegR = 0.076f, HeadR = 0.098f };
            var medium = new Figure { Height = 1.72f, Shoulder = 0.425f, Belly = 0.015f, ArmR = 0.049f, LegR = 0.063f, HeadR = 0.094f };
            var youth = new Figure { Height = 1.54f, Shoulder = 0.345f, Belly = 0.0f, ArmR = 0.040f, LegR = 0.052f, HeadR = 0.088f };

            // the customer at the counter is not fixed scenery: he comes from AddCustomer, so the
            // person the player serves is the person the loop says is there

            // passer-by crossing left to right, mid-stride
            Add(parts, "walkA", stocky, new Pose { LegSwingL = 0.42f, LegSwingR = -0.34f, ArmSwingL = -0.30f, ArmSwingR = 0.34f, Lean = 0.06f },
                new Vec3(-1.85f, 0f, -5.10f), 92f,
                new[] { 0.78f, 0.42f, 0.26f }, new[] { 0.34f, 0.33f, 0.36f }, new[] { 0.94f, 0.84f, 0.76f });

            // and one going the other way, further back
            Add(parts, "walkB", youth, new Pose { LegSwingL = -0.30f, LegSwingR = 0.38f, ArmSwingL = 0.28f, ArmSwingR = -0.26f, Lean = 0.03f },
                new Vec3(1.95f, 0f, -6.30f), -95f,
                new[] { 0.88f, 0.88f, 0.84f }, new[] { 0.28f, 0.34f, 0.44f }, new[] { 0.88f, 0.78f, 0.70f });

            // a third, further down the street, so the pavement has depth rather than one flat plane
            Add(parts, "walkC", medium, new Pose { LegSwingL = 0.30f, LegSwingR = -0.26f, ArmSwingL = -0.22f, ArmSwingR = 0.24f, Lean = 0.04f },
                new Vec3(0.55f, 0f, -8.40f), 96f,
                new[] { 0.52f, 0.48f, 0.44f }, new[] { 0.24f, 0.26f, 0.30f }, new[] { 0.86f, 0.76f, 0.68f });

            // the vendor: inside, behind the fryer, facing out. Without him the stall reads as closed.
            Add(parts, "vendor", medium, new Pose { Lean = 0.06f, HandsOnWork = true, LegSwingL = 0.03f, LegSwingR = -0.05f, HeadTurn = -0.12f },
                new Vec3(-0.20f, 0f, 0.34f), 180f,
                new[] { 0.93f, 0.90f, 0.83f }, new[] { 0.20f, 0.20f, 0.24f }, new[] { 0.78f, 0.66f, 0.55f });

            return parts;
        }
    }
}
