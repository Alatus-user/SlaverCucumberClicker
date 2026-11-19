using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CucumberClicker
{
    /// <summary>
    /// Marks where the banner ad goes. Move and resize this RectTransform in the Scene view like any
    /// UI element; at runtime <see cref="BannerAds"/> places the real (native) ad on top of it.
    /// The grey preview shows in edit mode only. While the game runs, the house ad (your own
    /// default banner, child "HouseAd") fills the slot whenever no real ad is showing.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class BannerAdSlot : MonoBehaviour
    {
        public enum AdSize
        {
            /// <summary>As wide as the slot; the ad network picks the height (about 50–90 dp).</summary>
            Adaptive,
            /// <summary>320×50 dp, centered in the slot.</summary>
            Banner_320x50,
            /// <summary>320×90 dp, centered in the slot.</summary>
            Large_320x90,
            /// <summary>300×250 dp, centered in the slot.</summary>
            MediumRectangle_300x250,
            /// <summary>Exactly the slot's size. Unusual sizes may get few or no ads.</summary>
            ExactSlotSize,
        }

        [Tooltip("Adaptive fills the slot's width. The fixed sizes are centered in the slot. " +
                 "ExactSlotSize uses the slot as drawn, but ad networks rarely fill unusual sizes.")]
        [SerializeField] private AdSize size = AdSize.Adaptive;

        [Tooltip("Once an ad loads, move the game UI down so it starts below the ad. " +
                 "Only applies when the slot touches the top of the screen.")]
        [SerializeField] private bool pushGameDown = true;

        [Tooltip("Your own default banner, shown whenever no real ad is showing (no internet, no ad " +
                 "available, or still loading). Edit the child \"HouseAd\" freely: color, text, images.")]
        [SerializeField] private GameObject houseAd;

        [Tooltip("Optional link opened when the house ad is tapped, e.g. your Google Play page. " +
                 "Leave empty to make it not tappable.")]
        [SerializeField] private string houseAdUrl = "";

        [SerializeField] private Graphic[] previewGraphics;
        [SerializeField] private TMP_Text previewLabel;

        public AdSize Size => size;
        public bool PushGameDown => pushGameDown;
        public RectTransform Rect => (RectTransform)transform;

        public GameObject HouseAd => houseAd;

        private void Awake()
        {
            // While the game runs, the house ad stands in until a real ad loads.
            SetPreviewVisible(false);
            if (houseAd == null) CreateDefaultHouseAd();
            SetupHouseAdLink();
            SetHouseAdVisible(true);
        }

        /// <summary>Shown when no real ad is showing; hidden once one is (see BannerAds).</summary>
        public void SetHouseAdVisible(bool visible)
        {
            if (houseAd != null) houseAd.SetActive(visible);
        }

        private void SetupHouseAdLink()
        {
            if (houseAd == null) return;
            bool hasLink = !string.IsNullOrWhiteSpace(houseAdUrl);
            var image = houseAd.GetComponent<Image>();
            if (image != null) image.raycastTarget = hasLink;
            var button = houseAd.GetComponent<Button>();
            if (button == null) return;
            button.interactable = hasLink;
            if (hasLink) button.onClick.AddListener(() => Application.OpenURL(houseAdUrl.Trim()));
        }

        /// <summary>
        /// Builds a simple default house ad as a child of the slot: a green bar with the game's
        /// name. Used by the scene builder and, if the scene has none, at runtime.
        /// </summary>
        public GameObject CreateDefaultHouseAd()
        {
            var go = new GameObject("HouseAd", typeof(RectTransform), typeof(Image), typeof(Button))
                { layer = gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var background = go.GetComponent<Image>();
            background.color = new Color(0.24f, 0.56f, 0.18f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;

            var textGo = new GameObject("Text", typeof(RectTransform)) { layer = gameObject.layer };
            var textRt = (RectTransform)textGo.transform;
            textRt.SetParent(rt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(24, 8);
            textRt.offsetMax = new Vector2(-24, -8);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.text = "<b>Cucumber Clicker</b>\nTap faster, pickle smarter!";
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 48;
            text.raycastTarget = false;

            houseAd = go;
            return go;
        }

        public void SetPreviewVisible(bool visible)
        {
            if (previewGraphics == null) return;
            foreach (Graphic graphic in previewGraphics)
                if (graphic != null) graphic.enabled = visible;
        }

        /// <summary>Screen-pixel rectangle of the slot (origin bottom-left, like Screen.safeArea).</summary>
        public Rect GetScreenRect()
        {
            Canvas.ForceUpdateCanvases();
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera : null;
            var corners = new Vector3[4];
            Rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return new Rect(min, max - min);
        }

#if UNITY_EDITOR
        // Changing TMP text inside OnValidate logs SendMessage warnings, so do it a frame later.
        private void OnValidate() => UnityEditor.EditorApplication.delayCall += RefreshLabel;
#endif

        private void RefreshLabel()
        {
            if (this == null || previewLabel == null) return;
            previewLabel.text = size switch
            {
                AdSize.Adaptive => "AD BANNER\n(adaptive, slot width)",
                AdSize.Banner_320x50 => "AD BANNER\n320 × 50",
                AdSize.Large_320x90 => "AD BANNER\n320 × 90",
                AdSize.MediumRectangle_300x250 => "AD BANNER\n300 × 250",
                _ => "AD BANNER\n(exact slot size)",
            };
        }
    }
}
