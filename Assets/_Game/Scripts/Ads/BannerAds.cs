// Real ads need the Google Mobile Ads package (ADMOB comes from the asmdef's versionDefines) and an
// Android or iOS phone build. In the Editor the BannerAdSlot preview stands in for the ad instead.
#if ADMOB && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
#define ADS_ON
#endif

using UnityEngine;
using CucumberClicker.UI;
#if ADS_ON
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace CucumberClicker
{
    /// <summary>
    /// Shows one Google AdMob banner where the scene's <see cref="BannerAdSlot"/> is (size and place
    /// it in the Scene view). Without a slot, it falls back to an adaptive banner at the top.
    /// If the slot asks for it, the game UI is pushed down below the ad once it loads
    /// (<see cref="SafeArea.ReservedTopPixels"/>). Created at runtime, so no scene rebuild is needed.
    /// </summary>
    public class BannerAds : MonoBehaviour
    {
        // ---- Ad unit IDs ----
        // The App ID lives in Assets ▸ Google Mobile Ads ▸ Settings.
        // RELEASE builds use the game's real AdMob banner unit. DEVELOPMENT builds always use
        // Google's public TEST units ("Test Ad" label, no money, safe to click), so testing can
        // never load or click a real ad. iOS has no real unit yet, so it always uses test ads.
#if UNITY_IOS
        private const string RealBannerId = "";
        private const string TestAdaptiveBannerId = "ca-app-pub-3940256099942544/2435281174";
        private const string TestFixedBannerId = "ca-app-pub-3940256099942544/2934735716";
#else
        private const string RealBannerId = "ca-app-pub-7142240279878824/6170581581";
        private const string TestAdaptiveBannerId = "ca-app-pub-3940256099942544/9214589741";
        private const string TestFixedBannerId = "ca-app-pub-3940256099942544/6300978111";
#endif

        /// <summary>
        /// Hashed device IDs that must always get test ads (never click real ads on your own device).
        /// Logcat prints a device's ID as: Use RequestConfiguration.Builder().setTestDeviceIds(...)
        /// </summary>
        private static readonly System.Collections.Generic.List<string> TestDeviceIds =
            new System.Collections.Generic.List<string>
            {
                "D59580BDF0FDE61502B8BC6B180801DA", // Waydroid
            };

        /// <summary>True in development builds and on platforms without a real ad unit.</summary>
        public static bool UsingTestAds => Debug.isDebugBuild || string.IsNullOrEmpty(RealBannerId);

        private static string BannerIdFor(bool adaptive) =>
            !UsingTestAds ? RealBannerId : adaptive ? TestAdaptiveBannerId : TestFixedBannerId;

        /// <summary>
        /// True when the player is in a region (EU/UK…) where Google requires a "Privacy choices"
        /// button so they can change their ad consent later. The Settings panel shows it then.
        /// </summary>
        public static bool PrivacyOptionsRequired
        {
            get
            {
#if ADS_ON
                return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
                return false;
#endif
            }
        }

        public static BannerAds Instance { get; private set; }

#if ADS_ON
        private BannerView banner;
        private BannerAdSlot slot;
        private Rect slotPx;          // Slot in screen pixels, origin bottom-left.
        private float pxPerDp = 1f;   // Ad sizes and positions are in dp (Android) / points (iOS).
        private bool lastLoadFailed;  // Log each run of failures once, not on every refresh.
        private bool everLoaded;      // After the first load, AdMob's own refresh takes over.
        private int failedLoads;      // Consecutive failures before the first load, for back-off.
        private Coroutine retry;
        private bool initialized;
        private bool initStarted;   // Consent flow started.
        private bool sdkStarted;    // MobileAds.Initialize called.
#endif

        // A banner that never loaded is not refreshed by the SDK, so until the first ad loads the
        // game retries itself: 15 s, 30 s, 60 s, then every 2 min.
        private const float FirstRetrySeconds = 15f;
        private const float MaxRetrySeconds = 120f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register() => GameScene.WhenLoaded(CreateInGame);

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
                SetSlotVisible(false); // Bought "Remove Ads": no banner, no house ad, no ad SDK.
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
            // 1) Ask Google's consent tool (UMP) whether this player must answer a consent form
            //    (EU/UK). SDK callbacks can arrive on another thread: OnMainThread hands them to
            //    Update() before they touch the scene.
            ConsentInformation.Update(new ConsentRequestParameters(),
                error => OnMainThread(() => OnConsentInfoUpdated(error)));
            // Consent given in an earlier session counts already, so ads can start in parallel.
            StartSdkIfAllowed();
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
            DestroyBanner();
#endif
            SafeArea.ReservedTopPixels = 0;
            if (Instance == this) Instance = null;
        }

#if ADS_ON
        // Ad SDK callbacks may come from a background thread; Unity objects may only be used on the
        // main thread, so callbacks are queued here and run in Update().
        private static readonly System.Collections.Concurrent.ConcurrentQueue<System.Action> mainThreadQueue =
            new System.Collections.Concurrent.ConcurrentQueue<System.Action>();

        private static void OnMainThread(System.Action action) => mainThreadQueue.Enqueue(action);

        private void Update()
        {
            while (mainThreadQueue.TryDequeue(out System.Action action))
            {
                try { action(); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        private void OnConsentInfoUpdated(FormError error)
        {
            if (this == null) return;
            if (error != null)
            {
                Debug.LogWarning($"[BannerAds] Consent info update failed: {error.Message}");
                StartSdkIfAllowed();
                return;
            }
            // 2) Shows the form only if needed (EU/UK and no answer yet); otherwise returns at once.
            ConsentForm.LoadAndShowConsentFormIfRequired(
                formError => OnMainThread(() =>
                {
                    if (formError != null) Debug.LogWarning($"[BannerAds] Consent form: {formError.Message}");
                    if (this != null) StartSdkIfAllowed();
                }));
        }

        /// <summary>3) Start the ad SDK once, as soon as consent allows requesting ads.</summary>
        private void StartSdkIfAllowed()
        {
            if (sdkStarted || !ConsentInformation.CanRequestAds()) return;
            sdkStarted = true;
            // Our own test devices always get test ads, even in release builds with real IDs.
            MobileAds.SetRequestConfiguration(new RequestConfiguration { TestDeviceIds = TestDeviceIds });
            MobileAds.Initialize(status => OnMainThread(() => OnInitialized(status)));
        }

        private void OnInitialized(InitializationStatus status)
        {
            if (this == null) return;
            if (status == null)
            {
                Debug.LogWarning("[BannerAds] Google Mobile Ads failed to initialize");
                return;
            }
            Debug.Log("[BannerAds] Google Mobile Ads initialized" + (UsingTestAds ? " (TEST ads)" : ""));
            pxPerDp = PixelsPerDp();
            slot = FindAnyObjectByType<BannerAdSlot>();
            initialized = true;
            if (!RemoveAds.Owned) CreateAndLoadBanner();
        }

        /// <summary>Makes a new banner and loads it; each retry starts with a fresh BannerView.</summary>
        private void CreateAndLoadBanner()
        {
            DestroyBanner();
            if (RemoveAds.Owned) return;
            if (slot != null) slot.SetHouseAdVisible(true); // No real ad on screen until the new one loads.

            if (slot == null)
            {
                int widthDp = Mathf.RoundToInt(Screen.safeArea.width / pxPerDp);
                AdSize adaptive = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(widthDp);
                banner = new BannerView(BannerIdFor(adaptive: true), adaptive, AdPosition.Top);
            }
            else
            {
                slotPx = slot.GetScreenRect();
                AdSize size = SizeFor(slot.Size, slotPx);
                Rect adPx = PlaceInSlot(size, slotPx);
                // Custom positions are the ad's top-left corner, in dp from the screen's top-left.
                int x = Mathf.RoundToInt(adPx.xMin / pxPerDp);
                int y = Mathf.RoundToInt((Screen.height - adPx.yMax) / pxPerDp);
                string unitId = BannerIdFor(adaptive: slot.Size == BannerAdSlot.AdSize.Adaptive);
                banner = new BannerView(unitId, size, x, y);
            }

            BannerView view = banner;
            banner.OnBannerAdLoaded += () => OnMainThread(() => OnBannerLoaded(view));
            banner.OnBannerAdLoadFailed += error => OnMainThread(() => OnBannerLoadFailed(view, error));
            banner.LoadAd(new AdRequest()); // Shows on load and refreshes itself afterwards.
        }

        private void DestroyBanner()
        {
            if (banner == null) return;
            banner.Destroy(); // Late callbacks from it are ignored: they no longer match `banner`.
            banner = null;
        }

        private void OnBannerLoadFailed(BannerView from, LoadAdError error)
        {
            if (this == null || from != banner) return; // An old, destroyed banner.
            // Code 3 "No fill" = no ad available for this request right now, not a code problem.
            if (!lastLoadFailed)
                Debug.LogWarning($"[BannerAds] Banner load failed: {error?.GetMessage()} (code {error?.GetCode()})");
            lastLoadFailed = true;

            if (everLoaded) return; // AdMob keeps refreshing and keeps the old ad shown.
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
            if (!paused && initialized && !everLoaded && !RemoveAds.Owned) ScheduleRetry(1f);
        }

        private void OnBannerLoaded(BannerView from)
        {
            if (this == null || from != banner) return; // An old, destroyed banner.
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

            float heightPx = banner.GetHeightInPixels();
            float widthPx = banner.GetWidthInPixels();
            if (heightPx <= 0) return;

            if (slot == null)
            {
                SafeArea.ReservedTopPixels = Mathf.Ceil(heightPx);
                return;
            }
            if (!slot.PushGameDown) return;

            // Keep the game below the ad, but only when the ad sits at the top of the screen.
            Rect ad = PlaceInSlotPx(widthPx, heightPx, slotPx);
            if (!IsAtTop(ad)) return;
            float reserve = Screen.safeArea.yMax - ad.yMin;
            if (reserve > 0 && reserve < Screen.height * 0.5f)
                SafeArea.ReservedTopPixels = Mathf.Ceil(reserve);
        }

        private AdSize SizeFor(BannerAdSlot.AdSize kind, Rect px)
        {
            int widthDp = Mathf.Max(1, Mathf.RoundToInt(px.width / pxPerDp));
            int heightDp = Mathf.Max(1, Mathf.RoundToInt(px.height / pxPerDp));
            return kind switch
            {
                BannerAdSlot.AdSize.Banner_320x50 => AdSize.Banner,
                BannerAdSlot.AdSize.Large_320x90 => new AdSize(320, 100), // AdMob's "large banner"
                BannerAdSlot.AdSize.MediumRectangle_300x250 => AdSize.MediumRectangle,
                BannerAdSlot.AdSize.ExactSlotSize => new AdSize(widthDp, heightDp),
                _ => AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(widthDp),
            };
        }

        /// <summary>
        /// Where an ad of this size lands, in screen pixels: fixed sizes are centered in the slot,
        /// adaptive and exact sizes start at the slot's top-left.
        /// </summary>
        private Rect PlaceInSlot(AdSize size, Rect px)
        {
            float w = size.Width > 0 ? size.Width * pxPerDp : px.width;
            float h = size.Height > 0 ? size.Height * pxPerDp : px.height;
            return PlaceInSlotPx(w, h, px);
        }

        private Rect PlaceInSlotPx(float w, float h, Rect px)
        {
            bool centered = slot != null
                && slot.Size != BannerAdSlot.AdSize.Adaptive
                && slot.Size != BannerAdSlot.AdSize.ExactSlotSize;
            float x = centered ? px.center.x - w / 2 : px.xMin;
            float top = centered ? px.center.y + h / 2 : px.yMax;
            return new Rect(x, top - h, w, h);
        }

        private static float PixelsPerDp()
        {
            float scale = MobileAds.Utils.GetDeviceScale();
            if (scale >= 0.75f && scale <= 5f) return scale;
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
                Debug.Log("[BannerAds] Can't reload yet: Google Mobile Ads hasn't finished starting.");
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
        /// Opens Google's Ad Inspector (shows the ad setup and each ad request). Test devices and
        /// test ad units only. Called from the cheat panel.
        /// </summary>
        public static void OpenAdInspector()
        {
#if ADS_ON
            MobileAds.OpenAdInspector(error =>
            {
                if (error != null) Debug.LogWarning($"[BannerAds] Ad Inspector: {error.GetMessage()}");
            });
#else
            Debug.Log("[BannerAds] The Ad Inspector only runs in an Android/iOS build.");
#endif
        }

        /// <summary>Opens Google's privacy options form (the Settings panel's "Privacy choices" button).</summary>
        public static void ShowPrivacyOptions()
        {
#if ADS_ON
            ConsentForm.ShowPrivacyOptionsForm(error => OnMainThread(() =>
            {
                if (error != null) Debug.LogWarning($"[BannerAds] Privacy options: {error.Message}");
                if (Instance != null) Instance.StartSdkIfAllowed();
            }));
#else
            Debug.Log("[BannerAds] Privacy options only exist in an Android/iOS build.");
#endif
        }

        private static bool IsAtTop(Rect px) =>
            px.yMax >= Screen.safeArea.yMax - Screen.height * TopTolerance;
    }
}
