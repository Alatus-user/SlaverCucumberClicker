using UnityEditor;

namespace CucumberClicker.EditorTools
{
    /// <summary>
    /// Creates the producer assets and lists them in GameConfig the first time the Editor loads
    /// this code, so producers work without running Build Main Scene. Does nothing once the
    /// config has producers, so Inspector tuning is never overwritten.
    /// </summary>
    [InitializeOnLoad]
    internal static class ProducerDataSetup
    {
        private const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";

        static ProducerDataSetup()
        {
            EditorApplication.delayCall += Populate;
        }

        private static void Populate()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null || (config.producers != null && config.producers.Length > 0)) return;

            GameDataBuilder.PopulateProducers(config);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[ProducerDataSetup] Created producer assets and added them to GameConfig.");
        }
    }
}
