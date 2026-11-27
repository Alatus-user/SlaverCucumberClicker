using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CucumberClicker.Tests
{
    public class RebirthTests
    {
        /// <summary>Random that always rolls the same number, so chance-based passives are testable.</summary>
        private class FixedRandom : Random
        {
            public double Value;
            public override double NextDouble() => Value;
        }

        private GameConfig config;
        private RecipeData brine, dill;
        private UpgradeData tapPower;
        private GameState state;
        private Wallet wallet;
        private UpgradeManager upgrades;
        private PicklingManager pickling;
        private RebirthManager rebirth;
        private FixedRandom roll;

        [SetUp]
        public void SetUp()
        {
            brine = ScriptableObject.CreateInstance<RecipeData>();
            brine.id = "quick_brine";
            brine.baseDurationSeconds = 180;
            brine.baseValuePerCucumber = 50;
            dill = ScriptableObject.CreateInstance<RecipeData>();
            dill.id = "garlic_dill";
            dill.baseDurationSeconds = 600;
            dill.baseValuePerCucumber = 125;
            dill.unlockCost = 100;
            tapPower = ScriptableObject.CreateInstance<UpgradeData>();
            tapPower.id = "tap_power";
            tapPower.effect = UpgradeEffect.TapPower;
            tapPower.baseCost = 15;
            tapPower.growth = 1.5;
            tapPower.maxLevel = 100;

            config = GameConfig.CreateDefault();
            config.recipes = new[] { brine, dill };
            config.upgrades = new[] { tapPower };

            state = new GameState();
            wallet = new Wallet(state);
            upgrades = new UpgradeManager(state, wallet, config);
            pickling = new PicklingManager(state, wallet, config, upgrades);
            roll = new FixedRandom { Value = 0.99 }; // Misses every chance by default.
            rebirth = new RebirthManager(state, config, wallet, upgrades, pickling, roll);
        }

        [TearDown]
        public void TearDown()
        {
            TimeService.Reset();
            Object.DestroyImmediate(config);
            Object.DestroyImmediate(brine);
            Object.DestroyImmediate(dill);
            Object.DestroyImmediate(tapPower);
        }

        [TestCase(0, 1.0)]
        [TestCase(1, 1.15)]
        [TestCase(10, 2.5)]
        [TestCase(49, 8.35)]
        [TestCase(50, 16.0)]  // Half-Sour Mastery doubles the per-rebirth bonus, retroactively.
        [TestCase(99, 30.7)]
        [TestCase(100, 93.0)] // (1 + 0.30 × 100) × 3 from The Mother Brine.
        public void ProductionMultiplier(int level, double expected)
        {
            state.rebirthLevel = level;
            Assert.AreEqual(expected, rebirth.ProductionMultiplier, 1e-9);
        }

        [Test]
        public void RequirementGrowsWithLevel()
        {
            Assert.AreEqual(1_000_000, rebirth.Requirement, 1e-6);
            state.rebirthLevel = 2;
            Assert.AreEqual(1_000_000 * 1.15 * 1.15, rebirth.Requirement, 1e-6);
        }

        [Test]
        public void CannotRebirthBeforeRequirement()
        {
            wallet.AddCoins(999_999);
            Assert.IsFalse(rebirth.CanRebirth);
            Assert.IsFalse(rebirth.TryRebirth());
            Assert.AreEqual(0, state.rebirthLevel);
        }

        [Test]
        public void CannotRebirthPastMax()
        {
            state.rebirthLevel = config.maxRebirths;
            state.runCoins = 1e300;
            Assert.IsFalse(rebirth.TryRebirth());
            Assert.AreEqual(config.maxRebirths, state.rebirthLevel);
        }

        [Test]
        public void RebirthResetsTheRunAndKeepsLifetime()
        {
            wallet.AddCoins(2_000_000);
            wallet.AddCucumbers(500);
            state.rawSales = 7;
            state.pickles.Add(new PickleStack { recipeId = "quick_brine", count = 5, totalValue = 250 });
            Assert.IsTrue(upgrades.TryBuy(upgrades.Find(UpgradeEffect.TapPower)));
            Assert.IsTrue(upgrades.TryBuy(upgrades.Find("recipe:garlic_dill")));
            Assert.IsTrue(pickling.TryStartBatch(0, brine, 5));
            state.announcedItems.Add("recipe:garlic_dill");
            double lifetime = state.stats.lifetimeCoins;

            int raised = -1;
            rebirth.Reborn += level => raised = level;
            Assert.IsTrue(rebirth.TryRebirth());

            Assert.AreEqual(1, state.rebirthLevel);
            Assert.AreEqual(1, raised);
            Assert.AreEqual(10, state.coins, "starting cash = 10 × rebirth level");
            Assert.AreEqual(0, state.cucumbers);
            Assert.AreEqual(0, state.rawSales);
            Assert.AreEqual(0, state.runCoins);
            Assert.IsEmpty(state.pickles);
            Assert.AreEqual(config.startingJars, state.jars.Count);
            Assert.AreEqual(JarStatus.Empty, state.jars[0].StatusAt(TimeService.UtcNowTicks));
            Assert.AreEqual(0, upgrades.LevelOf(UpgradeEffect.TapPower));
            Assert.IsFalse(upgrades.IsRecipeUnlocked(dill));
            Assert.AreEqual(1, upgrades.UnlockedRecipes.Count);
            Assert.AreEqual(lifetime, state.stats.lifetimeCoins, "lifetime stats survive");
            Assert.Contains("recipe:garlic_dill", state.announcedItems);
        }

        [Test]
        public void DoubleDipNeedsRebirthFive()
        {
            roll.Value = 0;
            state.rebirthLevel = 4;
            Assert.AreEqual(10, rebirth.ManualTap(10, 0, 0).gained);
            state.rebirthLevel = 5;
            TapResult result = rebirth.ManualTap(10, 0, 1);
            Assert.IsTrue(result.doubled);
            Assert.AreEqual(20, result.gained);
        }

        [Test]
        public void CriticalCrunchStacksWithDoubleDip()
        {
            roll.Value = 0;
            state.rebirthLevel = 55;
            TapResult result = rebirth.ManualTap(10, 0, 0);
            Assert.IsTrue(result.critical);
            Assert.AreEqual(200, result.gained);
        }

        [Test]
        public void SourSurgeTriggersAtFiftyTapsAndExpires()
        {
            state.rebirthLevel = 25;
            double t = 0;
            for (int i = 0; i < 49; i++, t += 0.1) Assert.IsFalse(rebirth.ManualTap(1, 0, t).surgeStarted);
            Assert.AreEqual(49, rebirth.Combo);

            Assert.IsTrue(rebirth.ManualTap(1, 0, t).surgeStarted);
            Assert.AreEqual(2, rebirth.SurgeMultiplier(t + 1));
            Assert.AreEqual(1, rebirth.SurgeMultiplier(t + 10.01));
        }

        [Test]
        public void ComboResetsAfterAPause()
        {
            state.rebirthLevel = 25;
            for (int i = 0; i < 30; i++) rebirth.ManualTap(1, 0, i * 0.1);
            Assert.AreEqual(0, rebirth.ComboAt(10));
            rebirth.ManualTap(1, 0, 10);
            Assert.AreEqual(1, rebirth.Combo);
        }

        [Test]
        public void EchoEveryTenthTapGivesFiveSecondsOfProduction()
        {
            state.rebirthLevel = 85;
            for (int i = 1; i <= 9; i++) Assert.AreEqual(0, rebirth.ManualTap(1, 30, i).echo);
            TapResult tenth = rebirth.ManualTap(1, 30, 10);
            Assert.AreEqual(150, tenth.echo);
            Assert.AreEqual(150, state.cucumbers, "echo goes to the wallet");
        }

        [Test]
        public void AutoClickJarRates()
        {
            Assert.AreEqual(0, rebirth.AutoTapsPerSecond);
            state.rebirthLevel = 40;
            Assert.AreEqual(3, rebirth.AutoTapsPerSecond);
            state.rebirthLevel = 95;
            Assert.AreEqual(15, rebirth.AutoTapsPerSecond);
        }

        [Test]
        public void AutoJarCritsOnlyWithInfiniteJar()
        {
            roll.Value = 0;
            state.rebirthLevel = 94;
            Assert.AreEqual(5, rebirth.AutoTap(5, out bool crit));
            Assert.IsFalse(crit);
            state.rebirthLevel = 95;
            Assert.AreEqual(50, rebirth.AutoTap(5, out crit));
            Assert.IsTrue(crit);
        }

        [Test]
        public void InterestIsCappedByProduction()
        {
            state.rebirthLevel = 44;
            Assert.AreEqual(0, rebirth.Interest(1_000_000, 10, 1));
            state.rebirthLevel = 45;
            Assert.AreEqual(5_000, rebirth.Interest(1_000_000, 10, 1), 1e-9); // 0.5%; cap 600 × 10 = 6,000
            Assert.AreEqual(600, rebirth.Interest(1_000_000, 1, 1), 1e-9);    // capped at 10 min of production
        }

        [Test]
        public void DillDynastyHalvesShopPrices()
        {
            state.rebirthLevel = 90;
            upgrades.CostMultiplier = rebirth.CostMultiplier;
            Assert.AreEqual(7.5, upgrades.Find(UpgradeEffect.TapPower).Cost, 1e-9);
            Assert.AreEqual(50, upgrades.Find("recipe:garlic_dill").Cost, 1e-9);
        }

        [Test]
        public void NextPassiveAndPreview()
        {
            Assert.AreEqual(RebirthPassive.DoubleDip, rebirth.NextPassive);
            state.rebirthLevel = 49;
            Assert.AreEqual(16.0, rebirth.NextProductionMultiplier, 1e-9);
            Assert.AreEqual(49, state.rebirthLevel, "the preview doesn't change the level");
            state.rebirthLevel = 100;
            Assert.IsNull(rebirth.NextPassive);
            Assert.AreEqual(20, rebirth.UnlockedPassiveCount);
        }
    }

    public class SaveTests
    {
        private string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "cucumber_save_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown()
        {
            TimeService.Reset();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void RoundTrip()
        {
            var state = new GameState { coins = 123.5, cucumbers = 7.25, rawSales = 3, rebirthLevel = 12, runCoins = 999 };
            state.jars.Add(new JarState { recipeId = "quick_brine", amount = 5, startUtcTicks = 42, durationSeconds = 180, valuePerPickle = 50 });
            state.pickles.Add(new PickleStack { recipeId = "garlic_dill", count = 3, totalValue = 375 });
            state.upgradeLevels.Add(new UpgradeLevel { id = "tap_power", level = 4 });
            state.announcedItems.Add("market_haggle");
            state.stats.totalTaps = 77;

            var save = new SaveSystem(directory);
            save.Save(state);
            SaveData loaded = save.Load();

            Assert.AreEqual(SaveSystem.CurrentVersion, loaded.saveVersion);
            GameState s = loaded.state;
            Assert.AreEqual(123.5, s.coins);
            Assert.AreEqual(7.25, s.cucumbers);
            Assert.AreEqual(3, s.rawSales);
            Assert.AreEqual(12, s.rebirthLevel);
            Assert.AreEqual(999, s.runCoins);
            Assert.AreEqual(42, s.jars[0].startUtcTicks);
            Assert.AreEqual(375, s.pickles[0].totalValue);
            Assert.AreEqual(4, s.upgradeLevels[0].level);
            Assert.Contains("market_haggle", s.announcedItems);
            Assert.AreEqual(77, s.stats.totalTaps);
        }

        [Test]
        public void SecondSaveKeepsABackup()
        {
            var save = new SaveSystem(directory);
            save.Save(new GameState { coins = 1 });
            save.Save(new GameState { coins = 2 });
            Assert.IsTrue(File.Exists(Path.Combine(directory, "save.bak")));
            Assert.AreEqual(2, save.Load().state.coins);
        }

        [Test]
        public void BrokenSaveFallsBackToBackup()
        {
            var save = new SaveSystem(directory);
            save.Save(new GameState { coins = 1 });
            save.Save(new GameState { coins = 2 });
            File.WriteAllText(Path.Combine(directory, "save.json"), "{ not json");

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.AreEqual(1, save.Load().state.coins);
        }

        [Test]
        public void NoSaveLoadsNull() => Assert.IsNull(new SaveSystem(directory).Load());

        [Test]
        public void OldSaveWithoutRebirthFieldsLoads()
        {
            // A save written before rebirths existed: no rebirthLevel / runCoins.
            File.WriteAllText(Path.Combine(directory, "save.json"),
                "{\"saveVersion\":0,\"lastSeenUtcTicks\":5,\"state\":{\"coins\":50,\"rawSales\":2}}");
            SaveData data = new SaveSystem(directory).Load();
            Assert.AreEqual(50, data.state.coins);
            Assert.AreEqual(0, data.state.rebirthLevel);
            Assert.IsNotNull(data.state.jars);
            Assert.IsNotNull(data.state.stats);
            Assert.AreEqual(SaveSystem.CurrentVersion, data.saveVersion);
        }

        [Test]
        public void ClockRollbackGivesNoElapsedTime()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            long saved = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc).Ticks;
            long earlier = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
            Assert.AreEqual(0, SaveSystem.ElapsedSeconds(saved, earlier));
            Assert.AreEqual(86400, SaveSystem.ElapsedSeconds(earlier, saved), 1e-6);
        }
    }
}
