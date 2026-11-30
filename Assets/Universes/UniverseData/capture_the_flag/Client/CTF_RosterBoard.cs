using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.UI;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// The full board: both teams, bots and players, with flags, eliminations and deaths (from the
    /// roster, <see cref="CTF_RosterBroadcast"/>). It takes the shared player list's place: the list
    /// only knows players, so in a match of one player and seven bots it showed one row. Tab (or the
    /// top bar's players button) opens this board instead; it also opens by itself at the result.
    /// </summary>
    public sealed class CTF_RosterBoard : MonoBehaviour {
        /// <summary>Colours of the rows.</summary>
        [Serializable]
        public struct Look {
            public Color text, highlight, ownRow, stripe;
        }

        public HudPopup board;
        public TMP_Text redHeader, blueHeader, redMore, blueMore;
        [Tooltip("Row slots per team (the authoring builds this many); more players fold into \"+N more\".")]
        public CTF_BoardRow[] redRows, blueRows;
        [Tooltip("At the result the board hangs this far under the result banner (one centred column; a fixed spot left a gap that changed with the banner's lines).")]
        public RectTransform stackUnder;
        [Min(0f)] public float stackGap = 16f;
        public Look look = new() {
            text = new Color(0.93f, 0.95f, 0.98f), highlight = new Color(1f, 0.85f, 0.3f),
            ownRow = new Color(1f, 0.85f, 0.3f, 0.14f), stripe = new Color(1f, 1f, 1f, 0.04f),
        };

        ClientManager manager;
        CTF_RosterBroadcast roster;
        bool hasRoster, autoShown, hasState;
        uint sequence;
        CTF_Phase phase;
        int redScore, blueScore;
        readonly List<CTF_BotView> rows = new();
        readonly Vector3[] corners = new Vector3[4];
        Vector2 home;
        bool hasHome;

        void OnEnable() => HudPanel.VisibilityChanged += OnPanel;
        void OnDisable() => HudPanel.VisibilityChanged -= OnPanel;

        void OnDestroy() {
            if (manager == null) return;
            manager.UnregisterBroadcast<CTF_RosterBroadcast>(OnRoster);
            manager.UnregisterBroadcast<CTF_StateBroadcast>(OnState);
            manager.OnClientConnectionState -= OnConnectionState;
        }

        /// <summary>A new connection starts a new state sequence.</summary>
        void OnConnectionState(ClientConnectionStateArgs args) {
            if (args.ConnectionState == LocalConnectionState.Started) hasState = false;
        }

        public bool IsOpen => board != null && board.Visible;

        int MyId => manager != null && manager.Connection != null ? manager.Connection.ClientId : -1;

        void Update() {
            if (manager == null && InstanceFinder.ClientManager != null) {
                manager = InstanceFinder.ClientManager;
                manager.RegisterBroadcast<CTF_RosterBroadcast>(OnRoster);
                manager.RegisterBroadcast<CTF_StateBroadcast>(OnState);
                manager.OnClientConnectionState += OnConnectionState;
            }
            // The shared list opens with the HUD: this board stands in for it here.
            if (hasRoster && HudPanel.IsVisible(HudPanelId.PlayerList)) HudPanel.Hide(HudPanelId.PlayerList, true);
        }

        /// <summary>After layout: at the result, under the banner; otherwise (Tab) its authored spot.</summary>
        void LateUpdate() {
            if (board == null || !board.Visible) return;
            var rect = (RectTransform)board.transform;
            if (!hasHome) {
                home = rect.anchoredPosition;
                hasHome = true;
            }
            bool under = autoShown && stackUnder != null && stackUnder.gameObject.activeInHierarchy && rect.parent != null;
            Vector2 target = home;
            if (under) {
                stackUnder.GetWorldCorners(corners);
                float bottom = ((RectTransform)rect.parent).InverseTransformPoint(corners[0]).y;
                // anchoredPosition is from the anchor; convert the parent-local bottom into it.
                var parent = (RectTransform)rect.parent;
                float anchorY = Mathf.Lerp(parent.rect.yMin, parent.rect.yMax, rect.anchorMin.y);
                target = new Vector2(home.x, bottom - stackGap - anchorY + (rect.pivot.y - 1f) * rect.rect.height);
            }
            if ((rect.anchoredPosition - target).sqrMagnitude > 0.25f) rect.anchoredPosition = target;
        }

        /// <summary>Tab or the players button toggled the shared list: toggle this board instead.</summary>
        void OnPanel(HudPanelId id, bool visible) {
            if (id != HudPanelId.PlayerList || !visible || !hasRoster) return;
            HudPanel.Hide(HudPanelId.PlayerList, true);
            autoShown = false;
            if (board.Visible) board.Hide();
            else Show();
        }

        void OnRoster(CTF_RosterBroadcast message, Channel channel) {
            roster = message;
            hasRoster = true;
            if (board.Visible) Draw();
        }

        void OnState(CTF_StateBroadcast message, Channel channel) {
            // States are unreliable: a late Results state arriving in the next countdown re-opened the
            // board with the old score (polish-pass review), so older ones are dropped as the HUD does.
            if (hasState && !CTF_Rules.IsNewer(message.sequence, sequence)) return;
            hasState = true;
            sequence = message.sequence;
            bool scoreChanged = message.redScore != redScore || message.blueScore != blueScore;
            redScore = message.redScore;
            blueScore = message.blueScore;
            var was = phase;
            phase = message.phase;
            if (phase == CTF_Phase.Results && was != CTF_Phase.Results && hasRoster) {
                // The result: everyone's line, beside the banner and the summary card.
                autoShown = true;
                Show();
            } else if (phase != CTF_Phase.Results && was == CTF_Phase.Results && autoShown) {
                autoShown = false;
                board.Hide();
            } else if (scoreChanged && board.Visible) Draw();
        }

        void Show() {
            Draw();
            board.Show();
        }

        void Draw() {
            redHeader.SetText("{0}", redScore);
            blueHeader.SetText("{0}", blueScore);
            DrawTeam(CTF_Team.Red, redRows, redMore);
            DrawTeam(CTF_Team.Blue, blueRows, blueMore);
        }

        void DrawTeam(CTF_Team team, CTF_BoardRow[] slots, TMP_Text more) {
            CTF_Board.Rows(roster.bots, roster.players, team, rows);
            int shown = CTF_Board.Shown(rows.Count, slots.Length, out int extra);
            int me = MyId;
            for (int i = 0; i < slots.Length; i++) {
                if (i < shown) slots[i].Show(rows[i], me, i % 2 == 1, look);
                else slots[i].Hide();
            }
            more.gameObject.SetActive(extra > 0);
            if (extra > 0) more.SetText("+{0} more", extra);
        }
    }
}
