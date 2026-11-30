using FishNet.Object.Synchronizing;
using RyanAssets.DataService;
using RyanAssets.Shared.Declarations;
using RyanAssets.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RyanAssets.Client.ClientUI.PlayerList {
    /// <summary>One player in the player list: team marker, name and their leaderboard stats.</summary>
    public class PlayerListRow : MonoBehaviour {
        [SerializeField] TMP_Text nameText;
        [SerializeField] PlayerListStatColumns stats;
        [Tooltip("Small marker painted with the player's team colour; hidden when they have no team.")]
        [SerializeField] Image teamMarker;
        [Tooltip("Row background; tinted for the local player.")]
        [SerializeField] Image background;

        PlayerData player;
        ThemedFont nameFont;

        public PlayerData Player => player;

        public void Init(PlayerData data) {
            Unbind();
            player = data;
            if (isActiveAndEnabled)
                Bind();
        }

        void OnEnable() => Bind();

        void OnDisable() => Unbind();

        void Bind() {
            if (player == null)
                return;
            player.leaderboard.OnChange += OnLeaderboardChanged;
            player.username.OnChange += OnUsernameChanged;
            player.team.OnChange += OnTeamChanged;
            UITheme.Changed += OnThemeChanged;
            RefreshIdentity();
            RefreshStats();
        }

        void Unbind() {
            if (player == null)
                return;
            player.leaderboard.OnChange -= OnLeaderboardChanged;
            player.username.OnChange -= OnUsernameChanged;
            player.team.OnChange -= OnTeamChanged;
            UITheme.Changed -= OnThemeChanged;
        }

        // A game restyling the shared panels (UITheme.SetScoped) recolours and refonts the rows already shown.
        void OnThemeChanged(UITheme _) => RefreshIdentity();

        void OnLeaderboardChanged(SyncListOperation op, int index, int oldItem, int newItem, bool asServer) {
            if (op == SyncListOperation.Set && index < stats.Count)
                stats.Set(index, newItem);
            else if (op == SyncListOperation.Complete)
                RefreshStats();
        }

        void OnUsernameChanged(string oldValue, string newValue, bool asServer) => RefreshIdentity();

        void OnTeamChanged(TeamConfig oldValue, TeamConfig newValue, bool asServer) => RefreshIdentity();

        void RefreshStats() {
            stats.SetCount(player.leaderboard.Count);
            for (int i = 0; i < player.leaderboard.Count; i++)
                stats.Set(i, player.leaderboard[i]);
        }

        void RefreshIdentity() {
            UITheme theme = UITheme.Active;
            nameText.text = player.username.Value;
            // Your own row stands out by its brighter text and row tint, not bold: a bold name no longer fit the
            // column and was cut mid-word. A name too long for the column ends in an ellipsis.
            nameText.color = player.IsOwner ? theme.textPrimary : theme.textSecondary;
            nameText.fontStyle = FontStyles.Normal;
            (nameFont ??= new ThemedFont(nameText)).Apply();
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.overflowMode = TextOverflowModes.Ellipsis;

            // Players see their own real team; everyone else's is what the game chooses to show.
            TeamColor team = player.IsOwner ? player.team.Value.realTeam : player.team.Value.displayTeam;
            bool hasTeam = team != TeamColor.None && team != TeamColor.White;
            if (teamMarker != null) {
                teamMarker.enabled = hasTeam;
                teamMarker.color = TeamConfig.TeamToColor(team);
            }
            if (background != null) {
                Color tint = player.IsOwner ? theme.surfaceHover : theme.surfaceInset;
                background.color = tint;
            }
        }
    }
}
