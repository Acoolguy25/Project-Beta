using System;
using FishNet;
using RyanAssets.Client.ClientUI.Vote;
using RyanAssets.Core;
using RyanAssets.GameFeel;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Global;
using RyanAssets.Shared.Requests;

namespace Universes.UniverseData.tower_defense.Client {
    /// <summary>
    /// The map vote between games, drawn on the HUD's own vote panel (the mode vote's cards, with a picture of
    /// each battlefield) instead of the shared vote panel. Keys 1-3 send the usual <see cref="VoteRequest"/>, so
    /// the server's vote (<c>TD_ServerRunner.MapVoteAsync</c>) is unchanged.
    /// </summary>
    public sealed class TD_MapVote : IDisposable {
        readonly TD_Hud hud;
        readonly UnityEngine.Sprite[] pictures;
        TD_MapId[] maps;
        int[] votes = Array.Empty<int>();
        int mine = -1;
        float boundEndTime = -1f;

        public TD_MapVote(TD_Hud hud, UnityEngine.Sprite[] pictures) {
            this.hud = hud;
            this.pictures = pictures;
            ClientVote.CustomDynamicVote = IsMapVote;
        }

        public void Dispose() {
            if (ClientVote.CustomDynamicVote == (Predicate<SharedDynamicVote>)IsMapVote) ClientVote.CustomDynamicVote = null;
            hud.ShowMapVote(null, null, -1, 0, null);
        }

        /// <summary>Whether the map vote is up (keys 1-3 then vote for a map).</summary>
        public bool Active => maps != null;

        static bool IsMapVote(SharedDynamicVote vote) => vote.title == TD_Rules.MapVoteTitle;

        public void Update() {
            var events = SharedGlobalEvents.Instance;
            bool active = events != null && SharedGlobalEvents.isVoting
                && events.SharedVoteHeader.Value.voteId == VoteEnum.Dynamic && IsMapVote(events.DynamicVote.Value);
            if (!active) {
                if (maps != null) {
                    maps = null;
                    hud.ShowMapVote(null, null, -1, 0, null);
                }
                return;
            }
            var header = events.SharedVoteHeader.Value;
            var vote = events.DynamicVote.Value;
            if (maps == null || !UnityEngine.Mathf.Approximately(header.endTime, boundEndTime)) {
                boundEndTime = header.endTime;
                mine = -1;
                maps = new TD_MapId[vote.OptionCount];
                for (int i = 0; i < maps.Length; i++)
                    maps[i] = Enum.TryParse(vote.options[i], out TD_MapId id) ? id : (TD_MapId)i;
                votes = new int[maps.Length];
            }
            for (int i = 0; i < votes.Length; i++) votes[i] = i < events.VoteTotals.Count ? events.VoteTotals[i] : 0;
            int seconds = UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(0f, header.endTime - NetworkHelper.ServerTime));
            hud.ShowMapVote(maps, votes, mine, seconds, pictures);
        }

        /// <summary>Votes for the map on card <paramref name="index"/> (keys 1-3).</summary>
        public void Vote(int index) {
            if (maps == null || index < 0 || index >= maps.Length || InstanceFinder.ClientManager == null) return;
            mine = index;
            InstanceFinder.ClientManager.Broadcast(new VoteRequest { optionId = index });
            GameSfx.Play(SfxCue.UiClick);
        }
    }
}
