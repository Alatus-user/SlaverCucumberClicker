using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Auto-Click Jar (rebirth 40): a jar that floats beside the big cucumber and bumps it as it taps.
    /// Built at runtime, so the scene doesn't need rebuilding. It also shows Fermentation Interest.
    /// </summary>
    public class AutoClickJarView : MonoBehaviour
    {
        private const float Size = 150;
        private const float TextEvery = 0.5f; // Sum auto taps into one floating number this often.

        private static readonly Color Glass = new Color(0.75f, 0.92f, 0.8f, 0.95f);
        private static readonly Color Lid = new Color(0.85f, 0.6f, 0.15f);
        private static readonly Color TextColor = new Color(0.35f, 0.55f, 0.2f);
        private static readonly Color CritColor = new Color(0.9f, 0.25f, 0.1f);
        private static Sprite jarSprite;

        private RectTransform cucumber;
        private RectTransform rect;
        private FloatingTextSpawner floatingText;
        private Image image;
        private double pending;
        private bool pendingCritical;
        private float textTimer, bumpTime = 1, bobTime;

        public static AutoClickJarView Create(RectTransform cucumber, FloatingTextSpawner floatingText)
        {
            RectTransform rect = new GameObject("AutoClickJar", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(cucumber.parent, false);
            rect.SetSiblingIndex(cucumber.GetSiblingIndex() + 1);
            rect.anchorMin = rect.anchorMax = cucumber.anchorMin;
            rect.sizeDelta = new Vector2(Size, Size);

            var view = rect.gameObject.AddComponent<AutoClickJarView>();
            view.cucumber = cucumber;
            view.rect = rect;
            view.floatingText = floatingText;
            view.image = rect.gameObject.AddComponent<Image>();
            view.image.sprite = JarSprite();
            view.image.color = Glass;
            view.image.preserveAspect = true;
            view.image.raycastTarget = false; // Never steals taps from the cucumber.

            GameManager.Instance.AutoTapped += view.OnAutoTapped;
            GameManager.Instance.InterestPaid += view.OnInterest;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance == null) return;
            GameManager.Instance.AutoTapped -= OnAutoTapped;
            GameManager.Instance.InterestPaid -= OnInterest;
        }

        private void OnAutoTapped(double gained, bool critical)
        {
            pending += gained;
            pendingCritical |= critical;
            bumpTime = 0;
        }

        private void OnInterest(double coins)
        {
            if (floatingText != null)
                floatingText.SpawnAtWorld(rect.position + Vector3.up * 60,
                    Strings.InterestGain(NumberFormatter.Format(coins)), UIStyle.CoinText);
        }

        // Runs from the cucumber's Update too, because this object is inactive until rebirth 40.
        public void Refresh()
        {
            bool show = GameManager.Instance.Rebirth.AutoTapsPerSecond > 0;
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bobTime += dt;
            bumpTime += dt;

            // Sit at the cucumber's lower right and lean toward it on each tap.
            Vector2 c = cucumber.anchoredPosition;
            // The button box can be wider than the screen (see CucumberAreaLayout.spriteScale): keep the jar on screen.
            float half = Mathf.Min(cucumber.rect.width, cucumber.rect.height) * 0.5f;
            float maxX = ((RectTransform)cucumber.parent).rect.width * 0.5f - Size * 0.6f;
            rect.anchoredPosition = c + new Vector2(Mathf.Min(half * 0.85f, maxX), -half * 0.45f + Mathf.Sin(bobTime * 2f) * 12);
            float lean = Mathf.Clamp01(1 - bumpTime / 0.12f);
            rect.localRotation = Quaternion.Euler(0, 0, 18 * lean);

            textTimer += dt;
            if (textTimer < TextEvery || pending <= 0) return;
            textTimer = 0;
            string amount = NumberFormatter.Format(pending);
            if (floatingText != null)
                floatingText.SpawnAtWorld(rect.position + Vector3.up * 40,
                    pendingCritical ? Strings.CriticalGain(amount) : Strings.FloatingGain(amount),
                    pendingCritical ? CritColor : TextColor);
            pending = 0;
            pendingCritical = false;
        }

        /// <summary>A white jar silhouette with a band for the lid; tinted by the Image.</summary>
        private static Sprite JarSprite()
        {
            if (jarSprite != null) return jarSprite;
            const int W = 96, H = 128;
            var texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "AutoJar" };
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[W * H];
            Color lidTint = Lid / Glass.maxColorComponent;
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float body = RoundedBox(px, py, 48, 52, 40, 46, 16);
                float lid = RoundedBox(px, py, 48, 110, 32, 10, 4);
                float d = Mathf.Min(body, lid);
                float alpha = Mathf.Clamp01(0.5f - d);
                Color color = lid < body ? lidTint : Color.white;
                // A lighter stripe so it reads as glass.
                if (lid >= body && px > 22 && px < 32 && py > 22 && py < 82) color = Color.Lerp(color, Color.white, 0.6f);
                color.a = alpha;
                pixels[y * W + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            jarSprite = Sprite.Create(texture, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100);
            jarSprite.name = "AutoJar";
            return jarSprite;
        }

        private static float RoundedBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
            float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }
    }
}
