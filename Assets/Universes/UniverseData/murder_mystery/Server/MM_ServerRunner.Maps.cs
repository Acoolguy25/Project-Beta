using Cysharp.Threading.Tasks;
using FishNet;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using System;
using System.Threading;
using UnityEngine;
using Universes.UniverseData.murder_mystery;

namespace Universes.murder_mystery.Server {
    /// <summary>
    /// Murder mystery's maps: a vote after the mode vote picks where the round is played (<see cref="MM_Maps"/>),
    /// the scene switches to that map's root (<see cref="MM_MapSite"/>) and every client is told, before anyone
    /// spawns, so characters never land on a map that is not there yet.
    /// </summary>
    public partial class MM_ServerRunner {
        [Header("Maps")]
        [Tooltip("Play every round on this map (an MM_MapId index); -1 lets the players vote.")]
        [SerializeField, Min(-1)]
        int pinnedMap = -1;
        [Tooltip("How long the map vote runs (seconds). It ends early once every player voted.")]
        [SerializeField, Min(3f)]
        float mapVoteSeconds = 10f;

        bool mapInitialized;

        /// <summary>
        /// Once, at the first map vote (the map scene is loaded by then, unlike when the runner wakes): shows
        /// the scene's current map, or the pinned one, so only one map's NavMesh and lamps are live.
        /// </summary>
        void InitializeMap() {
            if (mapInitialized)
                return;
            mapInitialized = true;
            MM_MapId first = MM_Maps.IsValid(pinnedMap) ? (MM_MapId)pinnedMap : MM_MapSite.Current;
            if (!MM_MapSite.Show(first))
                Debug.LogError("[MM] murder_mystery_start has no MM_MapSite roots. Run Ryan > Murder Mystery > Wire Maps.", this);
            ServerPathfinding.Invalidate();
            lampPositions = null;
        }

        /// <summary>The map vote. Returns once the round's map is showing everywhere.</summary>
        async UniTask ChooseMapAsync(CancellationToken token) {
            InitializeMap();
            int winner = -1;
            if (!DebugNoIntermission.Value && !MM_Maps.IsValid(pinnedMap) && MM_Maps.Count > 1) {
                string[] pitches = Array.ConvertAll(MM_Maps.All, map => map.pitch);
                VoteResult result = await ServerVote.StartDynamicVote("Pick a map", string.Empty, MM_Maps.VoteOptions(), pitches,
                    mapVoteSeconds, token, imageSet: MM_Maps.VoteImageSet);
                winner = result.winner;
            }
            MM_MapId next = DebugNoIntermission.Value && !MM_Maps.IsValid(pinnedMap)
                ? MM_MapSite.Current
                : MM_Maps.Choose(MM_MapSite.Current, winner, pinnedMap);
            // A new map: its name plays on its own (MM_MapPresenter) before anyone spawns and the role card shows.
            if (ShowMap(next))
                await UniTask.Delay(TimeSpan.FromSeconds(MM_Maps.TitleSeconds), cancellationToken: token);
        }

        /// <summary>
        /// Switches the server to <paramref name="map"/> (its NavMesh, lamps and spawns) and tells every client.
        /// The characters standing on the old map are left for the round's spawn. Returns true when the map changed.
        /// </summary>
        bool ShowMap(MM_MapId map) {
            MM_MapId before = MM_MapSite.Current;
            if (!MM_MapSite.Show(map))
                return false;
            if (map != before) {
                // The sampled NavMesh, the lamps and the coins all belonged to the old map.
                ServerPathfinding.Invalidate();
                lampPositions = null;
                RyanAssets.Server.ServerFeatures.ServerCoin.ClearAllCoins();
                Debug.Log($"[MM] Map: {MM_Maps.NameOf(map)}.");
            }
            if (InstanceFinder.ServerManager != null && InstanceFinder.ServerManager.Started)
                InstanceFinder.ServerManager.Broadcast(new MM_MapBroadcast { map = map });
            return map != before;
        }
    }
}
