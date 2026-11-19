using CucumberClicker.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.EditorTools
{
    /// <summary>
    /// Creates the banner ad slot: Canvas ▸ AdLayer (fitted to the safe area, placed right after
    /// Background) ▸ BannerAdSlot.
    /// Move/resize BannerAdSlot in the Scene view to place the ad. Build Main Scene keeps
    /// the slot's layout and settings (see <see cref="Capture"/> / <see cref="Create"/>).
    /// </summary>
    public static class AdSlotBuilder
    {
        private const string LayerName = "AdLayer";
        private const string SlotName = "BannerAdSlot";
        private const float DefaultHeight = 150; // ≈ 50–60 dp on a typical phone.

        /// <summary>The slot's editable values, carried across a scene rebuild.</summary>
        public class Saved
        {
            public Vector2 anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta;
            public string settingsJson;
            public bool hasHouseAd;
            public string houseAdText;
            public Color houseAdColor;
        }

        [MenuItem("Cucumber Clicker/Add Banner Ad Slot")]
        private static void AddFromMenu()
        {
            var existing = Object.FindAnyObjectByType<BannerAdSlot>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (existing.HouseAd == null)
                {
                    Undo.RecordObject(existing, "Add House Ad");
                    GameObject houseAd = existing.CreateDefaultHouseAd();
                    Undo.RegisterCreatedObjectUndo(houseAd, "Add House Ad");
                    EditorUtility.SetDirty(existing);
                    EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
                    Selection.activeGameObject = houseAd;
                    return;
                }
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                return;
            }

            Canvas canvas = FindGameCanvas();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Cucumber Clicker",
                    "No game Canvas in the open scene. Open Main.unity (or run Build Main Scene) first.", "OK");
                return;
            }

            BannerAdSlot slot = Create(canvas.transform, null);
            Undo.RegisterCreatedObjectUndo(slot.transform.parent.gameObject, "Add Banner Ad Slot");
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
            Selection.activeGameObject = slot.gameObject;
        }

        /// <summary>Reads the slot from the currently open scene, or null if there is none.</summary>
        public static Saved Capture()
        {
            var slot = Object.FindAnyObjectByType<BannerAdSlot>(FindObjectsInactive.Include);
            if (slot == null) return null;
            RectTransform rt = slot.Rect;
            return new Saved
            {
                anchorMin = rt.anchorMin, anchorMax = rt.anchorMax, pivot = rt.pivot,
                anchoredPosition = rt.anchoredPosition, sizeDelta = rt.sizeDelta,
                settingsJson = EditorJsonUtility.ToJson(slot),
                hasHouseAd = slot.HouseAd != null,
                houseAdText = slot.HouseAd != null ? slot.HouseAd.GetComponentInChildren<TMP_Text>(true)?.text : null,
                houseAdColor = slot.HouseAd != null && slot.HouseAd.TryGetComponent(out Image img) ? img.color : default,
            };
        }

        /// <summary>Builds the slot under the canvas, restoring <paramref name="saved"/> if given.</summary>
        public static BannerAdSlot Create(Transform canvas, Saved saved)
        {
            RectTransform layer = Node(LayerName, canvas);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            layer.gameObject.AddComponent<SafeArea>().GameRoot = false;
            // SafeArea resets this rect at runtime, so lock it: move BannerAdSlot, not AdLayer.
            layer.hideFlags = HideFlags.NotEditable;
            // Right after Background: the preview draws behind the game UI. (The real ad on a phone
            // is drawn by the OS and always sits on top of everything.)
            Transform background = canvas.Find("Background");
            layer.SetSiblingIndex(background != null ? background.GetSiblingIndex() + 1 : 0);

            RectTransform rt = Node(SlotName, layer);
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, DefaultHeight);
            rt.anchoredPosition = new Vector2(0, -SceneBuilder.TopBarHeight); // Right under the top bar.

            var image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(0.1f, 0.1f, 0.1f, 0.55f);
            image.raycastTarget = false;

            RectTransform labelRt = Node("PreviewLabel", rt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = labelRt.offsetMax = Vector2.zero;
            var label = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = "AD BANNER\n(adaptive, slot width)";
            label.fontSize = 40;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = 48;
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;

            var slot = rt.gameObject.AddComponent<BannerAdSlot>();
            if (saved != null)
            {
                EditorJsonUtility.FromJsonOverwrite(saved.settingsJson, slot);
                rt.anchorMin = saved.anchorMin;
                rt.anchorMax = saved.anchorMax;
                rt.pivot = saved.pivot;
                rt.anchoredPosition = saved.anchoredPosition;
                rt.sizeDelta = saved.sizeDelta;
            }

            // Always point at the freshly built preview objects (saved JSON holds stale references).
            var so = new SerializedObject(slot);
            SerializedProperty graphics = so.FindProperty("previewGraphics");
            graphics.arraySize = 2;
            graphics.GetArrayElementAtIndex(0).objectReferenceValue = image;
            graphics.GetArrayElementAtIndex(1).objectReferenceValue = label;
            so.FindProperty("previewLabel").objectReferenceValue = label;
            so.FindProperty("houseAd").objectReferenceValue = null; // Saved JSON points at the old scene.
            so.ApplyModifiedPropertiesWithoutUndo();

            // Default banner shown when no real ad is showing; keep the user's text and color.
            GameObject houseAd = slot.CreateDefaultHouseAd();
            if (saved != null && saved.hasHouseAd)
            {
                var text = houseAd.GetComponentInChildren<TMP_Text>(true);
                if (text != null && !string.IsNullOrEmpty(saved.houseAdText)) text.text = saved.houseAdText;
                houseAd.GetComponent<Image>().color = saved.houseAdColor;
            }
            EditorUtility.SetDirty(slot);
            return slot;
        }

        private static Canvas FindGameCanvas()
        {
            foreach (SafeArea area in Object.FindObjectsByType<SafeArea>(FindObjectsInactive.Include))
                if (area.GameRoot) return area.GetComponentInParent<Canvas>().rootCanvas;
            return Object.FindAnyObjectByType<Canvas>();
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
