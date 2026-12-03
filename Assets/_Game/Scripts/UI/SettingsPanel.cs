using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Popup opened by the settings (gear) button. Built at runtime on first use, so the scene
    /// doesn't need rebuilding. Holds the screenshot button, which saves to the phone gallery.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        private const string Album = "Cucumber Clicker";
        private const float FontSize = 44;
        private const string ScreenshotIconName = "Screenshot-icon"; // In Assets/_Game/Art/Resources.

        private static readonly Color Cream = new Color(1f, 0.97f, 0.9f);
        private static readonly Color Ink = new Color(0.17f, 0.25f, 0.12f);

        public static SettingsPanel Instance { get; private set; }

        private GameObject panel;
        private RectTransform card, privacyButton, closeButton;
        private Toast toast;
        private bool capturing;

        public bool IsOpen => panel != null && panel.activeSelf;

        public static SettingsPanel GetOrCreate(Toast toast)
        {
            if (Instance != null) return Instance;

            var go = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900; // Above the game, below the cheat panel.

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Instance = go.AddComponent<SettingsPanel>();
            Instance.toast = toast;
            Instance.Build();
            return Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            // Google requires a way to change ad consent where the consent form applies (EU/UK).
            bool privacy = BannerAds.PrivacyOptionsRequired && !RemoveAds.Owned;
            privacyButton.gameObject.SetActive(privacy);
            card.sizeDelta = new Vector2(820, privacy ? 1260 : 1100);
            if (privacy) Dock(privacyButton, 1, -1040, -910);
            Dock(closeButton, 1, privacy ? -1200 : -1040, privacy ? -1070 : -910);
            panel.SetActive(true);
        }

        private void ShowPrivacyOptions()
        {
            Close();
            BannerAds.ShowPrivacyOptions();
        }

        public void Close()
        {
            panel.SetActive(false);
            PlayerPrefs.Save(); // Keep the chosen volumes even if the app is killed.
        }

        private void Build()
        {
            RectTransform root = Stretch(Node("SafeRoot", transform));
            root.gameObject.AddComponent<SafeArea>();

            RectTransform dim = Stretch(Node("Panel", root));
            var dimButton = dim.gameObject.AddComponent<Button>(); // Tap outside the card to close.
            dimButton.targetGraphic = Image(dim, new Color(0, 0, 0, 0.6f));
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);
            panel = dim.gameObject;

            card = Node("Card", dim);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(820, 1100);
            Image(card, Cream); // Blocks taps so they don't reach the dim button.

            TextMeshProUGUI title = Label(card, Strings.SettingsTitle, 60);
            title.fontStyle = FontStyles.Bold;
            title.color = Ink;
            Dock(title.rectTransform, 1, -140, -30);

            VolumeRow(card, "MusicRow", Strings.Music, SoundSettings.Music, v => SoundSettings.Music = v, -270, -160);
            VolumeRow(card, "SoundRow", Strings.Sounds, SoundSettings.Sound, v => SoundSettings.Sound = v, -390, -280);

            RectTransform shot = MakeButton(card, "ScreenshotButton", Strings.TakeScreenshot, UIStyle.Affordable, TakeScreenshot);
            Dock(shot, 1, -560, -430);
            AddIcon(shot, ScreenshotIconName);

            RectTransform share = MakeButton(card, "ShareButton", Strings.Share, UIStyle.Highlight, ShareScreenshot);
            Dock(share, 1, -720, -590);

            RectTransform reset = MakeButton(card, "ResetButton", Strings.ResetProgress, new Color(0.85f, 0.25f, 0.2f), AskReset);
            Dock(reset, 1, -880, -750);

            privacyButton = MakeButton(card, "PrivacyButton", Strings.PrivacyChoices, UIStyle.Affordable, ShowPrivacyOptions);
            privacyButton.gameObject.SetActive(false); // Shown by Open() when required.

            closeButton = MakeButton(card, "CloseButton", Strings.Close, UIStyle.Unaffordable, Close);
            Dock(closeButton, 1, -1040, -910);

            panel.SetActive(false);
        }

        /// <summary>Two-step confirmation (gamerule 5). The dialog sits under this canvas, so close first.</summary>
        private void AskReset()
        {
            var dialog = FindAnyObjectByType<ConfirmDialog>(FindObjectsInactive.Include);
            if (dialog == null) return;
            Close();
            dialog.Show(Strings.ResetQuestion, Strings.Reset, Strings.Cancel, () =>
                dialog.Show(Strings.ResetQuestionAgain, Strings.Reset, Strings.Cancel, () =>
                {
                    GameManager.Instance.ResetProgress();
                    if (toast != null) toast.Show(Strings.ResetDone);
                }));
        }

        /// <summary>Puts a sprite from a Resources folder at the left end of a button.</summary>
        private static void AddIcon(RectTransform button, string spriteName)
        {
            var sprite = Resources.Load<Sprite>(spriteName);
            if (sprite == null)
            {
                Debug.LogWarning($"SettingsPanel: no sprite named '{spriteName}' in a Resources folder.");
                return;
            }

            RectTransform icon = Node("Icon", button);
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0, 0.5f);
            icon.anchoredPosition = new Vector2(40, 0);
            icon.sizeDelta = new Vector2(100, 80);
            Image image = Image(icon, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false; // Taps go to the button.
        }

        /// <summary>A label on the left and a 0..1 volume slider on the right.</summary>
        private static void VolumeRow(RectTransform card, string name, string text, float value, Action<float> onChange, float bottom, float top)
        {
            RectTransform row = Node(name, card);
            Dock(row, 1, bottom, top);

            TextMeshProUGUI label = Label(row, text, FontSize);
            label.color = Ink;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Left;
            label.rectTransform.anchorMax = new Vector2(0.3f, 1);

            RectTransform sliderRect = Stretch(Node("Slider", row));
            sliderRect.anchorMin = new Vector2(0.32f, 0);

            Slider slider = MakeSlider(sliderRect);
            slider.value = value; // Before the listener, so opening the panel doesn't re-save.
            slider.onValueChanged.AddListener(v => onChange(v));
        }

        private static Slider MakeSlider(RectTransform root)
        {
            const float HandleSize = 70;

            RectTransform track = Stretch(Node("Track", root));
            track.anchorMin = new Vector2(0, 0.4f);
            track.anchorMax = new Vector2(1, 0.6f);
            Image(track, new Color(0.82f, 0.8f, 0.74f)); // Also the hit area for taps on the bar.

            // Fill and handle travel inside these insets so the handle's centre stays on the track.
            RectTransform fillArea = Stretch(Node("FillArea", root));
            fillArea.anchorMin = track.anchorMin;
            fillArea.anchorMax = track.anchorMax;
            fillArea.offsetMin = new Vector2(HandleSize / 2, 0);
            fillArea.offsetMax = new Vector2(-HandleSize / 2, 0);
            RectTransform fill = Node("Fill", fillArea);
            fill.sizeDelta = new Vector2(HandleSize, 0);
            Image(fill, UIStyle.Affordable).raycastTarget = false;

            RectTransform handleArea = Stretch(Node("HandleArea", root));
            handleArea.offsetMin = new Vector2(HandleSize / 2, 0);
            handleArea.offsetMax = new Vector2(-HandleSize / 2, 0);
            RectTransform handle = Node("Handle", handleArea);
            handle.sizeDelta = new Vector2(HandleSize, -20);
            Image handleImage = Image(handle, Ink);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = 0;
            slider.maxValue = 1;
            return slider;
        }

        private void TakeScreenshot()
        {
            if (!capturing) StartCoroutine(Capture((shot, filename) =>
                NativeGallery.SaveImageToGallery(shot, Album, filename, (success, path) =>
                    toast.Show(success ? Strings.ScreenshotSaved : Strings.ScreenshotFailed))));
        }

        /// <summary>Opens the phone's share sheet (WhatsApp, LINE, Instagram...) with a screenshot.</summary>
        private void ShareScreenshot()
        {
            if (!capturing) StartCoroutine(Capture((shot, filename) =>
                new NativeShare().AddFile(shot, filename).SetText(Strings.ShareText).Share()));
        }

        /// <summary>Closes the popup, grabs the game screen, and hands it to <paramref name="use"/>.</summary>
        private IEnumerator Capture(Action<Texture2D, string> use)
        {
            capturing = true;
            Close(); // Capture the game, not this popup.
            yield return new WaitForEndOfFrame();

            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            string filename = $"CucumberClicker_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            try
            {
                use(shot, filename);
            }
            finally
            {
                // Both plugins encode the PNG before returning, so destroying here is safe.
                Destroy(shot);
                capturing = false;
            }
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Pins a rect across the card's width, between two offsets from the top (edge 1).</summary>
        private static void Dock(RectTransform rect, float edge, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.offsetMin = new Vector2(50, bottom);
            rect.offsetMax = new Vector2(-50, top);
        }

        private static Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string text, float size)
        {
            RectTransform rect = Stretch(Node("Label", parent));
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform MakeButton(RectTransform parent, string name, string text, Color color, Action onClick)
        {
            RectTransform rect = Node(name, parent);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Image(rect, color);
            button.onClick.AddListener(() => onClick());

            TextMeshProUGUI label = Label(rect, text, FontSize);
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
            return rect;
        }
    }
}
