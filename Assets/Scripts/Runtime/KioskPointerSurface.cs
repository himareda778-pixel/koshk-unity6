using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>The adapter the game is played through: a real pointer event on the Unity window.
    ///
    /// The scene is not made of Unity colliders (one GameObject per generated part, no MeshColliders),
    /// so the press is picked by `Koshk.Core.Picker` against the real part bounds rather than by the
    /// physics raycaster. What comes from Unity here is only the event itself: the pixel the pointer
    /// was at when it went down, delivered by the EventSystem. Everything after that is the same code
    /// path the offline frames were rendered from, so the editor and the frame cannot drift apart.
    ///
    /// Every press is logged with the part it hit and the phase change, or the reason it was refused.</summary>
    [RequireComponent(typeof(KioskRuntime))]
    public class KioskPointerSurface : MonoBehaviour, IPointerDownHandler
    {
        KioskRuntime runtime;

        void Awake()
        {
            runtime = GetComponent<KioskRuntime>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (runtime == null || runtime.Loop == null || runtime.Parts == null) return;

            // Unity's screen origin is bottom-left, the input layer's is top-left like the
            // rasteriser's, so the y flips here once and nowhere else.
            float px = eventData.position.x;
            float py = Screen.height - eventData.position.y;

            string line = Press.At(runtime.Parts, runtime.Pointer, px, py, runtime.Loop, runtime.Loop.Log);
            Debug.Log("[kiosk] " + line);
        }
    }

    /// <summary>Builds what the pointer needs and nothing else: an EventSystem, and a full-screen
    /// transparent surface that receives the clicks. Attach this next to KioskRuntime on the same
    /// GameObject and the build is playable with a mouse or a finger.</summary>
    [RequireComponent(typeof(KioskRuntime))]
    public class KioskInputBootstrap : MonoBehaviour
    {
        void Start()
        {
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("KioskPointerCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;   // under the HUD, so the HUD keeps its clicks
            canvasGo.AddComponent<CanvasScaler>();

            var surface = new GameObject("PointerSurface");
            surface.transform.SetParent(canvasGo.transform, false);
            var rect = surface.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = surface.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;

            surface.AddComponent<KioskPointerSurface>();
        }
    }
}
