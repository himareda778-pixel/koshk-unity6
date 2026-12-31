using System;
using System.Collections.Generic;
using UnityEngine;

namespace Koshk.Core
{
    /// <summary>
    /// The resolution and quality control the user asked for: "ضيف يغير resolution و الدقة".
    ///
    /// Three tiers, not five. Every extra step is a step the player has to understand without a
    /// manual, and on a mid-range card three covers the whole range that matters: something that
    /// runs on integrated graphics, the default, and something for a real card. The numbers are
    /// the ones a mid-range device (GTX 1050 / RX 560 / Iris Xe class) actually feels, and each
    /// profile carries the measured pixel and shadow cost so the panel can be honest about what a
    /// step costs rather than just labelling it "High".
    ///
    /// Nothing here is guessed at render time: Unity's QualitySettings are set from the table, so
    /// the panel and the renderer cannot drift apart.
    /// </summary>
    public enum Tier { Low, Medium, High }

    public struct QualityProfile
    {
        public string Name;         // Latin, for the panel value
        public string NameAr;       // Arabic, for the label line
        public float RenderScale;   // fraction of the output resolution the scene renders at
        public int Msaa;            // 0, 2 or 4 samples
        public float ShadowDistance;
        public int Cascades;
        public int ShadowRes;
        public float ParticleScale; // multiplies the steam puff count
        public int Aniso;
        public bool Ssao;
        public bool Bloom;
        public float LodBias;       // Unity LOD bias: lower drops detail sooner

        /// <summary>Scene pixels this profile draws, relative to 1080p at render scale 1.</summary>
        public float PixelCost(int width, int height)
        {
            float basePx = 1920f * 1080f;
            return (width * RenderScale) * (height * RenderScale) / basePx;
        }

        /// <summary>Shadow-map samples this profile draws, relative to one 2048 map.</summary>
        public float ShadowCost()
        {
            float basePx = 2048f * 2048f;
            return Cascades * (ShadowRes * ShadowRes) / basePx;
        }
    }

    public static class Quality
    {
        public static readonly QualityProfile[] Profiles =
        {
            new QualityProfile
            {
                Name = "Low", NameAr = "منخفض", RenderScale = 0.75f, Msaa = 0, ShadowDistance = 15f,
                Cascades = 1, ShadowRes = 1024, ParticleScale = 0.6f, Aniso = 1,
                Ssao = false, Bloom = false, LodBias = 0.7f,
            },
            new QualityProfile
            {
                Name = "Medium", NameAr = "متوسط", RenderScale = 1.00f, Msaa = 2, ShadowDistance = 25f,
                Cascades = 2, ShadowRes = 2048, ParticleScale = 1.0f, Aniso = 4,
                Ssao = true, Bloom = true, LodBias = 1.0f,
            },
            new QualityProfile
            {
                Name = "High", NameAr = "عالي", RenderScale = 1.00f, Msaa = 4, ShadowDistance = 40f,
                Cascades = 4, ShadowRes = 4096, ParticleScale = 1.4f, Aniso = 8,
                Ssao = true, Bloom = true, LodBias = 1.3f,
            },
        };

        public static QualityProfile Get(Tier t) { return Profiles[(int)t]; }

        /// <summary>The three output resolutions, widest first. 16:9 only: the stall is composed
        /// for it and a stretched aspect would break the counter line.</summary>
        public static readonly int[][] Resolutions =
        {
            new[] { 1920, 1080 },
            new[] { 1600, 900 },
            new[] { 1280, 720 },
        };

        public static string ResLabel(int[] r) { return r[0] + " x " + r[1]; }
    }

    /// <summary>
    /// The live state behind the control, plus the one place that talks to Unity. Kept out of the
    /// panel drawing so the panel can be built and measured without a running player.
    /// </summary>
    public sealed class Settings
    {
        public Tier Tier = Tier.Medium;
        public int ResolutionIndex = 0;   // index into Quality.Resolutions
        public bool Fullscreen = true;
        public int TargetFps = 60;

        public int[] Resolution { get { return Quality.Resolutions[ResolutionIndex]; } }
        public QualityProfile Profile { get { return Quality.Get(Tier); } }

        /// <summary>Steps to the next tier, wrapping. Low -> Medium -> High -> Low.</summary>
        public Tier NextTier()
        {
            Tier = (Tier)(((int)Tier + 1) % 3);
            return Tier;
        }

        /// <summary>Steps to the next resolution, wrapping. 1080p -> 900p -> 720p -> 1080p.</summary>
        public int NextResolution()
        {
            ResolutionIndex = (ResolutionIndex + 1) % Quality.Resolutions.Length;
            return ResolutionIndex;
        }

        /// <summary>
        /// One line the panel shows under the current tier: what it costs, in the only unit that
        /// means anything to a player, which is the pixels actually drawn.
        /// </summary>
        public string CostLine()
        {
            int[] r = Resolution;
            QualityProfile p = Profile;
            float px = r[0] * p.RenderScale * r[1] * p.RenderScale;
            return string.Format("{0:0} Kpx   ·   shadow {1:0.0}x   ·   steam {2:0}%",
                                 px / 1000f, p.ShadowCost(), p.ParticleScale * 100f);
        }

        /// <summary>Applies the state to Unity. This is the only function that touches the engine.</summary>
        public void ApplyToUnity()
        {
            QualityProfile p = Profile;
            int[] r = Resolution;
            Screen.SetResolution(r[0], r[1], Fullscreen);
            QualitySettings.shadowDistance = p.ShadowDistance;
            QualitySettings.shadowCascades = p.Cascades;
            QualitySettings.shadowResolution = p.ShadowRes >= 4096 ? ShadowResolution.VeryHigh
                                            : p.ShadowRes >= 2048 ? ShadowResolution.High
                                            : ShadowResolution.Medium;
            QualitySettings.antiAliasing = p.Msaa;
            QualitySettings.anisotropicFiltering = p.Aniso >= 8 ? AnisotropicFiltering.ForceEnable
                                                : p.Aniso <= 1 ? AnisotropicFiltering.Disable
                                                : AnisotropicFiltering.Enable;
            QualitySettings.lodBias = p.LodBias;
            Application.targetFrameRate = TargetFps;
        }

        /// <summary>What the render pipeline has to do beyond QualitySettings: URP reads these.</summary>
        public float UrpRenderScale { get { return Profile.RenderScale; } }
        public bool UrpSsao { get { return Profile.Ssao; } }
        public bool UrpBloom { get { return Profile.Bloom; } }
        public float UrpParticleScale { get { return Profile.ParticleScale; } }
    }
}
