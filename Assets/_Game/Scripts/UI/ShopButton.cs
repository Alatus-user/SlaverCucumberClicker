using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Shopping-cart button at the top right, under the Settings gear and the banner ad slot.
    /// Built at runtime into the game canvas (above the cucumber area, below the drawer and
    /// popups), so the scene doesn't need rebuilding. Opens the <see cref="ShopPanel"/>.
    /// </summary>
    public class ShopButton : MonoBehaviour
    {
        private const float Size = 130;
        private const float RightMargin = 30;     // Lines up with the Settings gear.
        private const float Gap = 16;             // Space under the ad slot / top bar.
        private const float TopBarHeight = 160;   // Same as SceneBuilder.TopBarHeight.
        private const string IconName = "Cart-icon"; // Optional sprite in a Resources folder.

        private static readonly Color Ink = new Color(0.17f, 0.25f, 0.12f);
        private static Sprite cartSprite, circleSprite;

        private RectTransform rect;
        private Vector2Int lastScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register() => GameScene.WhenLoaded(CreateInGame);

        private static void CreateInGame()
        {
            if (GameManager.Instance == null) return;
            var topBar = FindAnyObjectByType<TopBar>();
            if (topBar == null) return;
            Create(topBar.transform.parent);
        }

        public static ShopButton Create(Transform safeRoot)
        {
            var go = new GameObject("ShopButton", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(safeRoot, false);

            // Under the dim overlay and drawer, so the open drawer covers it like the rest of the game.
            Transform dim = safeRoot.Find("DimOverlay");
            if (dim == null) dim = safeRoot.Find("Drawer");
            if (dim != null) rect.SetSiblingIndex(dim.GetSiblingIndex());

            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.sizeDelta = new Vector2(Size, Size);
            rect.anchoredPosition = new Vector2(-RightMargin, -(TopBarHeight + Gap));

            var background = go.AddComponent<Image>();
            background.sprite = CircleSprite();
            background.color = new Color(1, 1, 1, 0.85f);

            var iconRect = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(86, 86);
            var icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = CartSprite();
            icon.color = icon.sprite.name == IconName ? Color.white : Ink;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => ShopPanel.GetOrCreate().Open());

            var shop = go.AddComponent<ShopButton>();
            shop.rect = rect;
            return shop;
        }

        private bool dirty = true;

        private void Start() => RemoveAds.Changed += MarkDirty;

        private void OnDestroy() => RemoveAds.Changed -= MarkDirty;

        // Remove Ads hides the ad slot, so the button moves up under the top bar.
        private void MarkDirty() => dirty = true;

        private void LateUpdate()
        {
            // Rotation/resize moves the slot, so re-place on a screen size change.
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (dirty || screen != lastScreen) PlaceBelowAdSlot();
        }

        /// <summary>Puts the button just under the banner ad slot (or under the top bar if there's none).</summary>
        private void PlaceBelowAdSlot()
        {
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            dirty = false;
            float top = TopBarHeight + Gap;

            var slot = FindAnyObjectByType<BannerAdSlot>();
            Canvas canvas = GetComponentInParent<Canvas>();
            if (slot != null && slot.isActiveAndEnabled && canvas != null)
            {
                Rect slotPx = slot.GetScreenRect();
                var corners = new Vector3[4];
                ((RectTransform)rect.parent).GetWorldCorners(corners); // Overlay: world = screen px.
                float scale = Mathf.Max(canvas.rootCanvas.scaleFactor, 0.0001f);
                float slotBottom = (corners[1].y - slotPx.yMin) / scale; // Canvas units below the root's top.
                top = Mathf.Max(top, slotBottom + Gap);
            }

            rect.anchoredPosition = new Vector2(-RightMargin, -top);
        }

        // ------------------------------------------------------------------ sprites

        private static Sprite CartSprite()
        {
            if (cartSprite != null) return cartSprite;
            cartSprite = Resources.Load<Sprite>(IconName);
            if (cartSprite != null) return cartSprite;

            // No art supplied: draw a simple cart outline (white, tinted by the Image).
            const int S = 128;
            const float Stroke = 5f; // Half-width of the lines.
            var handle = new[] { new Vector2(10, 106), new Vector2(28, 106) };
            var basket = new[]
            {
                new Vector2(28, 106), new Vector2(44, 46),  // Back edge down to the base.
                new Vector2(44, 46), new Vector2(104, 46),  // Base.
                new Vector2(104, 46), new Vector2(118, 92), // Front edge.
                new Vector2(118, 92), new Vector2(32, 92),  // Rim.
                new Vector2(76, 92), new Vector2(76, 46),   // Divider.
                new Vector2(38, 68), new Vector2(111, 68),  // Middle rail.
            };

            cartSprite = Draw("Cart", S, (x, y) =>
            {
                float d = Segment(x, y, handle[0], handle[1]) - Stroke;
                for (int i = 0; i < basket.Length; i += 2)
                    d = Mathf.Min(d, Segment(x, y, basket[i], basket[i + 1]) - Stroke);
                d = Mathf.Min(d, Vector2.Distance(new Vector2(x, y), new Vector2(52, 26)) - 10);
                d = Mathf.Min(d, Vector2.Distance(new Vector2(x, y), new Vector2(98, 26)) - 10);
                return d;
            });
            return cartSprite;
        }

        private static Sprite CircleSprite()
        {
            if (circleSprite != null) return circleSprite;
            const int S = 128;
            circleSprite = Draw("ShopCircle", S, (x, y) =>
                Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) - (S / 2f - 1));
            return circleSprite;
        }

        /// <summary>Renders a signed distance function (negative = inside) as a white, anti-aliased sprite.</summary>
        private static Sprite Draw(string name, int size, System.Func<float, float, float> sdf)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name };
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float alpha = Mathf.Clamp01(0.5f - sdf(x + 0.5f, y + 0.5f));
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            sprite.name = name;
            return sprite;
        }

        private static float Segment(float x, float y, Vector2 a, Vector2 b)
        {
            var p = new Vector2(x, y);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
