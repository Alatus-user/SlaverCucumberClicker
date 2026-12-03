using System;
using UnityEngine;

namespace CucumberClicker
{
    /// <summary>
    /// Owns the game state and the plain-C# systems. UI scripts read from here and call
    /// its methods; they never change numbers directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private GameConfig config;

        public GameConfig Config => config;
        public GameState State { get; private set; }
        public Wallet Wallet { get; private set; }
        public Market Market { get; private set; }
        public PicklingManager Pickling { get; private set; }
        public UpgradeManager Upgrades { get; private set; }
        public RebirthManager Rebirth { get; private set; }
        public Wardrobe Wardrobe { get; private set; }
        public ProducerManager Producers { get; private set; }

        /// <summary>Cucumbers per tap: upgrades × rebirth production × Sour Surge.</summary>
        public double TapPower => CostFormula.TapPower(config.baseTapPower,
                                      Upgrades.LevelOf(UpgradeEffect.TapPower), Upgrades.LevelOf(UpgradeEffect.TapMultiplier))
                                  * Rebirth.ProductionMultiplier * Rebirth.SurgeMultiplier(Now) * Producers.TapMultiplier;

        /// <summary>Producer output with every bonus.</summary>
        public double CucumbersPerSecond => Producers.CucumbersPerSecond;

        /// <summary>Cucumbers granted for time away that the UI hasn't shown yet (0 = none).</summary>
        public double PendingOfflineCucumbers { get; private set; }
        public double PendingOfflineSeconds { get; private set; }

        /// <summary>Raised when returning to the app grants offline cucumbers.</summary>
        public event Action OfflineIncomeGranted;

        /// <summary>The UI calls this once it has shown the welcome-back message.</summary>
        public void ClearOfflineIncome() => PendingOfflineCucumbers = PendingOfflineSeconds = 0;

        public bool HasProducers => CucumbersPerSecond > 0;

        /// <summary>Producers plus the Auto-Click Jar, in cucumbers per second (Echo and Interest use it).</summary>
        public double ProductionPerSecond => CucumbersPerSecond + Rebirth.AutoTapsPerSecond * TapPower;

        /// <summary>Monotonic session clock for combo/surge timers.</summary>
        public double Now => Time.unscaledTimeAsDouble;

        /// <summary>Cucumbers from the Auto-Click Jar this frame, and whether one was a crit.</summary>
        public event Action<double, bool> AutoTapped;
        /// <summary>Coins paid by Fermentation Interest.</summary>
        public event Action<double> InterestPaid;

        private const float AutoSaveSeconds = 30;

        private TapLimiter tapLimiter;
        private SaveSystem saveSystem;
        private float saveTimer, interestTimer;
        private double autoTapCarry;
        private long pausedAtTicks;
        private const double MinOfflineSecondsToShow = 60;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (config == null)
            {
                Debug.LogWarning("GameManager has no GameConfig assigned; using defaults.");
                config = GameConfig.CreateDefault();
            }

            Application.targetFrameRate = 60;

