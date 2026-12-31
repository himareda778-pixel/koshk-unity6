using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>What the build says about itself on the first frame.
    ///
    /// Nobody can look over the player's shoulder the first time he presses Play, and a black screen
    /// tells him nothing. So the build prints one block: the versions it is running on, what it
    /// spawned, what it loaded, and what state the loop is in. Every number that is zero, and every
    /// object that is missing, prints its own line saying what it means, because "it does not work"
    /// costs a conversation and "no Arabic sprites loaded" costs one message.
    ///
    /// It runs after one frame, so every other Start has already built its part of the scene.</summary>
    public static class KioskSelfTest
    {
        public static IEnumerator Report(KioskRuntime runtime)
        {
            yield return null;   // every other Start has run by now

            var sb = new StringBuilder();
            var problems = new List<string>();

            sb.AppendLine("[kiosk] ===== self test =====");
            sb.AppendLine("[kiosk] unity " + Application.unityVersion +
                          "  ·  urp " + UrpVersion() +
                          "  ·  " + Screen.width + "x" + Screen.height +
                          "  ·  " + QualitySettings.GetQualityLevel() + " quality level");

            // ---- the scene
            int parts = runtime.Parts != null ? runtime.Parts.Count : 0;
            int tris = runtime.Triangles;
            sb.AppendLine("[kiosk] parts " + parts + "  ·  triangles " + tris +
                          "  ·  materials " + runtime.Materials.Count);
            if (parts == 0) problems.Add("no parts spawned: the kiosk geometry did not build, the screen will be empty");
            if (tris == 0) problems.Add("no triangles: the meshes are empty");
            if (runtime.Materials.Count == 0) problems.Add("no materials: every part will render magenta");

            for (int i = 0; i < runtime.Materials.Count && i < 3; i++)
            {
                Material m = runtime.Materials[i];
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                sb.AppendLine("[kiosk] material " + m.name + "  rgb(" +
                              (int)(c.r * 255) + "," + (int)(c.g * 255) + "," + (int)(c.b * 255) + ")");
            }

            // ---- the interface
            int glyphs = KioskArabic.Loaded;
            var atlas = KioskArabic.Atlas();
            sb.AppendLine("[kiosk] arabic sprites " + glyphs +
                          (atlas != null ? "  ·  atlas " + atlas.width + "x" + atlas.height : "  ·  atlas MISSING"));
            if (atlas == null)
                problems.Add("Assets/Resources/arabic_atlas.png did not load: every interface word will be blank");
            else if (glyphs == 0)
                problems.Add("the atlas loaded but no sprite was built: the interface text will be blank");

            var hud = Object.FindObjectOfType<KioskHud>();
            sb.AppendLine("[kiosk] hud " + (hud != null ? "present" : "MISSING"));
            if (hud == null) problems.Add("no KioskHud in the scene: no step, order or money on screen");

            var quality = Object.FindObjectOfType<KioskQualityControl>();
            if (quality != null)
            {
                QualityProfile p = quality.Settings.Profile;
                sb.AppendLine("[kiosk] quality tier " + p.Name + " (" + p.NameAr + ")  " +
                              p.Width + "x" + p.Height + " @ scale " + p.RenderScale.ToString("0.00") +
                              "  ·  shadows " + p.ShadowDistance.ToString("0") + "m/" + p.Cascades +
                              "/" + p.ShadowRes + "  ·  msaa " + p.Msaa + "  ·  " + p.TargetFps + " fps");
            }
            else problems.Add("no KioskQualityControl in the scene: there is no quality button");

            bool events = EventSystem.current != null;
            sb.AppendLine("[kiosk] event system " + (events ? "present" : "MISSING") +
                          "  ·  pointer surface " + (Object.FindObjectOfType<KioskPointerSurface>() != null ? "present" : "MISSING"));
            if (!events) problems.Add("no EventSystem: the quality button will draw but never answer a press");
            if (Object.FindObjectOfType<KioskPointerSurface>() == null)
                problems.Add("no KioskPointerSurface: the fryer cannot be clicked, so the loop cannot be played");

            // ---- the pipeline and the camera
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            sb.AppendLine("[kiosk] urp asset " + (pipeline != null ? "assigned" : "MISSING") +
                          (pipeline != null ? "  ·  render scale " + pipeline.renderScale.ToString("0.00") : ""));
            if (pipeline == null)
                problems.Add("no URP asset on Graphics settings: materials will not shade as the frames do");

            var cam = runtime.View != null ? runtime.View : Camera.main;
            if (cam == null) problems.Add("no camera: the screen will be black");
            else sb.AppendLine("[kiosk] camera " + cam.transform.position.ToString("0.00") +
                               " fov " + cam.fieldOfView.ToString("0"));

            // ---- the loop
            Loop loop = runtime.Loop;
            if (loop != null)
            {
                sb.AppendLine("[kiosk] loop " + loop.Phase +
                              "  ·  customer " + loop.CustomerIndex + " of " + loop.Plan.Count +
                              (loop.Current != null ? "  ·  order " + loop.Current.Item + " x" + loop.Current.Qty : "  ·  no order") +
                              "  ·  clock " + Hud.Clock(loop));
                if (loop.Plan.Count == 0) problems.Add("the day has no planned orders: nobody will ever walk up");
            }
            else problems.Add("no Loop: the game has no state");

            sb.AppendLine("[kiosk] =====================");
            Debug.Log(sb.ToString());

            for (int i = 0; i < problems.Count; i++)
                Debug.LogError("[kiosk][FAIL] " + problems[i]);

            if (problems.Count == 0)
                Debug.Log("[kiosk] self test passed: nothing missing, nothing zero. Copy this block if the game looks wrong.");
            else
                Debug.LogError("[kiosk] self test found " + problems.Count + " problem(s). Copy the whole block above.");
        }

        static string UrpVersion()
        {
            var t = typeof(UniversalRenderPipelineAsset);
            var v = t.Assembly.GetName().Version;
            return v != null ? v.ToString(3) : "unknown";
        }
    }
}
