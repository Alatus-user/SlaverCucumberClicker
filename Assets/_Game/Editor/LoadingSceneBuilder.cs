using System.Linq;
using CucumberClicker.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CucumberClicker.EditorTools
{
    /// <summary>
    /// Builds Assets/_Game/Scenes/Loading.unity, puts it first in the build list (before Main) and
    /// turns off the Unity splash screen so the game opens straight on the loading screen.
    /// Menu: Cucumber Clicker ▸ Build Loading Scene. Re-running it rebuilds the scene from scratch.
    /// </summary>
    public static class LoadingSceneBuilder
    {
        private const string GameFolder = "Assets/_Game";
        private const string ArtFolder = GameFolder + "/Art/Generated";
        internal const string ScenePath = GameFolder + "/Scenes/Loading.unity";
        private const string MainScenePath = GameFolder + "/Scenes/Main.unity";

        private static readonly Color BackgroundColor = new Color(0.78f, 0.91f, 0.62f);
        private static readonly Color TextDark = new Color(0.18f, 0.27f, 0.13f);
        private static readonly Color TextMuted = new Color(0.45f, 0.5f, 0.4f);

        private const string LogoPath = "Assets/Sprite/logo.png";

        [MenuItem("Cucumber Clicker/Build Loading Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorUtility.DisplayDialog("Cucumber Clicker",
                $"Loading scene built at {ScenePath} and set as the first scene.\n" +
                "Unity splash screen: " + (PlayerSettings.SplashScreen.show ? "STILL ON (see Console)" : "off") +
                "\n\nOpen Loading.unity and press Play to try it.", "OK");
        }

        /// <summary>Entry point for -batchmode -executeMethod.</summary>
        public static void Build()
        {
            Sprite background = LoadArt("background");
            Sprite cucumberSprite = LoadArt("cucumber");
            Sprite rounded = LoadArt("rounded");
            Sprite shadowSprite = LoadArt("shadow");
            Sprite logo = AssetDatabase.LoadAllAssetsAtPath(LogoPath).OfType<Sprite>()
                .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            // Background gradient, same as the game.
            RectTransform bg = Stretch(Node("Background", root));
            Img(bg, background, Color.white);

            // Everything else stays inside the safe area (notches, rounded corners).
            RectTransform safe = Stretch(Node("SafeAreaRoot", root));
            safe.gameObject.AddComponent<SafeArea>().GameRoot = false; // don't touch the game's shared insets

            // The logo replaces the title text when Assets/Sprite/logo.png exists.
            Image logoImage = null;
            if (logo != null)
            {
                RectTransform logoRect = Node("Logo", safe);
                Place(logoRect, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(1000, 300));
                logoImage = Img(logoRect, logo, Color.white);
                logoImage.preserveAspect = true;
            }
            TextMeshProUGUI title = Text(safe, "Title", Strings.GameTitle, 110, TextDark, FontStyles.Bold);
            title.gameObject.SetActive(logo == null);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(960, 160));
            title.enableAutoSizing = true;
            title.fontSizeMin = 60;
            title.fontSizeMax = 110;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.outlineWidth = 0.15f;
            title.outlineColor = new Color32(255, 255, 255, 200);

            RectTransform shadow = Node("CucumberShadow", safe);
            Place(shadow, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(420, 90));
            Img(shadow, shadowSprite, new Color(0, 0, 0, 0.22f));

            RectTransform cucumber = Node("Cucumber", safe);
            Place(cucumber, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(560, 560));
            Image pickleImage = Img(cucumber, cucumberSprite, Color.white);
            pickleImage.preserveAspect = true;

            TextMeshProUGUI loading = Text(safe, "LoadingLabel", Strings.Loading, 52, TextDark, FontStyles.Bold,
                TextAlignmentOptions.Left);
            Place(loading.rectTransform, new Vector2(0.5f, 0f), new Vector2(40, 560), new Vector2(320, 80));

            // Progress bar: a dark track with a green fill whose right anchor grows.
            RectTransform track = Node("ProgressBar", safe);
            Place(track, new Vector2(0.5f, 0f), new Vector2(0, 460), new Vector2(760, 64));
            Sliced(Img(track, rounded, new Color(TextDark.r, TextDark.g, TextDark.b, 0.18f)), 1.5f);

            RectTransform fill = Node("Fill", track);
            fill.anchorMin = new Vector2(0, 0);
            fill.anchorMax = new Vector2(0.06f, 1);
            fill.offsetMin = new Vector2(6, 6);
            fill.offsetMax = new Vector2(-6, -6);
            Sliced(Img(fill, rounded, UIStyle.Affordable), 1.8f);

            TextMeshProUGUI percent = Text(track, "Percent", "0%", 34, Color.white, FontStyles.Bold);
            Stretch(percent.rectTransform);
            percent.outlineWidth = 0.2f;
            percent.outlineColor = new Color32(40, 70, 30, 255);

            TextMeshProUGUI tip = Text(safe, "Tip", Strings.LoadingTips[0], 38, TextMuted, FontStyles.Italic);
            Place(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(900, 130));
            tip.textWrappingMode = TextWrappingModes.Normal;

            TextMeshProUGUI version = Text(safe, "Version", "v0.0.0", 28, TextMuted, FontStyles.Normal,
                TextAlignmentOptions.BottomRight);
            Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-30, 30), new Vector2(300, 50), new Vector2(1, 0));

            var screen = new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("sceneToLoad").stringValue = System.IO.Path.GetFileNameWithoutExtension(MainScenePath);
            so.FindProperty("cucumber").objectReferenceValue = cucumber;
            so.FindProperty("barFill").objectReferenceValue = fill;
            so.FindProperty("percentLabel").objectReferenceValue = percent;
            so.FindProperty("loadingLabel").objectReferenceValue = loading;
            so.FindProperty("tipLabel").objectReferenceValue = tip;
            so.FindProperty("versionLabel").objectReferenceValue = version;
            // Loaded here, not at the top: creating the new scene unloads assets nothing references yet,
            // which left this link empty.
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(SkinDataSetup.ConfigPath);
            if (config == null) Debug.LogWarning($"Loading scene: no GameConfig at {SkinDataSetup.ConfigPath}; it will show the default cucumber.");
            so.FindProperty("config").objectReferenceValue = config;
            so.FindProperty("pickleImage").objectReferenceValue = pickleImage;
            so.FindProperty("logoImage").objectReferenceValue = logoImage;
            so.FindProperty("logo").objectReferenceValue = logo;
            so.FindProperty("logoRect").rectValue = logo != null ? SkinDataSetup.TightRect(logo) : default;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyBuildOrder();
            DisableUnitySplash();
            AssetDatabase.SaveAssets();
            Debug.Log($"Cucumber Clicker: built {ScenePath} (first scene in the build).");
        }

        /// <summary>Loading first, Main second, everything else after. Called by both scene builders.</summary>
        internal static void ApplyBuildOrder()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            bool hasLoading = System.IO.File.Exists(ScenePath);
            scenes.RemoveAll(s => s.path == ScenePath || s.path == MainScenePath);
            if (System.IO.File.Exists(MainScenePath)) scenes.Insert(0, new EditorBuildSettingsScene(MainScenePath, true));
            if (hasLoading) scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void DisableUnitySplash()
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            // Shown by some platforms before the first frame; match the loading screen.
            PlayerSettings.SplashScreen.backgroundColor = BackgroundColor;
            if (PlayerSettings.SplashScreen.show)
                Debug.LogWarning("Cucumber Clicker: Unity would not turn the splash screen off " +
                                 "(Project Settings ▸ Player ▸ Splash Image ▸ Show Splash Screen).");
        }

        private static Sprite LoadArt(string name)
        {
            string path = $"{ArtFolder}/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                PlaceholderArt.Generate(ArtFolder);
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return sprite;
        }

        // ---------- small UI helpers ----------

        private static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static Image Img(RectTransform rt, Sprite sprite, Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Sliced(Image image, float pixelsPerUnitMultiplier)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            return image;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            RectTransform rt = Node(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
