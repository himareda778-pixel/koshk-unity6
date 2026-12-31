using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>The in-game quality control: a button the player presses, not a panel in a frame.
    ///
    /// One press steps the tier Low -> Medium -> High -> Low, and the tier sets the output
    /// resolution through Screen.SetResolution, the internal resolution through the URP asset's
    /// render scale, and the shadow, texture, MSAA, anisotropy and frame-rate settings through
    /// QualitySettings and Application. Nothing is recorded without being applied: `Apply` is the
    /// only path that changes state, and it is called at start and on every press.
    ///
    /// The panel is laid out in the same design units (1280x720) and the same order as the offline
    /// panel art, and every number it prints comes from `Koshk.Core.Quality`, so the build and the
    /// frame cannot show different tiers.
    ///
    /// The keyboard shortcut exists because a kiosk panel with no mouse attached still has to be
    /// changeable by whoever sets the machine up.</summary>
    public class KioskQualityControl : MonoBehaviour
    {
        public bool ShowPanel = true;
        public KeyCode CycleKey = KeyCode.F2;

        public Settings Settings = new Settings();

        const int DesignWidth = 1280, DesignHeight = 720;
        const float PanelW = 440f, PanelH = 296f, PanelX = 80f, PanelY = 100f;

        object currentText, buttonText;
        readonly List<object> rowNames = new List<object>();
        readonly List<object> rowRes = new List<object>();
        readonly List<object> rowNums = new List<object>();
        readonly List<Image> rowBars = new List<Image>();
        readonly List<Image> rowRules = new List<Image>();
        static readonly Color Cream = new Color(0.933f, 0.910f, 0.855f);
        static readonly Color Gold = new Color(0.776f, 0.651f, 0.408f);
        static readonly Color Dim = new Color(0.63f, 0.63f, 0.61f);

        void Start()
        {
            if (ShowPanel) Build();
            EnsureEventSystem();
            Apply();
            Refresh();
        }

        void Update()
        {
            if (Input.GetKeyDown(CycleKey)) Cycle();
        }

        /// <summary>The one press the player has. Public so a kiosk's own input surface can call it.</summary>
        public void Cycle()
        {
            Settings.NextTier();
            Apply();
            Refresh();
            QualityProfile p = Settings.Profile;
            Debug.Log(string.Format("[kiosk] quality -> {0} {1}x{2} (internal {3}x{4}, render scale {5:0.00}), " +
                                    "shadows {6:0}m/{7}/{8}, texture mip limit {9}, msaa {10}, aniso {11}, {12} fps",
                p.Name, p.Width, p.Height, p.InternalWidth, p.InternalHeight, p.RenderScale,
                p.ShadowDistance, p.Cascades, p.ShadowRes, p.MipLimit, p.Msaa, p.Aniso, p.TargetFps));
        }

        /// <summary>Applies the current tier to the engine. Every number the panel prints is set
        /// here: output resolution, shadows, texture mip limit, MSAA, anisotropy, LOD bias, frame
        /// rate, and the URP asset's render scale. Core stays pure C#; the engine calls live here.</summary>
        public void Apply()
        {
            QualityProfile p = Settings.Profile;

            Screen.SetResolution(p.Width, p.Height, Settings.Fullscreen);

            QualitySettings.shadowDistance = p.ShadowDistance;
            QualitySettings.shadowCascades = p.Cascades;
            QualitySettings.shadowResolution = p.ShadowRes >= 4096 ? UnityEngine.ShadowResolution.VeryHigh
                                            : p.ShadowRes >= 2048 ? UnityEngine.ShadowResolution.High
                                            : UnityEngine.ShadowResolution.Medium;
            QualitySettings.antiAliasing = p.Msaa;
            QualitySettings.anisotropicFiltering = p.Aniso >= 8 ? AnisotropicFiltering.ForceEnable
                                                : p.Aniso <= 1 ? AnisotropicFiltering.Disable
                                                : AnisotropicFiltering.Enable;
            QualitySettings.lodBias = p.LodBias;
            QualitySettings.globalTextureMipmapLimit = p.MipLimit;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = p.TargetFps;

            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                asset.renderScale = p.RenderScale;
                asset.msaaSampleCount = p.Msaa;
            }
            else
            {
                // no URP asset assigned yet: the QualitySettings half is applied, and the render
                // scale lands the first time a pipeline asset is present
                Debug.LogWarning("[kiosk] no URP asset on GraphicsSettings: render scale " +
                                 p.RenderScale.ToString("0.00") + " not applied this time.");
            }
        }

        /// <summary>A uGUI button only receives a press when something is raycasting input at it.
        /// A scene built from code has no EventSystem, so the panel would draw and never answer.
        /// The input module is chosen by what is present: the Input System's module when the package
        /// is resolved, otherwise the legacy one. Looked up by name so this file compiles either way.</summary>
        void EnsureEventSystem()
        {
            if (UnityEngine.EventSystems.EventSystem.current != null) return;
            var go = new GameObject("KioskEventSystem");
            go.transform.SetParent(transform, false);
            go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            var module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (module != null)
            {
                go.AddComponent(module);
                Debug.Log("[kiosk] input module: InputSystemUIInputModule");
            }
            else
            {
                go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
                Debug.Log("[kiosk] input module: StandaloneInputModule");
            }
        }

        void Build()
        {
            var canvasGo = new GameObject("KioskQualityCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;             // above the HUD panel
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.matchWidthOrHeight = 1f;

            var panelGo = new GameObject("Panel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var rect = panelGo.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(PanelW, PanelH);
            rect.anchoredPosition = new Vector2(PanelX, -PanelY);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.063f, 0.067f, 0.078f, 0.965f);
            bg.raycastTarget = false;

            KioskText.Label(panelGo.transform, 24f, 12f, 320f, 36f, 30, Cream, "Right", "الجودة و الدقة");
            currentText = KioskText.Label(panelGo.transform, 20f, 14f, 220f, 30f, 22, Gold, "Left", "");

            float y = 64f;
            for (int i = 0; i < Quality.Count; i++)
            {
                QualityProfile p = Quality.Get((Tier)i);
                // the selected row is marked by a gold bar at its edge and a gold rule under it,
                // never by a gold fill: a filled row would look like the filled button, and the row
                // a player most needs to read would be the one with the least contrast
                var barGo = new GameObject("Bar" + i);
                barGo.transform.SetParent(panelGo.transform, false);
                var br2 = barGo.AddComponent<RectTransform>();
                br2.anchorMin = new Vector2(0f, 1f);
                br2.anchorMax = new Vector2(0f, 1f);
                br2.pivot = new Vector2(0f, 1f);
                br2.sizeDelta = new Vector2(5f, 60f);
                br2.anchoredPosition = new Vector2(PanelW - 10f, -y + 8f);
                var bar = barGo.AddComponent<Image>();
                bar.raycastTarget = false;
                rowBars.Add(bar);

                var ruleGo = new GameObject("Rule" + i);
                ruleGo.transform.SetParent(panelGo.transform, false);
                var rr = ruleGo.AddComponent<RectTransform>();
                rr.anchorMin = new Vector2(0f, 1f);
                rr.anchorMax = new Vector2(0f, 1f);
                rr.pivot = new Vector2(0f, 1f);
                rr.sizeDelta = new Vector2(PanelW - 22f, 2f);
                rr.anchoredPosition = new Vector2(8f, -y - 53f);
                var rule = ruleGo.AddComponent<Image>();
                rule.raycastTarget = false;
                rowRules.Add(rule);

                rowNames.Add(KioskText.Label(panelGo.transform, PanelW - 20f - 200f, y - 2f, 200f, 34f, 24, Cream, "Right", p.NameAr));
                rowRes.Add(KioskText.Label(panelGo.transform, 22f, y, 200f, 30f, 22, Cream, "Left", p.Width + "x" + p.Height));
                rowNums.Add(KioskText.Label(panelGo.transform, 22f, y + 28f, 400f, 24f, 14, Dim, "Left", Quality.Numbers(p)));
                y += 58f;
            }

            // the pressable control: a real uGUI Button, gold filled, so a thumb on a phone screen
            // hits a target the size of a fingertip rather than a line of text
            var btnGo = new GameObject("ChangeQuality");
            btnGo.transform.SetParent(panelGo.transform, false);
            var br = btnGo.AddComponent<RectTransform>();
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(0f, 1f);
            br.pivot = new Vector2(0f, 1f);
            br.sizeDelta = new Vector2(PanelW - 41f, 44f);
            br.anchoredPosition = new Vector2(20f, -244f);
            var img = btnGo.AddComponent<Image>();
            img.color = new Color(0.776f, 0.651f, 0.408f, 1f);
            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            var colours = btn.colors;
            colours.pressedColor = new Color(0.62f, 0.51f, 0.30f, 1f);
            colours.highlightedColor = new Color(0.86f, 0.74f, 0.50f, 1f);
            btn.colors = colours;
            btn.onClick.AddListener(Cycle);

            buttonText = KioskText.Label(btnGo.transform, 0f, 9f, PanelW - 48f, 28f, 22,
                                         new Color(0.08f, 0.09f, 0.10f), "Center", "اضغط لتغيير الجودة");


        }

        void Refresh()
        {
            KioskText.SetText(currentText, "الحالي: " + Settings.Profile.NameAr);

            for (int i = 0; i < rowBars.Count; i++)
            {
                bool on = (int)Settings.Tier == i;
                var mark = on ? new Color(0.776f, 0.651f, 0.408f, 1f) : new Color(0f, 0f, 0f, 0f);
                rowBars[i].color = mark;
                rowRules[i].color = mark;
                Tint(rowNames[i], on ? Gold : Dim);
                Tint(rowRes[i], on ? Gold : Cream);
                Tint(rowNums[i], on ? Gold : Dim);
            }
        }

        static void Tint(object comp, Color colour)
        {
            if (comp == null) return;
            var p = comp.GetType().GetProperty("color");
            if (p != null && p.CanWrite) { try { p.SetValue(comp, colour); } catch (System.Exception) { } }
        }
    }
}
