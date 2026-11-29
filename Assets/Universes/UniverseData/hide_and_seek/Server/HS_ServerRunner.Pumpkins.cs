using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.Server.ServerCore;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Server {
    /// <summary>
    /// The pumpkin hunt (<see cref="HS_Pumpkins"/>): a few glowing jack-o'-lanterns light up on the map's hide
    /// points while the seekers hunt. A hider who walks into one grabs it for points (a full bag of three pays
    /// a bonus), but everyone hears it and the seekers see where. A seeker who reaches one first snuffs it out.
    /// Each take lights another one somewhere else a little later. Pickups are checked every frame, so a
    /// sprinting player never runs through one between two seek ticks.
    /// The Gold Rush event adds one gold pumpkin to the same list: it lights far from everyone, pays far more,
    /// is outside the hunt's count, bag and cap, and ends the event when it is taken.
    /// </summary>
    public sealed partial class HS_ServerRunner {
        [Header("Pumpkin hunt")]
        [SerializeField] HS_PumpkinTuning pumpkinTuning = new();

        readonly List<HS_Pumpkin> pumpkins = new();
        /// <summary>When the next pumpkins light up (Time.time), one entry per pumpkin owed.</summary>
        readonly List<float> pumpkinSchedule = new();
        /// <summary>Pumpkins each player took this round (grabbed or snuffed), for the bag and the per-round cap.</summary>
        readonly Dictionary<NetworkConnection, int> pumpkinsTaken = new();
        readonly List<Vector3> pumpkinSpots = new(), playerSpots = new();
        int nextPumpkinId = 1;

        HS_Pumpkin[] LivePumpkins => pumpkins.ToArray();

        /// <summary>Puts every pumpkin out and forgets the round's counts (a new round, or the round is over).</summary>
        void ResetPumpkins() {
            foreach (HS_Pumpkin pumpkin in pumpkins) BroadcastPutOut(pumpkin);
            pumpkins.Clear();
            pumpkinSchedule.Clear();
            pumpkinsTaken.Clear();
            MarkDirty();
        }

        /// <summary>The seekers are released: the first pumpkins light up a little later.</summary>
        void StartPumpkins() {
            pumpkinSchedule.Clear();
            for (int i = 0; i < pumpkinTuning.liveCount; i++) pumpkinSchedule.Add(Time.time + pumpkinTuning.firstSpawnDelay);
        }

        /// <summary>Lights the pumpkins that are due and hands out the ones players walked into (every frame, seek phase only).</summary>
        void TickPumpkins() {
            if (phase != HS_Phase.Seeking || map == null) return;
            for (int due = HS_Pumpkins.TakeDue(pumpkinSchedule, Time.time); due > 0; due--) SpawnPumpkin();
            if (pumpkins.Count == 0) return;
            foreach (var pair in roles) {
                HS_PumpkinTake take = HS_Pumpkins.TakeBy(pair.Value);
                if (take == HS_PumpkinTake.None || !pair.Key.IsActive || !TryGetLiveCharacter(pair.Key, out LocalCharacter character)) continue;
                Vector3 feet = character.transform.position;
                float reach = pumpkinTuning.pickupRadius * PerkOf(pair.Key).pumpkinReach;
                for (int i = 0; i < pumpkins.Count; i++) {
                    if (!HS_Pumpkins.InReach(feet, pumpkins[i].position, reach, pumpkinTuning.verticalReach)) continue;
                    HS_Pumpkin taken = pumpkins[i];
                    pumpkins.RemoveAt(i);
                    // Paying changes the leaderboard and saves, never roles, so the walk over roles can go on.
                    OnPumpkinTaken(pair.Key, taken, take);
                    break;
                }
                if (pumpkins.Count == 0) break;
            }
        }

        void SpawnPumpkin() {
            if (HuntPumpkinsLive() >= pumpkinTuning.liveCount) return;
            LightPumpkin(false, pumpkinTuning.minSpacing, pumpkinTuning.minPlayerDistance);
        }

        int HuntPumpkinsLive() {
            int live = 0;
            foreach (HS_Pumpkin pumpkin in pumpkins) if (!pumpkin.golden) live++;
            return live;
        }

        /// <summary>Lights a pumpkin on a hide point clear of the live ones and the players; false when the map has none.</summary>
        bool LightPumpkin(bool golden, float minSpacing, float minPlayerDistance) {
            if (map == null) return false;
            pumpkinSpots.Clear();
            foreach (HS_Pumpkin live in pumpkins) pumpkinSpots.Add(live.position);
            playerSpots.Clear();
            foreach (var pair in LocalCharacter.Characters)
                if (pair.Value != null && !pair.Value.IsDead) playerSpots.Add(pair.Value.transform.position);
            int spot = HS_Pumpkins.PickSpot(map.hidePoints, pumpkinSpots, playerSpots, minSpacing, minPlayerDistance, random);
            if (spot < 0) return false;
            var pumpkin = new HS_Pumpkin { id = nextPumpkinId++, position = map.hidePoints[spot], golden = golden };
            pumpkins.Add(pumpkin);
            InstanceFinder.ServerManager.Broadcast(new HS_PumpkinBroadcast { id = pumpkin.id, position = pumpkin.position, take = HS_PumpkinTake.None, clientId = -1, golden = golden });
            MarkDirty();
            return true;
        }

        /// <summary>Gold Rush starts: the gold pumpkin lights as far from every player as the map allows.</summary>
        bool SpawnGoldenPumpkin() => LightPumpkin(true, pumpkinTuning.minSpacing, events.goldenMinPlayerDistance);

        /// <summary>Gold Rush ran out (or the round ended): the gold pumpkin nobody took goes out.</summary>
        void PutOutGoldenPumpkin() {
            for (int i = pumpkins.Count - 1; i >= 0; i--) {
                if (!pumpkins[i].golden) continue;
                BroadcastPutOut(pumpkins[i]);
                pumpkins.RemoveAt(i);
                MarkDirty();
            }
        }

        /// <summary>A pumpkin goes out with no taker (clients shrink it away without fanfare).</summary>
        static void BroadcastPutOut(HS_Pumpkin pumpkin) =>
            InstanceFinder.ServerManager.Broadcast(new HS_PumpkinBroadcast { id = pumpkin.id, position = pumpkin.position, take = HS_PumpkinTake.Snuffed, clientId = -1, golden = pumpkin.golden });

        void OnPumpkinTaken(NetworkConnection taker, HS_Pumpkin pumpkin, HS_PumpkinTake take) {
            if (pumpkin.golden) {
                OnGoldenTaken(taker, pumpkin, take);
                return;
            }
            pumpkinSchedule.Add(Time.time + pumpkinTuning.respawnSeconds);
            int count = (pumpkinsTaken.TryGetValue(taker, out int n) ? n : 0) + 1;
            pumpkinsTaken[taker] = count;
            InstanceFinder.ServerManager.Broadcast(new HS_PumpkinBroadcast { id = pumpkin.id, position = pumpkin.position, take = take, clientId = taker.ClientId, count = count });
            MarkDirty();
            HS_PerkEffect perk = PerkOf(taker);
            bool paid = count <= pumpkinTuning.paidPerRound;
            if (take == HS_PumpkinTake.Collected) {
                retention.Count(taker, HS_Retention.Stats.Pumpkins);
                PlayerProgress.Modify<HS_SaveData>(taker, save => save.pumpkins++);
                if (!paid) return;
                int inBag = HS_Pumpkins.InBag(count, pumpkinTuning.bagSize);
                AddPoints(taker, HS_Perks.Scale(pumpkinTuning.collectPoints, perk.pumpkinPoints), $"Pumpkin {inBag}/{pumpkinTuning.bagSize}", true, "Pumpkin");
                if (HS_Pumpkins.FillsBag(count, pumpkinTuning.bagSize)) AddPoints(taker, HS_Perks.Scale(pumpkinTuning.bagPoints, perk.pumpkinPoints), "Full bag", true);
            } else {
                retention.Count(taker, HS_Retention.Stats.Snuffed);
                PlayerProgress.Modify<HS_SaveData>(taker, save => save.pumpkinsSnuffed++);
                if (paid) AddPoints(taker, HS_Perks.Scale(pumpkinTuning.snuffPoints, perk.snuffPoints), "Snuffed", true);
            }
        }

        /// <summary>
        /// The gold pumpkin is taken: the grab pays big (pumpkin perks apply, and double on Gold Rush Day), a snuff pays
        /// the seeker, and either way the event is over.
        /// </summary>
        void OnGoldenTaken(NetworkConnection taker, HS_Pumpkin pumpkin, HS_PumpkinTake take) {
            InstanceFinder.ServerManager.Broadcast(new HS_PumpkinBroadcast { id = pumpkin.id, position = pumpkin.position, take = take, clientId = taker.ClientId, count = 1, golden = true });
            MarkDirty();
            HS_PerkEffect perk = PerkOf(taker);
            if (take == HS_PumpkinTake.Collected) {
                retention.Count(taker, HS_Retention.Stats.Pumpkins);
                PlayerProgress.Modify<HS_SaveData>(taker, save => save.goldenPumpkins++);
                AddFeaturedPoints(taker, HS_Perks.Scale(scoring.goldenPoints, perk.pumpkinPoints), HS_RoundEvent.Golden, "Gold pumpkin", "Gold pumpkin x2");
            } else {
                retention.Count(taker, HS_Retention.Stats.Snuffed);
                PlayerProgress.Modify<HS_SaveData>(taker, save => save.goldenSnuffed++);
                AddFeaturedPoints(taker, HS_Perks.Scale(scoring.goldenSnuffPoints, perk.snuffPoints), HS_RoundEvent.Golden, "Gold snuffed", "Gold snuffed x2");
            }
            if (activeEvent == HS_RoundEvent.Golden) EndEvent(false);
        }

        void ForgetPumpkins(NetworkConnection c) => pumpkinsTaken.Remove(c);
    }
}
