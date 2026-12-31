using System;

namespace Koshk.Core
{
    /// <summary>
    /// The resolution and quality control the user asked for: "ضيف يغير resolution و الدقة".
    ///
    /// Three tiers, and each tier owns both halves of that ask, because on a mid-range phone the two
    /// are one decision: a player who drops to 720p is doing it to afford the frame rate, and a player
    /// who asks for 1080p is asking for the shadows and textures that go with it. Two independent
    /// knobs would let the panel describe a combination the device cannot hold.
    ///
    /// Every number below is one the runtime applies: Screen.SetResolution for the output
    /// resolution, the URP asset's render scale for the internal one, QualitySettings for the
    /// shadow, texture, MSAA and anisotropy settings, and Application.targetFrameRate for the cap.
    /// The panel reads this table, so what it prints cannot drift from what is applied.
    /// </summary>
    public enum Tier { Low = 0, Medium = 1, High = 2 }

    public struct QualityProfile
    {
        public string Name;         // Latin, for the numbers line
        public string NameAr;       // Arabic, for the label line
        public int Width, Height;   // output resolution the tier sets through Screen.SetResolution
        public float RenderScale;   // URP render scale: internal resolution = output * scale
        public int Msaa;            // 0, 2 or 4 samples
        public float ShadowDistance;
        public int Cascades;
        public int ShadowRes;
        public int MipLimit;        // global texture mipmap limit: 1 draws half-resolution textures
        public int Aniso;
        public int TargetFps;
        public float LodBias;
        public float ParticleScale; // multiplies the steam puff count

        /// <summary>The resolution the GPU actually shades at, after the render scale.</summary>
        public int InternalWidth { get { return (int)(Width * RenderScale); } }
        public int InternalHeight { get { return (int)(Height * RenderScale); } }

        /// <summary>Shaded pixels, relative to 1080p at render scale 1.</summary>
        public float PixelCost()
        {
            float basePx = 1920f * 1080f;
            return (float)InternalWidth * InternalHeight / basePx;
        }

        /// <summary>Shadow-map samples this profile draws, relative to one 2048 map.</summary>
        public float ShadowCost()
        {
            float basePx = 2048f * 2048f;
            return Cascades * (ShadowRes * (float)ShadowRes) / basePx;
        }
    }

    public static class Quality
    {
        public static readonly QualityProfile[] Profiles =
        {
            new QualityProfile
            {
                Name = "Low", NameAr = "منخفض",
                Width = 1280, Height = 720, RenderScale = 0.85f, Msaa = 0,
                ShadowDistance = 15f, Cascades = 1, ShadowRes = 1024,
                MipLimit = 1, Aniso = 1, TargetFps = 30, LodBias = 0.7f, ParticleScale = 0.6f,
            },
            new QualityProfile
            {
                Name = "Medium", NameAr = "متوسط",
                Width = 1600, Height = 900, RenderScale = 0.90f, Msaa = 2,
                ShadowDistance = 25f, Cascades = 2, ShadowRes = 2048,
                MipLimit = 0, Aniso = 4, TargetFps = 60, LodBias = 1.0f, ParticleScale = 1.0f,
            },
            new QualityProfile
            {
                Name = "High", NameAr = "عالي",
                Width = 1920, Height = 1080, RenderScale = 1.00f, Msaa = 4,
                ShadowDistance = 40f, Cascades = 4, ShadowRes = 4096,
                MipLimit = 0, Aniso = 8, TargetFps = 60, LodBias = 1.3f, ParticleScale = 1.4f,
            },
        };

        public static QualityProfile Get(Tier t) { return Profiles[(int)t]; }

        public static int Count { get { return Profiles.Length; } }

        /// <summary>One tier's applied numbers, in a single Latin line. Both the panel art and the
        /// runtime label are built from this, so a frame and a running build print the same string.</summary>
        public static string Numbers(QualityProfile p)
        {
            return string.Format("{0}x{1}  \u00b7  sh {2:0}m/{3}  \u00b7  tex {4}  \u00b7  msaa {5}  \u00b7  {6}fps",
                p.Width, p.Height, p.ShadowDistance, p.ShadowRes,
                p.MipLimit == 0 ? "1:1" : "/" + (1 << p.MipLimit), p.Msaa, p.TargetFps);
        }
    }

    /// <summary>
    /// The live state behind the control, plus the one place that talks to Unity. Kept out of the
    /// panel drawing so the panel can be built and measured without a running player.
    /// </summary>
    public sealed class Settings
    {
        public Tier Tier = Tier.Medium;
        public bool Fullscreen = true;

        public QualityProfile Profile { get { return Quality.Get(Tier); } }
        public int[] Resolution { get { return new[] { Profile.Width, Profile.Height }; } }

        /// <summary>Steps to the next tier, wrapping. Low -> Medium -> High -> Low.</summary>
        public Tier NextTier()
        {
            Tier = (Tier)(((int)Tier + 1) % Quality.Count);
            return Tier;
        }

        /// <summary>The tier's numbers in one Latin line, for the panel's second row.</summary>
        public string NumbersLine() { return Quality.Numbers(Profile); }

        /// <summary>What the tier costs, in the only unit a player can weigh, which is shaded pixels.</summary>
        public string CostLine()
        {
            QualityProfile p = Profile;
            return string.Format("{0:0} Kpx  \u00b7  in {1}x{2}  \u00b7  shadow {3:0.0}x  \u00b7  steam {4:0}%",
                                 p.PixelCost() * 1000f, p.InternalWidth, p.InternalHeight,
                                 p.ShadowCost(), p.ParticleScale * 100f);
        }

        /// <summary>What URP has to do beyond QualitySettings: the asset's render scale and MSAA.
        /// The runtime applies these to the live pipeline asset, because they are not QualitySettings.</summary>
        public float UrpRenderScale { get { return Profile.RenderScale; } }
        public int UrpMsaa { get { return Profile.Msaa; } }
        public float UrpParticleScale { get { return Profile.ParticleScale; } }
    }
}
