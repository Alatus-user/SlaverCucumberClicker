// Real ads need the LevelPlay package (LEVELPLAY comes from the asmdef's versionDefines) and an
// Android or iOS phone build. LevelPlay's Editor mock banner ignores dp scaling and lands in the wrong
// place, so in the Editor the BannerAdSlot preview itself stands in for the ad instead.
#if LEVELPLAY && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
#define ADS_ON
#endif

using UnityEngine;
using CucumberClicker.UI;
#if ADS_ON
using Unity.Services.LevelPlay;
#endif

namespace CucumberClicker
{
    /// <summary>
    /// Shows one LevelPlay banner where the scene's <see cref="BannerAdSlot"/> is (size and place it
    /// in the Scene view). Without a slot, it falls back to an adaptive banner at the top.
    /// If the slot asks for it, the game UI is pushed down below the ad once it loads
    /// (<see cref="SafeArea.ReservedTopPixels"/>). Created at runtime, so no scene rebuild is needed.
    /// </summary>
    public class BannerAds : MonoBehaviour
    {
        // ---- From cloud.unity.com → Monetization (LevelPlay) ----
#if UNITY_IOS
        // iOS still uses LevelPlay's public DEMO app (test ads only, no revenue).
        // Replace with the iOS app's own App Key and Banner Ad Unit ID before shipping on iOS.
        private const string AppKey = "25c43a4a5";
        private const string BannerAdUnitId = "xc2bsuntn9ea734t";
#else
        // Android: this game's real LevelPlay app.
        private const string AppKey = "29b54932d";
        private const string BannerAdUnitId = "z7w4rqdsdjzxcj58";
#endif

        public static BannerAds Instance { get; private set; }

#if ADS_ON
        private LevelPlayBannerAd banner;
        private BannerAdSlot slot;
        private Rect slotPx;          // Slot in screen pixels, origin bottom-left.
        private float pxPerDp = 1f;   // Ad sizes and positions are in dp (Android) / points (iOS).
        private bool lastLoadFailed;  // Log each run of failures once, not on every refresh.
        private bool everLoaded;      // After the first load, LevelPlay's own refresh takes over.
        private int failedLoads;      // Consecutive failures before the first load, for back-off.
        private Coroutine retry;
        private bool awaitingResult;  // LevelPlay can report one failed request twice; count it once.
        private bool initialized;
        private bool initStarted;
#endif

        // LevelPlay does NOT retry if the very first load fails (it only refreshes once a banner
        // has loaded), so until then the game retries itself: 15 s, 30 s, 60 s, then every 2 min.
        private const float FirstRetrySeconds = 15f;
        private const float MaxRetrySeconds = 120f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInGame()
        {
            if (GameManager.Instance == null || Instance != null) return;
            Instance = new GameObject(nameof(BannerAds)).AddComponent<BannerAds>();
            DontDestroyOnLoad(Instance.gameObject);
        }

        /// <summary>
        /// A slot counts as "at the top" when its top edge is within this fraction of the screen
        /// height from the safe-area top. Only then does Push Game Down move the game.
        /// </summary>
        private const float TopTolerance = 0.02f;

        private void Awake()
        {
            RemoveAds.Changed += OnRemoveAdsChanged;
            if (RemoveAds.Owned)
            {
                SetSlotVisible(false); // Bought "Remove Ads": no banner, no house ad, no LevelPlay.
                return;
            }
            StartAds();
        }

        private void StartAds()
        {
#if !ADS_ON
            // Editor / desktop: no real ad. Mimic the layout with the slot preview.
            var previewSlot = FindAnyObjectByType<BannerAdSlot>();
            if (previewSlot != null && previewSlot.PushGameDown)
            {
                Rect px = previewSlot.GetScreenRect();
                if (IsAtTop(px)) SafeArea.ReservedTopPixels = Mathf.Ceil(Screen.safeArea.yMax - px.yMin);
            }
#else
            if (initStarted) return;
            initStarted = true;
            if (Debug.isDebugBuild)
            {
                // Development builds: allow the LevelPlay Test Suite (cheat panel) and log each
                // ad network's own messages to logcat, so "no fill" errors show their cause.
                LevelPlay.SetMetaData("is_test_suite", "enable");
                LevelPlay.SetAdaptersDebug(true);
            }
            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            LevelPlay.Init(AppKey);
#endif
        }

        /// <summary>Remove Ads was bought (or toggled by the cheat panel): take the banner away or bring it back.</summary>
        private void OnRemoveAdsChanged()
        {
            if (RemoveAds.Owned)
            {
#if ADS_ON
                if (retry != null) { StopCoroutine(retry); retry = null; }
                DestroyBanner();
#endif
                SafeArea.ReservedTopPixels = 0;
                SetSlotVisible(false);
                return;
            }

            SetSlotVisible(true);
#if ADS_ON
            if (initialized) Reload();
            else StartAds();
#else
            StartAds();
#endif
        }

