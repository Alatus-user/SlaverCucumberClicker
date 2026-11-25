using System;
using UnityEngine;

namespace CucumberClicker
{
    /// <summary>
    /// Whether the player owns the "Remove Ads" item. Saved in PlayerPrefs so the banner stays
    /// away from the first frame; the store re-confirms it (and restores it on a new phone).
    /// </summary>
    public static class RemoveAds
    {
        private const string Key = "remove_ads_owned";

        public static event Action Changed;

        public static bool Owned => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void Set(bool owned)
        {
            if (owned == Owned) return;
            PlayerPrefs.SetInt(Key, owned ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
