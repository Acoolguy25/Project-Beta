using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Connection;
using FishNet.Managing.Object;
using FishNet.Object;
using RyanAssets.Characters.Server;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Server.ServerCore;
using RyanAssets.Server.ServerFeatures;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Global;
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server
{
    [Serializable]
    public enum WV_ActiveGameState {
        Wave,
        AdvanceWave,
        FinishEnemiesOff,
        /// <summary>The flag is down. The round is over and only the epilogue is left to play.</summary>
        GameOver,
        /// <summary>Every wave was beaten with the flag standing. Only the victory epilogue is left.</summary>
        Victory
    }
    public partial class WV_ServerRunner : ServerRunner
    {
        // Where the flag and the commanders start comes from the round's map (WV_Battlefield).
        private const float SpawnRadius = 25f;
        [SerializeField]
        private StructureComponent[] _buildableStructures;
        [SerializeField]
        private WV_Flag _flagPrefab;
        [SerializeField]
        private WV_Economy _economyPrefab;
        [SerializeField]
        private int WaveNumber = -1;

        [SerializeField]
        [Tooltip("The soldier body every troop and wave enemy is built from. Only the first entry is " +
                 "used: each kind of troop is this body with its own weapon and build.")]
        private GameObject[] RobotNPC_Prefab;

        [Header("Waves")]
        [SerializeField]
        [Tooltip("How the waves grow. Each wave is built from its number, so the round gets harder " +
                 "every wave and new kinds of troop join as it goes.")]
        private WV_WaveTuning WaveTuning = new();

        /// <summary>Seconds between one enemy of a wave arriving and the next, so a wave streams in.</summary>
        private const float WaveSpawnSpacingSeconds = 0.6f;

        /// <summary>The wave currently being fought, for the top bar.</summary>
        private WV_Wave currentWave;

        /// <summary>Wave enemies killed this round (not cleared away by a reset), for the end-of-round summary.</summary>
        private int enemiesDefeated;

        /// <summary>Waves fully fought this round: the last one whose bounty was paid.</summary>
        private int wavesHeld;

        /// <summary>How long the victory message is held before the next round begins.</summary>
        private const int VictorySeconds = 12;

        /// <summary>
        /// Debug multiplier on how long every barracks, hangar, helipad, and airfield takes to turn
        /// out what was queued. Read once in <see cref="Awake"/>, so this runner is the single place
        /// a tester changes production pace.
        /// </summary>
        [SerializeField]
        [Tooltip("Editor only. Multiplies every production queue timer: 1 is the authored build " +
                 "time, 0.1 builds ten times faster, 3 makes a tank a real commitment.")]
        private DebugFloat DebugBuildDuration = new();

        // --- Debug shortcuts for testing a base without playing a round up to it. Each one is honoured
        // in the Editor only, so a shipped server always plays the tuned game whatever is left ticked.
        [Header("Debug (Editor only)")]
        [SerializeField]
        [Tooltip("Editor only. Every purchase - structures, units, troops, research - is free, and " +
                 "dying costs nothing.")]
        private DebugBool DebugInfiniteMoney = new(false);

        [SerializeField]
        [Tooltip("Editor only. Structures finish construction and production queues finish each " +
                 "item almost immediately. Overrides DebugBuildDuration.")]
        private DebugBool DebugInstantBuild = new(false);

        [SerializeField]
        [Tooltip("Editor only. Research completes the moment it is started.")]
        private DebugBool DebugInstantResearch = new(false);

        [SerializeField]
        [Tooltip("Editor only. Every technology starts each round already researched, so locked " +
                 "structures and units are available from the opening whistle.")]
        private DebugBool DebugAllResearched = new(false);

        private WV_Flag spawnedFlag;
        private WV_Economy spawnedEconomy;
        private WV_ServerEconomy serverEconomy;
        private WV_ServerArmy serverArmy;
        private WV_ServerTroops serverTroops;
        private bool flagDown;

        /// <summary>How long the defeat message is held before the next round begins.</summary>
        private const int GameOverSeconds = 8;

        [Header("Mode")]
        [SerializeField]
        [Tooltip("The rules alliances are decided by. Survival - every player allied against the " +
                 "waves - is the only mode.")]
        private WV_GameMode GameMode = WV_GameMode.Survival;

        public WV_ActiveGameState GameState;
        protected override void Awake() {
            base.Awake();
            // Alliances come from the mode: which side commanders and waves are on, and who may hurt
            // whom. Published before anything spawns so no entity starts life on an unknown side.
            WV_Alliances.Mode = GameMode;
            SharedGlobalEvents.TeamEnemies = WV_Alliances.BuildEnemyTable();
            ServerPlayerCharacter.CanSpawnFunction = CanSpawnFunction;
            ServerPlayerCharacter.SpawnLocationFunction = SpawnLocationFunction;

            foreach (StructureComponent structure in _buildableStructures)
                OfferStructure(structure);
            OfferGeneratedStructures();

            // The build economy and the unit roster are server-only behaviours, so they are attached
            // here rather than serialized on the runner prefab, which a client build also loads.
            serverEconomy = gameObject.AddComponent<WV_ServerEconomy>();
            serverArmy = gameObject.AddComponent<WV_ServerArmy>();
            serverTroops = gameObject.AddComponent<WV_ServerTroops>();
            serverTroops.Initialize(GetTroopPrefab());
            InitializeCampaign();

            // Applied here rather than read per timer so that a building which starts its queue
            // mid-round uses the same pace as one that started at the opening whistle. The economy
            // and research ledgers are respawned every round and pick their switches up as they open.
            ApplyDebugSettings();
            WV_ServerCommand.Register();
        }

        /// <summary>Adds one structure to the build menu every player sees, once.</summary>
        private static void OfferStructure(StructureComponent structure) {
            if (structure == null || structure.NetworkObject == null)
                return;
            ushort prefabId = structure.NetworkObject.PrefabId;
            if (!SharedGlobalEvents.Instance.Builds.Contains(prefabId))
                SharedGlobalEvents.Instance.Builds.Add(prefabId);
        }

        /// <summary>
        /// Offers every generated War Valley structure - any spawnable prefab carrying a construction
        /// phase - alongside the authored list.
        /// <para>
        /// The list on the scene's runner has to be re-wired by hand from the dedicated-server Editor
        /// whenever a structure is added, and the gate and shield generator were added without that
        /// step: they were fully built on the server side and never reachable from the build menu.
        /// FishNet already registers every generated prefab as spawnable, so reading that
        /// registration here makes a new structure buildable the moment its prefab exists.
        /// </para>
        /// </summary>
        private static void OfferGeneratedStructures() {
            PrefabObjects prefabs = InstanceFinder.NetworkManager != null
                ? InstanceFinder.NetworkManager.SpawnablePrefabs
                : null;
            if (prefabs == null)
                return;

            int count = prefabs.GetObjectCount();
            for (int id = 0; id < count; id++) {
                NetworkObject prefab = prefabs.GetObject(asServer: true, id);
                if (prefab != null
                    && prefab.GetComponent<WV_Constructable>() != null
                    && prefab.TryGetComponent(out StructureComponent structure))
                    OfferStructure(structure);
            }
        }

        /// <summary>
        /// Pushes the runner's debug switches into the systems that honour them. Each system holds
        /// its switch statically, the way <see cref="WV_ProductionBuilding.BuildDurationMultiplier"/>
        /// already did, so this runner stays the single place a tester flips them.
        /// </summary>
        private void ApplyDebugSettings() {
            bool instantBuild = DebugInstantBuild.Value;
            WV_ProductionBuilding.BuildDurationMultiplier = instantBuild ? 0f : DebugBuildDuration.Value;
            WV_Constructable.ConstructionDurationMultiplier = instantBuild ? 0f : 1f;
            WV_Economy.DebugInfiniteFunds = DebugInfiniteMoney.Value;
            WV_Research.InstantResearch = DebugInstantResearch.Value;
            WV_Research.StartFullyResearched = DebugAllResearched.Value;

            if (instantBuild || DebugInfiniteMoney.Value || DebugInstantResearch.Value || DebugAllResearched.Value)
                Debug.LogWarning(
                    $"War Valley debug: infinite money={DebugInfiniteMoney.Value}, instant build={instantBuild}, " +
                    $"instant research={DebugInstantResearch.Value}, all researched={DebugAllResearched.Value}.", this);
        }
        bool CanSpawnFunction(NetworkConnection conn) {
            //PlayerData.GetPlayerData(conn)
            return true;
        }
        Vector3 SpawnLocationFunction(NetworkConnection conn) {
            WV_Battlefield battlefield = WV_Battlefield.Active;
            if (battlefield == null) {
                Debug.LogError($"{nameof(WV_ServerRunner)}: no War Valley map is loaded to spawn {conn} on.", this);
                return Vector3.zero;
            }
            return ServerPathfinding.GetRandomPositionOnCircle(battlefield.CommanderSpawn, SpawnRadius);
        }
        protected override bool UpdateInGameBar(int durationLeft, bool interrupted) {
            // Account for wave index being zero-based
            switch (GameState) {
                case WV_ActiveGameState.Wave:
                    // Kept short: the client's wave banner and edge arrows carry the detail, and a
                    // long pill here would repeat the banner hanging just under it.
                    SetTopMessage((currentWave == null
                        ? $"Wave {WaveNumber + 1}"
                        : WV_WavePlan.DescribeTopBar(currentWave, AnnouncedWaveCount)));
                    break;
                case WV_ActiveGameState.AdvanceWave:
                    // The wave being fought and when the next one lands, in one short pill.
                    string current = IsEndless ? $"Wave {WaveNumber + 1}" : $"Wave {WaveNumber + 1}/{WaveTuning.WaveCount}";
                    // While raiders are still on the field the pill says so: a countdown alone read as
                    // "nothing is happening" with a fight going on off screen.
                    int raiders = GameCharacter.TeamCount(WV_Alliances.GetWaveSide());
                    if (raiders > 0)
                        current += raiders == 1 ? "  ·  1 raider left" : $"  ·  {raiders} raiders left";
                    // The last wave has no next one, so it shows no countdown: a timer there read as the
                    // round ending on its own.
                    SetTopMessage(!IsEndless && WaveNumber + 2 > WaveTuning.WaveCount
                        ? $"{current}  ·  final wave"
                        : $"{current}  ·  next in {durationLeft}s");
                    break;
                case WV_ActiveGameState.FinishEnemiesOff:
                    int npcs = GameCharacter.TeamCount(WV_Alliances.GetWaveSide());
                    SetTopMessage(npcs == 1 ? "Final wave  ·  1 raider left" : $"Final wave  ·  {npcs} raiders left");
                    return npcs > 0;
                case WV_ActiveGameState.GameOver:
                    // Returning false ends whichever countdown is running, so the round stops the
                    // moment the flag falls instead of playing out the rest of the wave timer.
                    SetTopMessage("Flag lost");
                    return false;
                case WV_ActiveGameState.Victory:
                    return false;
            }
            return true;
        }
        protected override void OnPlayerAdded(PlayerData playerData) {
            base.OnPlayerAdded(playerData);
            // The mode decides the side a commander fights for; ownership is carried by the display
            // half of the existing team setting rather than by a second parallel colour field. The
            // player list already tints names by display team, so a base and its owner's name match.
            int clientId = playerData.Owner != null && playerData.Owner.IsValid
                ? playerData.Owner.ClientId
                : WV_Owned.NoOwner;
            playerData.SetPlayerTeam(
                new TeamConfig(WV_Alliances.GetCommanderSide(clientId), WV_Rules.GetCommanderColor(clientId)));
            playerData.cameraTypes.Add(GameCameraType.ThirdPersonCamera);
            PlayerProgress.Load<WV_SaveData>(playerData, WV_SaveData.Universe).Forget();
            CampaignPlayerJoined(playerData);
        }
        protected override void OnCharacterAdded(LocalCharacter character) {
            base.OnCharacterAdded(character);
            //character.SetScale(UnityEngine.Random.Range(1f, 3f) * 5 * Vector3.one);

            // A commander who dies pays for it out of their war chest. Each respawn is a new
            // character, so this subscription lives and dies with the one it was made for.
            int clientId = character.Owner != null && character.Owner.IsValid
                ? character.Owner.ClientId
                : WV_Owned.NoOwner;
            void HandleCommanderDied(DamageType source, IEntity attacker) {
                character.OnDied -= HandleCommanderDied;
                // Being cleared away by a round reset or a despawn is housekeeping, not a death
                // the commander could have avoided.
                if (source is DamageType.Reset or DamageType.Despawn)
                    return;
                serverEconomy.ApplyDeathPenalty(clientId);
            }
            character.OnDied += HandleCommanderDied;
            serverShop?.CharacterAdded(character.Owner, character);
        }
        protected async UniTask<bool> StartTimerCountdown(int duration, CancellationToken token) {
            return await GameTimerCountdown(duration, token);
        }
        protected static Vector3 GetSpawnLocation(WV_Approach approach) => WV_WavePlan.GetEntrance(approach);
        /// <summary>
        /// The body every troop and wave enemy is built from. Each kind of troop is this soldier with
        /// a different weapon and build, so one authored prefab serves them all.
        /// </summary>
        protected GameObject GetTroopPrefab() {
            GameObject prefab = RobotNPC_Prefab != null && RobotNPC_Prefab.Length > 0 ? RobotNPC_Prefab[0] : null;
            if (prefab == null)
                Debug.LogError($"{nameof(WV_ServerRunner)} has no NPC prefab; no wave can spawn.", this);
            return prefab;
        }

        /// <summary>
        /// Spawns one enemy of <paramref name="kind"/> near <paramref name="center"/>, with the
        /// kind's weapon and build, health raised by the wave's health multiplier for how far into
        /// the round it is, and speed eased by the wave's march multiplier for the opening waves.
        /// </summary>
        protected void SpawnNpc(WV_TroopKind kind, Vector3 center, WV_Wave wave) {
            WV_TroopProfile profile = WV_TroopCatalog.Get(kind);
            SpawnNpc(kind, profile.DisplayName, WithMarchSpeed(profile.Build, wave), center, wave.HealthMultiplier);
        }

        /// <summary>Spawns a sapper: a <see cref="WV_Sappers.BodyKind"/> body carrying a charge for the nearest building.</summary>
        protected void SpawnSapper(Vector3 center, WV_Wave wave) {
            WV_TroopProfile profile = WV_TroopCatalog.Get(WV_Sappers.BodyKind);
            SpawnNpc(WV_Sappers.BodyKind, WV_Sappers.DisplayName, WithMarchSpeed(profile.Build, wave), center,
                wave.HealthMultiplier, isSapper: true);
        }

        /// <summary>Spawns a wave's boss: its kind's weapon on the boss's own, larger body and name.</summary>
        protected void SpawnBoss(WV_Wave wave, Vector3 center) {
            WV_WaveBoss boss = wave.Boss;
            SpawnNpc(boss.Kind, boss.DisplayName, WithMarchSpeed(boss.Build, wave), center,
                wave.HealthMultiplier * boss.HealthMultiplier, isBoss: true);
        }

        /// <summary>The build with its speed scaled by the wave's march multiplier (1 after the opening waves).</summary>
        private CharacterBuild WithMarchSpeed(CharacterBuild build, WV_Wave wave) {
            build = build.OrStandard;
            build.SpeedMultiplier *= wave.MarchSpeedMultiplier;
            // A front's plating (Iron Storm) makes every enemy of the day bigger, so the day shows on the field.
            build.Proportions *= Mathf.Max(0.5f, frontEffect.EnemyScale);
            return build;
        }

        private void SpawnNpc(WV_TroopKind kind, string displayName, CharacterBuild build, Vector3 center,
            float healthMultiplier, bool isBoss = false, bool isSapper = false) {
            GameObject prefab = GetTroopPrefab();
            if (prefab == null)
                return;

            if (!WV_NavAreas.TryFindSpawnPosition(center, SpawnRadius, WV_NavAreas.GetAreaMask(WV_Alliances.GetWaveSide()), out Vector3 spawnLocation))
                Debug.LogWarning($"War Valley: no NavMesh near the enemy spawn at {center}; the wave's units may be stranded.", this);
            LocalNPC npc = ServerNPC.SpawnNPC(prefab, location: spawnLocation);
            GameCharacter character = npc.GetComponent<GameCharacter>();
            character.SetTeam(new TeamConfig(WV_Alliances.GetWaveSide()));
            character.DisplayName = displayName;
            // The robot body picks a random paint on spawn, which left a wave in every colour.
            // Every invader carries its side's one colour, the way a commander's troops carry theirs.
            RobotColor robotColor = npc.GetComponent<RobotColor>();
            if (robotColor != null)
                robotColor.ApplyColor(WV_Alliances.GetWaveSide());
            // The body - proportions, health, speed, damage - comes from the kind's build, and the
            // wave's own health growth scales the base it is applied to.
            character.ApplyBuild(
                build,
                (long)Mathf.Round(WV_TroopCatalog.BaseHealth * Mathf.Max(0.1f, healthMultiplier)));
            // Waves may break through walls and gates but never use a gate's own passage.
            WV_NavAreas.Apply(npc.agent, character.GetTeam());
            WV_NavAreas.PlaceOnNavMesh(npc.agent, spawnLocation);
            // The weapon half is attached before the brain so the loadout is settled before either
            // component's first frame.
            WV_NpcCombat.Attach(npc.gameObject, kind);
            if (isSapper)
                WV_Sapper.Attach(npc.gameObject);
            npc.gameObject.AddComponent<WV_NPC>();
            // A body that never leaves keeps counting toward the wave that is supposed to be over.
            WV_Corpses.DespawnWhenDead(this, character);
            character.OnDied += (DamageType source, IEntity sourceEntity) =>
            {
                if (source is not (DamageType.Reset or DamageType.Despawn)) {
                    enemiesDefeated++;
                    CreditKill(sourceEntity, isBoss);
                }
                if (GameState == WV_ActiveGameState.FinishEnemiesOff) {
                    RefreshInGameBar();
                }
            };
        }

        /// <summary>
        /// Streams a wave onto the field. Each group of one kind comes along the approach the wave
        /// plan gave it, so most waves press from more than one side, and enemies arrive a few a
        /// second (faster for a blitz, slower for a siege) rather than all in one frame. A boss
        /// marches at the head of the first group.
        /// </summary>
        protected async UniTask SpawnWaveAsync(WV_Wave wave, CancellationToken token) {
            TimeSpan spacing = TimeSpan.FromSeconds(WaveSpawnSpacingSeconds * wave.SpawnSpacingMultiplier);
            int sappersLeft = wave.SapperCount;
            for (int groupIndex = 0; groupIndex < wave.Groups.Count; groupIndex++) {
                WV_WaveGroup group = wave.Groups[groupIndex];
                Vector3 center = GetSpawnLocation(wave.Approaches[groupIndex]);
                if (groupIndex == 0 && wave.Boss != null && !flagDown && !token.IsCancellationRequested)
                    SpawnBoss(wave, center);
                // The day's front may put extra heavies at the head of every wave (Iron Storm).
                if (groupIndex == 0 && !flagDown && !token.IsCancellationRequested) {
                    for (int heavy = 0; heavy < frontEffect.ExtraHeavies; heavy++)
                        SpawnNpc(WV_TroopKind.Punk, center, wave);
                }
                for (int i = 0; i < group.Count; i++) {
                    // Backpressure prevents fast countdowns from accumulating an unwinnable army.
                    while (!flagDown && !token.IsCancellationRequested
                        && GameCharacter.TeamCount(WV_Alliances.GetWaveSide()) >= Math.Max(1, WaveTuning.MaxActiveEnemies)) {
                        bool waitCancelled = await UniTask.Delay(500, cancellationToken: token)
                            .SuppressCancellationThrow();
                        if (waitCancelled)
                            return;
                    }
                    if (flagDown || token.IsCancellationRequested)
                        return;
                    // A Demolition wave's charges go to its first runners, so the sappers lead the escort in.
                    if (group.Kind == WV_Sappers.BodyKind && sappersLeft > 0) {
                        sappersLeft--;
                        SpawnSapper(center, wave);
                    } else {
                        SpawnNpc(group.Kind, center, wave);
                    }
                    bool cancelled = await UniTask.Delay(spacing, cancellationToken: token)
                        .SuppressCancellationThrow();
                    if (cancelled)
                        return;
                }
            }
        }

        protected override async UniTask StartAsync(CancellationToken token) {
            await base.StartAsync(token);

            // Enabled before the economy opens accounts so the column exists by the time balances
            // are first published, and so players joining later are given the matching row.
            SetLeaderboardEnabled(WV_Rules.FundsLeaderboard, true);

            PrepareBattlefield();
            SpawnEconomy();
            SpawnFlag();
            BeginCampaignRound();

            SharedGlobalEvents.Instance.CanBuild.Value = true;
            // The commanders pick the round's tier while they start building; the preparation
            // countdown begins once it is settled.
            await ChooseDifficulty(token);
            if (token.IsCancellationRequested)
                return;
            ApplyDifficulty();
            // The front and tier are on the briefing banner and the campaign card; the pill is the timer.
            await TimerCountdown("First wave in {0}s", Math.Max(5, WaveTuning.PreparationSeconds), token);
            if (token.IsCancellationRequested)
                return;
            preparing = false;
            SetGlobalInvul(false);
            for (WaveNumber = 0; (IsEndless || WaveNumber < WaveTuning.WaveCount) && !flagDown && !token.IsCancellationRequested; WaveNumber++) {
                // Reaching the next wave with the flag up means the last one was held.
                if (currentWave != null)
                    PayWaveBounty(currentWave.Number);
                // Each wave is built from its number, so the round hardens as it goes.
                currentWave = WV_WavePlan.Build(WaveNumber + 1, WaveTuning, GetWaveScaling(WaveNumber + 1));
                GameState = WV_ActiveGameState.Wave;
                int waveNumber = currentWave.Number;
                PlayerProgress.ModifyAll<WV_SaveData>(save => save.RecordWave(waveNumber));
                RecordWaveReached(waveNumber);
                BroadcastToAll(new WV_WaveStarted {
                    waveNumber = currentWave.Number,
                    waveCount = AnnouncedWaveCount,
                    theme = (byte)currentWave.Theme,
                    approaches = WV_WavePlan.EncodeApproaches(currentWave.Approaches),
                    enemyCount = currentWave.EnemyCount + frontEffect.ExtraHeavies,
                    isSurge = currentWave.IsSurge,
                    hasBoss = currentWave.Boss != null,
                    bossName = currentWave.Boss != null ? currentWave.Boss.DisplayName : string.Empty,
                    difficulty = (byte)difficulty
                });
                // No countdown runs while a wave streams in, so nothing else would replace the
                // previous intermission's "next wave in N seconds" on the top bar.
                UpdateInGameBar(0, false);
                RefreshInGameBar();
                // Await the stream so a capped wave can finish spawning before another starts,
                // and the final cleanup never sees an empty field while spawns are still pending.
                float startedAt = Time.time;
                await SpawnWaveAsync(currentWave, token);
                if (token.IsCancellationRequested)
                    return;
                // With the whole wave on the field, the lull before the next is when a doctrine
                // hand is dealt, so the pick lands before the next wave arrives.
                OfferDoctrines(currentWave.Number);
                int waveAdvanceSec = Math.Max(0,
                    currentWave.IntermissionSeconds - Mathf.CeilToInt(Time.time - startedAt));
                if (waveAdvanceSec > 0 && !flagDown) {
                    GameState = WV_ActiveGameState.AdvanceWave;
                    await StartTimerCountdown(waveAdvanceSec, token);
                }
            }

            if (token.IsCancellationRequested)
                return;
            if (!flagDown) {
                GameState = WV_ActiveGameState.FinishEnemiesOff;
                await StartTimerCountdown(-1, token);
            }

            if (token.IsCancellationRequested)
                return;
            if (flagDown)
                await AnnounceFlagLost(token);
            else
                await AnnounceVictory(token);
        }

        /// <summary>Pays every commander for the wave they just held, and says so.</summary>
        private void PayWaveBounty(int waveNumber) {
            wavesHeld = waveNumber;
            long bounty = WV_WavePlan.GetWaveBounty(waveNumber, WaveTuning);
            if (bounty > 0)
                serverEconomy.PayBounty(bounty, Profile.BountyMultiplier, "+{0:N0} funds");
            HoldWave(waveNumber);
        }

        /// <summary>
        /// Plays out the end of a won round: every wave beaten and the flag still standing. Pays the
        /// victory bounty and holds the summary on the top bar before the next round begins.
        /// </summary>
        private async UniTask AnnounceVictory(CancellationToken token) {
            if (currentWave != null) {
                wavesHeld = currentWave.Number;
                // The last wave is held too: its XP, and its place in every commander's attendance.
                HoldWave(currentWave.Number);
            }
            GameState = WV_ActiveGameState.Victory;
            // Each commander's saved win count is raised in FinishCampaignRound, only where the win counts.
            EndRound(victory: true);
            SharedGlobalEvents.Instance.CanBuild.Value = false;
            if (WaveTuning.VictoryBounty > 0)
                serverEconomy.PayBounty(WaveTuning.VictoryBounty, Profile.BountyMultiplier, "Victory bonus: +{0:N0} funds");
            // The client's result banner carries the summary; the top bar only counts down.
            await TimerCountdown("Victory  ·  next round {0}s", VictorySeconds, token);
        }

        /// <summary>
        /// Records the finished round in every commander's saved progress and tells every client how
        /// it ended, so they can play the result.
        /// </summary>
        private void EndRound(bool victory) {
            int reached = currentWave != null ? currentWave.Number : 0;
            int held = wavesHeld;
            int defeated = enemiesDefeated;
            PlayerProgress.ModifyAll<WV_SaveData>(save => save.RecordRound(held, defeated));
            int stars = WV_Campaign.HasStars(difficulty) ? WV_Campaign.Stars(victory, lowestFlagFraction, DifficultyTuning) : 0;
            // Each commander is sent their own result (a late joiner's win does not count), with their summary.
            FinishCampaignRound(new WV_RoundEnded {
                victory = victory,
                waveReached = reached,
                wavesHeld = held,
                enemiesDefeated = defeated,
                difficulty = (byte)difficulty,
                stars = (byte)stars,
                endless = IsEndless,
                threeStarPercent = (byte)Mathf.RoundToInt(DifficultyTuning.ThreeStarFlagFraction * 100f),
                twoStarPercent = (byte)Mathf.RoundToInt(DifficultyTuning.TwoStarFlagFraction * 100f),
                lowestFlagPercent = (byte)Mathf.Clamp(Mathf.FloorToInt(lowestFlagFraction * 100f), 0, 100)
            });
        }

        /// <summary>Sends <paramref name="message"/> to every connected client, while the server is running.</summary>
        private static void BroadcastToAll<T>(T message) where T : struct, FishNet.Broadcast.IBroadcast {
            if (InstanceFinder.ServerManager != null && InstanceFinder.ServerManager.Started)
                InstanceFinder.ServerManager.Broadcast(message);
        }

        /// <summary>
        /// Plays out the end of a lost round. Returning from here lets the runner's own loop restart
        /// the match, the same way finishing the last wave does.
        /// </summary>
        private async UniTask AnnounceFlagLost(CancellationToken token) {
            GameState = WV_ActiveGameState.GameOver;
            // The round is over: the waves stop where they stand rather than wreck the base under the banner.
            WV_NPC.StandDownAll();
            EndRound(victory: false);
            SharedGlobalEvents.Instance.CanBuild.Value = false;
            // The client's result banner carries the summary; the top bar only counts down.
            await TimerCountdown("Defeat  ·  next round {0}s", GameOverSeconds, token);
        }

        /// <summary>
        /// The objective is the round. Losing it ends the match immediately rather than leaving
        /// players to fight out a wave timer over a flag that is no longer there.
        /// </summary>
        private void HandleFlagDied(DamageType source, IEntity attacker) {
            if (flagDown)
                return;

            flagDown = true;
            GameState = WV_ActiveGameState.GameOver;
            // Interrupts whichever countdown is running so the round does not sit on a stale wave
            // message until the next tick.
            RefreshInGameBar();
        }
        protected override void Stop() {
            base.Stop();
            SharedGlobalEvents.Instance.CanBuild.Value = false;
        }
        protected override void Restart() {
            // Reset before base.Restart starts the next asynchronous round. Otherwise
            // its first countdown can publish with the prior loop's wave number, then
            // this assignment changes it for the following one-second update.
            WaveNumber = -1;
            currentWave = null;
            flagDown = false;
            enemiesDefeated = 0;
            wavesHeld = 0;
            ResetCampaignRound();
            base.Restart();
        }

        private void SpawnFlag() {
            DespawnFlag();
            if (_flagPrefab == null) {
                Debug.LogError($"{nameof(WV_ServerRunner)} is missing its flag prefab.");
                return;
            }

            WV_Battlefield battlefield = WV_Battlefield.Active;
            if (battlefield == null) {
                Debug.LogError($"{nameof(WV_ServerRunner)}: no War Valley map is loaded to plant the flag on.", this);
                return;
            }
            GameObject clone = Instantiate(_flagPrefab.gameObject, battlefield.FlagPosition, Quaternion.identity);
            MoveToStartScene(clone);
            spawnedFlag = clone.GetComponent<WV_Flag>();
            InstanceFinder.ServerManager.Spawn(clone);
            spawnedFlag.OnDied += HandleFlagDied;
            spawnedFlag.Health.OnChange += HandleFlagHealthChanged;
        }

        private void DespawnFlag() {
            if (spawnedFlag == null)
                return;

            spawnedFlag.OnDied -= HandleFlagDied;
            spawnedFlag.Health.OnChange -= HandleFlagHealthChanged;
            if (InstanceFinder.IsServerStarted && spawnedFlag.IsSpawned)
                spawnedFlag.Despawn();
            else
                Destroy(spawnedFlag.gameObject);
            spawnedFlag = null;
        }

        protected override void Reset() {
            DespawnFlag();
            DespawnEconomy();
            base.Reset();
        }

        protected override void OnDestroy() {
            WV_ServerCommand.Unregister();
            DisposeCampaign();
            base.OnDestroy();
        }

        private void SpawnEconomy() {
            DespawnEconomy();
            if (_economyPrefab == null) {
                Debug.LogError($"{nameof(WV_ServerRunner)} is missing its economy prefab; nobody can build.");
                return;
            }

            GameObject clone = Instantiate(_economyPrefab.gameObject);
            MoveToStartScene(clone);
            spawnedEconomy = clone.GetComponent<WV_Economy>();
            InstanceFinder.ServerManager.Spawn(clone);

            // Accounts are opened only once the ledger exists, so players who joined during the
            // lobby get their starting funds instead of an empty wallet.
            serverEconomy.ResetAccounts();
        }

        private void DespawnEconomy() {
            if (spawnedEconomy == null)
                return;

            if (InstanceFinder.IsServerStarted && spawnedEconomy.IsSpawned)
                spawnedEconomy.Despawn();
            else
                Destroy(spawnedEconomy.gameObject);
            spawnedEconomy = null;
        }

        private static void MoveToStartScene(GameObject clone) {
            Scene startScene = SceneManager.GetSceneByName("war_valley_start");
            if (startScene.IsValid() && startScene.isLoaded)
                SceneManager.MoveGameObjectToScene(clone, startScene);
        }
    }
}
