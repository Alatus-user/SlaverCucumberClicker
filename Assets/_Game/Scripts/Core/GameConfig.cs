using UnityEngine;

namespace CucumberClicker
{
    /// <summary>Global balance numbers. Gameplay code reads these; it never hard-codes them.</summary>
    [CreateAssetMenu(menuName = "Cucumber Clicker/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Tapping")]
        [Min(1)] public double baseTapPower = 1;
        [Tooltip("Anti auto-clicker cap, counted across all fingers.")]
        [Min(1)] public int maxTapsPerSecond = 20;

        [Header("Market")]
        [Min(0)] public double rawCucumberSellPrice = 1;
        [Tooltip("Cucumbers in the first raw sale. Each sale is one fixed lot.")]
        [Min(1)] public double firstRawSaleAmount = 1;
        [Tooltip("Each raw sale needs this many times more cucumbers than the last.")]
        [Min(1)] public double rawSaleGrowth = 2;
        [Tooltip("Pickles sell for recipe value × this ^ (market level − 1).")]
        [Min(1)] public double pickleValueGrowth = 1.15;

        [Header("Pickling")]
        [Min(1)] public int startingJars = 1;
        [Tooltip("Cucumbers per jar before upgrades.")]
        [Min(1)] public double baseJarCapacity = 5;
        public RecipeData[] recipes = new RecipeData[0];

        [Header("Shop")]
        public UpgradeData[] upgrades = new UpgradeData[0];
        [Tooltip("Share of an unlock condition at which an item appears as \"???\".")]
        [Range(0, 1)] public float teaserThreshold = 0.5f;

        [Header("Per-recipe upgrades")]
        [Tooltip("Base cost = max(this, recipe unlock cost × factor).")]
        [Min(0)] public double recipeUpgradeMinCost = 50;
        [Min(0)] public double recipeUpgradeCostFactor = 0.5;
        [Tooltip("Better Ingredients: value bonus per level.")]
        [Min(0)] public double qualityPerLevel = 0.1;
        [Min(1)] public double qualityGrowth = 1.6;
        [Min(1)] public int qualityMaxLevel = 25;
        [Tooltip("Faster Fermentation: duration reduction per level.")]
        [Min(0)] public double speedPerLevel = 0.05;
        [Min(1)] public double speedGrowth = 2;
        [Min(1)] public int speedMaxLevel = 10;

        [Header("Producers")]
        public ProducerData[] producers = new ProducerData[0];

        [Header("Offline")]
        [Range(0, 1)] public float offlineEfficiency = 0.5f;
        [Min(0)] public float offlineCapHours = 8;

        [Header("Rebirth (gamerule 3.9)")]
        [Min(1)] public int maxRebirths = 100;
        [Tooltip("Coins earned this run needed for the first rebirth.")]
        [Min(0)] public double rebirthBaseRequirement = 1_000_000;
        [Tooltip("Each rebirth needs this many times more run coins than the last.")]
        [Min(1)] public double rebirthRequirementGrowth = 1.15;
        [Tooltip("Brine Multiplier gained per rebirth (0.15 = +15% production).")]
        [Min(0)] public double brinePerRebirth = 0.15;
        [Tooltip("A run starts with this × rebirth level coins.")]
        [Min(0)] public double startingCoinsPerRebirth = 10;
        [Range(0, 1)] public float doubleDipChance = 0.15f;
        [Min(1)] public double doubleDipMultiplier = 2;
        [Min(1)] public int sourSurgeTaps = 50;
        [Tooltip("The combo meter resets after this long without a manual tap.")]
        [Min(0.1f)] public float sourSurgeComboTimeout = 2f;
        [Min(0.1f)] public float sourSurgeDuration = 10f;
        [Min(1)] public double sourSurgeMultiplier = 2;
        [Min(0)] public float autoJarTapsPerSecond = 3f;
        [Min(0)] public float infiniteJarTapsPerSecond = 15f;
        [Range(0, 1)] public double interestRate = 0.005;
        [Min(1)] public float interestIntervalSeconds = 60f;
        [Tooltip("Interest is capped at this many seconds of production.")]
        [Min(0)] public float interestCapSeconds = 600f;
        [Tooltip("Half-Sour Mastery multiplies brinePerRebirth by this.")]
        [Min(1)] public double halfSourBrineFactor = 2;
        [Range(0, 1)] public float criticalChance = 0.05f;
        [Min(1)] public double criticalMultiplier = 10;
        [Min(1)] public int echoEveryTaps = 10;
        [Min(0)] public float echoProductionSeconds = 5f;
        [Range(0, 1)] public double dillDynastyCostFactor = 0.5;
        [Min(1)] public double motherBrineMultiplier = 3;
        [Tooltip("Dill-igent Workers: producer output factor.")]
        [Min(1)] public double dilligentWorkersFactor = 1.2;
        [Tooltip("Starter Brine: free first-tier producers after a rebirth.")]
        [Min(0)] public int starterBrineProducers = 10;
        [Tooltip("Bulk Brining: the part of producer price growth above 1 is multiplied by this (1.18 → 1.171).")]
        [Range(0, 1)] public double bulkBriningFactor = 0.95;
        [Tooltip("Garlic Infusion: tap power bonus per producer owned.")]
        [Min(0)] public double garlicInfusionPerProducer = 0.005;
        [Tooltip("Kosher Synergy: output bonus for a tier when the tier above it is owned.")]
        [Min(0)] public double kosherSynergyBonus = 0.1;
        [Tooltip("Offline Curing: offline producer efficiency.")]
        [Range(0, 1)] public float offlineCuringEfficiency = 0.75f;

        [Header("Skins (filled from Assets/Sprite by SkinDataSetup)")]
        [Tooltip("Big tap button picture by coins held: element 0 for 0-9, 1 for 10-99, 2 for 100-999, ... (x10 each).")]
        public Sprite[] pickleSkins = new Sprite[0];
        [Tooltip("Non-transparent part of each pickle skin (texture pixels), for the small top-bar icon. Filled by SkinDataSetup.")]
        public Rect[] pickleIconRects = new Rect[0];
        [Tooltip("Collectible skins found in fermented jars when sold (Assets/Sprite/skin/skin_N.png). Worn from the Shop.")]
        public RareSkin[] rareSkins = new RareSkin[0];
        [Tooltip("Background by rebirth level: the entry with the highest rebirthLevel not above the player's is shown.")]
        public BackgroundSkin[] backgrounds = new BackgroundSkin[0];

        public static GameConfig CreateDefault() => CreateInstance<GameConfig>();
    }
}
