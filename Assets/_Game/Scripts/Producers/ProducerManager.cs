using System;
using System.Collections.Generic;

namespace CucumberClicker
{
    /// <summary>
    /// Producer output (gamerule 3.6) and the rebirth passives that touch producers. Producers are
    /// shop items, so buying, prices, unlocks and saving all go through <see cref="UpgradeManager"/>.
    /// </summary>
    public class ProducerManager
    {
        private readonly UpgradeManager upgrades;
        private readonly GameConfig config;
        private readonly RebirthManager rebirth;

        public ProducerManager(UpgradeManager upgrades, GameConfig config, RebirthManager rebirth)
        {
            this.upgrades = upgrades;
            this.config = config;
            this.rebirth = rebirth;
        }

        public IReadOnlyList<ShopItem> Items => upgrades.Producers;

        public int TotalOwned
        {
            get
            {
                int total = 0;
                foreach (ShopItem item in Items) total += item.Level;
                return total;
            }
        }

        /// <summary>Kosher Synergy: a tier gets a bonus while the tier directly above it is owned.</summary>
        public double SynergyMultiplier(int index)
        {
            if (!rebirth.Has(RebirthPassive.KosherSynergy)) return 1;
            bool aboveOwned = index + 1 < Items.Count && Items[index + 1].Level > 0;
            return aboveOwned ? 1 + config.kosherSynergyBonus : 1;
        }

        /// <summary>Cucumbers per second from one of this producer, with every bonus applied.</summary>
        public double RateEach(int index) =>
            Items[index].Producer.cucumbersPerSecond * rebirth.ProducerMultiplier * SynergyMultiplier(index);

        public double RateOf(int index) => Items[index].Level * RateEach(index);

        public int IndexOf(ShopItem item)
        {
            for (int i = 0; i < Items.Count; i++)
                if (Items[i] == item) return i;
            return -1;
        }

        public double CucumbersPerSecond
        {
            get
            {
                double rate = 0;
                for (int i = 0; i < Items.Count; i++) rate += RateOf(i);
                return rate;
            }
        }

        /// <summary>Garlic Infusion: tap power multiplier from producers owned.</summary>
        public double TapMultiplier =>
            rebirth.Has(RebirthPassive.GarlicInfusion) ? 1 + config.garlicInfusionPerProducer * TotalOwned : 1;

        public double OfflineEfficiency =>
            rebirth.Has(RebirthPassive.OfflineCuring) ? config.offlineCuringEfficiency : config.offlineEfficiency;

        /// <summary>Cucumbers earned while away: rate × min(elapsed, cap) × efficiency.</summary>
        public double OfflineIncome(double elapsedSeconds)
        {
            double seconds = Math.Max(0, Math.Min(elapsedSeconds, config.offlineCapHours * 3600.0));
            return CucumbersPerSecond * seconds * OfflineEfficiency;
        }

        /// <summary>Bulk Brining lowers the part of each producer's price growth above 1.</summary>
        public void ApplyPriceGrowth()
        {
            bool bulk = rebirth.Has(RebirthPassive.BulkBrining);
            foreach (ShopItem item in Items)
            {
                double growth = item.Producer.growth;
                item.Growth = bulk ? 1 + (growth - 1) * config.bulkBriningFactor : growth;
            }
        }

        /// <summary>Starter Brine: free first-tier producers at the start of a run.</summary>
        public void GrantStarterBrine()
        {
            if (rebirth.Has(RebirthPassive.StarterBrine) && Items.Count > 0)
                Items[0].GrantLevel(config.starterBrineProducers);
        }
    }
}
