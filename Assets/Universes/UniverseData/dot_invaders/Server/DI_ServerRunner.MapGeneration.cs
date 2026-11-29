#if UNITY_SERVER
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RyanAssets.DataService;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Requests;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    // Match setup: which board is played (rotation and the vote between matches) and building it.
    public sealed partial class DI_ServerRunner {
        // Seeds every generated board; boards differ every match even on the same layout.
        readonly System.Random boardRandom = new(unchecked(Environment.TickCount * 397 ^ DateTime.UtcNow.Ticks.GetHashCode()));
        DI_BoardLayout layout = DI_BoardLayouts.All[0];
        int layoutIndex = -1;
        // Chosen by the vote (or rotation) at the end of a match; survives the round reset.
        int nextLayoutIndex = -1;

        internal DI_BoardLayout Layout => layout;

        void InitializeMatch() => InitializeMatch(TakeNextLayout());

        void InitializeMatch(int boardIndex) {
            // Match bonuses come only from the newly generated bases.
            teamSpeedBases.Clear();
            playerDamageMultipliers.Clear();
            playerProductionMultipliers.Clear();
            simulationAccumulator = 0f;
            snapshotTimer = 0f;
            dots.Clear();
            npcTeams.Clear();
            playerTeams.Clear();
            dotInvadersTeams.Clear();
            announcedEliminations.Clear();
            clashPositions.Clear();
            matchRecords.Clear();
            matchSummaries.Clear();
            ClearMatchProgression();
            nextTeamId = 0;
            nextDotId = 0;
            revision = 0;
            winningTeamId = -1;
            matchElapsed = 0f;
            matchInProgress = false;
            ResetBounty();
            SeparateMatchChat();

            layoutIndex = Mathf.Clamp(boardIndex, 0, DI_BoardLayouts.All.Count - 1);
            layout = DI_BoardLayouts.All[layoutIndex];
            secondsRemaining = Mathf.Min(layout.matchSeconds, matchDurationSeconds);
            BuildBoard(layout, boardRandom.Next());
            initialized = true;

            ChooseNpcTier();
            foreach (PlayerData player in PlayerData.Players.Values)
                AssignPlayer(player);

            SpawnNpcTeams(layout.npcTeams);
            matchInProgress = true;
            BeginMatchForPlayers();
            UpdateTopMessage();
            BroadcastState();
        }

        /// <summary>The voted board, else the next one in rotation (a random one for the first match).</summary>
        int TakeNextLayout() {
            int count = DI_BoardLayouts.All.Count;
            int next = nextLayoutIndex >= 0 ? nextLayoutIndex
                : layoutIndex >= 0 ? (layoutIndex + 1) % count
                : boardRandom.Next(count);
            nextLayoutIndex = -1;
            return next;
        }

        /// <summary>Replaces the board with a fresh one generated from <paramref name="board"/>.</summary>
        void BuildBoard(DI_BoardLayout board, int seed) {
            DI_BoardPlan plan = DI_BoardGenerator.Generate(board, seed);
            bases.Clear();
            links.Clear();
            for (int i = 0; i < plan.Count; i++) {
                DI_BaseKind kind = plan.kinds[i];
                bases.Add(new BaseState {
                    position = plan.positions[i],
                    spawnable = plan.spawnable[i],
                    isTurret = kind == DI_BaseKind.Turret,
                    isSuperProducer = kind == DI_BaseKind.Super,
                    isSpeedBase = kind == DI_BaseKind.Speed,
                    isFactory = kind == DI_BaseKind.Factory,
                    isFortress = kind == DI_BaseKind.Fortress,
                    warpPartner = plan.warpPartners[i],
                });
            }
            links.AddRange(plan.links);
            warpPartners = (int[])plan.warpPartners.Clone();
        }

        /// <summary>
        /// Lets the players pick the next board from a few (never the one just played). Nobody voting, or a
        /// tie, falls back to a random top option; with nobody online the first option is simply played.
        /// </summary>
        async UniTask VoteNextBoardAsync(CancellationToken token) {
            // An admin already picked the next board (NextBoard): no vote, or it would overrule them.
            if (nextLayoutIndex >= 0)
                return;
            int[] options = DI_BoardLayouts.VoteOptions(boardVoteOptions, layoutIndex, boardRandom);
            if (options.Length == 0)
                return;
            if (boardVoteSeconds <= 0 || options.Length == 1 || GetActivePlayersCount() == 0) {
                nextLayoutIndex = options[0];
                return;
            }

            var titles = new string[options.Length];
            var descriptions = new string[options.Length];
            for (int i = 0; i < options.Length; i++) {
                DI_BoardLayout option = DI_BoardLayouts.All[options[i]];
                titles[i] = option.title;
                descriptions[i] = option.Describe();
            }
            VoteResult result = await ServerVote.StartDynamicVote(DI_BoardLayouts.VoteTitle, DI_BoardLayouts.VoteDescription, titles, descriptions,
                boardVoteSeconds, token);
            nextLayoutIndex = options[PickVotedOption(result)];
            // No chat line: the next board's name is in the top bar as soon as it starts.
        }

        /// <summary>The winning option, a random one among tied leaders, or the first when nobody voted.</summary>
        int PickVotedOption(VoteResult result) {
            if (result.winner >= 0)
                return result.winner;
            int top = result.TopVotes;
            if (top <= 0 || result.totals == null)
                return 0;
            int leaders = 0;
            foreach (int total in result.totals)
                if (total == top) leaders++;
            int pick = boardRandom.Next(leaders);
            for (int i = 0; i < result.totals.Length; i++)
                if (result.totals[i] == top && pick-- == 0)
                    return i;
            return 0;
        }

        /// <summary>Moves the next match to a board (NextBoard command); false for an unknown id.</summary>
        internal bool SetNextBoard(string boardId) {
            int index = DI_BoardLayouts.IndexOf(boardId);
            if (index < 0)
                return false;
            nextLayoutIndex = index;
            return true;
        }

        static bool IsSpecial(BaseState state) =>
            state.isTurret || state.isSuperProducer || state.isSpeedBase || state.isFactory || state.isFortress ||
            state.warpPartner >= 0;

        // The board's warp gates as sent to clients (DI_StateBroadcast.baseWarpPartners); fixed per board.
        int[] warpPartners = Array.Empty<int>();

        /// <summary>
        /// Board units of the leg from base <paramref name="a"/> to <paramref name="b"/> as troops travel it (a
        /// warp is <see cref="DI_Rules.WarpLegLength"/> long). Movement, routing and bot timing all use this.
        /// </summary>
        float LegLength(int a, int b) =>
            bases[a].warpPartner == b ? DI_Rules.WarpLegLength : Vector2.Distance(bases[a].position, bases[b].position);

        /// <summary>True while <paramref name="dot"/> is inside a warp: it cannot clash or be shot.</summary>
        bool IsWarping(DotState dot) => bases[dot.sourceBaseId].warpPartner == dot.targetBaseId;

        int Capacity(BaseState state) => state.isSuperProducer ? superMaxCapacity : maxCapacity;

        /// <summary>
        /// Troops per second the base trains as everyone sees it: perks and Overdrive included, the
        /// admin's private player multiplier left out (it must not show in the shared snapshot).
        /// </summary>
        float PublicProductionRate(BaseState state) => (state.isSuperProducer
            ? DI_Rules.SuperProductionRate(state.uninterruptedSeconds, superProductionSpeed, superSpeedupSeconds)
            : DI_Rules.BaseProductionRate(productionSpeed, state.isFactory, factoryMultiplier)) *
            TeamProductionMultiplier(state.teamId);

        /// <summary>Every multiplier on a base's training: the admin's player multiplier, perks and Overdrive.</summary>
        float ProductionMultiplier(BaseState state) =>
            GetPlayerProductionMultiplier(state.ownerClientId) * TeamProductionMultiplier(state.teamId);

        /// <summary>Attackers this garrison needs per defender: fortress, the holder's defence perk and Bulwark.</summary>
        float DefenceOf(BaseState state) =>
            DI_Rules.DefenceMultiplier(state.isFortress, fortressMultiplier, EffectsOf(state.teamId).defence * BulwarkMultiplier(state.teamId));

        static void InterruptProduction(BaseState state) {
            state.uninterruptedSeconds = 0f;
            state.actionTimer = 0f;
        }
    }
}
#endif