        private static void SetSlotVisible(bool visible)
        {
            var slot = FindAnyObjectByType<BannerAdSlot>(FindObjectsInactive.Include);
            if (slot != null) slot.gameObject.SetActive(visible);
        }

        private void OnDestroy()
        {
            RemoveAds.Changed -= OnRemoveAdsChanged;
#if ADS_ON
            LevelPlay.OnInitSuccess -= OnInitSuccess;
            LevelPlay.OnInitFailed -= OnInitFailed;
            banner?.DestroyAd();
            banner = null;
#endif
            SafeArea.ReservedTopPixels = 0;
            if (Instance == this) Instance = null;
        }

#if ADS_ON
        private void OnInitSuccess(LevelPlayConfiguration config)
        {
            Debug.Log("[BannerAds] LevelPlay initialized");
            if (Debug.isDebugBuild) LevelPlay.ValidateIntegration(); // Logs adapter status to logcat.
            pxPerDp = PixelsPerDp();
            slot = FindAnyObjectByType<BannerAdSlot>();
            initialized = true;
            if (!RemoveAds.Owned) CreateAndLoadBanner();
        }

        /// <summary>
        /// Makes a new banner and loads it. A failed banner can't be reloaded: the native SDK
        /// ignores a second LoadAd() on it (no request, no callback), so each retry starts fresh.
        /// </summary>
        private void CreateAndLoadBanner()
        {
            DestroyBanner();
            if (RemoveAds.Owned) return;
            if (slot != null) slot.SetHouseAdVisible(true); // No real ad on screen until the new one loads.

            var builder = new LevelPlayBannerAd.Config.Builder();
            if (slot == null)
            {
                builder.SetSize(LevelPlayAdSize.CreateAdaptiveAdSize())
                       .SetPosition(LevelPlayBannerPosition.TopCenter)
                       .SetRespectSafeArea(true);
            }
            else
            {
                slotPx = slot.GetScreenRect();
                LevelPlayAdSize size = SizeFor(slot.Size, slotPx);
                Rect adPx = PlaceInSlot(size, slotPx);
                // Custom positions are the ad's top-left corner, measured from the screen's top-left.
                var topLeftDp = new Vector2(adPx.xMin / pxPerDp, (Screen.height - adPx.yMax) / pxPerDp);
                builder.SetSize(size)
                       .SetPosition(new LevelPlayBannerPosition(topLeftDp))
                       .SetRespectSafeArea(false); // The slot already sits inside the safe area.
            }

            banner = new LevelPlayBannerAd(BannerAdUnitId, builder.Build());
            banner.OnAdLoaded += OnBannerLoaded;
            banner.OnAdLoadFailed += OnBannerLoadFailed;
            awaitingResult = true;
            banner.LoadAd(); // Shows on load and auto-refreshes afterwards.
        }

        private void DestroyBanner()
        {
            if (banner == null) return;
            banner.OnAdLoaded -= OnBannerLoaded;
            banner.OnAdLoadFailed -= OnBannerLoadFailed;
            banner.DestroyAd();
            banner = null;
        }

        private void OnBannerLoadFailed(LevelPlayAdError error)
        {
            // 509 "No fill" = the ad server had no ad for this request (dashboard setup, new app,
            // or simply no demand right now), not a code problem.
            if (!lastLoadFailed)
                Debug.LogWarning($"[BannerAds] Banner load failed: {error}");
            lastLoadFailed = true;

            if (everLoaded) return; // LevelPlay's refresh keeps trying and keeps the old ad shown.
            if (!awaitingResult) return; // Duplicate report of the same failed request.
            awaitingResult = false;
            failedLoads++;
            float delay = Mathf.Min(FirstRetrySeconds * Mathf.Pow(2, failedLoads - 1), MaxRetrySeconds);
            ScheduleRetry(delay);
        }

        private void ScheduleRetry(float delay)
        {
            if (retry != null) StopCoroutine(retry);
            retry = StartCoroutine(RetryLoad(delay));
        }

        private System.Collections.IEnumerator RetryLoad(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            retry = null;
            if (everLoaded || RemoveAds.Owned) yield break;
            Debug.Log($"[BannerAds] Retrying banner load (attempt {failedLoads + 1})");
            CreateAndLoadBanner();
        }

        private void OnApplicationPause(bool paused)
        {
            // Back from the background with no banner yet: try again right away.
            if (!paused && banner != null && !everLoaded && !RemoveAds.Owned) ScheduleRetry(1f);
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"[BannerAds] LevelPlay init failed: {error}");
        }

