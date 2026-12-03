using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Swaps the full-screen background (Canvas ▸ Background) for the one unlocked by the
    /// player's rebirth level (GameConfig.backgrounds). The picture fills the screen without
    /// stretching: on phones taller or wider than the art, the edges are cropped.
    /// Added at runtime, so the scene doesn't need rebuilding.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class BackgroundView : MonoBehaviour
    {
        private Image image;
        private AspectRatioFitter fitter;
        private Sprite shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install() => GameScene.WhenLoaded(Create);

        private static void Create()
        {
            var button = FindAnyObjectByType<CucumberButton>();
            Canvas canvas = button != null ? button.GetComponentInParent<Canvas>() : null;
            Transform background = canvas != null ? canvas.rootCanvas.transform.Find("Background") : null;
            if (background == null || background.GetComponent<Image>() == null)
            {
                Debug.LogWarning("[BackgroundView] Canvas ▸ Background image not found; backgrounds won't change.");
                return;
            }
            if (background.GetComponent<BackgroundView>() == null)
                background.gameObject.AddComponent<BackgroundView>();
        }

        private void Awake()
        {
            image = GetComponent<Image>();
        }

        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            Sprite sprite = Skins.BackgroundFor(game.Config.backgrounds, game.State.rebirthLevel);
            if (sprite == null || sprite == shown) return;

            shown = sprite;
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;

            if (fitter == null)
            {
                fitter = GetComponent<AspectRatioFitter>();
                if (fitter == null) fitter = gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        }
    }
}
