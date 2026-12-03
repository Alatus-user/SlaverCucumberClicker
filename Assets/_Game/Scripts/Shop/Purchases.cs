// Needs com.unity.purchasing 5.x (UNITY_PURCHASING_PKG comes from the asmdef's versionDefines).
// In the Editor, Unity IAP uses its fake store, so purchases can be tested in Play mode.
using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_PURCHASING_PKG
using Unity.Services.Core;
using UnityEngine.Purchasing;
#endif

namespace CucumberClicker
{
    /// <summary>
    /// In-app purchases. Connects to Google Play / App Store, loads the products and grants
    /// what the player owns. Created at runtime, so no scene rebuild is needed.
    /// </summary>
    public class Purchases : MonoBehaviour
    {
        /// <summary>Must match the product ID in Google Play Console / App Store Connect.</summary>
        public const string RemoveAdsId = "remove_ads";

        public static Purchases Instance { get; private set; }

        /// <summary>Products loaded, price known, or ownership changed: refresh the shop.</summary>
        public static event Action Changed;

        /// <summary>Short message for the player (purchase failed, restored...).</summary>
        public static event Action<string> Message;

        /// <summary>True once products are loaded and Buy can be used.</summary>
        public bool Ready { get; private set; }

        /// <summary>Localized price from the store, e.g. "฿35.00". Null until loaded.</summary>
        public string RemoveAdsPrice { get; private set; }

        /// <summary>True when this instance talks to Unity's fake store (no real money).</summary>
        public bool UsingFakeStore { get; private set; }

        private const string FakeStoreName = "fake"; // UnityEngine.Purchasing.FakeAppStore.Name (internal).
        private const string UseFakeStoreKey = "iap_use_fake_store";

        /// <summary>
        /// Use the fake store instead of Google Play / App Store? Always in the Editor; in
        /// development builds it's on by default (Waydroid has no Play Store) and can be switched
        /// in the cheat panel. Release builds always use the real store.
        /// </summary>
        public static bool UseFakeStore
        {
            get => Application.isEditor || (Debug.isDebugBuild && PlayerPrefs.GetInt(UseFakeStoreKey, 1) == 1);
            set
            {
                PlayerPrefs.SetInt(UseFakeStoreKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Throws the store connection away and starts a new one (after switching stores).</summary>
        public static void Restart()
        {
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
            CreateInGame();
            Changed?.Invoke();
        }

#if UNITY_PURCHASING_PKG
        private StoreController store;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register() => GameScene.WhenLoaded(CreateInGame);

        private static void CreateInGame()
        {
            if (GameManager.Instance == null || Instance != null) return;
            Instance = new GameObject(nameof(Purchases)).AddComponent<Purchases>();
            DontDestroyOnLoad(Instance.gameObject);
        }

        private void OnDestroy()
        {
#if UNITY_PURCHASING_PKG
            if (store != null)
            {
                store.OnProductsFetched -= OnProductsFetched;
                store.OnProductsFetchFailed -= OnProductsFetchFailed;
                store.OnPurchasesFetched -= OnPurchasesFetched;
                store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
                store.OnPurchasePending -= OnPurchasePending;
                store.OnPurchaseFailed -= OnPurchaseFailed;
                store.OnPurchaseDeferred -= OnPurchaseDeferred;
                store.OnStoreDisconnected -= OnStoreDisconnected;
            }
#endif
            if (Instance == this) Instance = null;
        }

#if UNITY_PURCHASING_PKG
        private async void Start()
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                    await UnityServices.InitializeAsync();
            }
            catch (Exception e)
            {
                // IAP still works without Unity Services (no network, no project link).
                Debug.LogWarning($"[Purchases] Unity Services init failed: {e.Message}");
            }

            if (this == null) return; // Destroyed (store switched) while Unity Services started.

            // The Editor's default store already is the fake one.
            UsingFakeStore = UseFakeStore;
            store = UsingFakeStore && !Application.isEditor
                ? UnityIAPServices.StoreController(FakeStoreName)
                : UnityIAPServices.StoreController();
            Debug.Log($"[Purchases] Using {(UsingFakeStore ? "the FAKE store (test purchases)" : "the real store")}");

            store.OnProductsFetched += OnProductsFetched;
            store.OnProductsFetchFailed += OnProductsFetchFailed;
            store.OnPurchasesFetched += OnPurchasesFetched;
            store.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
            store.OnPurchasePending += OnPurchasePending;
            store.OnPurchaseFailed += OnPurchaseFailed;
            store.OnPurchaseDeferred += OnPurchaseDeferred;
            store.OnStoreDisconnected += OnStoreDisconnected;

            try
            {
                await store.Connect();
                if (this == null) return;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Purchases] Store connect failed: {e.Message}");
                return;
            }

            store.FetchProducts(new List<ProductDefinition>
            {
                new ProductDefinition(RemoveAdsId, ProductType.NonConsumable),
            });
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription f) =>
            Debug.LogWarning($"[Purchases] Fetch purchases failed: {f.failureReason} {f.message}");