        private void OnBannerLoaded(LevelPlayAdInfo info)
        {
            if (RemoveAds.Owned)
            {
                DestroyBanner(); // Bought while this ad was loading.
                return;
            }
            if (!everLoaded || lastLoadFailed) Debug.Log("[BannerAds] Banner loaded");
            lastLoadFailed = false;
            everLoaded = true;
            failedLoads = 0;
            if (retry != null) { StopCoroutine(retry); retry = null; }
            if (slot != null) slot.SetHouseAdVisible(false); // The real ad covers the slot now.
            LevelPlayAdSize size = info.AdSize ?? banner?.GetAdSize();
            if (size == null || size.Height <= 0) return;

            if (slot == null)
            {
                SafeArea.ReservedTopPixels = Mathf.Ceil(size.Height * pxPerDp);
                return;
            }
            if (!slot.PushGameDown) return;

            // Keep the game below the ad, but only when the ad sits at the top of the screen.
            Rect ad = PlaceInSlot(size, slotPx);
            if (!IsAtTop(ad)) return;
            float reserve = Screen.safeArea.yMax - ad.yMin;
            if (reserve > 0 && reserve < Screen.height * 0.5f)
                SafeArea.ReservedTopPixels = Mathf.Ceil(reserve);
        }

        private LevelPlayAdSize SizeFor(BannerAdSlot.AdSize kind, Rect px)
        {
            int widthDp = Mathf.Max(1, Mathf.RoundToInt(px.width / pxPerDp));
            int heightDp = Mathf.Max(1, Mathf.RoundToInt(px.height / pxPerDp));
            return kind switch
            {
                BannerAdSlot.AdSize.Banner_320x50 => LevelPlayAdSize.BANNER,
                BannerAdSlot.AdSize.Large_320x90 => LevelPlayAdSize.LARGE,
                BannerAdSlot.AdSize.MediumRectangle_300x250 => LevelPlayAdSize.MEDIUM_RECTANGLE,
                BannerAdSlot.AdSize.ExactSlotSize => LevelPlayAdSize.CreateCustomBannerSize(widthDp, heightDp),
                _ => LevelPlayAdSize.CreateAdaptiveAdSize(widthDp),
            };
        }

        /// <summary>
        /// Where an ad of this size lands, in screen pixels: fixed sizes are centered in the slot,
        /// adaptive and exact sizes start at the slot's top-left.
        /// </summary>
        private Rect PlaceInSlot(LevelPlayAdSize size, Rect px)
        {
            float w = size.Width > 0 ? size.Width * pxPerDp : px.width;
            float h = size.Height > 0 ? size.Height * pxPerDp : px.height;
            bool centered = slot != null
                && slot.Size != BannerAdSlot.AdSize.Adaptive
                && slot.Size != BannerAdSlot.AdSize.ExactSlotSize;
            float x = centered ? px.center.x - w / 2 : px.xMin;
            float top = centered ? px.center.y + h / 2 : px.yMax;
            return new Rect(x, top - h, w, h);
        }

        /// <summary>
        /// A full-width adaptive size reports the screen width in dp/points, which gives the exact
        /// scale. Falls back to the screen DPI if that isn't available.
        /// </summary>
        private static float PixelsPerDp()
        {
            int screenDp = LevelPlayAdSize.CreateAdaptiveAdSize().Width;
            if (screenDp > 0)
            {
                float scale = Screen.width / (float)screenDp;
                if (scale >= 0.75f && scale <= 5f) return scale;
            }
            return Screen.dpi > 0 ? Screen.dpi / 160f : 2f;
        }
#endif

        /// <summary>
        /// Throws away the current banner and requests a brand-new one right now (cheat panel).
        /// The house ad shows until the new ad loads.
        /// </summary>
        public static void ForceReload()
        {
            if (RemoveAds.Owned)
            {
                Debug.Log("[BannerAds] Ads are removed (Remove Ads owned).");
                return;
            }
#if ADS_ON
            if (Instance == null || !Instance.initialized)
            {
                Debug.Log("[BannerAds] Can't reload yet: LevelPlay hasn't finished starting.");
                return;
            }
            Instance.Reload();
#else
            Debug.Log("[BannerAds] Banner reload only works in an Android/iOS build.");
#endif
        }

#if ADS_ON
        private void Reload()
        {
            Debug.Log("[BannerAds] Force reload");
            if (retry != null) { StopCoroutine(retry); retry = null; }
            everLoaded = false;   // Use the game's own retries again until this new banner loads.
            failedLoads = 0;
            lastLoadFailed = false;
            CreateAndLoadBanner();
        }
#endif

        /// <summary>
        /// Opens LevelPlay's Integration Test Suite (development builds only): shows each ad
        /// network's setup status and can load test ads. Called from the cheat panel.
        /// </summary>
        public static void OpenTestSuite()
        {
#if ADS_ON
            if (Debug.isDebugBuild) LevelPlay.LaunchTestSuite();
#else
            Debug.Log("[BannerAds] The LevelPlay Test Suite only runs in an Android/iOS development build.");
#endif
        }

        private static bool IsAtTop(Rect px) =>
            px.yMax >= Screen.safeArea.yMax - Screen.height * TopTolerance;
    }
}
