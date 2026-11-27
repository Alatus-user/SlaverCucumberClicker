namespace CucumberClicker
{
    public enum ShopItemKind { Upgrade, RecipeUnlock, RecipeQuality, RecipeSpeed, Producer }

    public enum ShopVisibility { Hidden, Teaser, Available, Maxed }

    /// <summary>One thing the player can buy. Upgrades and recipe purchases share these rules.</summary>
    public class ShopItem
    {
        private readonly UpgradeLevel saved;

        public ShopItem(string id, ShopItemKind kind, ShopSection section, string displayName, double baseCost,
            double growth, int maxLevel, UnlockCondition condition, UpgradeLevel saved)
        {
            Id = id;
            Kind = kind;
            Section = section;
            DisplayName = displayName;
            BaseCost = baseCost;
            Growth = growth;
            MaxLevel = maxLevel;
            Condition = condition;
            this.saved = saved;
        }

        public string Id { get; }
        public ShopItemKind Kind { get; }
        public ShopSection Section { get; }
        public string DisplayName { get; }
        public double BaseCost { get; }
        /// <summary>Settable so Bulk Brining can lower producer price growth.</summary>
        public double Growth { get; set; }
        public int MaxLevel { get; }
        public UnlockCondition Condition { get; }

        /// <summary>Set for <see cref="ShopItemKind.Upgrade"/>.</summary>
        public UpgradeData Upgrade { get; set; }

        /// <summary>Set for the recipe kinds.</summary>
        public RecipeData Recipe { get; set; }

        /// <summary>Set for <see cref="ShopItemKind.Producer"/>; the level is how many are owned.</summary>
        public ProducerData Producer { get; set; }

        public int Level => saved.level;
        public bool IsMaxed => Level >= MaxLevel;
        /// <summary>Discount from rebirth passives (Dill Dynasty). 1 = full price.</summary>
        public double CostMultiplier { get; set; } = 1;

        public double Cost => CostFormula.Cost(BaseCost, Growth, Level) * CostMultiplier;

        public void AddLevel() => saved.level++;

        /// <summary>Back to level 0, for a rebirth or a full reset.</summary>
        public void ResetLevel() => saved.level = 0;

        /// <summary>Raises the level to at least this, for free (Starter Brine).</summary>
        public void GrantLevel(int level) => saved.level = System.Math.Max(saved.level, System.Math.Min(level, MaxLevel));

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public void SetLevel(int level) => saved.level = level;
#endif
    }
}
