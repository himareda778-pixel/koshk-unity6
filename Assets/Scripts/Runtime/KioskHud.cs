using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>The HUD in the build, built at runtime and driven by the loop.
    ///
    /// The same rect the offline frame uses (456x200 at 800,20 on a 1280x720 frame) is reproduced as
    /// a right-aligned panel, and every string comes from `Koshk.Core.Hud`, so the build and the frame
    /// cannot disagree about the step.
    ///
    /// Arabic text goes through RTLTMPro when the package is resolved, because that is what shapes and
    /// orders Arabic correctly; if it is not resolved yet the component falls back to TMP so the
    /// project still opens and runs, and a warning says which one is in use. The component type is
    /// looked up by name so this file compiles before either package is present in the editor.</summary>
    public class KioskHud : MonoBehaviour
    {
        public KioskRuntime Runtime;
        public int DesignWidth = 1280, DesignHeight = 720;

        object clock, money, step, fry, order, speech;
        Type textType;

        void Start()
        {
            if (Runtime == null) Runtime = GetComponent<KioskRuntime>();
            Build();
        }

        void Update()
        {
            if (Runtime == null || Runtime.Loop == null || textType == null) return;
            var loop = Runtime.Loop;
            Set(clock, Hud.Clock(loop));
            Set(money, Hud.Money(loop));
            Set(step, Hud.Step(loop));
            Set(fry, Hud.Fry(loop));
            Set(order, Hud.OrderLine(loop));
            Set(speech, Hud.Speech(loop));
        }

        void Build()
        {
            textType = Type.GetType("RTLTMPro.RTLTextMeshPro, RTLTMPro");
            bool rtl = textType != null;
            if (!rtl)
            {
                textType = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
                Debug.LogWarning("[kiosk] RTLTMPro not resolved: HUD text falls back to TMP and Arabic " +
                                 "will not be shaped or reordered until the package is imported.");
            }
            if (textType == null)
            {
                Debug.LogError("[kiosk] no text component available; the HUD is not built.");
                return;
            }

            var canvasGo = new GameObject("KioskHudCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.matchWidthOrHeight = 1f;

            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var pr = panel.AddComponent<RectTransform>();
            // right-aligned, 20 px in from the top-right corner, 456x120 in design units
            pr.anchorMin = new Vector2(1f, 1f);
            pr.anchorMax = new Vector2(1f, 1f);
            pr.pivot = new Vector2(1f, 1f);
            pr.sizeDelta = new Vector2(456f, 200f);
            pr.anchoredPosition = new Vector2(-24f, -20f);
            var img = panel.AddComponent<Image>();
            img.color = new Color(0.08f, 0.09f, 0.10f, 0.88f);
            img.raycastTarget = false;

            clock = AddText(panel.transform, new Vector2(-24f, -8f), 34, new Color(0.93f, 0.91f, 0.85f));
            money = AddText(panel.transform, new Vector2(-92f, -52f), 28, new Color(0.93f, 0.91f, 0.85f));
            step = AddText(panel.transform, new Vector2(-214f, -8f), 30, new Color(0.78f, 0.65f, 0.41f));
            fry = AddText(panel.transform, new Vector2(-214f, -58f), 26, new Color(0.93f, 0.91f, 0.85f));
            // the order line: what was asked for and how many, at reading size. The paper slip on
            // the counter stays a prop, the same way a real kiosk shows the order on the till.
            order = AddText(panel.transform, new Vector2(-96f, -104f), 32, new Color(0.78f, 0.65f, 0.41f));
            speech = AddText(panel.transform, new Vector2(-96f, -154f), 24, new Color(0.93f, 0.91f, 0.85f));

            if (rtl) Debug.Log("[kiosk] HUD text uses RTLTMPro.");
        }

        object AddText(Transform parent, Vector2 anchored, int size, Color colour)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(300f, 44f);
            rect.anchoredPosition = anchored;

            var comp = go.AddComponent(textType);
            SetProp(comp, "fontSize", (float)size);
            SetProp(comp, "color", colour);
            SetProp(comp, "alignment", Enum.Parse(GetPropType(comp, "alignment"), "Right"));
            SetProp(comp, "raycastTarget", false);
            // RTLTMPro's own switch; ignored when the fallback component is in use
            SetProp(comp, "isRTLText", true);
            return comp;
        }

        static Type GetPropType(object o, string name)
        {
            var p = o.GetType().GetProperty(name);
            return p != null ? p.PropertyType : null;
        }

        static void SetProp(object o, string name, object value)
        {
            var p = o.GetType().GetProperty(name);
            if (p == null || !p.CanWrite) return;
            if (value != null && !p.PropertyType.IsInstanceOfType(value) && p.PropertyType != typeof(float))
            {
                // enums and other exact types: only assign when the type matches
                if (!p.PropertyType.Equals(value.GetType())) return;
            }
            try { p.SetValue(o, value); } catch (Exception) { /* a missing property is not fatal */ }
        }

        void Set(object comp, string value)
        {
            if (comp == null) return;
            var p = comp.GetType().GetProperty("text");
            if (p != null && p.CanWrite) p.SetValue(comp, value);
        }
    }
}
