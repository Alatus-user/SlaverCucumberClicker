using System;
using UnityEngine;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Fits this RectTransform inside <see cref="Screen.safeArea"/> on the top and sides,
    /// minus <see cref="ReservedTopPixels"/> at the top for the banner ad.
    /// The bottom is left at the screen edge so the drawer background can run under the
    /// home indicator; the drawer pads its own buttons with <see cref="BottomInset"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        /// <summary>Insets in canvas (reference) units.</summary>
        public static float TopInset { get; private set; }
        public static float BottomInset { get; private set; }
        public static event Action Changed;

        /// <summary>
        /// Extra screen pixels kept free below the safe-area top (the top banner ad sits there).
        /// </summary>
        public static float ReservedTopPixels { get; set; }

        [Tooltip("On for the game's root: leaves the bottom at the screen edge, applies ReservedTopPixels " +
                 "and publishes the insets. Off: just fits all four sides to the safe area (ad layer).")]
        [SerializeField] private bool gameRoot = true;

        public bool GameRoot { get => gameRoot; set => gameRoot = value; }

        private RectTransform rectTransform;
        private Canvas canvas;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private float lastScale;
        private float lastReserved;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
        }

        private void OnEnable() => Apply();

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea
                || lastScreenSize.x != Screen.width || lastScreenSize.y != Screen.height
                || !Mathf.Approximately(lastScale, canvas.scaleFactor)
                || !Mathf.Approximately(lastReserved, ReservedTopPixels))
            {
                Apply();
            }
        }

        private void Apply()
        {
            Rect safe = Screen.safeArea;
            float width = Screen.width, height = Screen.height;
            if (width <= 0 || height <= 0) return;

            lastSafeArea = safe;
            lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            lastScale = canvas.scaleFactor;
            lastReserved = ReservedTopPixels;

            if (!gameRoot)
            {
                rectTransform.anchorMin = new Vector2(safe.xMin / width, safe.yMin / height);
                rectTransform.anchorMax = new Vector2(safe.xMax / width, safe.yMax / height);
                rectTransform.offsetMin = Vector2.zero;
                rectTransform.offsetMax = Vector2.zero;
                return;
            }

            float top = Mathf.Clamp(safe.yMax - ReservedTopPixels, safe.yMin, safe.yMax);
            rectTransform.anchorMin = new Vector2(safe.xMin / width, 0);
            rectTransform.anchorMax = new Vector2(safe.xMax / width, top / height);
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;

            float scale = Mathf.Max(lastScale, 0.0001f);
            TopInset = (height - safe.yMax) / scale;
            BottomInset = safe.yMin / scale;
            Changed?.Invoke();
        }
    }
}
