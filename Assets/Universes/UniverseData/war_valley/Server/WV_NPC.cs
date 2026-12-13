using RyanAssets.Characters.Server;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using UnityEngine.AI;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>
    /// War Valley's NPC combat policy. The flag is the strategic target; a costly wall link
    /// temporarily becomes the target when it blocks the selected route.
    /// </summary>
    [RequireComponent(typeof(LocalNPC), typeof(GameCharacter), typeof(WV_NpcCombat))]
    public sealed class WV_NPC : MonoBehaviour {
        private const float BlockingWallProbeDistance = 6f;
        private const float LongRangeFallbackDistance = 12f;
        private const float StalledDuration = 1.5f;
        private const float ProgressDistance = 0.25f;
        private const float FallbackPathInterval = 0.5f;
        private const float TargetNavMeshSampleRadius = 8f;
        // A wave NPC that walks past a player's tank to reach the flag makes the whole army
        // pointless, so it engages whatever hostile thing is standing in front of it first. A troop
        // carrying a gun looks at least as far as it can shoot.
        private const float MinimumThreatEngageRadius = 16f;
        private const float ThreatScanInterval = 0.75f;

        private LocalNPC localNPC;
        private GameCharacter gameCharacter;
        private WV_NpcCombat combat;
        private NavMeshAgent agent;
        private float lastProgressTime;
        private float nextFallbackPathTime;
        private Vector3 lastProgressPosition;
        private WV_DestructibleObstacle wallTarget;
        private bool traversingClearedWall;
        private float nextThreatScanTime;
        private HealthComponent health;
        private WV_Sapper sapper;
        private float stunnedUntil;

        /// <summary>True while a Shock Wave holds this enemy in place.</summary>
        public bool IsStunned => stunnedUntil > 0f;

        private void Awake() {
            localNPC = GetComponent<LocalNPC>();
            gameCharacter = GetComponent<GameCharacter>();
            combat = GetComponent<WV_NpcCombat>();
            agent = GetComponent<NavMeshAgent>();

            localNPC.WalkSpeed = 12f;
            localNPC.FleeSpeed = 15f;
            localNPC.AttackSpeed = 14f;
            agent.autoTraverseOffMeshLink = false;
            lastProgressPosition = transform.position;
            lastProgressTime = Time.time;
            health = GetComponent<HealthComponent>();
            if (health != null)
                health.OnDamage += TurnOnAttacker;
        }

        private void OnDestroy() {
            if (health != null)
                health.OnDamage -= TurnOnAttacker;
        }

        /// <summary>
        /// A raider busy wrecking a building turns on the soldier that hits it, so defenders can pull
        /// raiders off the base instead of trading blows with one that ignores them.
        /// </summary>
        private void TurnOnAttacker(DamageType source, IEntity attacker) {
            // A sapper ignores the soldiers shooting at it: its charge is meant for the base.
            if (!enabled || IsStunned || sapper != null || attacker is not GameCharacter soldier || soldier.IsDead)
                return;
            IEntity current = localNPC.CurrentAttackEntityTarget;
            if (current is GameCharacter)
                return;
            if (WV_Combat.IsValidTarget(attacker, gameCharacter.GetTeam()))
                localNPC.TargetEntity(attacker);
        }

        private void Start() {
            sapper = GetComponent<WV_Sapper>();
            localNPC.SetTargetingType(NPCTargetingType.Attack);
            TargetObjective();
        }

        /// <summary>
        /// Holds this enemy where it stands for <paramref name="seconds"/>: it neither moves nor
        /// fights, then picks up its objective again. A longer stun on a stunned enemy extends it.
        /// </summary>
        public void Stun(float seconds) {
            if (!enabled || seconds <= 0f || gameCharacter.IsDead)
                return;
            bool wasStunned = IsStunned;
            stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
            if (wasStunned)
                return;
            if (combat != null)
                combat.SetCombatEnabled(false);
            // LocalNPC re-arms its agent every frame, so the stun switches it off as a whole;
            // switching it off also clears its target and parks the agent.
            localNPC.enabled = false;
        }

        /// <summary>Ends a finished stun. True while the enemy is still stunned, so this frame does nothing else.</summary>
        private bool UpdateStun() {
            if (!IsStunned)
                return false;
            if (Time.time < stunnedUntil)
                return true;
            stunnedUntil = 0f;
            localNPC.enabled = true;
            if (combat != null)
                combat.SetCombatEnabled(true);
            localNPC.SetTargetingType(NPCTargetingType.Attack);
            wallTarget = null;
            traversingClearedWall = false;
            lastProgressTime = Time.time;
            TargetObjective();
            return false;
        }

        /// <summary>
        /// The round is lost: every wave enemy stops where it stands, so the fight does not go on under
        /// the result banner and knock down a base whose round is already over.
        /// </summary>
        public static void StandDownAll() {
            if (!GameCharacter.TeamToCharacter.TryGetValue(WV_Alliances.GetWaveSide(), out var wave) || wave == null)
                return;
            foreach (GameCharacter character in wave.ToArray()) {
                if (character == null || !character.TryGetComponent(out WV_NPC brain))
                    continue;
                brain.StandDown();
            }
        }

        private void StandDown() {
            stunnedUntil = 0f;
            localNPC.enabled = true;
            if (combat != null)
                combat.SetCombatEnabled(false);
            localNPC.SetTargetingType(NPCTargetingType.None);
            if (agent != null && agent.isOnNavMesh)
                agent.isStopped = true;
            enabled = false;
        }

        private void Update() {
            if (UpdateStun())
                return;
            UpdateWallTraversal();
        }

        private void LateUpdate() {
            if (IsStunned)
                return;
            EnsureLongRangeMovement();
        }

        private void UpdateWallTraversal() {
            if (traversingClearedWall) {
                if (!agent.isOnOffMeshLink) {
                    traversingClearedWall = false;
                    agent.autoTraverseOffMeshLink = false;
                    wallTarget = null;
                    TargetObjective();
                }
                return;
            }

            if (agent.isOnOffMeshLink) {
                WV_DestructibleObstacle wall = GetCurrentWall();
                if (wall != null && !wall.IsDestroyed) {
                    TargetWall(wall);
                    return;
                }

                // The wall is gone (or this is a normal link), so let Unity complete this
                // traversal. War Valley keeps automatic traversal off otherwise so an NPC
                // cannot pass through a living destructible wall.
                agent.autoTraverseOffMeshLink = true;
                traversingClearedWall = true;
                return;
            }

            agent.autoTraverseOffMeshLink = false;
            if (wallTarget != null) {
                if (!wallTarget.IsDestroyed) {
                    if (localNPC.CurrentAttackEntityTarget != wallTarget.Entity)
                        localNPC.TargetEntity(wallTarget.Entity);
                    return;
                }

                wallTarget = null;
                TargetObjective();
            }

            WV_DestructibleObstacle blockingWall = FindBlockingWall();
            if (blockingWall != null && TargetWall(blockingWall))
                return;

            if (sapper != null) {
                sapper.Steer(localNPC);
                return;
            }

            if (IsHoldingThreat() || TryTargetNearbyThreat())
                return;

            WV_Flag flag = WV_Flag.Instance;
            if (flag != null && !flag.IsDead && localNPC.CurrentAttackEntityTarget != flag.GetComponent<IEntity>())
                TargetFlag();
        }

        /// <summary>What this enemy is here to destroy: the flag, or a sapper's building.</summary>
        private void TargetObjective() {
            if (sapper != null)
                sapper.Steer(localNPC);
            else
                TargetFlag();
        }

        /// <summary>True while already engaging something other than the objective itself.</summary>
        private bool IsHoldingThreat() {
            IEntity current = localNPC.CurrentAttackEntityTarget;
            return current is not null
                && current is not WV_Flag
                && WV_Combat.IsValidTarget(current, gameCharacter.GetTeam());
        }

        /// <summary>
        /// Engages the nearest player unit or structure within reach. Scanned on an interval rather
        /// than per frame: this is a physics sweep running on every NPC in the wave.
        /// </summary>
        private bool TryTargetNearbyThreat() {
            if (Time.time < nextThreatScanTime)
                return false;

            nextThreatScanTime = Time.time + ThreatScanInterval;
            IEntity threat = WV_Combat.FindNearestEnemy(
                transform.position,
                Mathf.Max(MinimumThreatEngageRadius, combat.EngageRange),
                gameCharacter.GetTeam(),
                preferCharacters: true,
                ignoreRoot: transform);
            return threat != null && localNPC.TargetEntity(threat);
        }

        private bool TargetWall(WV_DestructibleObstacle wall) {
            if (wall == null || wall.IsDestroyed || !localNPC.TargetEntity(wall.Entity))
                return false;

            wallTarget = wall;
            return true;
        }

        private WV_DestructibleObstacle FindBlockingWall() {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                return null;

            Vector3 destination = agent.hasPath ? agent.steeringTarget : GetObjectivePosition();
            Vector3 direction = destination - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.01f)
                return null;

            Vector3 origin = transform.position + Vector3.up * Mathf.Max(agent.height * 0.5f, 0.5f);
            float radius = Mathf.Max(agent.radius * 0.8f, 0.1f);
            if (!Physics.SphereCast(
                    origin,
                    radius,
                    direction.normalized,
                    out RaycastHit hit,
                    BlockingWallProbeDistance,
                    LayerMask.GetMask("Structure"),
                    QueryTriggerInteraction.Ignore))
                return null;

            return hit.collider.GetComponentInParent<WV_DestructibleObstacle>();
        }

        private WV_DestructibleObstacle GetCurrentWall() {
            Object owner = agent.currentOffMeshLinkData.owner;
            if (owner is Component component)
                return component.GetComponentInParent<WV_DestructibleObstacle>();
            if (owner is GameObject gameObject)
                return gameObject.GetComponentInParent<WV_DestructibleObstacle>();
            return null;
        }

        /// <summary>
        /// Heads for the flag. When a shield stands over it the flag cannot be hurt from outside, so
        /// the wave goes for the shield covering it instead and returns to the flag once it is down.
        /// </summary>
        private void TargetFlag() {
            WV_Flag flag = WV_Flag.Instance;
            if (flag == null || flag.IsDead || localNPC.TargetEntity(flag))
                return;

            WV_ShieldBarrier shield = WV_ShieldBarrier.FindHostileShieldCovering(
                flag.transform.position, transform.position, gameCharacter.GetTeam());
            if (shield != null && localNPC.CurrentAttackEntityTarget != (IEntity)shield)
                localNPC.TargetEntity(shield);
        }

        private Vector3 GetObjectivePosition() {
            if (localNPC.CurrentAttackEntityTarget is Component target && target != null)
                return target.transform.position;
            WV_Flag flag = WV_Flag.Instance;
            return flag != null ? flag.transform.position : transform.position;
        }

        private void EnsureLongRangeMovement() {
            if (agent == null
                || !agent.enabled
                || !agent.isOnNavMesh
                || agent.isOnOffMeshLink
                || traversingClearedWall
                || gameCharacter.IsDead)
                return;

            if ((transform.position - lastProgressPosition).sqrMagnitude >= ProgressDistance * ProgressDistance) {
                lastProgressPosition = transform.position;
                lastProgressTime = Time.time;
            }

            IEntity target = localNPC.CurrentAttackEntityTarget;
            if (target is not Component targetComponent || targetComponent == null)
                return;

            Vector3 targetPosition = targetComponent.transform.position;
            if ((targetPosition - transform.position).sqrMagnitude < LongRangeFallbackDistance * LongRangeFallbackDistance
                || Time.time - lastProgressTime < StalledDuration
                || Time.time < nextFallbackPathTime)
                return;

            nextFallbackPathTime = Time.time + FallbackPathInterval;
            if (!NavMesh.SamplePosition(targetPosition, out NavMeshHit hit, TargetNavMeshSampleRadius, agent.areaMask))
                return;

            // LocalNPC deliberately accepts only complete paths. War Valley spans a large map
            // with runtime-carved walls, so a temporarily partial path is still useful: it gets
            // the NPC moving toward the reachable edge where wall detection can take over.
            agent.isStopped = false;
            agent.SetDestination(hit.position);
        }

    }
}
