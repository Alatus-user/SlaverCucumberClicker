using System;

namespace CucumberClicker
{
    /// <summary>What one manual tap produced, so the UI can show crits and echoes.</summary>
    public struct TapResult
    {
        public double gained;   // cucumbers from the tap itself (0 = rate-limited)
        public bool doubled;    // Double Dip
        public bool critical;   // Critical Crunch
        public double echo;     // Pickle Jar Echo bonus, already added to the wallet
        public bool surgeStarted;
    }

    /// <summary>
    /// Rebirth (gamerule 3.9): the run reset, the Brine Multiplier and the milestone passives.
    /// Combo and surge timers use a monotonic clock in seconds (e.g. Time.unscaledTimeAsDouble);
    /// they only matter while the game is open, so they aren't saved.
    /// </summary>
    public class RebirthManager
    {
        private readonly GameState state;
        private readonly GameConfig config;
        private readonly Wallet wallet;
        private readonly UpgradeManager upgrades;
        private readonly PicklingManager pickling;
        private readonly Random random;

        private double lastComboTap = double.NegativeInfinity;
        private double surgeEnd = double.NegativeInfinity;
        private long manualTaps;

        /// <summary>Raised after a rebirth with the new level.</summary>
        public event Action<int> Reborn;

        public RebirthManager(GameState state, GameConfig config, Wallet wallet, UpgradeManager upgrades,
            PicklingManager pickling, Random random = null)
        {
            this.state = state;
            this.config = config;
            this.wallet = wallet;
            this.upgrades = upgrades;
            this.pickling = pickling;
            this.random = random ?? new Random();
        }

        public int Level => state.rebirthLevel;
        public bool IsMaxed => Level >= config.maxRebirths;
        public bool Has(RebirthPassive passive) => Level >= passive.Level();

        // ------------------------------------------------------------------ multipliers

        public double BrinePerRebirth =>
            config.brinePerRebirth * (Has(RebirthPassive.HalfSourMastery) ? config.halfSourBrineFactor : 1);

        /// <summary>1 + brine per rebirth × level.</summary>
        public double BrineMultiplier => 1 + BrinePerRebirth * Level;

        /// <summary>Applies to tap power and producer output.</summary>
        public double ProductionMultiplier =>
            BrineMultiplier * (Has(RebirthPassive.MotherBrine) ? config.motherBrineMultiplier : 1);

        /// <summary>Multiplier on every shop price.</summary>
        public double CostMultiplier => Has(RebirthPassive.DillDynasty) ? config.dillDynastyCostFactor : 1;

        /// <summary>Multiplier on producer output: production × Dill-igent Workers.</summary>
        public double ProducerMultiplier =>
            ProductionMultiplier * (Has(RebirthPassive.DilligentWorkers) ? config.dilligentWorkersFactor : 1);

        // ------------------------------------------------------------------ rebirthing

        /// <summary>Coins this run must earn before the next rebirth.</summary>
        public double Requirement => CostFormula.Cost(config.rebirthBaseRequirement, config.rebirthRequirementGrowth, Level);

        public double RunCoins => state.runCoins;
        public double Progress => Requirement <= 0 ? 1 : Math.Min(1, state.runCoins / Requirement);
        public bool CanRebirth => !IsMaxed && state.runCoins >= Requirement;

        public double StartingCoins(int level) => config.startingCoinsPerRebirth * level;

        /// <summary>What one more rebirth would give (handles Half-Sour Mastery and Mother Brine kicking in).</summary>
        public double NextProductionMultiplier
        {
            get
            {
                state.rebirthLevel++;
                double next = ProductionMultiplier;
                state.rebirthLevel--;
                return next;
            }
        }

        /// <summary>The passive unlocked exactly at this level, if any.</summary>
        public static RebirthPassive? PassiveAt(int level)
        {
            foreach (RebirthPassive passive in RebirthPassives.All)
                if (passive.Level() == level) return passive;
            return null;
        }

        /// <summary>The next passive not yet reached, or null at max.</summary>
        public RebirthPassive? NextPassive
        {
            get
            {
                foreach (RebirthPassive passive in RebirthPassives.All)
                    if (!Has(passive)) return passive;
                return null;
            }
        }

        public int UnlockedPassiveCount
        {
            get
            {
                int count = 0;
                foreach (RebirthPassive passive in RebirthPassives.All)
                    if (Has(passive)) count++;
                return count;
            }
        }

        /// <summary>Play time of the run that the last rebirth ended (read by analytics in Reborn).</summary>
        public double LastRunPlaySeconds { get; private set; }

