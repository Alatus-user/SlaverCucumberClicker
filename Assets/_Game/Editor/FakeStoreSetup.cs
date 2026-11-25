using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace CucumberClicker.EditorTools
{
    /// <summary>
    /// Unity IAP's Editor fake store asks "Buy / Cancel" in an IMGUI window, which doesn't get
    /// clicks in the Device Simulator. The define IAP_FAKE_STORE_DEFAULT turns that window off
    /// (purchases succeed straight away), and the shop shows its own test dialog instead.
    /// The fake store is only used in the Editor, so the define changes nothing in phone builds.
    /// </summary>
    [InitializeOnLoad]
    internal static class FakeStoreSetup
    {
        private const string Define = "IAP_FAKE_STORE_DEFAULT";

        static FakeStoreSetup()
        {
            EditorApplication.delayCall += AddDefine;
        }

        private static void AddDefine()
        {
            foreach (NamedBuildTarget target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
            {
                string[] defines = PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(';').Where(d => d.Length > 0).ToArray();
                if (defines.Contains(Define)) continue;
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines.Append(Define)));
                UnityEngine.Debug.Log($"[FakeStoreSetup] Added {Define} to {target.TargetName} scripting defines.");
            }
        }
    }
}
