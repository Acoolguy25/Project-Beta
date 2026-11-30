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
        [SerializeField] Button tabTemplate;
        [SerializeField] RectTransform gridRoot;
        [SerializeField] ShopItemCard cardTemplate;
        [SerializeField] ScrollRect scroll;
        [SerializeField] ShopIcons icons;
        [Tooltip("The window's card: it shrinks to the rows the open tab needs (see maxRows).")]
        [SerializeField] RectTransform windowCard;
        [SerializeField] GridLayoutGroup grid;

        [Header("Look")]
        [SerializeField] Color tabOn = new(0.25f, 0.5f, 0.95f);
        [SerializeField] Color tabOff = new(0.2f, 0.22f, 0.28f);

        [Header("Input")]
        [Tooltip("Opens and closes the shop.")]
        [SerializeField] InputAction openInput = new("Shop", InputActionType.Button, "<Keyboard>/p");

        [Header("Layout (applied in Awake)")]
        [SerializeField] bool showOpenButton = true;
        [SerializeField] Vector2 openButtonAnchor = new(0f, 0f);
        [SerializeField] Vector2 openButtonOffset = new(16f, 124f);
        [Tooltip("Rows of cards the window is authored to show; a tab with fewer rows shrinks the window from the bottom, more scroll.")]
        [SerializeField, Min(1)] int maxRows = 2;

        readonly List<ShopItemCard> cards = new();
        readonly List<Button> tabs = new();
        ShopCatalog catalog;
        Func<int> levelOf;
        ClientManager manager;
        bool registered, open, needsSync = true;
        float nextSyncTime;
        CursorLockMode cursorBefore;
        int slotIndex;
        float fullHeight;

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
            if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);
            if (tabTemplate != null) tabTemplate.gameObject.SetActive(false);
            PinWindowTop();
        }

        /// <summary>The window keeps its top edge where it was authored, so a shorter tab shrinks it from the bottom (the tabs never move).</summary>
        void PinWindowTop() {
            if (windowCard == null) return;
            fullHeight = windowCard.sizeDelta.y;
            Vector2 top = windowCard.anchoredPosition + new Vector2(0f, (1f - windowCard.pivot.y) * fullHeight);
            windowCard.pivot = new Vector2(windowCard.pivot.x, 1f);
            windowCard.anchoredPosition = top;
        }

        /// <summary>Fits the window to <paramref name="items"/> cards: one row of two guns left two thirds of it empty.</summary>
        void FitWindow(int items) {
            if (windowCard == null || grid == null || fullHeight <= 0f) return;
            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, grid.constraintCount) : 1;
            int rows = Mathf.Clamp(Mathf.CeilToInt(items / (float)columns), 1, maxRows);
            float row = grid.cellSize.y + grid.spacing.y;
            windowCard.sizeDelta = new Vector2(windowCard.sizeDelta.x, fullHeight - (maxRows - rows) * row);
        }

        void OnDestroy() {
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (scrimButton != null) scrimButton.onClick.RemoveListener(Close);
            if (openButton != null) openButton.onClick.RemoveListener(Toggle);
            if (open) RestoreCursor();
        }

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
        }

        void Refresh() {
            if (catalog == null || cardTemplate == null || !open) return;
            ShopSlot slot = catalog.Slots[Mathf.Clamp(slotIndex, 0, catalog.Slots.Count - 1)];
            for (int i = 0; i < tabs.Count; i++) {
                var image = tabs[i].GetComponent<Image>();
                if (image != null) image.color = i == slotIndex ? catalog.Slots[i].Accent ?? tabOn : tabOff;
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
            FitWindow(used);
            RefreshGold();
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
