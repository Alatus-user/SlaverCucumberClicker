using System;
using System.Collections.Generic;

namespace CucumberClicker
{
    /// <summary>
    /// Rare pickle skins: found in fermented jars when they're sold, worn from the Shop.
    /// Every jar sold rolls once for each skin the player doesn't have yet (1 in RareSkin.oneIn).
    /// Found and worn skins survive rebirths; only Reset Progress clears them.
    /// While a skin is worn, the big pickle no longer follows the player's coins.
    /// </summary>
    public class Wardrobe
    {
        private readonly GameState state;
        private readonly GameConfig config;
        private readonly Func<double> random; // [0, 1)

        /// <summary>Fired once per newly found skin.</summary>
        public event Action<RareSkin> Found;
        /// <summary>Fired when a skin is found, worn or taken off.</summary>
        public event Action Changed;

        public Wardrobe(GameState state, GameConfig config, Func<double> random = null)
        {
            this.state = state;
            this.config = config;
            this.random = random ?? (() => UnityEngine.Random.value * 0.99999994);
        }

        public RareSkin[] All => config.rareSkins ?? Array.Empty<RareSkin>();

        public bool Has(RareSkin skin) => skin != null && state.unlockedSkins.Contains(skin.id);

        /// <summary>The skin being worn, or null for the coin-based pickle.</summary>
        public RareSkin Worn => Skins.WornSkin(config, state);

        public bool IsWorn(RareSkin skin) => skin != null && Worn == skin;

        /// <summary>Wear a found skin, or pass null to go back to the coin-based pickle.</summary>
        public bool Wear(RareSkin skin)
        {
            if (skin != null && !Has(skin)) return false;
            state.wornSkin = skin == null ? "" : skin.id;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Rolls for every locked skin once per jar. Returns the skins found (usually none).</summary>
        public List<RareSkin> RollForJars(int jars)
        {
            var found = new List<RareSkin>();
            for (int jar = 0; jar < jars; jar++)
            {
                foreach (RareSkin skin in All)
                {
                    if (skin == null || string.IsNullOrEmpty(skin.id) || Has(skin)) continue;
                    if (random() * Math.Max(1, skin.oneIn) >= 1) continue;
                    Unlock(skin);
                    found.Add(skin);
                }
            }
            foreach (RareSkin skin in found) Found?.Invoke(skin);
            if (found.Count > 0) Changed?.Invoke();
            return found;
        }

        /// <summary>Cheat panel / tests.</summary>
        public void SetUnlocked(RareSkin skin, bool unlocked)
        {
            if (skin == null) return;
            if (unlocked) Unlock(skin);
            else
            {
                state.unlockedSkins.Remove(skin.id);
                if (state.wornSkin == skin.id) state.wornSkin = "";
            }
            Changed?.Invoke();
        }

        public void ResetAll()
        {
            state.unlockedSkins.Clear();
            state.wornSkin = "";
            Changed?.Invoke();
        }

        private void Unlock(RareSkin skin)
        {
            if (!state.unlockedSkins.Contains(skin.id)) state.unlockedSkins.Add(skin.id);
        }
    }
}
