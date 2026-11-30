using System.Globalization;
using RyanAssets.Client.ClientCore;
using RyanAssets.DataService;
using RyanAssets.Input;
using RyanAssets.Shared.Global;
using RyanAssets.UI;
using TMPro;
using UnityEngine;

namespace RyanAssets.Client.ClientUI.Topbar {
    /// <summary>
    /// The strip of floating controls along the top of the screen: menu, chat and player list
    /// buttons (<see cref="TopbarPanelButton"/>), the local player's coins, the game's status line
    /// and the player count. It also maps the keyboard shortcuts for those panels.
    /// </summary>
    public class ClientTopbar : MonoBehaviour {
        [Header("Status")]
        [Tooltip("Pill in the middle of the bar; hidden while there is nothing to say.")]
        [SerializeField] GameObject statusPill;
        [SerializeField] TMP_Text statusText;
        [Tooltip("Show the game's name while the server has no status message.")]
        [SerializeField] bool showGameNameWhenIdle = true;
        [Tooltip("Seconds the idle game name stays after joining; then the pill hides until the server has something to say. 0 keeps it up.")]
        [SerializeField, Min(0f)] float gameNameSeconds = 5f;

        [Header("Coins")]
        [SerializeField] GameObject coinPill;
        [SerializeField] TMP_Text coinsText;

        [Header("Players")]
        [SerializeField] TMP_Text playerCountText;

        PlayerData observedPlayerData;
        float gameNameUntil = float.PositiveInfinity;
        bool gameNameExpired;

        static bool hideGameName;
        static event System.Action GameNameRuleChanged;

        /// <summary>
        /// A game whose own HUD already names it can hide the idle game-name pill while it is loaded
        /// (set back to false when it unloads). Server status messages still show.
        /// </summary>
        public static bool HideGameName {
            get => hideGameName;
            set {
                if (hideGameName == value) return;
                hideGameName = value;
                GameNameRuleChanged?.Invoke();
            }
        }

        static bool statusHidden;

        /// <summary>
        /// Hides the status pill while a game's own banner says the same thing just under it (a wave
        /// banner over "Wave 2/20"). Games clear it when the banner closes.
        /// </summary>
        public static void SetStatusHidden(bool hidden) {
            if (statusHidden == hidden)
                return;
            statusHidden = hidden;
            GameNameRuleChanged?.Invoke();
        }

        static string statusOverride;

        /// <summary>
        /// Shows <paramref name="text"/> in the status pill instead of the server's shared message, for a line only this
        /// player should read ("You win!" where everyone else sees "Ryan wins!"). Null or empty goes back to the server's.
        /// Games clear it when they unload.
        /// </summary>
        public static void SetStatusOverride(string text) {
            if (string.IsNullOrEmpty(text)) text = null;
            if (statusOverride == text)
                return;
            statusOverride = text;
            GameNameRuleChanged?.Invoke();
        }

        void RefreshStatus() => OnTopMessageChanged(SharedGlobalEvents.Instance != null ? SharedGlobalEvents.Instance.TopMessage : null);

        void OnEnable() {
            TopbarControls.menuToggledEvent += OnMenuShortcut;
            TopbarControls.playerListEvent += OnPlayerListShortcut;
            SharedGlobalEvents.TopMessageChanged += OnTopMessageChanged;
            GameNameRuleChanged += RefreshStatus;
            PlayerData.OnMyPlayerAdded.Subscribe(OnMyPlayerAdded);
            PlayerData.OnMyPlayerRemoved += OnMyPlayerRemoved;
            PlayerData.OnPlayerAdded += OnPlayerCountChanged;
            PlayerData.OnPlayerRemoved += OnPlayerCountChanged;

            RefreshStatus();
            RefreshCoins(PlayerData.localData != null ? PlayerData.localData.gold.Value : 0);
            RefreshPlayerCount();
        }

        void OnDisable() {
            TopbarControls.menuToggledEvent -= OnMenuShortcut;
            TopbarControls.playerListEvent -= OnPlayerListShortcut;
            SharedGlobalEvents.TopMessageChanged -= OnTopMessageChanged;
            GameNameRuleChanged -= RefreshStatus;
            PlayerData.OnMyPlayerAdded.Unsubscribe(OnMyPlayerAdded);
            PlayerData.OnMyPlayerRemoved -= OnMyPlayerRemoved;
            PlayerData.OnPlayerAdded -= OnPlayerCountChanged;
            PlayerData.OnPlayerRemoved -= OnPlayerCountChanged;
            StopObservingCoins();
        }

        // --- Shortcuts ----------------------------------------------------------

        void OnMenuShortcut() => HudPanel.Toggle(HudPanelId.GameMenu);

        void OnPlayerListShortcut() => HudPanel.Toggle(HudPanelId.PlayerList);

        // --- Status ---------------------------------------------------------------

        void Update() {
            if (gameNameExpired || Time.unscaledTime < gameNameUntil) return;
            gameNameExpired = true;
            RefreshStatus();
        }

        void OnTopMessageChanged(string message) {
            if (statusOverride != null)
                message = statusOverride;
            bool showName = showGameNameWhenIdle && !hideGameName && !gameNameExpired;
            string text = string.IsNullOrEmpty(message) && showName
                ? FormatGameName(ClientConnector.joinUniverseId)
                : message;
            if (statusText != null)
                statusText.text = text ?? string.Empty;
            if (statusPill != null)
                statusPill.SetActive(!statusHidden && !string.IsNullOrEmpty(text));
        }

        /// <summary>The game's registered title ("The Drowned Choir"), or its id spaced and capitalised ("war_valley" -> "War Valley").</summary>
        static string FormatGameName(string universeId) {
            if (string.IsNullOrEmpty(universeId))
                return string.Empty;
            foreach (Universes.UniverseStruct universe in Universes.UniverseRegistry.All)
                if (universe.id == universeId && !string.IsNullOrEmpty(universe.title))
                    return universe.title;
            string spaced = universeId.Replace('_', ' ').Replace('-', ' ');
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(spaced);
        }

        // --- Coins ----------------------------------------------------------------

        void OnMyPlayerAdded(PlayerData playerData) {
            // A fresh join names the game for a few seconds.
            gameNameExpired = false;
            gameNameUntil = gameNameSeconds > 0f ? Time.unscaledTime + gameNameSeconds : float.PositiveInfinity;
            RefreshStatus();
            StopObservingCoins();
            observedPlayerData = playerData;
            playerData.gold.OnChange += OnGoldChanged;
            RefreshCoins(playerData.gold.Value);
        }

        void OnMyPlayerRemoved(PlayerData playerData) {
            if (observedPlayerData == playerData)
                StopObservingCoins();
            RefreshCoins(0);
        }

        void StopObservingCoins() {
            if (observedPlayerData == null)
                return;
            observedPlayerData.gold.OnChange -= OnGoldChanged;
            observedPlayerData = null;
        }

        void OnGoldChanged(ulong oldValue, ulong newValue, bool asServer) => RefreshCoins(newValue);

        void RefreshCoins(ulong coins) {
            if (coinsText != null)
                coinsText.text = coins.ToString("N0", CultureInfo.InvariantCulture);
        }

        // --- Player count ---------------------------------------------------------

        void OnPlayerCountChanged(PlayerData _) => RefreshPlayerCount();

        void RefreshPlayerCount() {
            if (playerCountText == null)
                return;
            int count = PlayerData.Players?.Count ?? 0;
            playerCountText.text = count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
