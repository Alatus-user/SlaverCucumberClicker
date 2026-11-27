using UnityEngine;

namespace CucumberClicker
{
    /// <summary>An auto-producer (gamerule 3.6). Bought like an upgrade; its level is how many the player owns.</summary>
    [CreateAssetMenu(menuName = "Cucumber Clicker/Producer", fileName = "Producer")]
    public class ProducerData : ScriptableObject
    {
        public string id;
        public string displayName;
        [Min(0)] public double cucumbersPerSecond = 1;
        [Min(0)] public double baseCost = 1000;
        [Tooltip("Each one owned makes the next cost this many times more.")]
        [Min(1)] public double growth = 1.18;
        [Min(1)] public int maxOwned = 1000;
        public Color tint = Color.green;
        public UnlockCondition unlockCondition = new UnlockCondition();
    }
}
