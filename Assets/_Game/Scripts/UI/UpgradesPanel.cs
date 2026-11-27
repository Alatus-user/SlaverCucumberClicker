using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>Drawer tab listing every shop item, grouped into sections.</summary>
    public class UpgradesPanel : MonoBehaviour
    {
        [Tooltip("Inactive child of the content used as the template.")]
        [SerializeField] private ItemRowView rowTemplate;
        [SerializeField] private TextMeshProUGUI headerTemplate;
        [SerializeField] private Sprite upgradeIcon;
        [SerializeField] private Sprite recipeIcon;

        private class Row
        {
            public ItemRowView view;
            public ShopItem item;
            public Sprite icon;   // The row's normal icon.
            public bool showsLock;
        }

        private class Section
        {
            public GameObject header;
            public readonly List<Row> rows = new List<Row>();
        }

        private readonly List<Section> sections = new List<Section>();

        private GameObject rebirthHeader;
        private ItemRowView rebirthRow;
        private ConfirmDialog dialog;
        private Toast toast;
        private RectTransform rebirthBar, rebirthFill;
        private Image rebirthFillImage;
        private TextMeshProUGUI rebirthPercent;
        private string shownPercent;

        private const float RebirthRowHeight = 190;
        private static readonly Color BarTrack = new Color(0.88f, 0.86f, 0.8f);
        private static readonly Color BarFill = new Color(1f, 0.66f, 0.15f);

        private void Start()
        {
            UpgradeManager upgrades = GameManager.Instance.Upgrades;
            BuildRebirthRow();
            foreach (ShopSection id in Enum.GetValues(typeof(ShopSection)))
            {
                var section = new Section();
                TextMeshProUGUI header = Instantiate(headerTemplate, headerTemplate.transform.parent);
                header.text = Strings.SectionName(id);
                section.header = header.gameObject;

                foreach (ShopItem item in upgrades.Items)
                    if (item.Section == id) section.rows.Add(AddRow(item));
                sections.Add(section);
            }
        }

        private Row AddRow(ShopItem item)
        {
            ItemRowView view = Instantiate(rowTemplate, rowTemplate.transform.parent);
            Sprite icon = item.Recipe != null ? recipeIcon : upgradeIcon;
            view.SetIcon(icon);
            view.Clicked += () =>
            {
                if (GameManager.Instance.Upgrades.TryBuy(item)) Haptics.Light();
                else view.CancelHold();
            };
            return new Row { item = item, view = view, icon = icon };
        }

        // ------------------------------------------------------------------ rebirth (gamerule 3.9)

        /// <summary>First in the list, so it sits above the Tapping section.</summary>
        private void BuildRebirthRow()
        {
            dialog = FindAnyObjectByType<ConfirmDialog>(FindObjectsInactive.Include);
            toast = FindAnyObjectByType<Toast>(FindObjectsInactive.Include);

            TextMeshProUGUI header = Instantiate(headerTemplate, headerTemplate.transform.parent);
            header.text = Strings.RebirthHeader;
            rebirthHeader = header.gameObject;

            rebirthRow = Instantiate(rowTemplate, rowTemplate.transform.parent);
            rebirthRow.SetIcon(upgradeIcon);

            // The templates are inactive, so their copies start hidden too.
            rebirthHeader.SetActive(true);
            rebirthRow.gameObject.SetActive(true);
            BuildRebirthBar();
            rebirthRow.Clicked += OnRebirthClicked;
        }

        /// <summary>
        /// Makes the rebirth row taller and puts a progress bar under the info line. The name and
        /// info labels are pinned to the top so they keep their usual spacing.
        /// </summary>
        private void BuildRebirthBar()
        {
            var row = (RectTransform)rebirthRow.transform;
            var element = row.GetComponent<LayoutElement>();
            if (element == null) element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = RebirthRowHeight;

            // Same left/right insets as the scene's row template (icon on the left, button on the right).
            const float Left = 148, Right = 270;
            PinTop(row.Find("Name") as RectTransform, Left, Right, 14, 75);
            PinTop(row.Find("Info") as RectTransform, Left, Right, 75, 128);

            rebirthBar = NewRect("RebirthBar", row);
            PinTop(rebirthBar, Left, Right, 134, 172);
            rebirthBar.gameObject.AddComponent<Image>().color = BarTrack;

            rebirthFill = NewRect("Fill", rebirthBar);
            rebirthFill.anchorMin = Vector2.zero;
            rebirthFill.anchorMax = new Vector2(0, 1);
            rebirthFill.offsetMin = rebirthFill.offsetMax = Vector2.zero;
            rebirthFillImage = rebirthFill.gameObject.AddComponent<Image>();
            rebirthFillImage.color = BarFill;

            RectTransform labelRect = NewRect("Percent", rebirthBar);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            rebirthPercent = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            rebirthPercent.fontSize = 26;
            rebirthPercent.fontStyle = FontStyles.Bold;
            rebirthPercent.alignment = TextAlignmentOptions.Center;
            rebirthPercent.color = new Color(0.17f, 0.25f, 0.12f);

            foreach (Graphic graphic in rebirthBar.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Spans the row between the insets, from <paramref name="top"/> to <paramref name="bottom"/> px below its top edge.</summary>
        private static void PinTop(RectTransform rect, float left, float right, float top, float bottom)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, -bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private void RefreshRebirthBar(RebirthManager rebirth)
        {
            bool show = !rebirth.IsMaxed;
            if (rebirthBar.gameObject.activeSelf != show) rebirthBar.gameObject.SetActive(show);
            if (!show) return;

            float progress = (float)rebirth.Progress;
            rebirthFill.anchorMax = new Vector2(progress, 1);
            rebirthFillImage.color = rebirth.CanRebirth ? UIStyle.Affordable : BarFill;

            string percent = rebirth.CanRebirth ? Strings.RebirthReady : Strings.RebirthPercent(Mathf.FloorToInt(progress * 100));
            if (percent != shownPercent) rebirthPercent.text = shownPercent = percent;
        }

        private void RefreshRebirthRow()
        {
            // Always shown, with progress toward the requirement, so players know rebirth exists.
            RebirthManager rebirth = GameManager.Instance.Rebirth;

            RebirthPassive? next = rebirth.NextPassive;
            string nextText = next.HasValue
                ? Strings.NextPassive(Strings.PassiveName(next.Value), next.Value.Level())
                : Strings.AllPassivesUnlocked;
            rebirthRow.Show(Strings.RebirthName(rebirth.Level),
                Strings.RebirthInfo(NumberFormatter.FormatMultiplier(rebirth.ProductionMultiplier), nextText), UIStyle.Highlight);

            RefreshRebirthBar(rebirth);
            if (rebirth.IsMaxed) rebirthRow.ShowMaxed(Strings.Maxed);
            else if (rebirth.CanRebirth) rebirthRow.ShowPrice(Strings.RebirthButton, true);
            else rebirthRow.ShowPrice(Strings.RebirthProgress(NumberFormatter.Format(rebirth.RunCoins),
                NumberFormatter.Format(rebirth.Requirement)), false);
        }

        private void OnRebirthClicked()
        {
            rebirthRow.CancelHold(); // A long press must never rebirth twice.
            RebirthManager rebirth = GameManager.Instance.Rebirth;
            if (rebirth.IsMaxed) return;

            if (!rebirth.CanRebirth)
            {
                if (toast != null)
                    toast.Show(Strings.RebirthNeedMore(NumberFormatter.Format(rebirth.Requirement - rebirth.RunCoins)));
                return;
            }

            int nextLevel = rebirth.Level + 1;
            RebirthPassive? passive = RebirthManager.PassiveAt(nextLevel);
            string message = Strings.RebirthConfirm(nextLevel,
                NumberFormatter.FormatMultiplier(rebirth.NextProductionMultiplier),
                NumberFormatter.Format(rebirth.StartingCoins(nextLevel)),
                passive.HasValue ? Strings.RebirthConfirmPassive(Strings.PassiveName(passive.Value)) : "");

            if (dialog == null) DoRebirth();
            else dialog.Show(message, Strings.RebirthButton, Strings.Cancel, DoRebirth);
        }

        private void DoRebirth()
        {
            RebirthManager rebirth = GameManager.Instance.Rebirth;
            if (!rebirth.TryRebirth()) return;
            Haptics.Light();
            if (toast == null) return;

            toast.Show(Strings.RebirthDone(rebirth.Level, NumberFormatter.FormatMultiplier(rebirth.ProductionMultiplier)));
            RebirthPassive? passive = RebirthManager.PassiveAt(rebirth.Level);
            if (passive.HasValue)
                toast.Show(Strings.PassiveUnlocked(Strings.PassiveName(passive.Value), Strings.PassiveEffect(passive.Value))
                           + (passive.Value.IsActiveInGame() ? "" : Strings.PassiveComingSoon));
        }

        private void Update()
        {
            RefreshRebirthRow();
            foreach (Section section in sections)
            {
                bool anyVisible = false;
                foreach (Row row in section.rows) anyVisible |= Refresh(row);
                if (section.header.activeSelf != anyVisible) section.header.SetActive(anyVisible);
            }
        }

        /// <summary>Returns whether the row is showing.</summary>
        private static bool Refresh(Row row)
        {
            UpgradeManager upgrades = GameManager.Instance.Upgrades;
            ShopItem item = row.item;
            ShopVisibility visibility = upgrades.Visibility(item);

            // Workers are always listed: before their unlock they show a padlock and the goal.
            bool locked = IsAlwaysShown(item) && (visibility == ShopVisibility.Hidden || visibility == ShopVisibility.Teaser);
            SetLockIcon(row, locked);
            if (locked)
            {
                if (!row.view.gameObject.activeSelf) row.view.gameObject.SetActive(true);
                row.view.Show(item.DisplayName, Strings.LockedInfo(NumberFormatter.Format(item.Condition.amount),
                    NumberFormatter.Format(GameManager.Instance.State.stats.lifetimeCoins)), UIStyle.Unaffordable);
                row.view.HideButton();
                return true;
            }

            // An owned recipe is replaced by its own upgrade rows.
            bool visible = visibility != ShopVisibility.Hidden &&
                           !(item.Kind == ShopItemKind.RecipeUnlock && visibility == ShopVisibility.Maxed);
            if (row.view.gameObject.activeSelf != visible) row.view.gameObject.SetActive(visible);
            if (!visible) return false;

            if (visibility == ShopVisibility.Teaser)
            {
                row.view.Show(Strings.TeaserName, Strings.TeaserInfo, UIStyle.Silhouette);
                row.view.HideButton();
                return true;
            }

            Color tint = item.Recipe != null ? item.Recipe.jarTint
                : item.Producer != null ? item.Producer.tint
                : UIStyle.Affordable;
            row.view.Show(item.DisplayName, Info(item), tint);
            if (visibility == ShopVisibility.Maxed) row.view.ShowMaxed(Strings.Maxed);
            else row.view.ShowPrice(NumberFormatter.Format(item.Cost), upgrades.CanAfford(item));
            return true;
        }

        /// <summary>Workers are always listed, so players can see what's ahead.</summary>
        private static bool IsAlwaysShown(ShopItem item) => item.Kind == ShopItemKind.Producer;

        private static void SetLockIcon(Row row, bool locked)
        {
            if (row.showsLock == locked) return;
            row.showsLock = locked;
            row.view.SetIcon(locked ? UISprites.Lock() : row.icon);
        }

        private static string Info(ShopItem item)
        {
            GameManager game = GameManager.Instance;
            switch (item.Kind)
            {
                case ShopItemKind.RecipeUnlock:
                    return Strings.RecipeInfo(NumberFormatter.Format(game.Market.PickleSellValue(game.Pickling.ValuePerPickle(item.Recipe))),
                        NumberFormatter.FormatDuration(game.Pickling.DurationSeconds(item.Recipe)));
                case ShopItemKind.RecipeQuality:
                    return LevelInfo(item, Strings.QualityEffect(item.Recipe.displayName, Percent(game.Config.qualityPerLevel)));
                case ShopItemKind.RecipeSpeed:
                    return LevelInfo(item, Strings.SpeedEffect(item.Recipe.displayName, Percent(game.Config.speedPerLevel)));
                case ShopItemKind.Producer:
                {
                    int index = game.Producers.IndexOf(item);
                    return Strings.ProducerInfo(item.Level.ToString(),
                        NumberFormatter.FormatRate(game.Producers.RateEach(index)),
                        NumberFormatter.FormatRate(game.Producers.RateOf(index)));
                }
                default:
                    return LevelInfo(item, item.Upgrade.description);
            }
        }

        private static string LevelInfo(ShopItem item, string effect) =>
            Strings.ShopLevelInfo(item.Level.ToString(), item.MaxLevel.ToString(), effect);

        private static string Percent(double fraction) => Mathf.RoundToInt((float)(fraction * 100)).ToString();
    }
}
