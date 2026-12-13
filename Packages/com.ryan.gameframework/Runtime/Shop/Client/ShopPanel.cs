using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.DataService;
using RyanAssets.GameFeel;
using RyanAssets.Input;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RyanAssets.Shop.Client {
    /// <summary>
    /// The shop window: one tab per <see cref="ShopSlot"/>, a grid of <see cref="ShopItemCard"/>s and the
    /// player's gold. It lives on the root of the generated ShopPanel prefab, which a game nests in its
    /// HUD (<c>ShopPanelAuthoring.AddTo</c>) and binds to its catalog with <see cref="Bind"/>. The
    /// <see cref="openInput"/> key (P) or the small shop button opens it. It sends requests and draws
    /// the answers; the server decides everything.
    /// <para>
    /// Never deactivate the root (it would miss broadcasts); close the window with <see cref="Close"/>.
    /// While open it frees a locked cursor and gives it back on close.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopPanel : MonoBehaviour {
        [Header("Parts")]
        [SerializeField] HudPopup window;
        [SerializeField] Button scrimButton;
        [SerializeField] Button closeButton;
        [SerializeField] Button openButton;
        [SerializeField] TMP_Text keyLabel;
        [SerializeField] TMP_Text goldLabel;
        [SerializeField] Image goldIcon;
        [SerializeField] RectTransform tabRoot;
        bool tabsFitted;
        [SerializeField] Button tabTemplate;
        [SerializeField] RectTransform gridRoot;
        [SerializeField] ShopItemCard cardTemplate;
        [SerializeField] ScrollRect scroll;
        [SerializeField] ShopIcons icons;

        [Header("Look")]
        [SerializeField] Color tabOn = new(0.25f, 0.5f, 0.95f);
        [SerializeField] Color tabOff = new(0.2f, 0.22f, 0.28f);
        [Tooltip("Label and icon colour on the selected tab, and on the other tabs.")]
        [SerializeField] Color tabTextOn = Color.white;
        [SerializeField] Color tabTextOff = Color.white;

        [Header("Window size")]
        [Tooltip("The window card; its height follows the open tab's rows, with its top edge kept in place.")]
        [SerializeField] RectTransform windowCard;
        [Tooltip("Height of the card around the grid: padding, header and the gap under it.")]
        [SerializeField, Min(0f)] float windowChrome = 110f;
        [Tooltip("Rows shown before the grid scrolls.")]
        [SerializeField, Min(1)] int maxVisibleRows = 2;
        [Tooltip("Share of the next row shown when a tab has more rows than fit, so it plainly scrolls.")]
        [SerializeField, Range(0f, 0.9f)] float peekRow = 0.4f;
        [Tooltip("A tab with fewer items than one row widens its cards up to this many times their width, so two cards fill the window instead of floating in its middle.")]
        [SerializeField, Range(1f, 2f)] float shortRowStretch = 2f;
        [Tooltip("Fade over the grid's bottom edge, shown while a row is cut by it.")]
        [SerializeField] GameObject bottomFade;

        [Header("Input")]
        [Tooltip("Opens and closes the shop.")]
        [SerializeField] InputAction openInput = new("Shop", InputActionType.Button, "<Keyboard>/p");

        [Header("Layout (applied in Awake)")]
        [SerializeField] bool showOpenButton = true;
        [SerializeField] Vector2 openButtonAnchor = new(0f, 0f);
        [SerializeField] Vector2 openButtonOffset = new(16f, 124f);

        readonly List<ShopItemCard> cards = new();
        readonly List<Button> tabs = new();
        ShopCatalog catalog;
        Func<int> levelOf;
        ClientManager manager;
        bool registered, open, needsSync = true;
        float nextSyncTime;
        CursorLockMode cursorBefore;
        int slotIndex;

        public bool IsOpen => open;
        public ShopCatalog Catalog => catalog;

        /// <summary>Raised when a purchase went through (the item and the rank now held).</summary>
        public event Action<ShopItem, int> Purchased;

        /// <summary>Moves the small shop button (anchor in 0..1, offset in canvas units from it).</summary>
        public void SetOpenButtonPlacement(Vector2 anchor, Vector2 offset) {
            openButtonAnchor = anchor;
            openButtonOffset = offset;
            ApplyLayout();
        }

        /// <summary>Moves the open shortcut off its default (P) when the game already uses that key; takes an Input System path such as "&lt;Keyboard&gt;/p".</summary>
        public void SetOpenKey(string bindingPath) {
            bool enabled = openInput.enabled;
            openInput.Disable();
            openInput = new InputAction("Shop", InputActionType.Button, bindingPath);
            if (enabled) openInput.Enable();
            if (keyLabel != null) keyLabel.text = openInput.GetBindingDisplayString(0);
        }

        /// <summary>
        /// Recolours the selected tab and the Equip buttons in a game's own accent, with <paramref name="onAccent"/>
        /// for the text on it; the shared look's blue is the default.
        /// </summary>
        public void SetAccent(Color accent, Color onAccent) {
            tabOn = accent;
            tabTextOn = onAccent;
            if (cardTemplate != null) cardTemplate.SetEquipColours(accent, onAccent);
            foreach (ShopItemCard card in cards) card.SetEquipColours(accent, onAccent);
            Refresh();
        }

        /// <summary>
        /// Moves the tabs from beside the window's title to a row of their own under it, the full width of the
        /// window, for a catalog with more tabs than fit next to the title and the gold (about five). The window
        /// grows by the row. Call once, before <see cref="Bind"/>; later calls do nothing.
        /// </summary>
        public void PutTabsOnOwnRow(float rowHeight = 44f) {
            if (tabsOnOwnRow || tabRoot == null || windowCard == null || tabRoot.parent == null || tabRoot.parent == windowCard) return;
            tabsOnOwnRow = true;
            RectTransform header = (RectTransform)tabRoot.parent;
            // Something must still push the gold and the close button to the right edge.
            var spacer = new GameObject("TabsSpacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(header, false);
            spacer.transform.SetSiblingIndex(tabRoot.GetSiblingIndex());
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            tabRoot.SetParent(windowCard, false);
            tabRoot.SetSiblingIndex(header.GetSiblingIndex() + 1);
            if (!tabRoot.TryGetComponent(out LayoutElement row)) row = tabRoot.gameObject.AddComponent<LayoutElement>();
            row.minHeight = row.preferredHeight = rowHeight;
            row.flexibleWidth = 1f;
            float gap = windowCard.TryGetComponent(out VerticalLayoutGroup column) ? column.spacing : 0f;
            windowChrome += rowHeight + gap;
        }

        bool tabsOnOwnRow;

        /// <summary>
        /// Gives the panel the game's catalog. <paramref name="level"/> reports the player's level in the
        /// game, for items that need one (leave null when none does).
        /// </summary>
        public void Bind(ShopCatalog shopCatalog, Func<int> level = null) {
            catalog = shopCatalog;
            levelOf = level;
            slotIndex = 0;
            BuildTabs();
            Refresh();
        }

        /// <summary>True when the screen point is over the open window or the open button; use it to keep board drags and clicks off the shop.</summary>
        public bool ContainsPointer(Vector2 screenPoint) {
            if (open && window != null
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)window.transform, screenPoint, null))
                return true;
            return openButton != null && openButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)openButton.transform, screenPoint, null);
        }

        public void Open() => SetOpen(true);
        public void Close() => SetOpen(false);
        public void Toggle() => SetOpen(!open);

        /// <summary>Makes <paramref name="slotId"/> the tab the shop shows (now, or when it next opens), e.g. the player's own role's perks.</summary>
        public void SelectSlot(string slotId) {
            if (catalog == null) return;
            for (int i = 0; i < catalog.Slots.Count; i++) {
                if (catalog.Slots[i].id != slotId || i == slotIndex) continue;
                slotIndex = i;
                if (scroll != null) scroll.verticalNormalizedPosition = 1f;
                Refresh();
                return;
            }
        }

        // ---------------------------------------------------------------- lifecycle

        void Awake() {
            if (transform.parent != null && transform.localScale == Vector3.zero) transform.localScale = Vector3.one;
            if (keyLabel != null && openInput.bindings.Count > 0) keyLabel.text = openInput.GetBindingDisplayString(0);
            ApplyLayout();
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (scrimButton != null) scrimButton.onClick.AddListener(Close);
            if (openButton != null) openButton.onClick.AddListener(Toggle);
            if (scroll != null) scroll.onValueChanged.AddListener(OnScrolled);
            if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);
            if (tabTemplate != null) tabTemplate.gameObject.SetActive(false);
        }


        void OnDestroy() {
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (scrimButton != null) scrimButton.onClick.RemoveListener(Close);
            if (openButton != null) openButton.onClick.RemoveListener(Toggle);
            if (scroll != null) scroll.onValueChanged.RemoveListener(OnScrolled);
            if (open) RestoreCursor();
        }

        void OnScrolled(Vector2 _) => RefreshFade();

        void OnEnable() {
            needsSync = true;
            openInput?.Enable();
            ShopState.InventoryChanged += Refresh;
            Register();
        }

        void OnDisable() {
            openInput?.Disable();
            ShopState.InventoryChanged -= Refresh;
            Unregister();
        }

        void Register() {
            if (registered) return;
            manager = InstanceFinder.ClientManager;
            if (manager == null) return;
            manager.RegisterBroadcast<ShopInventoryBroadcast>(OnInventory);
            manager.RegisterBroadcast<ShopResultBroadcast>(OnResult);
            manager.RegisterBroadcast<ShopLoadoutBroadcast>(OnLoadout);
            registered = true;
        }

        void Unregister() {
            if (!registered) return;
            registered = false;
            if (manager == null) return;
            manager.UnregisterBroadcast<ShopInventoryBroadcast>(OnInventory);
            manager.UnregisterBroadcast<ShopResultBroadcast>(OnResult);
            manager.UnregisterBroadcast<ShopLoadoutBroadcast>(OnLoadout);
            manager = null;
        }

        void Update() {
            if (!registered) Register();
            if (needsSync && manager != null && manager.Started && Time.unscaledTime >= nextSyncTime) {
                nextSyncTime = Time.unscaledTime + 2f;
                manager.Broadcast(new ShopRequest { action = (byte)ShopAction.Sync });
            }
            if (openInput != null && openInput.WasPressedThisFrame() && KeysAllowed()) Toggle();
            if (open && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            if (open) RefreshGold();
        }

        static bool KeysAllowed() =>
            InputService.Instance == null || InputService.GetActionMapActive(RyanAssetsActionMap.Character);

        // ---------------------------------------------------------------- state

        void SetOpen(bool value) {
            if (open == value || window == null) return;
            open = value;
            window.SetVisible(value);
            if (value) {
                cursorBefore = Cursor.lockState;
                if (cursorBefore != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                Refresh();
                GameSfx.Play(SfxCue.UiClick);
            } else {
                RestoreCursor();
            }
        }

        void RestoreCursor() {
            if (cursorBefore != CursorLockMode.None) Cursor.lockState = cursorBefore;
        }

        void OnInventory(ShopInventoryBroadcast message, Channel channel) {
            needsSync = false;
            ShopState.SetInventory(message);
        }

        void OnLoadout(ShopLoadoutBroadcast message, Channel channel) => ShopState.SetLoadout(message);

        void OnResult(ShopResultBroadcast message, Channel channel) {
            var result = (ShopResult)message.result;
            if (result != ShopResult.Ok) {
                GameSfx.Play(SfxCue.Error);
                return;
            }
            if ((ShopAction)message.action == ShopAction.Buy && catalog != null && catalog.TryGet(message.itemId, out ShopItem item)) {
                GameSfx.Play(SfxCue.Purchase);
                Purchased?.Invoke(item, ShopState.RankOf(item.id));
                foreach (ShopItemCard card in cards)
                    if (card.ItemId == item.id) Punch.Pop(card.Rect, 0.85f, 0.25f);
            } else {
                GameSfx.Play(SfxCue.UiClick);
            }
        }

        // ---------------------------------------------------------------- drawing

        void BuildTabs() {
            foreach (Button tab in tabs) Destroy(tab.gameObject);
            tabs.Clear();
            if (catalog == null || tabTemplate == null) return;
            for (int i = 0; i < catalog.Slots.Count; i++) {
                int index = i;
                ShopSlot slot = catalog.Slots[i];
                Button tab = Instantiate(tabTemplate, tabRoot);
                tab.gameObject.SetActive(true);
                tab.GetComponentInChildren<TMP_Text>(true).text = slot.title;
                Image iconImage = tab.transform.Find("Icon")?.GetComponent<Image>();
                if (iconImage != null) iconImage.sprite = icons.Get(slot.icon);
                tab.onClick.AddListener(() => {
                    slotIndex = index;
                    if (scroll != null) scroll.verticalNormalizedPosition = 1f;
                    GameSfx.Play(SfxCue.UiClick);
                    Refresh();
                });
                tabs.Add(tab);
            }
            tabRoot.gameObject.SetActive(tabs.Count > 1);
            tabsFitted = false;
        }

        /// <summary>
        /// A game with many slots (Hide and Seek has seven) would squeeze its tabs into each other: once the window is
        /// laid out, tabs that do not fit with their icons drop the icons and keep their names. Runs once per catalog.
        /// </summary>
        void FitTabs() {
            if (tabsFitted || tabs.Count < 2) return;
            tabsFitted = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabRoot.parent);
            var row = tabRoot.GetComponent<HorizontalLayoutGroup>();
            float need = row != null ? row.padding.horizontal + row.spacing * (tabs.Count - 1) : 0f;
            foreach (Button tab in tabs) need += LayoutUtility.GetPreferredWidth((RectTransform)tab.transform);
            if (need <= tabRoot.rect.width + 0.5f) return;
            foreach (Button tab in tabs) tab.transform.Find("Icon")?.gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabRoot.parent);
        }

        void Refresh() {
            if (catalog == null || cardTemplate == null || !open) return;
            FitTabs();
            ShopSlot slot = catalog.Slots[Mathf.Clamp(slotIndex, 0, catalog.Slots.Count - 1)];
            for (int i = 0; i < tabs.Count; i++) {
                bool selected = i == slotIndex;
                var image = tabs[i].GetComponent<Image>();
                if (image != null) image.color = selected ? catalog.Slots[i].Accent ?? tabOn : tabOff;
                foreach (Graphic mark in tabs[i].GetComponentsInChildren<Graphic>(true))
                    if (mark != image) mark.color = selected ? tabTextOn : tabTextOff;
            }
            ulong gold = PlayerData.localData != null ? PlayerData.localData.gold.Value : 0UL;
            int level = levelOf != null ? levelOf() : int.MaxValue;
            Sprite goldSprite = icons.Get("paid"), lockSprite = icons.Get("lock"), checkSprite = icons.Get("check_circle");

            int used = 0;
            foreach (ShopItem item in catalog.InSlot(slot.id)) {
                if (used == cards.Count) cards.Add(Instantiate(cardTemplate, gridRoot));
                ShopItemCard card = cards[used++];
                card.gameObject.SetActive(true);
                card.Bind(item, icons, Mathf.Max(ShopState.RankOf(item.id), item.IsFree ? 1 : 0), ShopState.IsEquipped(item.id), gold, level,
                    goldSprite, lockSprite, checkSprite, Buy, Equip);
            }
            for (int i = used; i < cards.Count; i++) cards[i].gameObject.SetActive(false);
            StretchShortRow(used);
            CentreLastRow(used);
            FitWindow(used);
            RefreshGold();
        }

        bool moreBelow;

        // The fade stays while rows are hidden below, and goes once the grid is scrolled to its end.
        void RefreshFade() {
            if (bottomFade == null) return;
            // Only a grid that actually overflows can be at its end; before its first layout it has no height yet.
            bool atEnd = scroll != null && scroll.content != null && scroll.viewport != null
                && scroll.content.rect.height > scroll.viewport.rect.height + 1f && scroll.verticalNormalizedPosition <= 0.01f;
            bottomFade.SetActive(moreBelow && !atEnd);
        }

        Vector2 authoredCellSize;

        /// <summary>
        /// A tab with fewer items than a full row widens its cards (up to <see cref="shortRowStretch"/>) across the
        /// grid's width; a full tab keeps the authored size.
        /// </summary>
        void StretchShortRow(int items) {
            if (gridRoot == null || !gridRoot.TryGetComponent(out GridLayoutGroup grid)) return;
            if (authoredCellSize == Vector2.zero) authoredCellSize = grid.cellSize;
            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, grid.constraintCount) : 4;
            Vector2 cell = authoredCellSize;
            // The room to fill: the grid's width once it has been laid out, and at least one authored full row
            // (the grid has no size yet the first time a closed shop fills its cards).
            float width = Mathf.Max(columns * authoredCellSize.x + (columns - 1) * grid.spacing.x,
                gridRoot.rect.width - grid.padding.left - grid.padding.right);
            if (items > 0 && items < columns) {
                float fill = (width - (items - 1) * grid.spacing.x) / items;
                cell.x = Mathf.Clamp(fill, authoredCellSize.x, authoredCellSize.x * shortRowStretch);
            }
            grid.cellSize = cell;
        }

        /// <summary>
        /// Sizes the window to the tab's rows: whole rows up to <see cref="maxVisibleRows"/>, plus a clear slice of the
        /// next one when more follow, so a short tab leaves no empty panel and a long one never shows a clipped sliver.
        /// </summary>
        void FitWindow(int items) {
            if (windowCard == null || gridRoot == null || !gridRoot.TryGetComponent(out GridLayoutGroup grid)) return;
            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, grid.constraintCount) : 4;
            int rows = Mathf.Max(1, Mathf.CeilToInt(items / (float)columns));
            int shown = Mathf.Min(rows, maxVisibleRows);
            int padding = grid.padding.top + (gridBottomPad >= 0 ? gridBottomPad : grid.padding.bottom);
            float height = windowChrome + padding + shown * grid.cellSize.y + (shown - 1) * grid.spacing.y;
            if (rows > shown) height += grid.spacing.y + peekRow * grid.cellSize.y;
            moreBelow = rows > shown;
            RefreshFade();
            windowCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        /// <summary>
        /// A grid lays a part-filled last row out from the left; its cards are taken out of the grid and placed centred under
        /// the full rows instead, so a tab of six reads as four over two in the middle.
        /// </summary>
        int gridBottomPad = -1;

        void CentreLastRow(int items) {
            if (gridRoot == null || !gridRoot.TryGetComponent(out GridLayoutGroup grid)) return;
            // The authored card carries a LayoutElement; a panel built before it keeps the plain grid.
            if (cardTemplate == null || !cardTemplate.TryGetComponent(out LayoutElement _)) return;
            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, grid.constraintCount) : 4;
            int inLastRow = items % columns, firstLoose = inLastRow == 0 ? items : items - inLastRow;
            int row = items / columns;
            Vector2 step = grid.cellSize + grid.spacing;
            // The grid no longer counts the loose row in its height, so its bottom padding makes room for it.
            if (gridBottomPad < 0) gridBottomPad = grid.padding.bottom;
            grid.padding.bottom = gridBottomPad + (inLastRow > 0 ? Mathf.CeilToInt(step.y) : 0);
            LayoutRebuilder.MarkLayoutForRebuild(gridRoot);
            // Padding may be uneven: centre on the full rows, not on the content.
            float centre = (grid.padding.left - grid.padding.right) * 0.5f;
            for (int i = 0; i < items; i++) {
                RectTransform rect = cards[i].Rect;
                bool loose = i >= firstLoose;
                if (!rect.TryGetComponent(out LayoutElement element)) continue;
                element.ignoreLayout = loose;
                if (!loose) continue;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = grid.cellSize;
                float column = i - firstLoose - (inLastRow - 1) * 0.5f;
                rect.anchoredPosition = new Vector2(centre + column * step.x, -(grid.padding.top + row * step.y));
            }
        }

        ulong shownGold = ulong.MaxValue;

        void RefreshGold() {
            ulong gold = PlayerData.localData != null ? PlayerData.localData.gold.Value : 0UL;
            if (gold == shownGold) return;
            shownGold = gold;
            if (goldLabel != null) goldLabel.text = gold.ToString("N0");
            Refresh();
        }

        void Buy(ShopItem item) => Send(ShopAction.Buy, item.id);

        void Equip(ShopItem item) => Send(ShopAction.Equip, item.id);

        void Send(ShopAction action, string itemId) {
            if (manager == null || !manager.Started) return;
            manager.Broadcast(new ShopRequest { action = (byte)action, itemId = itemId });
        }

        void ApplyLayout() {
            if (openButton == null) return;
            openButton.gameObject.SetActive(showOpenButton);
            var rect = (RectTransform)openButton.transform;
            rect.anchorMin = rect.anchorMax = openButtonAnchor;
            rect.pivot = openButtonAnchor;
            rect.anchoredPosition = openButtonOffset;
        }
    }
}
