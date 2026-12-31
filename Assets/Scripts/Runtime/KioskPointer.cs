using UnityEngine;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>Feeds the real pointer into the input layer.
    ///
    /// `Koshk.Core.Press.At` already does the work: it casts a ray through a pixel, hits the real part
    /// bounds, and only advances the loop when the ray reached the fryer and the phase allows it. This
    /// script supplies the pixel from a mouse or a finger and nothing else, so what runs in the editor
    /// is the same code path the offline frames were rendered from.
    ///
    /// Every press is logged with the hit part and the phase change, so the console shows the same
    /// evidence the frame does.</summary>
    [RequireComponent(typeof(KioskRuntime))]
    public class KioskPointer : MonoBehaviour
    {
        KioskRuntime runtime;

        void Awake()
        {
            runtime = GetComponent<KioskRuntime>();
        }

        void Update()
        {
            if (runtime == null || runtime.Loop == null || runtime.Parts == null) return;

            bool pressed = false;
            Vector2 screen = Vector2.zero;

            // touch first: this is a counter game and the build targets mid-range phones
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Ended)
                {
                    pressed = true;
                    screen = t.position;
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                pressed = true;
                screen = Input.mousePosition;
            }

            if (!pressed) return;

            // Unity's screen origin is bottom-left and the input layer's is top-left, the same as the
            // rasteriser's, so the y flips here once and nowhere else.
            float px = screen.x;
            float py = Screen.height - screen.y;

            string line = Press.At(runtime.Parts, runtime.Pointer, px, py, runtime.Loop, runtime.Loop.Log);
            Debug.Log("[kiosk] " + line);
        }
    }
}
