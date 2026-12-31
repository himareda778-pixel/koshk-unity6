using System;
using UnityEngine;

namespace Koshk.Runtime
{
    /// <summary>uGUI text without a compile-time dependency on the text package.
    ///
    /// Arabic has to go through RTLTMPro, because that is what shapes and orders it; if the package
    /// is not resolved yet the component falls back to TMP so the project still opens and runs. Both
    /// types are looked up by name, so this file compiles before either package is imported.
    /// The same helper serves the HUD and the quality panel: one place that knows how to make a
    /// right-aligned Arabic label, rather than two copies that can drift.</summary>
    public static class KioskText
    {
        static Type cached;
        public static bool IsRtl { get; private set; }

        public static Type ComponentType()
        {
            if (cached != null) return cached;
            cached = Type.GetType("RTLTMPro.RTLTextMeshPro, RTLTMPro");
            IsRtl = cached != null;
            if (cached == null)
            {
                cached = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
                if (cached != null)
                    Debug.LogWarning("[kiosk] RTLTMPro not resolved: text falls back to TMP and Arabic " +
                                     "will not be shaped or reordered until the package is imported.");
            }
            if (cached == null) Debug.LogError("[kiosk] no text component available; UI text is not built.");
            return cached;
        }

        /// <summary>A label anchored to its parent's top-left corner, x to the right and y downward,
        /// which is how the panel art is laid out in design units (1280x720).</summary>
        public static object Label(Transform parent, float x, float y, float w, float h,
                                   int size, Color colour, string align, string text)
        {
            var type = ComponentType();
            if (type == null) return null;
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);

            var comp = go.AddComponent(type);
            Set(comp, "fontSize", (float)size);
            Set(comp, "color", colour);
            Set(comp, "text", text);
            Set(comp, "raycastTarget", false);
            Set(comp, "enableWordWrapping", false);
            Set(comp, "isRTLText", true);
            var p = type.GetProperty("alignment");
            if (p != null)
            {
                try { p.SetValue(comp, Enum.Parse(p.PropertyType, align)); }
                catch (Exception) { /* an unknown alignment name leaves the default */ }
            }
            return comp;
        }

        public static void SetText(object comp, string value)
        {
            if (comp == null) return;
            var p = comp.GetType().GetProperty("text");
            if (p != null && p.CanWrite) p.SetValue(comp, value);
        }

        static void Set(object o, string name, object value)
        {
            var p = o.GetType().GetProperty(name);
            if (p == null || !p.CanWrite) return;
            if (value != null && !p.PropertyType.IsInstanceOfType(value)) return;
            try { p.SetValue(o, value); } catch (Exception) { /* a missing property is not fatal */ }
        }
    }
}
