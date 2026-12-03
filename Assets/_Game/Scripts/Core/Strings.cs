namespace CucumberClicker
{
    /// <summary>Every player-facing string lives here so the game can be translated later.</summary>
    public static class Strings
    {
        // Cucumber area
        public static string PerTap(string amount) => $"+{amount} per tap";
        public static string FloatingGain(string amount) => $"+{amount}";

        // Tabs
        public const string TabPickle = "Pickle";
        public const string TabMarket = "Market";
        public const string TabUpgrades = "Upgrades";
        public const string TabWorkers = "Workers";

        // Market
        public const string SellEverything = "Sell Everything";
        public static string SellEverythingValue(string coins) => $"+{coins} coins";
        public const string NothingToSell = "Nothing to sell";
        public const string RawCucumbersHeader = "Raw Cucumbers";
        public static string RawCucumbersInfo(string level, string pickleMultiplier, string owned) =>
            $"Market Lv {level}  ·  Pickles x{pickleMultiplier}  ·  You have {owned}";
        public static string SellAmount(string amount) => $"Sell {amount}";
        public const string SellAll = "Sell All";
        public const string PicklesHeader = "Pickles";
        public const string NoPicklesYet = "No pickles yet.\nFill a jar in the Pickle tab!";
        public static string CoinGain(string coins) => $"+{coins}";
        public static string PickleRowInfo(string owned, string price) => $"You have {owned}  ·  {price} coins each";

        // Pickling
        public const string CollectAll = "Collect All";
        public const string JarEmpty = "Empty Jar";
        public const string JarTapToFill = "Tap to fill";
        public const string JarReady = "Ready!";
        public const string JarTapToCollect = "Tap to collect";
        public static string JarRunning(string amount, string remaining) => $"{amount} in jar  ·  {remaining}";
        public static string PickleGain(string amount) => $"+{amount} pickled!";
        public const string FillJarTitle = "Fill the Jar";
        public static string RecipeInfo(string value, string duration) => $"{value} coins each  ·  {duration}";
        public static string BatchAmount(string amount, string max) => $"Cucumbers: {amount} / {max}";
        public static string BatchPreview(string coins, string duration) => $"Worth {coins} coins in {duration}";
        public const string NoCucumbersToPickle = "Tap the big cucumber to grow some first!";
        public const string StartBatch = "Start";

        // Upgrades
        public static string SectionName(ShopSection section) => section switch
        {
            ShopSection.Tapping => "Tapping",
            ShopSection.Jars => "Jars",
            ShopSection.Recipes => "Recipes",
            ShopSection.Workers => "Workers",
            _ => "Market",
        };
        public const string BetterIngredients = "Better Ingredients";
        public const string FasterFermentation = "Faster Fermentation";
        public static string QualityEffect(string recipe, string percent) => $"{recipe}: +{percent}% value";
        public static string SpeedEffect(string recipe, string percent) => $"{recipe}: -{percent}% time";
        public static string ShopLevelInfo(string level, string max, string effect) => $"Lv {level}/{max}  ·  {effect}";
        public const string TeaserName = "???";
        public const string TeaserInfo = "Keep earning coins to reveal this";
        public const string Maxed = "MAX";
        public static string NewRecipe(string name) => $"New recipe: {name}!";
        public static string NewUpgrade(string name) => $"New upgrade: {name}!";
        public static string NewWorker(string name) => $"New worker: {name}!";
        public static string LockedInfo(string need, string have) => $"Locked  ·  unlocks at {need} lifetime coins ({have})";
        public static string ProducerInfo(string owned, string each, string total) =>
            $"Owned {owned}  ·  {each} each  ·  {total} total";
        public static string WelcomeBack(string cucumbers, string away) =>
            $"Welcome back!\nYour workers grew {cucumbers} cucumbers while you were away ({away}).";
        public const string Collect = "Nice!";
        public static string JarBuyCost(string cost) => $"{cost} coins";

        // Notifications
        public const string NotificationChannelName = "Pickles Ready";
        public const string NotificationChannelDescription = "Tells you when a jar has finished fermenting.";
        public const string JarReadyTitle = "Your pickles are ready!";
        public static string JarReadyText(string amount, string recipe) => $"{amount} {recipe} pickles finished fermenting. Come collect them!";
        public static string JarsReadyText(int jars) => $"{jars} jars finished fermenting. Come collect them!";
        public const string PicklesFallbackName = "tasty";
        public const string TestNotificationTitle = "Test notification";
        public const string TestNotificationText = "Notifications work! Your pickles will call you when they're ready.";

        // Placeholders for later phases
        public const string ComingSoon = "Coming soon!";

        // Settings
        public const string SettingsTitle = "Settings";
        public const string Music = "Music";
        public const string Sounds = "Sounds";
        public const string TakeScreenshot = "Take Screenshot";
        public const string Share = "Share";
        public const string ShareText = "Look at my pickle empire in Cucumber Clicker!";
        public const string Close = "Close";
        public const string ScreenshotSaved = "Screenshot saved to your gallery!";
        public const string ScreenshotFailed = "Couldn't save the screenshot. Check photo permissions.";

        // Shop
        public const string ShopTitle = "Shop";
        public const string RemoveAdsTitle = "Remove Ads";
        public const string RemoveAdsDescription = "Removes the banner ad forever.";
        public const string Buy = "Buy";
        public const string Owned = "Owned";
        public const string RestorePurchases = "Restore Purchases";
        public const string AdsRemoved = "Ads removed. Thank you for your support!";
        public const string PurchaseFailed = "The purchase didn't go through.";
        public const string PurchaseDeferred = "Purchase is waiting for payment. Ads go away once it's done.";
        public const string StoreUnavailable = "The store isn't available right now. Try again later.";
        public const string PurchasesRestored = "Purchases restored.";
        public const string RestoreFailed = "Couldn't restore purchases. Try again later.";

        // Rare skins (Shop ▸ Skins)
        public const string SkinsTitle = "Skins";
        public const string SkinsHint = "Rare skins hide in fermented jars. Sell jars to find them!";
        public const string ClassicSkin = "Classic";
        public const string LockedSkin = "???";
        public const string Wearing = "Wearing";
        public static string SkinChance(int oneIn) => $"1 in {oneIn}";
        public static string SkinFound(string name) => $"Rare skin found: {name}! Wear it from the Shop.";

        // Rebirth (gamerule 3.9)
        public const string RebirthHeader = "Rebirth";
        public static string RebirthName(int level) => level > 0 ? $"Rebirth (Lv {level})" : "Rebirth";
        public static string RebirthInfo(string multiplier, string next) => $"x{multiplier} cucumbers  ·  {next}";
        public static string NextPassive(string name, int level) => $"Next: {name} at {level}";
        public const string AllPassivesUnlocked = "All passives unlocked";
        public const string RebirthButton = "Rebirth";
        public static string RebirthPercent(int percent) => $"{percent}% to next rebirth";
        public const string RebirthReady = "Ready to rebirth!";
        public static string RebirthProgress(string have, string need) => $"{have}/{need}";
        public static string RebirthNeedMore(string coins) => $"Earn {coins} more coins this run to rebirth.";
        public static string RebirthConfirm(int level, string multiplier, string startCoins, string passive) =>
            $"Rebirth to level {level}?\nCucumbers become x{multiplier}. You start with {startCoins} coins.{passive}\n" +
            "You lose coins, cucumbers, pickles, jars, upgrades, recipes and market level.";
        public static string RebirthConfirmPassive(string name) => $"\nNew passive: {name}!";
        public static string RebirthDone(int level, string multiplier) => $"Rebirth {level}! Cucumbers x{multiplier}";
        public static string PassiveUnlocked(string name, string effect) => $"{name}: {effect}";
        public const string PassiveComingSoon = " (coming with a later update)";
        public static string ComboMeter(int combo, int max) => $"Combo {combo}/{max}";
        public static string SurgeActive(string seconds) => $"SOUR SURGE x2 {seconds}s";
        public static string CriticalGain(string amount) => $"CRUNCH! +{amount}";
        public static string EchoGain(string amount) => $"Echo +{amount}";
        public static string InterestGain(string coins) => $"+{coins} interest";
        public const string SurgeStarted = "Sour Surge! Double tap power for 10s";

        public static string PassiveName(RebirthPassive passive) => passive switch
        {
            RebirthPassive.DoubleDip => "Double Dip",
            RebirthPassive.StarterBrine => "Starter Brine",
            RebirthPassive.DilligentWorkers => "Dill-igent Workers",
            RebirthPassive.GoldenPickleMagnet => "Golden Pickle Magnet",
            RebirthPassive.SourSurge => "Sour Surge",
            RebirthPassive.BulkBrining => "Bulk Brining",
            RebirthPassive.GarlicInfusion => "Garlic Infusion",
            RebirthPassive.AutoClickJar => "Auto-Click Jar",
            RebirthPassive.FermentationInterest => "Fermentation Interest",
            RebirthPassive.HalfSourMastery => "Half-Sour Mastery",
            RebirthPassive.CriticalCrunch => "Critical Crunch",
            RebirthPassive.VinegarOverflow => "Vinegar Overflow",
            RebirthPassive.RelishRecycling => "Relish Recycling",
            RebirthPassive.KosherSynergy => "Kosher Synergy",
            RebirthPassive.OfflineCuring => "Offline Curing",
            RebirthPassive.SpicyBrine => "Spicy Brine",
            RebirthPassive.PickleJarEcho => "Pickle Jar Echo",
            RebirthPassive.DillDynasty => "Dill Dynasty",
            RebirthPassive.InfiniteJar => "Infinite Jar",
            _ => "The Mother Brine",
        };

        public static string PassiveEffect(RebirthPassive passive) => passive switch
        {
            RebirthPassive.DoubleDip => "taps have a 15% chance to harvest double",
            RebirthPassive.StarterBrine => "start each run with 10 free Farmhands",
            RebirthPassive.DilligentWorkers => "workers produce 20% more",
            RebirthPassive.GoldenPickleMagnet => "Golden Pickles appear more often and stay longer",
            RebirthPassive.SourSurge => "50-tap combos give x2 tap power for 10s",
            RebirthPassive.BulkBrining => "worker prices grow 5% slower",
            RebirthPassive.GarlicInfusion => "every worker adds +0.5% tap power",
            RebirthPassive.AutoClickJar => "a jar taps the cucumber 3 times a second",
            RebirthPassive.FermentationInterest => "earn 0.5% of your coins every minute",
            RebirthPassive.HalfSourMastery => "every rebirth now gives +30% production",
            RebirthPassive.CriticalCrunch => "taps have a 5% chance to deal x10",
            RebirthPassive.VinegarOverflow => "Golden Pickle buffs last 50% longer",
            RebirthPassive.RelishRecycling => "selling workers refunds 100%",
            RebirthPassive.KosherSynergy => "each worker tier boosts the one below by 10%",
            RebirthPassive.OfflineCuring => "workers produce 75% while you're away",
            RebirthPassive.SpicyBrine => "Golden Pickles can give two buffs at once",
            RebirthPassive.PickleJarEcho => "every 10th tap adds 5s of production",
            RebirthPassive.DillDynasty => "everything in the shop costs 50% less",
            RebirthPassive.InfiniteJar => "the Auto-Click Jar taps 15 times a second and can crunch",
            _ => "x3 production and the Cosmic Cucumber skin",
        };

        // Settings ▸ Reset Progress
        public const string ResetProgress = "Reset Progress";
        public const string PrivacyChoices = "Privacy choices";
        public const string ResetQuestion = "Reset ALL progress?\nCoins, upgrades, recipes and rebirths will be lost.";
        public const string ResetQuestionAgain = "Are you sure? This can't be undone.";
        public const string Reset = "Reset";
        public const string ResetDone = "Progress reset. Fresh cucumbers!";

        // Dialogs
        public const string QuitQuestion = "Quit Cucumber Clicker?";
        public const string Quit = "Quit";
        public const string Cancel = "Cancel";

        // Loading screen
        public const string GameTitle = "Pickle Diggle";
        public const string Loading = "Loading";
        public static string LoadingPercent(int percent) => $"{percent}%";
        public static string Version(string version) => $"v{version}";
        public static readonly string[] LoadingTips =
        {
            "Tip: Pickles sell for much more than raw cucumbers.",
            "Tip: Jars keep fermenting while you're away.",
            "Tip: A higher market level makes every pickle worth more.",
            "Tip: Rebirth to earn permanent bonuses.",
            "Tip: Workers grow cucumbers even when you're not tapping.",
        };
    }
}
