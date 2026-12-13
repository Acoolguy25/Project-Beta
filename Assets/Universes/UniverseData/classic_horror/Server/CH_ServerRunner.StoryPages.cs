using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Server.ServerCore;
using UnityEngine;
using UnityEngine.Serialization;

namespace Universes.UniverseData.classic_horror.Server {
    /// <summary>
    /// The story books (<see cref="CH_StoryBooks"/>: Crane's sermon book and Lily's drawings): where tonight's pieces hang,
    /// and what happens when someone reads one. A piece is read aloud to the crew, so every investigator in the night keeps
    /// it, each one new to a player pays, and finishing a book earns its keepsake in Mara's shop.
    /// </summary>
    public sealed partial class CH_ServerRunner {
        [Header("Story books")]
        [SerializeField, FormerlySerializedAs("sermonPageXPReward")] ulong storyPageXPReward = 25;
        [SerializeField, FormerlySerializedAs("sermonPageCreditReward")] ulong storyPageCreditReward = 40;
        [Tooltip("Gold on top for the piece that completes one of a player's books.")]
        [SerializeField, FormerlySerializedAs("sermonBookCompleteCreditBonus")] ulong storyBookCompleteCreditBonus = 150;
        [Tooltip("A piece hangs at least this far (metres) from tonight's other items and pieces, so each is its own errand.")]
        [SerializeField, Min(0), FormerlySerializedAs("sermonPageMinimumSpread")] float storyPageMinimumSpread = 15f;

        /// <summary>The piece crumbles first (its dust and rustle), then its writer's voice reads it.</summary>
        const float StoryLineDelay = 0.6f;

        /// <summary>Where tonight's pieces hang, one per book, each on a spot nobody else's item uses.</summary>
        CH_Night.StoryPiece[] StoryPiecesTonight(int seed, System.Random random, List<Transform> pool, List<Transform> taken) {
            var pieces = new List<CH_Night.StoryPiece>(CH_StoryBooks.All.Length);
            foreach (CH_StoryBook book in CH_StoryBooks.All) {
                Transform spot = StoryPieceSpot(book, random, pool, taken);
                if (spot == null) continue;
                taken.Add(spot);
                pieces.Add(new CH_Night.StoryPiece(book.Kind, PageTonight(book, seed), new Pose(spot.position, spot.rotation)));
            }
            return pieces.ToArray();
        }

        /// <summary>Tonight's piece of <paramref name="book"/>: the earliest one somebody present still has to read.</summary>
        static int PageTonight(CH_StoryBook book, int seed) {
            var found = new List<int>(PlayerData.Players.Count);
            foreach (var player in PlayerData.Players.Values)
                if (player != null) found.Add(PlayerProgress.TryGet<CH_SaveData>(player, out var save) ? save.Found(book) : 0);
            return book.PageForTonight(found, seed);
        }

        /// <summary>
        /// Where a piece hangs: a search spot or bedroom nobody else's item uses, far enough from the night's other items that
        /// reading it is a detour. Null when the map has nowhere left.
        /// </summary>
        Transform StoryPieceSpot(CH_StoryBook book, System.Random random, List<Transform> pool, List<Transform> taken) {
            var candidates = new List<Transform>();
            void Consider(Transform spot) {
                if (spot == null || taken.Contains(spot) || candidates.Contains(spot)) return;
                foreach (Transform other in taken)
                    if (other != null && Vector3.Distance(other.position, spot.position) < storyPageMinimumSpread) return;
                candidates.Add(spot);
            }
            foreach (Transform spot in pool) Consider(spot);
            if (map.musicBoxSpots != null) foreach (Transform bedroom in map.musicBoxSpots) Consider(bedroom);
            if (candidates.Count > 0) return candidates[random.Next(candidates.Count)];
            Debug.LogWarning($"[Drowned Choir] no search spot or bedroom is free for tonight's piece of {book.Title}; the night has none. "
                + "Lower storyPageMinimumSpread or add spots.");
            return null;
        }

        /// <summary>Someone reads one of tonight's pieces: it is gone, every journal gets it, every save keeps it, and he knows.</summary>
        void ReadStoryPiece(NetworkConnection connection, LocalCharacter reader, int itemId) {
            CH_Night.Item item = night.GetItem(itemId);
            CH_StoryBook book = CH_StoryBooks.Of(item.Kind);
            Vector3 at = item.Position;
            if (book == null || !night.TryRead(itemId, out int page)) { Reject(connection, CH_Target.Item, "Not now."); return; }
            Debug.Log($"[Drowned Choir] client {connection.ClientId} read {book.Title}, {book.Label(page)} at {NightSeconds}s");
            // The piece first, then the records: a client files tonight's piece as news before its save brings the same piece
            // into the Choir Book, which is a silent update that would otherwise count it read.
            InstanceFinder.ServerManager.Broadcast(new CH_PageBroadcast { seed = night.Seed, page = page, position = at, readerId = reader.ObjectId, kind = item.Kind });
            foreach (var player in PlayerData.Players.Values) if (player != null) KeepStoryPiece(player, book, page);
            // Its writer reads it to everyone: Crane his sermon, Lily her caption. Queued, so it never talks over the radio.
            QueueEar(book.VoiceLine(page), StoryLineDelay);
            Accept(connection, CH_Target.Item);
            BroadcastState();
        }

        void KeepStoryPiece(PlayerData player, CH_StoryBook book, int page) {
            bool fresh = false, complete = false;
            PlayerProgress.Modify<CH_SaveData>(player, save => {
                fresh = save.ReadPage(book, page);
                complete = fresh && book.IsComplete(save.Found(book));
            });
            if (fresh)
                Award(player.Owner, storyPageXPReward, storyPageCreditReward + (complete ? storyBookCompleteCreditBonus : 0UL),
                    complete ? $"completing {book.Title}" : book.Label(page).ToLowerInvariant());
            if (complete) GrantKeepsakes(player.Owner);
            SendProgress(player);
        }
    }
}
