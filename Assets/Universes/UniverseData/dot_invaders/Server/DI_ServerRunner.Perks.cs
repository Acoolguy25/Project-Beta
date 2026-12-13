#if UNITY_SERVER
using System.Collections.Generic;
using FishNet.Connection;
using RyanAssets.DataService;
using RyanAssets.Retention;
using RyanAssets.Server.ServerCore;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Requests;
using UnityEngine;
using Channel = FishNet.Transporting.Channel;

namespace Universes.UniverseData.dot_invaders {
    // Commander perks (unlocked by level, equipped between matches) and the once-per-match abilities.
    public sealed partial class DI_ServerRunner {
        /// <summary>Shortest time between two perk requests from one client that are answered (seconds).</summary>
        const float PerkRequestInterval = 0.2f;

        /// <summary>A team's once-per-match ability: which one, whether it was used and when it stops.</summary>
        sealed class AbilityState {
            public DI_AbilityKind kind = DI_AbilityKind.Overdrive;
            public bool used;
            /// <summary>Match time (<see cref="matchElapsed"/>) at which it stops.</summary>
            public float endsAt;
        }

        // Effects locked in for each player team when it entered the match.
        readonly Dictionary<int, DI_PerkEffects> teamEffects = new();
        // Teams that carry an ability this match.
        readonly Dictionary<int, AbilityState> abilities = new();
        // Players whose loadout waits for their save to load.
        readonly HashSet<int> loadoutPending = new();
        readonly Dictionary<int, float> nextPerkRequestTime = new();
        readonly List<int> runningTeamsScratch = new();

        DI_PerkEffects EffectsOf(int teamId) =>
            teamId >= 0 && teamEffects.TryGetValue(teamId, out DI_PerkEffects effects) ? effects : DI_PerkEffects.None;

        /// <summary>Training multiplier of a team's bases: its perks and a running Overdrive.</summary>
        float TeamProductionMultiplier(int teamId) =>
            EffectsOf(teamId).production * (OverdriveRunning(teamId) ? overdrive.productionMultiplier : 1f);

        bool OverdriveRunning(int teamId) => AbilityRunning(teamId, DI_AbilityKind.Overdrive);

        /// <summary>Attackers needed per defender, extra, while the team's Bulwark stands.</summary>
        float BulwarkMultiplier(int teamId) => AbilityRunning(teamId, DI_AbilityKind.Bulwark) ? bulwark.defenceMultiplier : 1f;

        /// <summary>Troop speed multiplier, extra, while the team's Blitz runs.</summary>
        float BlitzMultiplier(int teamId) => AbilityRunning(teamId, DI_AbilityKind.Blitz) ? blitz.speedMultiplier : 1f;

        bool AbilityRunning(int teamId, DI_AbilityKind kind) =>
            abilities.TryGetValue(teamId, out AbilityState state) && state.kind == kind && state.used && matchElapsed < state.endsAt;

        float LockedSecondsOf(DI_AbilityKind kind) => kind switch {
            DI_AbilityKind.RallyCry => rally.lockedSeconds,
            DI_AbilityKind.Bulwark => bulwark.lockedSeconds,
            DI_AbilityKind.Blitz => blitz.lockedSeconds,
            _ => overdrive.lockedSeconds,
        };

        float DurationOf(DI_AbilityKind kind) => kind switch {
            DI_AbilityKind.RallyCry => rally.showSeconds,
            DI_AbilityKind.Bulwark => bulwark.seconds,
            DI_AbilityKind.Blitz => blitz.seconds,
            _ => overdrive.seconds,
        };

        /// <summary>
        /// Everything the player brings into a match: the level perks they picked (P) plus the shop perk and
        /// ability they bought and wear. A shop ability replaces a level one (a team carries one ability).
        /// </summary>
        List<string> MatchLoadoutOf(NetworkConnection connection) {
            List<string> loadout = LoadoutOf(connection);
            if (shop == null)
                return loadout;
            foreach (string id in shop.Equipped(connection, DI_Shop.PerkSlot))
                loadout.Add(id);
            foreach (string id in shop.Equipped(connection, DI_Shop.AbilitySlot)) {
                loadout.RemoveAll(other => DI_Perks.Find(other)?.Effects.ability is { } kind && kind != DI_AbilityKind.None);
                loadout.Add(id);
            }
            return loadout;
        }

        /// <summary>The player's saved loadout as their level allows it (empty while their save loads).</summary>
        List<string> LoadoutOf(NetworkConnection connection) {
            if (retention == null || !retention.IsReady(connection) || !PlayerProgress.TryGet(connection, out DI_SaveData save))
                return new List<string>();
            return DI_Perks.Sanitize(save.perks, retention.LevelOf(connection));
        }

        /// <summary>Locks the player's perks in for this match; waits for their save if it is still loading.</summary>
        void ApplyLoadout(NetworkConnection connection, int teamId) {
            if (retention == null || !retention.IsReady(connection)) {
                loadoutPending.Add(connection.ClientId);
                return;
            }
            loadoutPending.Remove(connection.ClientId);
            ApplySkins(connection, teamId);
            DI_PerkEffects effects = DI_Perks.EffectsOf(MatchLoadoutOf(connection));
            teamEffects[teamId] = effects;
            if (effects.startTroops > 0) {
                foreach (BaseState state in bases)
                    if (state.ownerClientId == connection.ClientId) {
                        state.troops += effects.startTroops;
                        break;
                    }
            }
            if (effects.ability != DI_AbilityKind.None)
                abilities[teamId] = new AbilityState { kind = effects.ability };
            else
                abilities.Remove(teamId);
        }

