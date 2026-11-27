using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CucumberClicker.Tests
{
    public class ProducerTests
    {
        private GameConfig config;
        private RecipeData brine;
        private ProducerData farmhand, garden;
        private GameState state;
        private Wallet wallet;
        private UpgradeManager upgrades;
        private RebirthManager rebirth;
        private ProducerManager producers;

        private static ProducerData MakeProducer(string id, double perSecond, double cost, double visibleAt)
        {
            var p = ScriptableObject.CreateInstance<ProducerData>();
            p.id = id;
            p.displayName = id;
            p.cucumbersPerSecond = perSecond;
            p.baseCost = cost;
            p.growth = 1.18;
            p.maxOwned = 1000;
            p.unlockCondition = new UnlockCondition { type = UnlockType.LifetimeCoinsAtLeast, amount = visibleAt };
            return p;
        }

        [SetUp]
        public void SetUp()
        {
            brine = ScriptableObject.CreateInstance<RecipeData>();
            brine.id = "quick_brine";
            farmhand = MakeProducer("farmhand", 10, 1000, 500);
            garden = MakeProducer("garden_plot", 60, 8000, 4000);
            config = GameConfig.CreateDefault();
            config.recipes = new[] { brine };
            config.producers = new[] { farmhand, garden };

            state = new GameState();
            wallet = new Wallet(state);
            upgrades = new UpgradeManager(state, wallet, config);
            var pickling = new PicklingManager(state, wallet, config, upgrades);
            rebirth = new RebirthManager(state, config, wallet, upgrades, pickling);
            producers = new ProducerManager(upgrades, config, rebirth);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(config);
            Object.DestroyImmediate(brine);
            Object.DestroyImmediate(farmhand);
            Object.DestroyImmediate(garden);
        }

        private ShopItem Farmhand => upgrades.Producers[0];
        private ShopItem Garden => upgrades.Producers[1];

        [Test]
        public void ProducersAreShopItemsInTheWorkersSection()
        {
            Assert.AreEqual(2, upgrades.Producers.Count);
            Assert.AreEqual(ShopItemKind.Producer, Farmhand.Kind);
            Assert.AreEqual(ShopSection.Workers, Farmhand.Section);
            Assert.AreSame(farmhand, Farmhand.Producer);
        }

        [Test]
        public void HiddenUntilLifetimeCoins()
        {
            Assert.AreEqual(ShopVisibility.Hidden, upgrades.Visibility(Farmhand));
            wallet.AddCoins(250);
            Assert.AreEqual(ShopVisibility.Teaser, upgrades.Visibility(Farmhand));
            wallet.AddCoins(250);
            Assert.AreEqual(ShopVisibility.Available, upgrades.Visibility(Farmhand));
        }

        [Test]
        public void BuyingAddsOutputAndRaisesCostBy18Percent()
        {
            wallet.AddCoins(10_000);
            Assert.IsTrue(upgrades.TryBuy(Farmhand));
            Assert.IsTrue(upgrades.TryBuy(Farmhand));
            Assert.AreEqual(2, Farmhand.Level);
            Assert.AreEqual(20, producers.CucumbersPerSecond, 1e-9);
            Assert.AreEqual(1000 * 1.18 * 1.18, Farmhand.Cost, 1e-6);
        }

        [Test]
        public void OfflineIncomeIsCappedAndHalved()
        {
            Farmhand.GrantLevel(1); // 10/s
            Assert.AreEqual(10 * 3600 * 0.5, producers.OfflineIncome(3600), 1e-6);
            Assert.AreEqual(10 * 8 * 3600 * 0.5, producers.OfflineIncome(100 * 3600), 1e-6, "capped at 8 h");
            Assert.AreEqual(0, producers.OfflineIncome(-50));
        }

        [Test]
        public void OfflineCuringRaisesEfficiency()
        {
            Farmhand.GrantLevel(1);
            state.rebirthLevel = 75;
            double rate = producers.CucumbersPerSecond;
            Assert.AreEqual(rate * 3600 * 0.75, producers.OfflineIncome(3600), 1e-6);
        }

        [Test]
        public void RebirthAndDilligentWorkersBoostOutput()
        {
            Farmhand.GrantLevel(1);
            state.rebirthLevel = 1;
            Assert.AreEqual(10 * 1.15, producers.CucumbersPerSecond, 1e-9);
            state.rebirthLevel = 15;
            Assert.AreEqual(10 * (1 + 0.15 * 15) * 1.2, producers.CucumbersPerSecond, 1e-9);
        }

        [Test]
        public void KosherSynergyBoostsTheTierBelow()
        {
            Farmhand.GrantLevel(1);
            state.rebirthLevel = 70;
            double without = producers.RateOf(0);
            Garden.GrantLevel(1);
            Assert.AreEqual(without * 1.1, producers.RateOf(0), 1e-6);
            Assert.AreEqual(1, producers.SynergyMultiplier(1), "top tier has nothing above it");
        }

        [Test]
        public void GarlicInfusionAddsTapPowerPerProducer()
        {
            Farmhand.GrantLevel(10);
            Garden.GrantLevel(4);
            Assert.AreEqual(1, producers.TapMultiplier);
            state.rebirthLevel = 35;
            Assert.AreEqual(1.07, producers.TapMultiplier, 1e-9);
        }

        [Test]
        public void BulkBriningLowersPriceGrowth()
        {
            state.rebirthLevel = 30;
            producers.ApplyPriceGrowth();
            Assert.AreEqual(1.171, Farmhand.Growth, 1e-9);
            state.rebirthLevel = 0;
            producers.ApplyPriceGrowth();
            Assert.AreEqual(1.18, Farmhand.Growth, 1e-9);
        }

        [Test]
        public void StarterBrineGivesTenFarmhandsAfterRebirth()
        {
            state.rebirthLevel = 9;
            state.runCoins = 1e300;
            rebirth.Reborn += _ => producers.GrantStarterBrine(); // GameManager does this.
            Assert.IsTrue(rebirth.TryRebirth());
            Assert.AreEqual(10, Farmhand.Level);
            Assert.AreEqual(0, Garden.Level);
        }

        [Test]
        public void RebirthResetsProducers()
        {
            Garden.GrantLevel(3);
            state.runCoins = 1e300;
            Assert.IsTrue(rebirth.TryRebirth());
            Assert.AreEqual(0, Garden.Level);
            Assert.AreEqual(0, producers.CucumbersPerSecond);
        }
    }
}
