using System;
using System.Collections.Generic;
using System.Text;
using RyanAssets.Characters.Shared;
using RyanAssets.Client.ClientUI.Command;
using RyanAssets.Core;
using RyanAssets.Retention.Client;
using RyanAssets.Shop.Client;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// Binds live match state to the authored War Valley HUD prefab.
    /// <para>
    /// Every label, panel, and the selection rectangle itself are authored in the prefab and wired in
    /// the Inspector; this component only writes text and toggles what the prefab already contains.
    /// The building panel and the build/research menu are the shared command UI from RyanAssets,
    /// nested into the prefab: this HUD hands them to <see cref="WV_StructureInspector"/>, which fills
    /// them from War Valley's rules.
    /// </para>
    /// </summary>
    public sealed class WV_HUD : MonoBehaviour {
        [Header("Economy")]
        [SerializeField] TextMeshProUGUI fundsLabel;
        [SerializeField] TextMeshProUGUI incomeLabel;
        [Tooltip("One line summarising the commander's research in progress.")]
        [SerializeField] TextMeshProUGUI researchLabel;
        [Tooltip("How much of each per-player limit the commander is using, one count beside each " +
                 "limit's icon, in WV_ForceCategory order: soldiers, vehicles, aircraft, buildings.")]
        [SerializeField] TextMeshProUGUI[] forceCounts = Array.Empty<TextMeshProUGUI>();
        [SerializeField] Color forceFullColor = new(1f, 0.72f, 0.35f, 1f);
        [Tooltip("Opens the donation panel.")]
        [SerializeField] Button donateButton;
        [Tooltip("The shared funds transfer panel, used to donate to allies.")]
        [SerializeField] FundsTransferPanel donatePanel;
        [Tooltip("Opens the research menu, whether or not a research station is selected.")]
        [SerializeField] Button researchButton;

        [Header("Selection")]
        [SerializeField] RectTransform selectionBox;
        [SerializeField] TextMeshProUGUI selectionLabel;
        [Tooltip("Combined health of the selection, as a filled bar.")]
        [SerializeField] Image selectionHealthFill;
        [SerializeField] GameObject selectionPanel;
        [SerializeField] WV_RangeIndicator troopRangeIndicator;
        [Tooltip("Sells the selected units and troops. Lives on the selection panel, so it is there " +
                 "exactly when something to sell is selected. Asks for a second click before it sells.")]
        [SerializeField] Button sellButton;
        [SerializeField] TextMeshProUGUI sellLabel;
        [SerializeField] Color sellTint = new(0.66f, 0.2f, 0.18f, 1f);
        [SerializeField] Color sellConfirmTint = new(0.9f, 0.35f, 0.1f, 1f);

        [Header("Structures")]
        [Tooltip("Details, queue, and actions for the selected building.")]
        [SerializeField] SelectionInfoPanel structurePanel;
        [Tooltip("The build and research menu opened by selecting a building.")]
        [SerializeField] CommandOptionGrid optionMenu;
        [Tooltip("Icons for foot soldiers, which have no prefab of their own to carry one.")]
        [SerializeField] WV_TroopIcon[] troopIcons = Array.Empty<WV_TroopIcon>();
        [Tooltip("Gap kept between the building panel and the build menu stacked above it.")]
        [SerializeField, Min(0f)] float dockSpacing = 12f;

        [Header("Commands")]
        [Tooltip("The command card: order and selection buttons. Stays open so every order is " +
                 "reachable without a shortcut.")]
        [SerializeField] GameObject commandPanel;
        [SerializeField] WV_CommandMenu commandMenu;

        [Header("Hints")]
        [SerializeField] TextMeshProUGUI hintLabel;
        [Tooltip("The pill around the hint; hidden while there is no hint.")]
        [SerializeField] GameObject hintPanel;
        [Tooltip("Seconds a hint stays up before the line clears, so a stale message never lingers.")]
        [SerializeField, Min(0.5f)] float hintSeconds = 3.5f;

        /// <summary>When the current hint clears (unscaled time); 0 while the line is empty or resting.</summary>
        float hintClearsAt;

        [Header("Battlefield")]
        [Tooltip("Small health bars over soldiers, drawn under every panel.")]
        [SerializeField] WV_HealthBarLayer healthBars;
        [Tooltip("Wave banner, approach arrows, and the flag alarm.")]
        [SerializeField] WV_WaveDrama waveDrama;

        [Header("Campaign")]
        [Tooltip("The shop window (B), with the commander's abilities, standing orders and paint.")]
        [SerializeField] ShopPanel shopPanel;
        [Tooltip("The keys (Q, E) of the abilities equipped in the shop.")]
        [SerializeField] WV_AbilityBar abilityBar;

        [Tooltip("The hand of doctrine cards dealt between waves.")]
        [SerializeField] WV_DoctrineOfferPanel doctrinePanel;
        [Tooltip("The round's tier, the commander's stars and next goal, and their doctrines.")]
        [SerializeField] WV_CampaignCard campaignCard;
        [Tooltip("The shared retention HUD: level chip, daily challenges, toasts and the round summary.")]
        [SerializeField] RetentionHud retentionHud;
        [Tooltip("The retention HUD's round summary card, which shares the left edge with the campaign card.")]
        [SerializeField] RetentionSummaryCard retentionSummary;
        [Tooltip("War Valley's tier choice, drawn over the shared vote.")]
        [SerializeField] WV_TierChoicePanel tierChoice;
        [Tooltip("Stars and tier unlocks, revealed beside the round summary.")]
        [SerializeField] WV_CampaignReveal campaignReveal;
        [Tooltip("Gap kept between the campaign card and an approach arrow pinned to the left edge.")]
        [SerializeField, Min(0f)] float arrowCardClearance = 24f;

        readonly StringBuilder builder = new();
        readonly Dictionary<string, int> troopCounts = new();
        readonly Dictionary<WV_UnitKind, int> unitCounts = new();

        RectTransform structureRect;
        RectTransform optionRect;
        float optionRestingY;
        bool summaryWasVisible;

        /// <summary>The round summary card closed (Continue, its close button, or it timed out).</summary>
        public event Action SummaryClosed;

        public WV_CommandMenu CommandMenu => commandMenu;
        public WV_RangeIndicator TroopRangeIndicator => troopRangeIndicator;
        public SelectionInfoPanel StructurePanel => structurePanel;
        public CommandOptionGrid OptionMenu => optionMenu;
        public FundsTransferPanel DonatePanel => donatePanel;
        public WV_HealthBarLayer HealthBars => healthBars;
        public WV_WaveDrama WaveDrama => waveDrama;
        public WV_DoctrineOfferPanel DoctrinePanel => doctrinePanel;
        public ShopPanel ShopPanel => shopPanel;
        public WV_AbilityBar AbilityBar => abilityBar;
        public WV_CampaignCard CampaignCard => campaignCard;
        public RetentionHud RetentionHud => retentionHud;

        /// <summary>True from the round's first wave until its result: the field needs the room then.</summary>
        public bool BattleUnderway { get; set; }
        public WV_TierChoicePanel TierChoice => tierChoice;
        public WV_CampaignReveal CampaignReveal => campaignReveal;

        /// <summary>The funds card's Donate button was clicked.</summary>
        public event Action DonateClicked;

        /// <summary>The Research button was clicked.</summary>
        public event Action ResearchClicked;

        /// <summary>The selection panel's Sell button was clicked. The controller decides whether this click confirms.</summary>
        public event Action SellClicked;

        void Awake() {
            if (structurePanel != null)
                structureRect = (RectTransform)structurePanel.transform;
            if (optionMenu != null) {
                optionRect = (RectTransform)optionMenu.transform;
                optionRestingY = optionRect.anchoredPosition.y;
            }

            SetSelectionBoxVisible(false);
            if (selectionPanel != null)
                selectionPanel.SetActive(false);
            // The campaign card waits for the server's first status rather than showing placeholders.
            if (campaignCard != null)
                campaignCard.gameObject.SetActive(false);
            if (doctrinePanel != null)
                doctrinePanel.Hide();
            if (structurePanel != null)
                structurePanel.Hide();
            if (optionMenu != null)
                optionMenu.Close();
            if (researchLabel != null)
                researchLabel.gameObject.SetActive(false);
            if (donatePanel != null)
                donatePanel.Close();
            if (donateButton != null)
                donateButton.onClick.AddListener(HandleDonateClicked);
            if (researchButton != null)
                researchButton.onClick.AddListener(HandleResearchClicked);
            if (sellButton != null)
                sellButton.onClick.AddListener(HandleSellClicked);
            SetSellConfirming(false, 0);
        }

        void OnDestroy() {
            if (donateButton != null)
                donateButton.onClick.RemoveListener(HandleDonateClicked);
            if (researchButton != null)
                researchButton.onClick.RemoveListener(HandleResearchClicked);
            if (sellButton != null)
                sellButton.onClick.RemoveListener(HandleSellClicked);
        }

        void HandleDonateClicked() => DonateClicked?.Invoke();

        void HandleResearchClicked() => ResearchClicked?.Invoke();

        void HandleSellClicked() => SellClicked?.Invoke();

        /// <summary>
        /// Shows whether a sale is waiting for its confirming click, and what it would refund. A sale
        /// cannot be undone, so the first click only names the price.
        /// </summary>
        public void SetSellConfirming(bool confirming, long refund) {
            if (sellLabel != null)
                sellLabel.text = confirming ? $"Confirm  +{refund:N0}" : "Sell";
            if (sellButton != null && sellButton.targetGraphic != null)
                sellButton.targetGraphic.color = confirming ? sellConfirmTint : sellTint;
        }

        /// <summary>
        /// Keeps the build menu docked on top of the building panel. Both are authored on the same
        /// bottom-right corner; the panel grows with its contents, so the menu is lifted clear of
        /// whatever height the panel has this frame rather than by a fixed offset that one day
        /// overlaps it.
        /// </summary>
        void LateUpdate() {
            if (hintClearsAt > 0f && Time.unscaledTime >= hintClearsAt)
                SetHintNow(string.Empty, 0f);
            // A wave card behind the open shop peeked out above its window; the shop owns the screen.
            if (shopPanel != null && shopPanel.IsOpen && waveDrama != null)
                waveDrama.DismissWaveBanner();
            // The round's tier vote fills the middle of the screen: the retention HUD (its summary card
            // and toasts wait) and the campaign card step out of its way until it closes.
            bool voting = RyanAssets.Shared.Global.SharedGlobalEvents.isVoting;
            if (retentionHud != null)
                retentionHud.SetHidden(voting);
            // The campaign card shares the left edge with the challenges panel and the round summary.
            bool summaryVisible = retentionSummary != null && retentionSummary.Visible;
            // It also steps aside once the waves come: the goal matters between rounds, the field during one.
            if (campaignCard != null)
                campaignCard.SetCovered(voting || BattleUnderway || (retentionHud != null && retentionHud.ChallengesOpen) || summaryVisible);
            if (summaryWasVisible && !summaryVisible)
                SummaryClosed?.Invoke();
            summaryWasVisible = summaryVisible;
            // An approach arrow pinned to the left edge is drawn beside the campaign card, not through it.
            if (waveDrama != null) {
                float clearance = 0f;
                if (campaignCard != null && campaignCard.Showing) {
                    var card = (RectTransform)campaignCard.transform;
                    clearance = card.anchoredPosition.x + card.rect.width * (1f - card.pivot.x) + arrowCardClearance;
                }
                waveDrama.LeftClearance = clearance;
            }

            if (optionRect == null || !optionMenu.IsOpen)
                return;

            float y = structureRect != null && structurePanel.IsOpen
                ? structureRect.anchoredPosition.y + structureRect.rect.height + dockSpacing
                : optionRestingY;
            Vector2 position = optionRect.anchoredPosition;
            if (!Mathf.Approximately(position.y, y))
                optionRect.anchoredPosition = new Vector2(position.x, y);
        }

        /// <summary>Shows <paramref name="text"/> on the hint line for a few seconds; empty clears it now.</summary>
        public void SetHint(string text) => SetHintNow(text, string.IsNullOrEmpty(text) ? 0f : Time.unscaledTime + hintSeconds);

        /// <summary>Shows <paramref name="text"/> until the next hint replaces it (the opening controls reminder).</summary>
        public void SetRestingHint(string text) => SetHintNow(text, 0f);

        void SetHintNow(string text, float clearsAt) {
            hintClearsAt = clearsAt;
            if (hintLabel != null)
                hintLabel.text = text;
            if (hintPanel != null)
                hintPanel.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>
        /// The icon authored for a troop kind. Every kind is the same robot body, so a kind added
        /// after the HUD was last authored shows the first icon rather than an empty frame.
        /// </summary>
        public Sprite GetTroopIcon(WV_TroopKind kind) {
            Sprite fallback = null;
            foreach (WV_TroopIcon entry in troopIcons) {
                if (entry == null)
                    continue;
                if (entry.kind == kind)
                    return entry.icon;
                if (fallback == null)
                    fallback = entry.icon;
            }
            return fallback;
        }

        public void RefreshEconomy(int clientId) {
            WV_Economy economy = WV_Economy.Instance;
            long funds = economy != null ? economy.GetFunds(clientId) : 0;
            int income = economy != null ? economy.GetIncomePerMinute(clientId) : 0;

            if (fundsLabel != null)
                fundsLabel.text = economy != null && economy.HasInfiniteFunds
                    ? "Unlimited"
                    : MathHelper.AddCommas((ulong)Mathf.Max(0, funds));
            if (incomeLabel != null)
                incomeLabel.text = income > 0 ? $"+{income}/min" : "0/min";
        }

        /// <summary>Shows the research line, or hides it when nothing is being researched.</summary>
        public void SetResearchSummary(string summary) {
            if (researchLabel == null)
                return;
            bool show = !string.IsNullOrEmpty(summary);
            if (researchLabel.gameObject.activeSelf != show)
                researchLabel.gameObject.SetActive(show);
            if (show)
                researchLabel.text = summary;
        }

        /// <summary>Writes one limit's use beside its icon, in the warning colour once it is full.</summary>
        public void SetForce(WV_ForceCategory category, int used, int limit) {
            int index = category switch {
                WV_ForceCategory.Soldier => 0,
                WV_ForceCategory.Vehicle => 1,
                WV_ForceCategory.Aircraft => 2,
                WV_ForceCategory.Building => 3,
                _ => -1
            };
            if (index < 0 || index >= forceCounts.Length || forceCounts[index] == null)
                return;
            TextMeshProUGUI label = forceCounts[index];
            label.SetText("{0}/{1}", (float)used, (float)limit);
            label.color = used >= limit ? forceFullColor : Color.white;
        }

        // --- Selection rectangle ---------------------------------------------

        public void SetSelectionBoxVisible(bool visible) {
            if (selectionBox != null)
                selectionBox.gameObject.SetActive(visible);
        }

        /// <summary>Stretches the authored rectangle across the drag, in screen space.</summary>
        public void UpdateSelectionBox(Vector2 screenStart, Vector2 screenEnd) {
            if (selectionBox == null)
                return;

            Vector2 min = Vector2.Min(screenStart, screenEnd);
            Vector2 max = Vector2.Max(screenStart, screenEnd);

            // The prefab anchors the box to the bottom-left so screen pixels map straight onto
            // anchoredPosition without a canvas-space conversion per frame.
            selectionBox.anchoredPosition = min / SelectionCanvasScale;
            selectionBox.sizeDelta = (max - min) / SelectionCanvasScale;
        }

        float SelectionCanvasScale {
            get {
                Canvas canvas = selectionBox != null ? selectionBox.GetComponentInParent<Canvas>() : null;
                return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            }
        }

        // --- Selection summary -----------------------------------------------

        public void RefreshSelection(IReadOnlyList<WV_Unit> selection, IReadOnlyList<GameCharacter> troops) {
            int unitCount = selection?.Count ?? 0;
            int troopCount = troops?.Count ?? 0;
            int total = unitCount + troopCount;
            if (selectionPanel != null)
                selectionPanel.SetActive(total > 0);
            if (commandMenu != null)
                commandMenu.SetHasSelection(total > 0);
            if (total == 0 || selectionLabel == null)
                return;

            // Counted by kind rather than listed, so a thirty-unit push stays readable.
            unitCounts.Clear();
            long health = 0;
            long maxHealth = 0;
            for (int i = 0; i < unitCount; i++) {
                WV_Unit unit = selection[i];
                if (unit == null)
                    continue;
                unitCounts.TryGetValue(unit.Kind, out int existing);
                unitCounts[unit.Kind] = existing + 1;
                health += unit.Health.Value;
                maxHealth += unit.MaxHealth.Value;
            }

            // A troop's loadout is not replicated as a field of its own. The server names the
            // character after its commander and its kind - "Player0's Skinny Legend" - so the kind
            // is read back from that name and the summary counts kinds, not owners.
            troopCounts.Clear();
            for (int i = 0; i < troopCount; i++) {
                GameCharacter troop = troops[i];
                if (troop == null)
                    continue;
                string kindName = WV_Rules.TryGetTroopKind(troop.DisplayName, out WV_TroopKind kind)
                    ? WV_Rules.GetTroopDisplayName(kind)
                    : troop.DisplayName;
                troopCounts.TryGetValue(kindName, out int existing);
                troopCounts[kindName] = existing + 1;
                health += troop.Health.Value;
                maxHealth += troop.MaxHealth.Value;
            }

            builder.Clear();
            builder.Append("<b>").Append(total).Append(" selected</b><color=#9AA4B2>");
            foreach (KeyValuePair<WV_UnitKind, int> entry in unitCounts)
                builder.Append("\n").Append(entry.Value).Append(" × ").Append(WV_Rules.GetUnitDisplayName(entry.Key));
            foreach (KeyValuePair<string, int> entry in troopCounts)
                builder.Append("\n").Append(entry.Value).Append(" × ").Append(entry.Key);
            builder.Append("</color>");
            // The army's health as a figure, so a doctrine that toughens it (Hardened Infantry) shows here.
            if (maxHealth > 0)
                builder.Append("\n<size=85%><color=#7FE08A>").Append(health.ToString("N0")).Append(" / ")
                    .Append(maxHealth.ToString("N0")).Append(" HP</color></size>");
            selectionLabel.text = builder.ToString();
            if (selectionHealthFill != null)
                selectionHealthFill.fillAmount = maxHealth > 0 ? Mathf.Clamp01(health / (float)maxHealth) : 1f;
        }

        // --- Command card -----------------------------------------------------

        /// <summary>Opens the command card. It is never hidden: an empty card still teaches the keys.</summary>
        public void ShowCommands() {
            if (commandPanel != null)
                commandPanel.SetActive(true);
        }

        /// <summary>Highlights the order waiting for a click, or clears it when passed null.</summary>
        public void SetArmedOrder(WV_OrderType? armed) {
            if (commandMenu != null)
                commandMenu.SetArmed(armed);
        }
    }
}