        public bool TryRebirth()
        {
            if (!CanRebirth) return false;
            LastRunPlaySeconds = Math.Max(0, state.stats.totalPlayTimeSeconds - state.runStartPlayTimeSeconds);
            state.rebirthLevel++;
            ResetRun();
            Reborn?.Invoke(state.rebirthLevel);
            return true;
        }

        /// <summary>Wipes the run (see the reset table in gamerule 3.9). The rebirth level and lifetime stats stay.</summary>
        public void ResetRun()
        {
            state.coins = StartingCoins(state.rebirthLevel);
            state.cucumbers = 0;
            state.rawSales = 0;
            state.runCoins = 0;
            state.runStartPlayTimeSeconds = state.stats.totalPlayTimeSeconds;
            state.pickles.Clear();
            state.jars.Clear();
            upgrades.ResetLevels(false);
            pickling.SyncJarCount();
            ResetSession();
        }

        /// <summary>Clears the combo, surge and echo counters.</summary>
        public void ResetSession()
        {
            lastComboTap = double.NegativeInfinity;
            surgeEnd = double.NegativeInfinity;
            Combo = 0;
            manualTaps = 0;
        }

        // ------------------------------------------------------------------ taps

        /// <summary>Sour Surge combo meter, 0 … sourSurgeTaps.</summary>
        public int Combo { get; private set; }

        public bool IsSurgeActive(double now) => now < surgeEnd;
        public double SurgeRemaining(double now) => Math.Max(0, surgeEnd - now);
        public double SurgeMultiplier(double now) => IsSurgeActive(now) ? config.sourSurgeMultiplier : 1;

        /// <summary>The combo shown to the player: drops to 0 once the timeout passes.</summary>
        public int ComboAt(double now) => now - lastComboTap > config.sourSurgeComboTimeout ? 0 : Combo;

        /// <summary>Auto-Click Jar taps per second (0 before rebirth 40).</summary>
        public float AutoTapsPerSecond =>
            Has(RebirthPassive.InfiniteJar) ? config.infiniteJarTapsPerSecond
            : Has(RebirthPassive.AutoClickJar) ? config.autoJarTapsPerSecond
            : 0;

        /// <summary>
        /// Rolls the bonuses for one manual tap. <paramref name="tapPower"/> already includes the
        /// production and surge multipliers. <paramref name="productionPerSecond"/> is cucumbers/sec
        /// from producers plus the Auto-Click Jar, used by Pickle Jar Echo. Adds nothing to the wallet
        /// except the echo.
        /// </summary>
        public TapResult ManualTap(double tapPower, double productionPerSecond, double now)
        {
            var result = new TapResult { gained = tapPower };

            if (Has(RebirthPassive.SourSurge) && !IsSurgeActive(now))
            {
                if (now - lastComboTap > config.sourSurgeComboTimeout) Combo = 0;
                Combo++;
                lastComboTap = now;
                if (Combo >= config.sourSurgeTaps)
                {
                    Combo = 0;
                    surgeEnd = now + config.sourSurgeDuration;
                    result.surgeStarted = true;
                }
            }

            if (Has(RebirthPassive.DoubleDip) && random.NextDouble() < config.doubleDipChance)
            {
                result.gained *= config.doubleDipMultiplier;
                result.doubled = true;
            }

            if (Has(RebirthPassive.CriticalCrunch) && random.NextDouble() < config.criticalChance)
            {
                result.gained *= config.criticalMultiplier;
                result.critical = true;
            }

            if (Has(RebirthPassive.PickleJarEcho))
            {
                manualTaps++;
                if (manualTaps % config.echoEveryTaps == 0)
                {
                    result.echo = productionPerSecond * config.echoProductionSeconds;
                    wallet.AddCucumbers(result.echo);
                }
            }

            return result;
        }

        /// <summary>One Auto-Click Jar tap. Only Infinite Jar (95) lets it Critical Crunch.</summary>
        public double AutoTap(double tapPower, out bool critical)
        {
            critical = Has(RebirthPassive.InfiniteJar) && Has(RebirthPassive.CriticalCrunch)
                       && random.NextDouble() < config.criticalChance;
            return critical ? tapPower * config.criticalMultiplier : tapPower;
        }

        /// <summary>
        /// Fermentation Interest for one interval: min(rate × coins, cap seconds of production in coins).
        /// 0 before rebirth 45.
        /// </summary>
        public double Interest(double coins, double productionPerSecond, double rawPrice)
        {
            if (!Has(RebirthPassive.FermentationInterest)) return 0;
            double cap = config.interestCapSeconds * productionPerSecond * rawPrice;
            return Math.Max(0, Math.Min(coins * config.interestRate, cap));
        }
    }
}
