using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.Server.ServerCore;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Server {
    /// <summary>
    /// Mid-round map events, so no two rounds play the same: a Blackout (the house goes dark on every
    /// client), a seekers' Frenzy (they run faster), a Shuffle (hiders must reach another room in time
    /// or the seekers get a fix on them), a Freeze (the opposite: hiders who move are pinged, those who
    /// hold still are paid), a Gold Rush (one gold pumpkin worth a lot lights up far from everyone, see
    /// <c>HS_ServerRunner.Pumpkins</c>) or Midnight (the clock counts down to twelve; at the stroke hiders in the
    /// open are pinged and hiders shut in a closet are paid, see <see cref="HS_RoundEnd.AtMidnight"/>). At most one per round, never the same kind twice in a row,
    /// except today's featured event (<see cref="HS_Daily"/>), which comes most rounds and pays double for its play.
    /// </summary>
    public sealed partial class HS_ServerRunner {
        [Header("Map events")]
        [SerializeField] HS_EventTuning events = new();

        HS_RoundEvent plannedEvent, activeEvent, lastEvent;
        float plannedAfter, eventEndsAt;
        /// <summary>Shuffle: the room each hider was in when it started, and the hiders who have moved since.</summary>
        readonly Dictionary<NetworkConnection, string> shuffleRooms = new();
        readonly HashSet<NetworkConnection> shuffled = new();
        /// <summary>Freeze: where each hider stood when moving started to count, and the hiders who have moved since.</summary>
        readonly Dictionary<NetworkConnection, Vector3> freezeSpots = new();
        readonly HashSet<NetworkConnection> frozeMoved = new();
        /// <summary>Freeze: hiders a seeker came near while they held still (only they are paid).</summary>
        readonly HashSet<NetworkConnection> frozeNear = new();
        readonly List<Vector3> seekerSpots = new();
        float freezeArmsAt;
        bool freezeArmed;

        /// <summary>The running event pings hiders itself (Freeze pings movers, Shuffle pings stayers).</summary>
        bool EventPingsHiders => activeEvent is HS_RoundEvent.Freeze or HS_RoundEvent.Shuffle;

        int EventSecondsLeft => activeEvent == HS_RoundEvent.None ? 0 : Mathf.Max(0, Mathf.CeilToInt(eventEndsAt - Time.time));

        /// <summary>Picks this round's event (or none) and when, in seconds after the seekers are released.</summary>
        void PlanEvent(float seekLength) {
            activeEvent = HS_RoundEvent.None;
            plannedEvent = HS_RoundEvents.Pick(random, events, lastEvent, FeaturedToday);
            plannedAfter = plannedEvent == HS_RoundEvent.None ? 0f : HS_RoundEvents.StartAfter(random, events, plannedEvent, seekLength);
        }

        void TickEvent(float seekElapsed) {
            if (activeEvent == HS_RoundEvent.None) {
                if (plannedEvent != HS_RoundEvent.None && seekElapsed >= plannedAfter) StartEvent(plannedEvent);
                return;
            }
            if (activeEvent == HS_RoundEvent.Shuffle) CheckShuffle();
            if (activeEvent == HS_RoundEvent.Freeze) CheckFreeze();
            if (activeEvent != HS_RoundEvent.None && Time.time >= eventEndsAt) EndEvent(false);
        }

        void StartEvent(HS_RoundEvent kind) {
            plannedEvent = HS_RoundEvent.None;
            // The gold pumpkin needs a spot on the map: without one the round simply has no event.
            if (kind == HS_RoundEvent.Golden && !SpawnGoldenPumpkin()) return;
            activeEvent = lastEvent = kind;
            int seconds = events.SecondsOf(kind);
            eventEndsAt = Time.time + seconds;
            if (kind == HS_RoundEvent.Shuffle) {
                shuffleRooms.Clear();
                shuffled.Clear();
                foreach (var pair in roles)
                    if (pair.Value == HS_Role.Hider && TryGetLiveCharacter(pair.Key, out LocalCharacter hider))
                        shuffleRooms[pair.Key] = map.AreaAt(hider.transform.position);
            }
            if (kind == HS_RoundEvent.Freeze) {
                freezeSpots.Clear();
                frozeMoved.Clear();
                frozeNear.Clear();
                freezeArmed = false;
                freezeArmsAt = Time.time + events.freezeGraceSeconds;
            }
            if (kind == HS_RoundEvent.Frenzy) ApplyAll();
            InstanceFinder.ServerManager.Broadcast(new HS_EventBroadcast { round = round, kind = kind, started = true, seconds = seconds });
            // No chat line: the HUD's alert and event chip announce it.
            MarkDirty();
        }

        /// <summary>A hider who reaches a room other than the one they started the shuffle in is paid once.</summary>
        void CheckShuffle() {
            foreach (var pair in shuffleRooms) {
                if (shuffled.Contains(pair.Key) || RoleOf(pair.Key) != HS_Role.Hider || !TryGetLiveCharacter(pair.Key, out LocalCharacter hider)) continue;
                string room = map.AreaAt(hider.transform.position);
                if (room.Length == 0 || room == pair.Value) continue;
                shuffled.Add(pair.Key);
                AddFeaturedPoints(pair.Key, scoring.shufflePoints, HS_RoundEvent.Shuffle, "Changed rooms", "Changed rooms x2");
            }
        }

        /// <summary>
        /// Freeze, once the grace is over: notes where every hider stands, then pings (once) each one who drifts
        /// from there, and marks the still ones a seeker comes near (only they are paid). Hiders found meanwhile
        /// drop out; blended hiders are rooted, so they never move.
        /// </summary>
        void CheckFreeze() {
            if (Time.time < freezeArmsAt) return;
            if (!freezeArmed) {
                freezeArmed = true;
                foreach (var pair in roles)
                    if (pair.Value == HS_Role.Hider && TryGetLiveCharacter(pair.Key, out LocalCharacter hider))
                        freezeSpots[pair.Key] = hider.transform.position;
                return;
            }
            seekerSpots.Clear();
            foreach (var pair in roles)
                if (Seeks(pair.Value) && TryGetLiveCharacter(pair.Key, out LocalCharacter seeker)) seekerSpots.Add(seeker.transform.position);
            foreach (var pair in freezeSpots) {
                if (frozeMoved.Contains(pair.Key) || RoleOf(pair.Key) != HS_Role.Hider || !TryGetLiveCharacter(pair.Key, out LocalCharacter hider)) continue;
                Vector3 now = hider.transform.position;
                if (HS_RoundEnd.MovedDuringFreeze(pair.Value, now, events.freezeMoveTolerance)) {
                    frozeMoved.Add(pair.Key);
                    NetworkConnection mover = pair.Key;
                    SendPing(new List<Vector3> { HS_Rules.Blur(now, random) }, HS_Rules.MovedWarning, other => other.Key == mover);
                    continue;
                }
                if (HS_RoundEnd.AnyWithin(now, seekerSpots, events.freezeNearRange)) frozeNear.Add(pair.Key);
            }
        }

        /// <summary>Pays every hider who held still through the Freeze while a seeker came near, and is still hiding.</summary>
        void PayStillHiders() {
            if (!freezeArmed) return;
            foreach (var pair in freezeSpots) {
                if (!pair.Key.IsActive || !HS_RoundEnd.HeldStillThroughFreeze(frozeMoved.Contains(pair.Key), RoleOf(pair.Key) == HS_Role.Hider, frozeNear.Contains(pair.Key))) continue;
                PlayerProgress.Modify<HS_SaveData>(pair.Key, save => save.freezesHeld++);
                AddFeaturedPoints(pair.Key, scoring.freezePoints, HS_RoundEvent.Freeze, "Held still", "Held still x2");
            }
        }

        /// <summary>
        /// Ends the running event. A shuffle that ran its course pings every hider who stayed put; a freeze, even one
        /// cut short by the round's end, pays every hider who held still near a seeker (before the event is cleared,
        /// so its featured double still applies); a gold pumpkin nobody took goes out.
        /// </summary>
        void EndEvent(bool roundOver) {
            HS_RoundEvent kind = activeEvent;
            if (kind == HS_RoundEvent.None) return;
            if (kind == HS_RoundEvent.Freeze) PayStillHiders();
            if (kind == HS_RoundEvent.Midnight && !roundOver) StrikeMidnight();
            activeEvent = HS_RoundEvent.None;
            if (kind == HS_RoundEvent.Shuffle && !roundOver) PingStayers();
            if (kind == HS_RoundEvent.Golden) PutOutGoldenPumpkin();
            if (kind == HS_RoundEvent.Frenzy) ApplyAll();
            InstanceFinder.ServerManager.Broadcast(new HS_EventBroadcast { round = round, kind = kind, started = false });
            MarkDirty();
        }

        /// <summary>
        /// Twelve o'clock (the Midnight event ran its course): every hider shut in a closet is paid (doubled on the Witching
        /// Hour), every hider out in the open is pinged to the seekers, and a blended hider is left alone.
        /// </summary>
        void StrikeMidnight() {
            var positions = new List<Vector3>();
            var pinged = new HashSet<NetworkConnection>();
            foreach (var pair in roles) {
                if (!pair.Key.IsActive || !TryGetLiveCharacter(pair.Key, out LocalCharacter hider)) continue;
                Vector3 at = hider.transform.position;
                switch (HS_RoundEnd.AtMidnight(pair.Value == HS_Role.Hider, InShutCloset(at), IsBlended(pair.Key))) {
                    case HS_RoundEnd.MidnightFate.Paid:
                        NetworkConnection safe = pair.Key;
                        PlayerProgress.Modify<HS_SaveData>(safe, save => save.midnightsSafe++);
                        AddFeaturedPoints(safe, scoring.midnightPoints, HS_RoundEvent.Midnight, "Safe at midnight", "Safe at midnight x2");
                        break;
                    case HS_RoundEnd.MidnightFate.Pinged:
                        positions.Add(HS_Rules.Blur(at, random));
                        pinged.Add(pair.Key);
                        break;
                }
            }
            SendPing(positions, HS_Rules.MidnightWarning, pair => pinged.Contains(pair.Key));
        }

        /// <summary>Whether <paramref name="position"/> is inside a walk-in hiding spot whose door is shut.</summary>
        bool InShutCloset(Vector3 position) {
            for (int i = 0; i < DoorCount; i++) {
                HS_HideDoor door = map.doors[i];
                if (door != null && !door.IsOpen && door.Contains(position)) return true;
            }
            return false;
        }

        void PingStayers() {
            var positions = new List<Vector3>();
            var stayers = new HashSet<NetworkConnection>();
            foreach (var pair in shuffleRooms) {
                if (!HS_RoundEnd.PingedAfterShuffle(shuffled.Contains(pair.Key), RoleOf(pair.Key) == HS_Role.Hider, IsBlended(pair.Key))
                    || !TryGetLiveCharacter(pair.Key, out LocalCharacter hider)) continue;
                positions.Add(HS_Rules.Blur(hider.transform.position, random));
                stayers.Add(pair.Key);
            }
            SendPing(positions, HS_Rules.PingWarning, pair => stayers.Contains(pair.Key));
        }

        /// <summary>The round is over: end whatever runs (without its penalty) and forget the plan.</summary>
        void StopEvent() {
            plannedEvent = HS_RoundEvent.None;
            EndEvent(true);
        }
    }
}