            saveSystem = SaveSystem.Default;
            State = LoadState();
            Wallet = new Wallet(State);
            Market = new Market(State, Wallet, config);
            Upgrades = new UpgradeManager(State, Wallet, config);
            Pickling = new PicklingManager(State, Wallet, config, Upgrades);
            Rebirth = new RebirthManager(State, config, Wallet, Upgrades, Pickling);
            Producers = new ProducerManager(Upgrades, config, Rebirth);
            Wardrobe = new Wardrobe(State, config);
            Market.JarsSold += jars => Wardrobe.RollForJars(jars);
            Wardrobe.Changed += Save; // a rare find (or a new outfit) must never be lost to a crash
            Upgrades.Purchased += _ =>
            {
                ApplyUpgrades();
                Save();
            };
            Rebirth.Reborn += _ =>
            {
                Producers.GrantStarterBrine();
                ApplyUpgrades();
                Save();
            };
            ApplyUpgrades();
            tapLimiter = new TapLimiter(config.maxTapsPerSecond);
            GrantOfflineIncome(loadedLastSeenTicks);
        }

        /// <summary>Producer income for the time since <paramref name="sinceTicks"/> (gamerule 3.6 / 4).</summary>
        private void GrantOfflineIncome(long sinceTicks)
        {
            double seconds = SaveSystem.ElapsedSeconds(sinceTicks, TimeService.UtcNowTicks);
            double cucumbers = Producers.OfflineIncome(seconds);
            if (cucumbers <= 0) return;

            Wallet.AddCucumbers(cucumbers);
            if (seconds < MinOfflineSecondsToShow) return;
            PendingOfflineCucumbers += cucumbers;
            PendingOfflineSeconds = Math.Max(PendingOfflineSeconds, seconds);
            OfflineIncomeGranted?.Invoke();
        }

        private GameState LoadState()
        {
            SaveData data = null;
            try
            {
                data = saveSystem.Load();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Loading the save failed: {e.Message}");
            }

            if (data == null)
            {
                var fresh = new GameState();
                fresh.stats.firstPlayUtcTicks = TimeService.UtcNowTicks;
                return fresh;
            }

            // Jars compare against their own start time; producer income is granted once the
            // systems exist (GrantOfflineIncome), which also applies the clock-rollback guard.
            loadedLastSeenTicks = data.lastSeenUtcTicks;
            return data.state;
        }

        /// <summary>Writes save.json now. Never throws: a full disk must not break the game.</summary>
        public void Save()
        {
            if (saveSystem == null || State == null) return;
            try
            {
                saveSystem.Save(State);
                saveTimer = 0;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Saving failed: {e.Message}");
            }
        }

        private long loadedLastSeenTicks;

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                pausedAtTicks = TimeService.UtcNowTicks;
                Save();
            }
            else if (pausedAtTicks > 0)
            {
                // Update doesn't run while the app is in the background, so pay for that time now.
                GrantOfflineIncome(pausedAtTicks);
                pausedAtTicks = 0;
            }
        }

        private void OnApplicationQuit() => Save();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            State.stats.totalPlayTimeSeconds += dt;
            if (HasProducers) Wallet.AddCucumbers(CucumbersPerSecond * Time.deltaTime);
            UpdateAutoClickJar(dt);
            UpdateInterest(dt);
            Upgrades.CheckUnlocks();

            saveTimer += dt;
            if (saveTimer >= AutoSaveSeconds) Save();
        }

        private void UpdateAutoClickJar(float dt)
        {
            float rate = Rebirth.AutoTapsPerSecond;
            if (rate <= 0)
            {
                autoTapCarry = 0;
                return;
            }

            // A long frame (e.g. after a hitch) is capped so the jar never fires a huge burst.
            autoTapCarry += Math.Min(dt, 1f) * rate;
            double gained = 0;
            bool anyCritical = false;
            double power = TapPower;
            while (autoTapCarry >= 1)
            {
                autoTapCarry -= 1;
                gained += Rebirth.AutoTap(power, out bool critical);
                anyCritical |= critical;
            }

            if (gained <= 0) return;
            Wallet.AddCucumbers(gained);
            AutoTapped?.Invoke(gained, anyCritical);
        }

        private void UpdateInterest(float dt)
        {
            if (!Rebirth.Has(RebirthPassive.FermentationInterest))
            {
                interestTimer = 0;
                return;
            }

            interestTimer += dt;
            if (interestTimer < config.interestIntervalSeconds) return;
            interestTimer -= config.interestIntervalSeconds;

            double interest = Rebirth.Interest(Wallet.Coins, ProductionPerSecond, Market.RawPrice);
            if (interest <= 0) return;
            Wallet.AddCoins(interest);
            InterestPaid?.Invoke(interest);
        }

        /// <summary>Re-applies everything that depends on upgrade levels or the rebirth level.</summary>
        public void ApplyUpgrades()
        {
            Market.SellPriceMultiplier = 1 + Upgrades.Bonus(UpgradeEffect.MarketHaggle);
            Upgrades.CostMultiplier = Rebirth.CostMultiplier;
            Producers.ApplyPriceGrowth();
            Pickling.SyncJarCount();
        }

        /// <summary>Registers one manual tap. gained is 0 if the tap was rate-limited.</summary>
        public TapResult Tap()
        {
            double now = Now;
            if (!tapLimiter.TryTap(now)) return default;

            TapResult result = Rebirth.ManualTap(TapPower, ProductionPerSecond, now);
            Wallet.AddCucumbers(result.gained);
            State.stats.totalTaps++;
            return result;
        }

        /// <summary>Wipes everything, rebirths included (Settings ▸ Reset Progress, cheat panel).</summary>
        public void ResetProgress()
        {
            State.rebirthLevel = 0;
            Rebirth.ResetRun();
            LifetimeStats stats = State.stats; // Reset in place: UI keeps references to this object.
            stats.lifetimeCoins = 0;
            stats.lifetimeCucumbers = 0;
            stats.totalTaps = 0;
            stats.picklesMade = 0;
            stats.picklesSold = 0;
            stats.totalPlayTimeSeconds = 0;
            State.runStartPlayTimeSeconds = 0;
            stats.firstPlayUtcTicks = TimeService.UtcNowTicks;
            Upgrades.ResetLevels(true);
            Wardrobe.ResetAll();
            ApplyUpgrades();
            Save();
        }
    }
}
