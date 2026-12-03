using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>
    /// Popup opened by the cart button. Built at runtime on first use, like the settings popup.
    /// Sells "Remove Ads" through <see cref="Purchases"/>; add more products in <see cref="Build"/>.
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        private static readonly Color Cream = new Color(1f, 0.97f, 0.9f);
        private static readonly Color Ink = new Color(0.17f, 0.25f, 0.12f);
        private static readonly Color LockGray = new Color(0.55f, 0.55f, 0.55f); // padlock on locked skins

        public static ShopPanel Instance { get; private set; }

        private GameObject panel;
        private Button removeAdsButton;
        private TextMeshProUGUI removeAdsLabel;
        private TextMeshProUGUI status;
        private readonly System.Collections.Generic.List<SkinTile> skinTiles = new System.Collections.Generic.List<SkinTile>();

        /// <summary>One square in the Skins row. skin == null is the Classic (coin-based) pickle.</summary>
        private class SkinTile
        {
            public RareSkin skin;
            public Button button;
            public Image background, icon, lockIcon;
            public TextMeshProUGUI name, info;
        }

        public bool IsOpen => panel != null && panel.activeSelf;

        public static ShopPanel GetOrCreate()
        {
            if (Instance != null) return Instance;

            var go = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900; // Same layer as the settings popup, below the cheat panel.

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Instance = go.AddComponent<ShopPanel>();
            Instance.Build();
            return Instance;
        }

        private void OnDestroy()
        {
            Purchases.Changed -= Refresh;
            RemoveAds.Changed -= Refresh;
            Purchases.Message -= ShowMessage;
            if (GameManager.Instance != null) GameManager.Instance.Wardrobe.Changed -= Refresh;
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            status.text = "";
            Refresh();
            panel.SetActive(true);
        }

        public void Close()
        {
            testConfirm.SetActive(false);
            panel.SetActive(false);
        }

        private void Build()
        {
            RectTransform root = Stretch(Node("SafeRoot", transform));
            root.gameObject.AddComponent<SafeArea>();

            RectTransform dim = Stretch(Node("Panel", root));
            var dimButton = dim.gameObject.AddComponent<Button>(); // Tap outside the card to close.
            dimButton.targetGraphic = Image(dim, new Color(0, 0, 0, 0.6f));
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);
            panel = dim.gameObject;

            RectTransform card = Node("Card", dim);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(820, 1420);
            Image(card, Cream); // Blocks taps so they don't reach the dim button.

            TextMeshProUGUI title = Label(card, Strings.ShopTitle, 60);
            title.fontStyle = FontStyles.Bold;
            title.color = Ink;
            Dock(title.rectTransform, 1, -140, -30);

            BuildRemoveAdsRow(card);

            RectTransform restore = MakeButton(card, "RestoreButton", Strings.RestorePurchases, 40,
                UIStyle.Affordable, () => Purchases.Instance?.Restore(), out _);
            Dock(restore, 1, -560, -450);

            BuildSkins(card);

            status = Label(card, "", 36);
            status.color = Ink;
            status.fontStyle = FontStyles.Italic;
            Dock(status.rectTransform, 1, -1170, -1050);

            RectTransform close = MakeButton(card, "CloseButton", Strings.Close, 44, UIStyle.Unaffordable, Close, out _);
            Dock(close, 0, 40, 170);

            BuildTestConfirm(card);
            Purchases.Changed += Refresh;
            RemoveAds.Changed += Refresh;
            Purchases.Message += ShowMessage;
            if (GameManager.Instance != null) GameManager.Instance.Wardrobe.Changed += Refresh;
            panel.SetActive(false);
        }

        /// <summary>"Skins" heading, a hint, and a row of tiles: Classic, then every rare skin.</summary>
        private void BuildSkins(RectTransform card)
        {
            TextMeshProUGUI heading = Label(card, Strings.SkinsTitle, 48);
            heading.color = Ink;
            heading.fontStyle = FontStyles.Bold;
            Dock(heading.rectTransform, 1, -660, -590);

            TextMeshProUGUI hint = Label(card, Strings.SkinsHint, 28);
            hint.color = new Color(0.4f, 0.42f, 0.36f);
            Dock(hint.rectTransform, 1, -720, -660);

            RectTransform row = Node("SkinRow", card);
            Dock(row, 1, -1040, -740);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;

            GameManager game = GameManager.Instance;
            skinTiles.Add(BuildSkinTile(row, null));
            if (game != null)
                foreach (RareSkin skin in game.Wardrobe.All)
                    if (skin != null && skin.sprite != null) skinTiles.Add(BuildSkinTile(row, skin));
        }

        private SkinTile BuildSkinTile(RectTransform row, RareSkin skin)
        {
            var tile = new SkinTile { skin = skin };
            RectTransform rect = Node(skin == null ? "Skin_Classic" : "Skin_" + skin.id, row);
            tile.background = Image(rect, Color.white);
            tile.button = rect.gameObject.AddComponent<Button>();
            tile.button.targetGraphic = tile.background;
            tile.button.transition = Selectable.Transition.None;
            tile.button.onClick.AddListener(() => GameManager.Instance?.Wardrobe.Wear(skin));

            RectTransform iconRect = Node("Icon", rect);
            iconRect.anchorMin = new Vector2(0, 0.3f);
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(10, 0);
            iconRect.offsetMax = new Vector2(-10, -10);
            tile.icon = Image(iconRect, Color.white);
            tile.icon.preserveAspect = true;
            tile.icon.raycastTarget = false;

            // Locked: the icon turns into a black silhouette with a padlock on top.
            RectTransform lockRect = Node("Lock", iconRect);
            lockRect.anchorMin = lockRect.anchorMax = lockRect.pivot = new Vector2(0.5f, 0.5f);
            lockRect.sizeDelta = new Vector2(80, 80);
            tile.lockIcon = Image(lockRect, LockGray);
            tile.lockIcon.sprite = UISprites.Lock();
            tile.lockIcon.raycastTarget = false;

            tile.name = Label(rect, "", 28);
            tile.name.fontStyle = FontStyles.Bold;
            tile.name.color = Ink;
            tile.name.enableAutoSizing = true;
            tile.name.fontSizeMin = 16;
            tile.name.fontSizeMax = 28;
            SetBand(tile.name.rectTransform, 0.15f, 0.3f);

            tile.info = Label(rect, "", 24);
            tile.info.color = new Color(0.4f, 0.42f, 0.36f);
            SetBand(tile.info.rectTransform, 0, 0.15f);
            return tile;
        }

        private static void SetBand(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0, bottom);
            rect.anchorMax = new Vector2(1, top);
            rect.offsetMin = new Vector2(6, 0);
            rect.offsetMax = new Vector2(-6, 0);
        }

        private void RefreshSkins()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            Wardrobe wardrobe = game.Wardrobe;
            foreach (SkinTile tile in skinTiles)
            {
                bool classic = tile.skin == null;
                bool owned = classic || wardrobe.Has(tile.skin);
                bool worn = classic ? wardrobe.Worn == null : wardrobe.IsWorn(tile.skin);

                tile.icon.sprite = classic ? Skins.PickleIcon(game.Config, Skins.CurrentPickleIndex(game)) : Skins.Icon(tile.skin);
                tile.icon.enabled = tile.icon.sprite != null;
                tile.icon.color = owned ? Color.white : Color.black;
                tile.lockIcon.gameObject.SetActive(!owned);
                tile.button.interactable = owned && !worn;
                tile.background.color = worn ? new Color(0.78f, 0.92f, 0.62f) : Color.white;
                tile.name.text = classic ? Strings.ClassicSkin : owned ? tile.skin.displayName : Strings.LockedSkin;
                tile.info.text = worn ? Strings.Wearing : owned ? "" : Strings.SkinChance(tile.skin.oneIn);
            }
        }

        /// <summary>White row: name and description on the left, price button on the right.</summary>
        private void BuildRemoveAdsRow(RectTransform card)
        {
            RectTransform row = Node("RemoveAdsRow", card);
            Dock(row, 1, -400, -180);
            Image(row, Color.white);

            TextMeshProUGUI name = Label(row, Strings.RemoveAdsTitle, 48);
            name.color = Ink;
            name.fontStyle = FontStyles.Bold;
            name.alignment = TextAlignmentOptions.BottomLeft;
            name.rectTransform.offsetMin = new Vector2(30, 110);
            name.rectTransform.offsetMax = new Vector2(-320, -20);

            TextMeshProUGUI info = Label(row, Strings.RemoveAdsDescription, 32);
            info.color = new Color(0.4f, 0.42f, 0.36f);
            info.alignment = TextAlignmentOptions.TopLeft;
            info.rectTransform.offsetMin = new Vector2(30, 20);
            info.rectTransform.offsetMax = new Vector2(-320, -120);

            RectTransform buy = MakeButton(row, "BuyButton", Strings.Buy, 42, UIStyle.Highlight,
                BuyRemoveAds, out removeAdsLabel);
            buy.anchorMin = buy.anchorMax = buy.pivot = new Vector2(1, 0.5f);
            buy.anchoredPosition = new Vector2(-25, 0);
            buy.sizeDelta = new Vector2(270, 130);
            removeAdsButton = buy.GetComponent<Button>();
        }

        private void BuyRemoveAds()
        {
            // The fake store has no popup of its own (see FakeStoreSetup), so ask first.
            Purchases purchases = Purchases.Instance;
            if (purchases != null && purchases.Ready && purchases.UsingFakeStore)
            {
                testConfirm.SetActive(true);
                return;
            }
            purchases?.BuyRemoveAds();
        }

        private GameObject testConfirm;

        /// <summary>Stand-in for the store's purchase sheet while using the fake store (Editor and development builds).</summary>
        private void BuildTestConfirm(RectTransform card)
        {
            RectTransform cover = Node("TestPurchase", card);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = cover.offsetMax = Vector2.zero;
            Image(cover, new Color(0.95f, 0.93f, 0.86f)); // Blocks the shop underneath.

            TextMeshProUGUI question = Label(cover, "TEST PURCHASE (fake store)\n\nBuy \"Remove Ads\"?\nNo real money is charged.", 44);
            question.color = Ink;
            Dock(question.rectTransform, 1, -520, -60);

            RectTransform buy = MakeButton(cover, "TestBuy", Strings.Buy, 44, UIStyle.Highlight, () =>
            {
                testConfirm.SetActive(false);
                Purchases.Instance?.BuyRemoveAds();
            }, out _);
            Dock(buy, 0, 210, 340);

            RectTransform cancel = MakeButton(cover, "TestCancel", Strings.Cancel, 44, UIStyle.Unaffordable,
                () => testConfirm.SetActive(false), out _);
            Dock(cancel, 0, 40, 170);

            testConfirm = cover.gameObject;
            testConfirm.SetActive(false);
        }

        private void Refresh()
        {
            RefreshSkins();
            if (removeAdsButton == null) return;
            bool owned = RemoveAds.Owned;
            string price = Purchases.Instance != null ? Purchases.Instance.RemoveAdsPrice : null;
            removeAdsLabel.text = owned ? Strings.Owned : string.IsNullOrEmpty(price) ? Strings.Buy : price;
            removeAdsButton.interactable = !owned;
            removeAdsButton.targetGraphic.color = owned ? UIStyle.Unaffordable : UIStyle.Highlight;
        }

        /// <summary>Store messages show inside the card while it's open, as a toast otherwise.</summary>
        private void ShowMessage(string message)
        {
            if (IsOpen)
            {
                status.text = message;
                return;
            }
            var toast = FindAnyObjectByType<Toast>();
            if (toast != null) toast.Show(message);
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Pins a rect across the card's width, between two offsets from an edge (1 = top, 0 = bottom).</summary>
        private static void Dock(RectTransform rect, float edge, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.offsetMin = new Vector2(50, bottom);
            rect.offsetMax = new Vector2(-50, top);
        }

        private static Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static RectTransform MakeButton(RectTransform parent, string name, string text, float size,
            Color color, System.Action onClick, out TextMeshProUGUI label)
        {
            RectTransform rect = Node(name, parent);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Image(rect, color);
            button.onClick.AddListener(() => onClick());
            label = Label(rect, text, size);
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
            return rect;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string text, float size)
        {
            RectTransform rect = Stretch(Node("Label", parent));
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
    }
}
