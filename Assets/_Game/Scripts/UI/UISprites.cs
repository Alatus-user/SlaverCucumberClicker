using UnityEngine;

namespace CucumberClicker.UI
{
    /// <summary>Small icons drawn in code, so they need no art files. White, tinted by the Image.</summary>
    public static class UISprites
    {
        private static Sprite lockSprite;

        /// <summary>A padlock: rounded body with a keyhole, and a ring-shaped shackle on top.</summary>
        public static Sprite Lock()
        {
            if (lockSprite != null) return lockSprite;
            const int S = 128;
            lockSprite = Draw("Lock", S, (x, y) =>
            {
                var p = new Vector2(x, y);
                float body = RoundedBox(p, new Vector2(64, 42), new Vector2(42, 34), 10);
                // Shackle: a ring (radius 26, 9 thick), only above the body's top.
                float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(64, 80)) - 26) - 9;
                if (y < 70) ring = Mathf.Max(ring, 70 - y);
                float keyhole = Mathf.Min(Vector2.Distance(p, new Vector2(64, 48)) - 9,
                    RoundedBox(p, new Vector2(64, 34), new Vector2(4, 12), 2));
                return Mathf.Max(Mathf.Min(body, ring), -keyhole);
            });
            return lockSprite;
        }

        private static float RoundedBox(Vector2 p, Vector2 center, Vector2 half, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + Vector2.one * r;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        /// <summary>Renders a signed distance function (negative = inside) as an anti-aliased sprite.</summary>
        private static Sprite Draw(string name, int size, System.Func<float, float, float> sdf)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name };
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - sdf(x + 0.5f, y + 0.5f)));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            sprite.name = name;
            return sprite;
        }
    }
}
