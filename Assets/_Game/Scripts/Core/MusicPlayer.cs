using UnityEngine;

namespace CucumberClicker
{
    /// <summary>
    /// Loops the background music. Created automatically when the game starts, so the scene
    /// doesn't need rebuilding. The track is loaded from Assets/Sound/Resources/BGM.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const string ClipName = "BGM";

        private AudioSource source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var clip = Resources.Load<AudioClip>(ClipName);
            if (clip == null)
            {
                Debug.LogWarning($"MusicPlayer: no AudioClip named '{ClipName}' in a Resources folder.");
                return;
            }

            if (FindAnyObjectByType<AudioListener>() == null)
            {
                Camera cam = Camera.main;
                (cam != null ? cam.gameObject : new GameObject("AudioListener")).AddComponent<AudioListener>();
            }

            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            var player = go.AddComponent<MusicPlayer>();
            player.source = go.AddComponent<AudioSource>();
            player.source.clip = clip;
            player.source.loop = true;
            player.source.playOnAwake = false;
            player.source.spatialBlend = 0; // 2D: same volume wherever the camera is.
            player.source.priority = 0;     // Never cut off by other sounds.
            player.ApplyVolume();
            player.source.Play();

            SoundSettings.Changed += player.ApplyVolume;
        }

        private void OnDestroy() => SoundSettings.Changed -= ApplyVolume;

        private void ApplyVolume() => source.volume = SoundSettings.Music;
    }
}
