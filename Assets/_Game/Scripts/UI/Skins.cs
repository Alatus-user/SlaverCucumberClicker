using System;
using System.Collections.Generic;
using UnityEngine;

namespace CucumberClicker
{
    [Serializable]
    public class BackgroundSkin
    {
        [Min(0)] public int rebirthLevel;
        public Sprite sprite;
    }

    /// <summary>A collectible pickle found in fermented jars when they're sold. Worn from the Shop.</summary>
    [Serializable]
    public class RareSkin
    {
        [Tooltip("Saved in the player's save file. Don't rename once released.")]
        public string id;
        public string displayName;
        public Sprite sprite;
        [Tooltip("Chance per fermented jar sold: 1 in this many.")]
        [Min(1)] public int oneIn = 20;
        [Tooltip("Non-transparent part of the sprite (texture pixels), for small icons. Filled by SkinDataSetup.")]
        public Rect iconRect;
    }

    /// <summary>Picks the tap-button picture and the background from the game state.</summary>
    public static class Skins
    {
        /// <summary>0 for 0-9 coins, 1 for 10-99, 2 for 100-999, ... capped at skinCount - 1. -1 if there are no skins.</summary>
        public static int PickleSkinIndex(double pickles, int skinCount)
        {
            if (skinCount <= 0) return -1;
            int index = 0;
            // Multiplying (not Log10) keeps exact powers of ten exact: 1000 must give 3, not 2.
            for (double threshold = 10; pickles >= threshold && index < skinCount - 1; threshold *= 10)
                index++;
            return index;
        }

        /// <summary>The coin-based pickle skin for the coins the player has right now, or -1 if there are no skins.</summary>
        public static int CurrentPickleIndex(GameManager game)
        {
            Sprite[] skins = game.Config.pickleSkins;
            return PickleSkinIndex(Math.Floor(game.Wallet.Coins), skins == null ? 0 : skins.Length);
        }

        /// <summary>The big pickle right now: the worn rare skin, or else the coin-based one. Null if none.</summary>
        public static Sprite CurrentSprite(GameManager game) => SpriteFor(game.Config, game.State);

        /// <summary>Same as <see cref="CurrentSprite"/>, cropped for small icons.</summary>
        public static Sprite CurrentIcon(GameManager game) => IconFor(game.Config, game.State);

        /// <summary>The player's pickle for a game state (works without a GameManager, e.g. on the loading screen).</summary>
        public static Sprite SpriteFor(GameConfig config, GameState state)
        {
            RareSkin worn = WornSkin(config, state);
            if (worn != null && worn.sprite != null) return worn.sprite;
            return CoinSprite(config, CoinIndex(config, state));
        }

        /// <summary>Same as <see cref="SpriteFor"/>, cropped to the visible part.</summary>
        public static Sprite IconFor(GameConfig config, GameState state)
        {
            RareSkin worn = WornSkin(config, state);
            if (worn != null && worn.sprite != null) return Icon(worn);
            return PickleIcon(config, CoinIndex(config, state));
        }

        private static int CoinIndex(GameConfig config, GameState state) =>
            PickleSkinIndex(Math.Floor(state?.coins ?? 0), config.pickleSkins == null ? 0 : config.pickleSkins.Length);

        /// <summary>The rare skin the player wears (only if they've found it), or null.</summary>
        public static RareSkin WornSkin(GameConfig config, GameState state)
        {
            if (state == null || string.IsNullOrEmpty(state.wornSkin) || config.rareSkins == null) return null;
            if (state.unlockedSkins == null || !state.unlockedSkins.Contains(state.wornSkin)) return null;
            foreach (RareSkin skin in config.rareSkins)
                if (skin != null && skin.id == state.wornSkin) return skin;
            return null;
        }

        /// <summary>Crops any sprite to <paramref name="rect"/> (texture pixels). Returns the sprite itself if rect is empty.</summary>
        public static Sprite Cropped(Sprite sprite, Rect rect) => sprite == null ? null : Crop(sprite, rect);

        public static Sprite CoinSprite(GameConfig config, int index)
        {
            Sprite[] skins = config.pickleSkins;
            return skins == null || index < 0 || index >= skins.Length ? null : skins[index];
        }

        /// <summary>Coin skin <paramref name="index"/> cropped to its visible part, so it fills a small icon. Null if missing.</summary>
        public static Sprite PickleIcon(GameConfig config, int index)
        {
            Sprite skin = CoinSprite(config, index);
            if (skin == null) return null;
            Rect[] rects = config.pickleIconRects;
            return Crop(skin, rects != null && index < rects.Length ? rects[index] : default);
        }

        public static Sprite Icon(RareSkin skin) => skin == null || skin.sprite == null ? null : Crop(skin.sprite, skin.iconRect);

        private static readonly Dictionary<Sprite, Sprite> iconCache = new Dictionary<Sprite, Sprite>();

        private static Sprite Crop(Sprite sprite, Rect rect)
        {
            if (iconCache.TryGetValue(sprite, out Sprite icon) && icon != null) return icon;
            // Not measured yet: the whole sprite still works, just smaller.
            if (rect.width < 1 || rect.height < 1) return sprite;
            icon = Sprite.Create(sprite.texture, rect, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit);
            icon.name = sprite.name + " (icon)";
            iconCache[sprite] = icon;
            return icon;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => iconCache.Clear();

        /// <summary>The background with the highest rebirthLevel not above <paramref name="rebirthLevel"/>, or null.</summary>
        public static Sprite BackgroundFor(BackgroundSkin[] backgrounds, int rebirthLevel)
        {
            Sprite best = null;
            int bestLevel = int.MinValue;
            if (backgrounds == null) return null;
            foreach (BackgroundSkin skin in backgrounds)
            {
                if (skin == null || skin.sprite == null || skin.rebirthLevel > rebirthLevel || skin.rebirthLevel < bestLevel) continue;
                best = skin.sprite;
                bestLevel = skin.rebirthLevel;
            }
            return best;
        }
    }
}
