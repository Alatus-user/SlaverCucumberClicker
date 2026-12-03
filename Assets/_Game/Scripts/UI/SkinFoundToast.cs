using UnityEngine;

namespace CucumberClicker.UI
{
    /// <summary>Shows a toast when a sold jar turns up a rare skin. Runtime-only; no scene changes.</summary>
    public static class SkinFoundToast
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install() => GameScene.WhenLoaded(() =>
            GameManager.Instance.Wardrobe.Found += skin =>
            {
                var toast = Object.FindAnyObjectByType<Toast>();
                if (toast != null) toast.Show(Strings.SkinFound(skin.displayName));
                Haptics.Light();
            });
    }
}
