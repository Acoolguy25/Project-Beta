using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using RyanAssets.Server.ServerCore;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>Which map the rounds are fought on.</summary>
    [System.Serializable]
    public sealed class WV_BattlefieldTuning {
        [Tooltip("Fight every round on this map instead of rotating through them.")]
        public bool pinned;
        [Tooltip("The pinned map, and the first round's map when rotating.")]
        public WV_BattlefieldId first = WV_BattlefieldId.Valley;
    }

    /// <summary>
    /// The maps: every round moves on to the next one in rotation (unless one is pinned), before the
    /// flag is planted, and every client is told so it can point its arrows and paint its sky.
    /// </summary>
    public partial class WV_ServerRunner {
        [Header("Maps")]
        [SerializeField]
        private WV_BattlefieldTuning BattlefieldTuning = new();

        /// <summary>Whether a round has picked its map yet, so the first round takes the first map.</summary>
        private bool battlefieldChosen;

        /// <summary>
        /// Picks this round's map and, when it changed, clears the bases left on the old one and moves
        /// the commanders onto the new one. Runs at the top of every round.
        /// </summary>
        private void PrepareBattlefield() {
            WV_Battlefield current = WV_Battlefield.Active;
            if (current == null) {
                Debug.LogError($"{nameof(WV_ServerRunner)}: no War Valley map is loaded.", this);
                return;
            }
            WV_BattlefieldId next = BattlefieldTuning.pinned || !battlefieldChosen
                ? BattlefieldTuning.first
                : WV_Battlefield.Next(current.Id);
            battlefieldChosen = true;
            if (!WV_Battlefield.Activate(next)) {
                Debug.LogWarning($"{nameof(WV_ServerRunner)}: map {next} is not in the scene; staying on {current.Id}.", this);
                next = current.Id;
            }
            BroadcastToAll(new WV_BattlefieldShown { battlefield = (byte)next });
            if (WV_Battlefield.Active != current) {
                ClearAbandonedBases();
                ServerPlayerCharacter.Instance.SpawnAllPlayerCharacters();
            }
        }

        /// <summary>
        /// Takes every commander's buildings, vehicles and troops off the map the rounds just left.
        /// Bases carry over between rounds on one map, but on a new map they would sit out of reach
        /// in the old one, still counted against the build cap and still paying income. Each round
        /// opens with fresh funds, so nothing is owed for them.
        /// </summary>
        private static void ClearAbandonedBases() {
            var abandoned = new List<NetworkObject>();
            foreach (WV_Owned owned in WV_Owned.All) {
                if (owned != null && owned.OwnerClientId != WV_Owned.NoOwner && owned.NetworkObject != null && owned.NetworkObject.IsSpawned)
                    abandoned.Add(owned.NetworkObject);
            }
            // Despawning edits WV_Owned.All, so the sweep works from its own copy.
            foreach (NetworkObject networkObject in abandoned)
                networkObject.Despawn();
            if (abandoned.Count > 0)
                Debug.Log($"{nameof(WV_ServerRunner)}: cleared {abandoned.Count} buildings and units left on the previous map.");
        }

        /// <summary>Tells a commander who just joined which map they are on.</summary>
        private static void SendBattlefield(NetworkConnection connection) {
            WV_Battlefield battlefield = WV_Battlefield.Active;
            if (battlefield != null && connection != null && connection.IsActive)
                connection.Broadcast(new WV_BattlefieldShown { battlefield = (byte)battlefield.Id });
        }
    }
}