        /// <summary>A save that loaded just after the match began still brings its perks, inside a short window.</summary>
        void ApplyLateLoadout(NetworkConnection connection) {
            RefreshEnteredRating(connection);
            if (!loadoutPending.Remove(connection.ClientId))
                return;
            if (!matchInProgress || matchElapsed > lateLoadoutSeconds || !playerTeams.TryGetValue(connection.ClientId, out int team) ||
                !dotInvadersTeams.Contains(team))
                return;
            ApplyLoadout(connection, team);
            BroadcastState();
        }

        void OnPerkRequest(NetworkConnection connection, DI_PerkRequest request, Channel channel) {
            if (!connection.IsValid || retention == null || !retention.IsReady(connection))
                return;
            float now = Time.unscaledTime;
            if (nextPerkRequestTime.TryGetValue(connection.ClientId, out float next) && now < next)
                return;
            nextPerkRequestTime[connection.ClientId] = now + PerkRequestInterval;
            List<string> loadout = DI_Perks.Sanitize(request.perks, retention.LevelOf(connection));
            PlayerProgress.Modify<DI_SaveData>(connection, save => save.perks = new List<string>(loadout));
            SendProfile(connection);
        }

        /// <summary>
        /// A newly unlocked perk goes straight into a free slot. No chat line: the summary card's "Unlocked" panel
        /// and the perk chip (which appears with the first perk) already tell the player.
        /// </summary>
        void OnUnlocked(NetworkConnection connection, UnlockDefinition unlock) {
            if (DI_Perks.Find(unlock.id) is { } perk) {
                List<string> loadout = LoadoutOf(connection);
                if (!loadout.Contains(perk.Id) && loadout.Count < DI_Perks.SlotsAt(retention.LevelOf(connection))) {
                    loadout.Add(perk.Id);
                    PlayerProgress.Modify<DI_SaveData>(connection, save => save.perks = new List<string>(loadout));
                }
            } else if (unlock.id != DI_Perks.SecondSlot) {
                return;
            }
            SendProfile(connection);
        }

        void OnAbilityRequest(NetworkConnection connection, DI_AbilityRequest request, Channel channel) {
            if (!matchInProgress || !connection.IsValid || !playerTeams.TryGetValue(connection.ClientId, out int team) ||
                AbilityStateOf(team) != DI_AbilityState.Ready)
                return;
            AbilityState state = abilities[team];
            state.used = true;
            state.endsAt = matchElapsed + DurationOf(state.kind);
            if (state.kind == DI_AbilityKind.RallyCry)
                ReinforceTeam(team);
            CountStat(connection.ClientId, DI_Retention.Stats.AbilitiesUsed);
            // No chat line: the rings on the team's bases and the caption show it.
            BroadcastState();
        }

        /// <summary>Rally Cry: every base of the team gains a share of its garrison at once, up to its capacity.</summary>
        void ReinforceTeam(int teamId) {
            foreach (BaseState state in bases) {
                if (state.teamId != teamId || state.isTurret)
                    continue;
                int gain = Mathf.Max(rally.minimumTroops, Mathf.RoundToInt(state.troops * rally.garrisonShare));
                state.troops = Mathf.Max(state.troops, Mathf.Min(state.troops + gain, Capacity(state)));
            }
        }

        DI_AbilityState AbilityStateOf(int teamId) {
            if (teamId < 0 || !abilities.TryGetValue(teamId, out AbilityState state))
                return DI_AbilityState.None;
            if (!state.used)
                return matchElapsed < LockedSecondsOf(state.kind) ? DI_AbilityState.Locked : DI_AbilityState.Ready;
            return matchElapsed < state.endsAt ? DI_AbilityState.Active : DI_AbilityState.Spent;
        }

        DI_AbilityKind AbilityKindOf(int teamId) =>
            teamId >= 0 && abilities.TryGetValue(teamId, out AbilityState state) ? state.kind : DI_AbilityKind.None;

        float AbilitySecondsOf(int teamId, DI_AbilityState state) => state switch {
            DI_AbilityState.Active => Mathf.Max(0f, abilities[teamId].endsAt - matchElapsed),
            DI_AbilityState.Locked => Mathf.Max(0f, LockedSecondsOf(abilities[teamId].kind) - matchElapsed),
            _ => 0f,
        };

        /// <summary>Teams whose ability of <paramref name="kind"/> is running right now.</summary>
        int[] RunningTeams(DI_AbilityKind kind) {
            runningTeamsScratch.Clear();
            foreach (KeyValuePair<int, AbilityState> entry in abilities)
                if (entry.Value.kind == kind && entry.Value.used && matchElapsed < entry.Value.endsAt)
                    runningTeamsScratch.Add(entry.Key);
            return runningTeamsScratch.ToArray();
        }

        /// <summary>Forgets everything perks, rating and the kit tracked for the match that is ending.</summary>
        void ClearMatchProgression() {
            teamEffects.Clear();
            abilities.Clear();
            ClearSkins();
            loadoutPending.Clear();
            ClearRatingState();
        }

        void ForgetPlayerProgression(int clientId) {
            loadoutPending.Remove(clientId);
            nextPerkRequestTime.Remove(clientId);
            ratedPlayers.Remove(clientId);
        }
    }
}
#endif
