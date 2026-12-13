#if UNITY_SERVER
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Connection;
using RyanAssets.DataService;
using RyanAssets.Server.ServerCore;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Global;
using RyanAssets.Shared.Requests;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    // Match end conditions, winner announcement and state broadcast.
    public sealed partial class DI_ServerRunner {
        void CheckEndConditions() {
            if (!matchInProgress || bases.Count == 0)
                return;

            int survivor = FindSoleSurvivingTeam();
            if (survivor != -2)
                CompleteMatch(survivor);
        }

        // -2 means contested, -1 means no survivors. Neutral bases do not compete.
        int FindSoleSurvivingTeam() {
            int survivor = -1;
            foreach (BaseState state in bases) {
                if (state.teamId < 0)
                    continue;
                if (survivor >= 0 && survivor != state.teamId)
                    return -2;
                survivor = state.teamId;
            }
            foreach (DotState dot in dots) {
                if (dot.teamId < 0)
                    continue;
                if (survivor >= 0 && survivor != dot.teamId)
                    return -2;
                survivor = dot.teamId;
            }
            return survivor;
        }

        void CheckEliminatedTeams() {
            foreach (int teamId in dotInvadersTeams) {
                if (announcedEliminations.Contains(teamId) || HasTeamPresence(teamId))
                    continue;

                announcedEliminations.Add(teamId);
                RecordElimination(teamId);
                CreditElimination(teamId);
                SendTeamChatMessage(teamId, "eliminated.");
            }
        }

        bool HasTeamPresence(int teamId) {
            for (int i = 0; i < bases.Count; i++) {
                if (bases[i].teamId == teamId)
                    return true;
            }
            for (int i = 0; i < dots.Count; i++) {
                if (dots[i].teamId == teamId)
                    return true;
            }
            return false;
        }

        /// <summary>The team with the best board score (see <see cref="TeamScore"/>), or -1 on a tie.</summary>
        int DetermineLeadingTeam() {
            int leader = -1;
            long bestScore = long.MinValue;
            bool tied = false;
            foreach (int team in dotInvadersTeams) {
                if (!HasTeamPresence(team))
                    continue;
                long score = TeamScore(team);
                if (score > bestScore) {
                    leader = team;
                    bestScore = score;
                    tied = false;
                } else if (score == bestScore) {
                    tied = true;
                }
            }
            return tied ? -1 : leader;
        }

        void CompleteMatch(int winnerTeamId) {
            if (!matchInProgress)
                return;

            CheckEliminatedTeams();
            matchInProgress = false;
            winningTeamId = winnerTeamId;
            for (int i = 0; i < bases.Count; i++)
                ClearSend(bases[i]);
            // A bounty still up when the match ends simply lapses.
            ResetBounty();

            // Rewards (XP and gold) are paid through the retention kit's summary card.
            RecordMatchProgress(winnerTeamId);
            // The winner is named in the top bar and on the banner, so chat stays quiet here.

            UpdateTopMessage();
            BroadcastState();
        }

        void SendTeamChatMessage(int teamId, string message) => SendMatchChat($"{ColoredTeamName(teamId)} {message}");

        /// <summary>A system chat line about the current match; the next board starts under a divider.</summary>
        void SendMatchChat(string message) {
            matchChatPosted = true;
            ServerChat.SendSystemMessage(new SystemMessageBroadcast(message, SystemMessageSource.CustomMessage));
        }

        /// <summary>
        /// A faint rule between the last match's lines and the next board's, so old eliminations are not
        /// read as new ones. Only sent when the last match said anything.
        /// </summary>
        void SeparateMatchChat() {
            if (!matchChatPosted)
                return;
            matchChatPosted = false;
            ServerChat.SendSystemMessage(new SystemMessageBroadcast(
                TeamConfig.ColorRichText(DI_Rules.ChatDivider, DI_Rules.ChatMutedColor), SystemMessageSource.CustomMessage));
        }

        /// <summary>"BLUE TEAM" in the team's readable colour, for chat lines.</summary>
        static string ColoredTeamName(int teamId) =>
            TeamConfig.ColorRichText(GetDotInvadersTeamName(teamId, teamId >= NpcTeamIdStart),
                DI_Rules.Readable(DI_Rules.TeamDisplayColor(teamId), DI_Rules.DefaultMinTeamLuminance));

        static string GetDotInvadersTeamName(int teamId, bool npc) {
            string name = DI_Rules.TeamColorName(teamId).ToUpperInvariant();
            return npc ? $"{name} BOT" : name;
        }

        void UpdateTopMessage() => SetTopMessage(TopMessageText());

        // The top bar only names the board: the clock is in the HUD strip, and the result is on the
        // banner and the summary card.
        string TopMessageText() => layout.title;

        // Leaderboard hook: each player's team standing (bases held and troops stationed in them).
        void UpdateLeaderboard() {
            int basesIndex = SharedGlobalEvents.GetLeaderboardIndex(BasesColumn);
            int troopsIndex = SharedGlobalEvents.GetLeaderboardIndex(TroopsColumn);
            int ratingIndex = SharedGlobalEvents.GetLeaderboardIndex(RatingColumn);
            if (basesIndex < 0 && troopsIndex < 0 && ratingIndex < 0)
                return;

            foreach (PlayerData player in PlayerData.Players.Values) {
                int baseTotal = 0;
                int troopTotal = 0;
                if (player.Owner.IsValid && playerTeams.TryGetValue(player.Owner.ClientId, out int teamId)) {
                    for (int i = 0; i < bases.Count; i++) {
                        if (bases[i].teamId != teamId)
                            continue;
                        baseTotal++;
                        troopTotal += bases[i].troops;
                    }
                }

                SetLeaderboardValue(player, basesIndex, baseTotal);
                SetLeaderboardValue(player, troopsIndex, troopTotal);
                if (player.Owner.IsValid)
                    SetLeaderboardValue(player, ratingIndex, RatingOf(player.Owner));
            }
        }

        static void SetLeaderboardValue(PlayerData player, int index, int value) {
            if (index >= 0 && index < player.leaderboard.Count && player.leaderboard[index] != value)
                player.leaderboard[index] = value;
        }

        void BroadcastState() {
            if (!initialized || !InstanceFinder.IsServerStarted)
                return;

            UpdateLeaderboard();
            DI_StateBroadcast state = CreateState();
            foreach (NetworkConnection connection in InstanceFinder.ServerManager.Clients.Values) {
                if (!connection.IsActive || !connection.IsAuthenticated)
                    continue;

                state.yourClientId = connection.ClientId;
                state.yourTeamId = playerTeams.TryGetValue(connection.ClientId, out int teamId) ? teamId : -1;
                state.yourSummary = matchSummaries.TryGetValue(connection.ClientId, out DI_MatchSummary summary)
                    ? summary : default;
                DI_AbilityState ability = AbilityStateOf(state.yourTeamId);
                state.yourAbilityState = (int)ability;
                state.yourAbilityKind = (int)AbilityKindOf(state.yourTeamId);
                state.yourAbilitySeconds = ability == DI_AbilityState.None ? 0f : AbilitySecondsOf(state.yourTeamId, ability);
                state.yourMatchRated = IsRated(connection.ClientId);
                InstanceFinder.ServerManager.Broadcast(connection, state);
            }
            // Clashes are events, not state: each one is sent in exactly one snapshot.
            clashPositions.Clear();
        }

        DI_StateBroadcast CreateState() {
            int baseCount = bases.Count;
            int linkCount = links.Count;
            int dotCount = dots.Count;

            var state = new DI_StateBroadcast {
                revision = ++revision,
                yourTeamId = -1,
                secondsRemaining = secondsRemaining,
                matchEnded = initialized && !matchInProgress,
                winningTeamId = winningTeamId,
                npcIntelligence = npcIntelligence,
                turretRange = turretRange,
                turretFireRate = turretFireRate,
                maxCapacity = maxCapacity,
                moveSpeed = moveSpeed,
                superProductionSpeed = superProductionSpeed,
                superSpeedupSeconds = superSpeedupSeconds,
                superMaxCapacity = superMaxCapacity,
                productionSpeed = productionSpeed,
                sendInterval = sendInterval,
                speedBaseBonus = speedBaseBonus,
                npcAggression = npcAggression,
                baseSuperProducers = new bool[baseCount],
                baseProductionCharge = new float[baseCount],
                baseProductionRates = new float[baseCount],
                basePositions = new Vector2[baseCount],
                baseTroops = new int[baseCount],
                baseOwners = new int[baseCount],
                baseTeams = new int[baseCount],
                basePendingTroops = new int[baseCount],
                linkSources = new int[linkCount],
                linkTargets = new int[linkCount],
                dotIds = new int[dotCount],
                dotPositions = new Vector2[dotCount],
                dotTeams = new int[dotCount],
                baseTurrets = new bool[baseCount],
                turretShotSequences = new int[baseCount],
                turretShotPositions = new Vector2[baseCount],
                baseRoutes = new DI_Route[baseCount],
                baseSpeedBases = new bool[baseCount],
                baseFactories = new bool[baseCount],
                baseFortresses = new bool[baseCount],
                clashPositions = clashPositions.ToArray(),
                factoryMultiplier = factoryMultiplier,
                fortressMultiplier = fortressMultiplier,
                layoutId = layout.id,
                npcTierName = NpcTierName,
                overdriveTeams = RunningTeams(DI_AbilityKind.Overdrive),
                rallyTeams = RunningTeams(DI_AbilityKind.RallyCry),
                bulwarkTeams = RunningTeams(DI_AbilityKind.Bulwark),
                blitzTeams = RunningTeams(DI_AbilityKind.Blitz),
                skinTeams = teamSkinTeams,
                skinTrails = teamSkinTrails,
                skinShapes = teamSkinShapes,
                skinFlairs = teamSkinFlairs,
                baseWarpPartners = warpPartners,
                dotWarpGates = new int[dotCount],
                matchElapsed = matchElapsed,
            };
            WriteBounty(ref state);

            for (int i = 0; i < baseCount; i++) {
                state.basePositions[i] = bases[i].position;
                state.baseTroops[i] = bases[i].troops;
                state.baseOwners[i] = bases[i].ownerClientId;
                state.baseTeams[i] = bases[i].teamId;
                state.basePendingTroops[i] = bases[i].pendingTroops;
                state.baseTurrets[i] = bases[i].isTurret;
                state.baseSuperProducers[i] = bases[i].isSuperProducer;
                state.baseSpeedBases[i] = bases[i].isSpeedBase;
                state.baseFactories[i] = bases[i].isFactory;
                state.baseFortresses[i] = bases[i].isFortress;
                state.baseProductionCharge[i] = Mathf.Clamp01(bases[i].uninterruptedSeconds / superSpeedupSeconds);
                BaseState production = bases[i];
                state.baseProductionRates[i] = production.teamId >= 0 && !production.isTurret &&
                    production.pendingTroops == 0 && production.productionDelay <= 0f &&
                    production.troops < Capacity(production) && !HasOutgoingTroops(i) ? PublicProductionRate(production) : 0f;
                state.turretShotSequences[i] = bases[i].shotSequence;
                state.turretShotPositions[i] = bases[i].shotPosition;
                state.baseRoutes[i] = new DI_Route { baseIds = bases[i].pendingRoute };
            }

            foreach (DotState dot in dots) {
                if (dot.route == null || dot.route.Length < 2)
                    continue;
                int source = dot.route[0];
                if (bases[source].ownerClientId == dot.ownerClientId && state.baseRoutes[source].baseIds == null)
                    state.baseRoutes[source] = new DI_Route { baseIds = dot.route };
            }

            for (int i = 0; i < linkCount; i++) {
                state.linkSources[i] = links[i].x;
                state.linkTargets[i] = links[i].y;
            }

            for (int i = 0; i < dotCount; i++) {
                state.dotIds[i] = dots[i].id;
                state.dotPositions[i] = GetDotPosition(dots[i]);
                state.dotTeams[i] = dots[i].teamId;
                state.dotWarpGates[i] = IsWarping(dots[i]) ? dots[i].sourceBaseId : -1;
            }

            return state;
        }
    }
}
#endif
