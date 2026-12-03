using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CucumberClicker.EditorTools
{
    /// <summary>
    /// Fills GameConfig.pickleSkins and GameConfig.backgrounds from the art folders.
    /// Files are named by number: Pickle Sprite/1.png, 2.png, ... (in order), and
    /// Background/1.jpg (start), 20.jpg (rebirth 20), 40.jpg, ... (the number is the rebirth level).
    /// Runs once when the lists are empty; use the menu to refresh after adding art.
    /// </summary>
    [InitializeOnLoad]
    internal static class SkinDataSetup
    {
        internal const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";
        internal const string PickleFolder = "Assets/Sprite/Pickle Sprite";
        internal const string BackgroundFolder = "Assets/Sprite/Background";
        internal const string RareSkinFolder = "Assets/Sprite/skin";

        // Defaults for new rare skins (skin_1, skin_2, ...). Edit them in GameConfig afterwards; refreshes keep your edits.
        private static readonly (string name, int oneIn)[] RareDefaults =
        {
            ("Scrap Knight", 20),
            ("Street Pickle", 100),
            ("Robo Pickle", 200),
        };

        static SkinDataSetup()
        {
            EditorApplication.delayCall += () =>
            {
                var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
                if (config == null) return;
                bool empty = config.pickleSkins == null || config.pickleSkins.Length == 0
                    || config.backgrounds == null || config.backgrounds.Length == 0
                    || config.pickleIconRects == null || config.pickleIconRects.Length != config.pickleSkins.Length
                    || config.rareSkins == null || config.rareSkins.Length == 0;
                if (empty) Populate(config);
            };
        }

        [MenuItem("Cucumber Clicker/Refresh Skins (pickles + backgrounds)")]
        private static void RefreshFromMenu()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError($"[SkinDataSetup] No GameConfig at {ConfigPath}. Run Build Main Scene first.");
                return;
            }
            Populate(config);
        }

        internal static void Populate(GameConfig config)
        {
            List<(int number, Sprite sprite)> pickles = LoadNumbered(PickleFolder);
            List<(int number, Sprite sprite)> backgrounds = LoadNumbered(BackgroundFolder);

            config.pickleSkins = pickles.Select(p => p.sprite).ToArray();
            config.pickleIconRects = config.pickleSkins.Select(TightRect).ToArray();
            config.rareSkins = LoadNumbered(RareSkinFolder, "skin_").Select(r =>
            {
                string id = "skin_" + r.Item1;
                RareSkin old = config.rareSkins?.FirstOrDefault(s => s != null && s.id == id);
                (string name, int oneIn) def = r.Item1 >= 1 && r.Item1 <= RareDefaults.Length
                    ? RareDefaults[r.Item1 - 1] : ("Rare Pickle " + r.Item1, 100);
                return new RareSkin
                {
                    id = id,
                    displayName = string.IsNullOrEmpty(old?.displayName) ? def.name : old.displayName,
                    oneIn = old != null && old.oneIn >= 1 ? old.oneIn : def.oneIn,
                    sprite = r.Item2,
                    iconRect = TightRect(r.Item2),
                };
            }).ToArray();
            config.backgrounds = backgrounds
                .Select(b => new BackgroundSkin { rebirthLevel = b.number <= 1 ? 0 : b.number, sprite = b.sprite })
                .ToArray();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SkinDataSetup] GameConfig now has {config.pickleSkins.Length} pickle skins, " +
                      $"{config.rareSkins.Length} rare skins ({string.Join(", ", config.rareSkins.Select(r => $"{r.displayName} 1/{r.oneIn}"))}) and " +
                      $"{config.backgrounds.Length} backgrounds (rebirth {string.Join(", ", config.backgrounds.Select(b => b.rebirthLevel))}).");
        }

        /// <summary>
        /// The part of the sprite that isn't transparent, in imported-texture pixels. Read from the
        /// source file, because the imported texture is compressed and may be scaled down.
        /// </summary>
        internal static Rect TightRect(Sprite sprite)
        {
            Rect full = sprite.textureRect;
            string path = AssetDatabase.GetAssetPath(sprite);
            var source = new Texture2D(2, 2);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path))) return full;
                float kx = (float)source.width / sprite.texture.width, ky = (float)source.height / sprite.texture.height;
                int x0 = Mathf.FloorToInt(full.xMin * kx), x1 = Mathf.CeilToInt(full.xMax * kx);
                int y0 = Mathf.FloorToInt(full.yMin * ky), y1 = Mathf.CeilToInt(full.yMax * ky);
                Color32[] px = source.GetPixels32();
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (px[y * source.width + x].a < 16) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
                if (maxX < 0) return full;
                var tight = Rect.MinMaxRect(minX / kx, minY / ky, (maxX + 1) / kx, (maxY + 1) / ky);
                // Stay inside the sprite (rounding).
                return Rect.MinMaxRect(Mathf.Max(tight.xMin, full.xMin), Mathf.Max(tight.yMin, full.yMin),
                    Mathf.Min(tight.xMax, full.xMax), Mathf.Min(tight.yMax, full.yMax));
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        /// <summary>Sprites from files named "&lt;number&gt;.ext", sorted by number. Sliced textures use their biggest slice.</summary>
        private static List<(int, Sprite)> LoadNumbered(string folder, string prefix = "")
        {
            var result = new List<(int, Sprite)>();
            if (!AssetDatabase.IsValidFolder(folder)) return result;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(path)?.Replace('\\', '/') != folder) continue;
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (!fileName.StartsWith(prefix) || !int.TryParse(fileName.Substring(prefix.Length), out int number)) continue;
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
                if (sprite == null)
                {
                    Debug.LogWarning($"[SkinDataSetup] {path} has no sprite. Set its Texture Type to Sprite (2D and UI).");
                    continue;
                }
                result.Add((number, sprite));
            }
            result.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return result;
        }
    }

    /// <summary>The tap button hit-tests the pickle's transparent pixels, which needs Read/Write on.</summary>
    internal class PickleSkinImportSettings : AssetPostprocessor
    {
        /// <summary>
        /// Changing a texture's Sprite Mode (Single/Multiple) or slices gives its sprite a new ID,
        /// which breaks the links in GameConfig. Re-link whenever art in the skin folders changes.
        /// </summary>
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touched = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(p => p.StartsWith(SkinDataSetup.PickleFolder + "/") || p.StartsWith(SkinDataSetup.BackgroundFolder + "/")
                          || p.StartsWith(SkinDataSetup.RareSkinFolder + "/"));
            if (!touched) return;
            EditorApplication.delayCall -= RefreshLater;
            EditorApplication.delayCall += RefreshLater;
        }

        private static void RefreshLater()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(SkinDataSetup.ConfigPath);
            if (config != null) SkinDataSetup.Populate(config);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SkinDataSetup.PickleFolder + "/") && !assetPath.StartsWith(SkinDataSetup.RareSkinFolder + "/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.isReadable = true;
        }
    }
}
