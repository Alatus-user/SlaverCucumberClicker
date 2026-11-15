using System;
using UnityEngine;

namespace CucumberClicker
{
    /// <summary>Player-chosen volumes (0..1) for music and sound effects, saved in PlayerPrefs.</summary>
    public static class SoundSettings
    {
        private const string MusicKey = "MusicVolume";
        private const string SoundKey = "SoundVolume";

        /// <summary>Raised whenever either volume changes.</summary>
        public static event Action Changed;

        private static float music = -1;
        private static float sound = -1;

        public static float Music
        {
            get => music >= 0 ? music : music = PlayerPrefs.GetFloat(MusicKey, 0.5f);
            set => Set(ref music, MusicKey, value);
        }

        public static float Sound
        {
            get => sound >= 0 ? sound : sound = PlayerPrefs.GetFloat(SoundKey, 1f);
            set => Set(ref sound, SoundKey, value);
        }

        private static void Set(ref float field, string key, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(field, value)) return;
            field = value;
            PlayerPrefs.SetFloat(key, value);
            Changed?.Invoke();
        }
    }
}
