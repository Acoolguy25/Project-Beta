using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Server.ServerCore;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Server {
    /// <summary>
    /// Crane's sermon book (<see cref="CH_SermonBook"/>): where tonight's page lies, and what happens when someone reads it.
    /// The page is read aloud to the crew, so every investigator in the night keeps it, and each one new to a player pays.
    /// </summary>
    public sealed partial class CH_ServerRunner {
        [Header("Sermon pages")]
        [SerializeField] ulong sermonPageXPReward = 25;
        [SerializeField] ulong sermonPageCreditReward = 40;
        [Tooltip("Gold on top for the page that completes a player's book.")]
        [SerializeField] ulong sermonBookCompleteCreditBonus = 150;
        [Tooltip("The page lies at least this far (metres) from tonight's other items, so it is its own errand.")]
        [SerializeField, Min(0)] float sermonPageMinimumSpread = 15f;

        /// <summary>Tonight's page: the earliest one somebody present still has to read.</summary>
        int SermonPageTonight(int seed) {
            var found = new List<int>(PlayerData.Players.Count);
            foreach (var player in PlayerData.Players.Values)
                if (player != null) found.Add(PlayerProgress.TryGet<CH_SaveData>(player, out var save) ? save.sermonPages : 0);
            return CH_SermonBook.PageForTonight(found, seed);
        }

        /// <summary>
        /// Where the page lies: a search spot or bedroom nobody else's item uses, far enough from the jetty and from the
        /// night's other items that reading it is a detour. Null when the map has nowhere left.
        /// </summary>
        Transform SermonPageSpot(System.Random random, List<Transform> pool, List<Transform> taken) {
            var candidates = new List<Transform>();
            void Consider(Transform spot) {
                if (spot == null || taken.Contains(spot) || candidates.Contains(spot)) return;
                foreach (Transform other in taken)
                    if (other != null && Vector3.Distance(other.position, spot.position) < sermonPageMinimumSpread) return;
                candidates.Add(spot);
            }
            foreach (Transform spot in pool) Consider(spot);
            if (map.musicBoxSpots != null) foreach (Transform bedroom in map.musicBoxSpots) Consider(bedroom);
            if (candidates.Count > 0) return candidates[random.Next(candidates.Count)];
            Debug.LogWarning("[Drowned Choir] no search spot or bedroom is free for tonight's sermon page; the night has none. Lower sermonPageMinimumSpread or add spots.");
            return null;
        }

        /// <summary>Someone reads tonight's page: it is gone, every journal gets it, every save keeps it, and he knows.</summary>
        void ReadSermonPage(NetworkConnection connection, LocalCharacter reader, int itemId) {
            Vector3 at = night.GetItem(itemId).Position;
            if (!night.TryRead(itemId, out int page)) { Reject(connection, CH_Target.Item, "Not now."); return; }
            Debug.Log($"[Drowned Choir] client {connection.ClientId} read sermon page {CH_SermonBook.Numeral(page)} at {NightSeconds}s");
            // The page first, then the records: a client files tonight's page as news before its save brings the same page
            // into the Choir Book, which is a silent update that would otherwise count it read.
            InstanceFinder.ServerManager.Broadcast(new CH_PageBroadcast { seed = night.Seed, page = page, position = at, readerId = reader.ObjectId });
            foreach (var player in PlayerData.Players.Values) if (player != null) KeepSermonPage(player, page);
            // His own words, read out in his village: he answers in the reader's ear.
            Whisper(connection, "whisper_join");
            Accept(connection, CH_Target.Item);
            BroadcastState();
        }

        void KeepSermonPage(PlayerData player, int page) {
            bool fresh = false, complete = false;
            PlayerProgress.Modify<CH_SaveData>(player, save => {
                fresh = save.ReadSermonPage(page);
                complete = fresh && CH_SermonBook.CountFound(save.sermonPages) == CH_SermonBook.Count;
            });
            if (fresh)
                Award(player.Owner, sermonPageXPReward, sermonPageCreditReward + (complete ? sermonBookCompleteCreditBonus : 0UL),
                    complete ? "completing Crane's sermon book" : "a sermon page");
            SendProgress(player);
        }
    }
}