        private void OnPurchaseDeferred(DeferredOrder order) => Message?.Invoke(Strings.PurchaseDeferred);

        private void OnStoreDisconnected(StoreConnectionFailureDescription d) =>
            Debug.LogWarning($"[Purchases] Store disconnected: {d.message}");

        private void OnProductsFetched(List<Product> products)
        {
            foreach (Product product in products)
                if (product.definition.id == RemoveAdsId)
                    RemoveAdsPrice = product.metadata.localizedPriceString;

            Ready = true;
            Changed?.Invoke();
            store.FetchPurchases(); // Grants what the player already owns (reinstall, new phone).
        }

        private void OnProductsFetchFailed(ProductFetchFailed failed)
        {
            Debug.LogWarning($"[Purchases] Products failed to load: {failed.FailureReason}");
        }

        private void OnPurchasesFetched(Orders orders)
        {
            // Unfinished orders are routed to OnPurchasePending by Unity IAP itself.
            foreach (ConfirmedOrder order in orders.ConfirmedOrders) Grant(order);
        }

        private void OnPurchasePending(PendingOrder order)
        {
            Grant(order);
            store.ConfirmPurchase(order); // Tells the store the item was delivered.
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            Debug.LogWarning($"[Purchases] Purchase failed: {order.FailureReason} {order.Details}");
            switch (order.FailureReason)
            {
                case PurchaseFailureReason.UserCancelled:
                    return;
                case PurchaseFailureReason.DuplicateTransaction:
                    store.FetchPurchases(); // Already owned: pick it up from the store.
                    return;
                default:
                    Message?.Invoke(Strings.PurchaseFailed);
                    return;
            }
        }

        private void Grant(Order order)
        {
            foreach (CartItem item in order.CartOrdered.Items())
            {
                if (item.Product?.definition?.id != RemoveAdsId) continue;
                if (!RemoveAds.Owned) Message?.Invoke(Strings.AdsRemoved);
                RemoveAds.Set(true);
                Changed?.Invoke();
            }
        }
#endif

        /// <summary>Starts the store's purchase flow for Remove Ads.</summary>
        public void BuyRemoveAds()
        {
#if UNITY_PURCHASING_PKG
            if (!Ready || store == null)
            {
                Message?.Invoke(Strings.StoreUnavailable);
                return;
            }
            store.PurchaseProduct(RemoveAdsId);
#else
            Message?.Invoke(Strings.StoreUnavailable);
#endif
        }

        /// <summary>Asks the store for past purchases again (Restore Purchases button).</summary>
        public void Restore()
        {
#if UNITY_PURCHASING_PKG
            if (!Ready || store == null)
            {
                Message?.Invoke(Strings.StoreUnavailable);
                return;
            }
            store.RestoreTransactions((ok, error) =>
            {
                if (!ok) Debug.LogWarning($"[Purchases] Restore failed: {error}");
                store.FetchPurchases();
                Message?.Invoke(ok ? Strings.PurchasesRestored : Strings.RestoreFailed);
            });
#else
            Message?.Invoke(Strings.StoreUnavailable);
#endif
        }
    }
}
