using System.Collections.Generic;
using RyanAssets.Characters.Server;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using UnityEngine.AI;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>
    /// A foot soldier that takes its orders from a commander instead of from the wave script.
    /// <para>
    /// This is the counterpart to <see cref="WV_NPC"/>: same character, same
    /// <see cref="WV_NpcCombat"/> weapon handling, but the strategic target is whatever its owner
    /// last right-clicked rather than the flag. It drives <see cref="LocalNPC"/> rather than
    /// steering the agent itself, so a troop paths, stands off, and gives ground through exactly the
    /// rules a wave NPC does.
    /// </para>
    /// <para>
    /// Ownership is recorded here on the server only. The troop's NetworkObject deliberately stays
    /// server-owned, for the same reason <see cref="WV_Owned"/> exists: handing a client the object
    /// would put it on the authority side of its own army and despawn the squad when that player
    /// dropped.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(LocalNPC), typeof(GameCharacter), typeof(WV_NpcCombat))]
    public sealed class WV_TroopBrain : MonoBehaviour, WV_ICommandable {
        /// <summary>How close counts as having reached an ordered position.</summary>
        const float ArrivalTolerance = 2f;

        /// <summary>How far an idle troop may be dragged from where it was left before it walks back.</summary>
        const float DefendLeash = 10f;

        /// <summary>
        /// How far from its post an idle troop goes after a wave soldier on its own (m). Its eyes reach
        /// only a few metres, so without this a squad left beside the flag watched raiders take apart
        /// the buildings round it; a held position (H) still never leaves its spot.
        /// </summary>
        const float GuardRadius = 75f;

        /// <summary>Seconds between an idle troop's looks round its post for raiders.</summary>
        const float GuardScanSeconds = 0.5f;

        /// <summary>
        /// Most troops that go after one raider on their own, so a squad spreads over a raid instead of
        /// all six chasing the same soldier while the rest of the wave works on the buildings.
        /// </summary>
        const int TroopsPerRaider = 2;

        /// <summary>The raider this troop chose on its own guard scan, if any.</summary>
        GameCharacter guardTarget;

        /// <summary>
        /// Radii searched, nearest first, for walkable ground around an ordered point. A formation
        /// slot fanned out around a click can land inside a building, on a wall, or just off the
        /// mesh; the troop takes the nearest point it can reach there instead of ignoring the order.
        /// </summary>
        static readonly float[] DestinationSearchRadii = { 4f, 10f, 24f };

        /// <summary>Seconds a troop waits before retrying a route that could not be planned.</summary>
        const float RetryPathSeconds = 0.25f;

        /// <summary>Failed attempts after which the destination itself is looked for again from where the troop now is.</summary>
        const int ResolveAgainAfterFailures = 4;

        static NavMeshPath scratchPath;
        static readonly Vector3[] CornerBuffer = new Vector3[64];

        static readonly List<WV_TroopBrain> all = new();

        public static IReadOnlyList<WV_TroopBrain> All => all;

        LocalNPC localNPC;
        GameCharacter gameCharacter;
        WV_NpcCombat combat;

        WV_OrderType order = WV_OrderType.Stop;
        Vector3 orderPosition;
        IEntity orderTarget;
        Vector3 holdOrigin;
        /// <summary>Where the player actually clicked, kept so an unreachable slot can be looked for again.</summary>
        Vector3 requestedPosition;
        float nextPathAttempt;
        int pathFailures;
        float nextGuardScan;

        public int OwnerClientId { get; private set; } = WV_Owned.NoOwner;
        public GameCharacter Character => gameCharacter;
        public WV_TroopKind Kind => combat != null ? combat.Kind : WV_TroopKind.Knife;
        public WV_OrderType CurrentOrder => order;

        /// <summary>
        /// Arms a freshly spawned character and puts it under a commander. The combat half is added
        /// first so its loadout is chosen before either component's first frame.
        /// </summary>
        public static WV_TroopBrain Attach(GameCharacter character, WV_TroopKind kind, int ownerClientId) {
            WV_NpcCombat.Attach(character.gameObject, kind);
            WV_TroopBrain brain = character.gameObject.AddComponent<WV_TroopBrain>();
            brain.OwnerClientId = ownerClientId;
            return brain;
        }

        public bool IsOwnedBy(int clientId) =>
            clientId != WV_Owned.NoOwner && OwnerClientId == clientId;

        void Awake() {
            localNPC = GetComponent<LocalNPC>();
            gameCharacter = GetComponent<GameCharacter>();
            combat = GetComponent<WV_NpcCombat>();
            holdOrigin = transform.position;
            orderPosition = holdOrigin;
        }

        void Start() {
            // A bare LocalNPC wanders. A troop holds the ground it was trained on until it is either
            // ordered somewhere or something hostile walks into its reach.
            localNPC.SetTargetingType(NPCTargetingType.None);
        }

        void OnEnable() => all.Add(this);

        void OnDisable() => all.Remove(this);

        // --- Orders ----------------------------------------------------------

        public void OrderMove(Vector3 destination) {
            ResumeCombat();
            order = WV_OrderType.Move;
            requestedPosition = destination;
            orderPosition = ResolveReachable(destination);
            orderTarget = null;
            // A new order is acted on at once, never after a wait left over from the last one.
            nextPathAttempt = 0f;
            pathFailures = 0;
        }

        public void OrderAttackMove(Vector3 destination) {
            OrderMove(destination);
            order = WV_OrderType.AttackMove;
        }

        public void OrderAttack(IEntity target) {
            if (!WV_Combat.IsValidTarget(target, gameCharacter.GetTeam()))
                return;
            ResumeCombat();
            order = WV_OrderType.Attack;
            orderTarget = target;
            localNPC.TargetEntity(target);
        }

        public void OrderStop() {
            ResumeCombat();
            order = WV_OrderType.Stop;
            orderTarget = null;
            holdOrigin = transform.position;
            orderPosition = holdOrigin;
            localNPC.SetTargetingType(NPCTargetingType.None);
        }

        public void OrderHoldPosition() {
            OrderStop();
            order = WV_OrderType.HoldPosition;
            localNPC.HoldCombatPosition = true;
        }

        public void OrderFreeze() {
            OrderStop();
            order = WV_OrderType.Freeze;
            localNPC.AutomaticTargeting = false;
            localNPC.HoldCombatPosition = true;
            combat.SetCombatEnabled(false);
        }

        void ResumeCombat() {
            localNPC.AutomaticTargeting = true;
            localNPC.HoldCombatPosition = false;
            combat.SetCombatEnabled(true);
        }

        // --- Tick ------------------------------------------------------------

        /// <summary>True while <see cref="LocalNPC"/> is running its own fight or retreat.</summary>
        bool IsEngaged =>
            localNPC.TargetingType is NPCTargetingType.Attack or NPCTargetingType.Flee;

        float MoveSpeed => localNPC.WalkSpeed * LocalNPC.WalkSpeedMultiplier;

        void Update() {
            if (gameCharacter == null || gameCharacter.IsDead) {
                enabled = false;
                return;
            }

            switch (order) {
                case WV_OrderType.Move:
                    TickMove(engageOnTheWay: true);
                    break;
                case WV_OrderType.AttackMove:
                    TickMove(engageOnTheWay: true);
                    break;
                case WV_OrderType.Attack:
                    TickAttack();
                    break;
                case WV_OrderType.HoldPosition:
                    TickDefend(leash: 0f);
                    break;
                case WV_OrderType.Freeze:
                    localNPC.AutomaticTargeting = false;
                    localNPC.SetTargetingType(NPCTargetingType.None);
                    break;
                default:
                    TickDefend(DefendLeash);
                    break;
            }
        }

        void TickMove(bool engageOnTheWay) {
            // Movement keeps its destination while combat interrupts it, then resumes after combat.
            localNPC.AutomaticTargeting = engageOnTheWay;
            if (engageOnTheWay && IsEngaged)
                return;

            if (HasArrived(orderPosition)) {
                // Its post is the slot it was sent to, not wherever inside the arrival tolerance it
                // stopped: after a chase it walks back to that slot and the formation keeps its shape.
                Vector3 slot = orderPosition;
                OrderStop();
                holdOrigin = orderPosition = slot;
                return;
            }

            if (Time.time < nextPathAttempt)
                return;
            if (localNPC.MoveTo(orderPosition, MoveSpeed)) {
                pathFailures = 0;
                return;
            }

            // No route from here yet - the troop may be mid-way over a gate or breach link. It must
            // not carry on along the route of the order it was given before: that is the order being
            // silently ignored. It waits a moment and tries again, and after a few misses looks for
            // the nearest reachable point again from where it now stands.
            NavMeshAgent agent = localNPC.agent;
            if (agent != null && agent.isOnNavMesh && agent.hasPath && !agent.isOnOffMeshLink)
                agent.ResetPath();
            nextPathAttempt = Time.time + RetryPathSeconds;
            if (++pathFailures >= ResolveAgainAfterFailures) {
                pathFailures = 0;
                orderPosition = ResolveReachable(requestedPosition);
            }
        }

        /// <summary>
        /// The nearest point to <paramref name="destination"/> this troop can walk to: the point
        /// itself when a complete route reaches it, otherwise walkable ground near it, otherwise as
        /// far along the way as a route gets. Falls back to the point unchanged when the troop is not
        /// on the mesh to ask from.
        /// </summary>
        Vector3 ResolveReachable(Vector3 destination) {
            // An order out over the frontier stops at the edge of the commanders' ground.
            destination = WV_PlayArea.ClampDestination(destination, gameCharacter.GetTeam().realTeam);
            NavMeshAgent agent = localNPC != null ? localNPC.agent : null;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                return destination;

            scratchPath ??= new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            Vector3 best = destination;
            bool haveFallback = false;
            foreach (float radius in DestinationSearchRadii) {
                if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, radius, filter)
                    || !agent.CalculatePath(hit.position, scratchPath))
                    continue;
                if (scratchPath.status == NavMeshPathStatus.PathComplete)
                    return hit.position;
                if (!haveFallback && scratchPath.status == NavMeshPathStatus.PathPartial) {
                    int corners = scratchPath.GetCornersNonAlloc(CornerBuffer);
                    if (corners > 0) {
                        best = CornerBuffer[corners - 1];
                        haveFallback = true;
                    }
                }
            }
            return best;
        }

        void TickAttack() {
            if (!WV_Combat.IsValidTarget(orderTarget, gameCharacter.GetTeam())) {
                // The ordered target is dead or gone; hold the ground it was killed on.
                OrderStop();
                return;
            }

            localNPC.AutomaticTargeting = true;
            if (localNPC.CurrentAttackEntityTarget != orderTarget)
                localNPC.TargetEntity(orderTarget);
        }

        void TickDefend(float leash) {
            localNPC.AutomaticTargeting = true;
            if (IsEngaged)
                return;

            // Look for raiders first, so a troop that has just won a fight goes on to the next raider
            // near its post instead of walking all the way home before it looks again.
            if (leash > 0f && Time.time >= nextGuardScan) {
                nextGuardScan = Time.time + GuardScanSeconds;
                GameCharacter raider = PickRaider();
                guardTarget = raider;
                if (raider != null && localNPC.TargetCharacter(raider))
                    return;
            }

            if (leash > 0f && (transform.position - holdOrigin).sqrMagnitude > leash * leash) {
                // A fight pulled it off its post. Walk back rather than standing wherever the chase
                // happened to end.
                localNPC.MoveTo(holdOrigin, MoveSpeed);
                return;
            }

            if (localNPC.TargetingType != NPCTargetingType.None)
                localNPC.SetTargetingType(NPCTargetingType.None);
        }

        /// <summary>
        /// The raider this troop should go after: a wave soldier within <see cref="GuardRadius"/> of its
        /// post, nearest to the troop itself, among those fewer than <see cref="TroopsPerRaider"/> other
        /// troops have already gone after. When every raider is covered, the nearest one anyway.
        /// </summary>
        GameCharacter PickRaider() {
            if (!GameCharacter.TeamToCharacter.TryGetValue(WV_Alliances.GetWaveSide(), out List<GameCharacter> wave))
                return null;
            TeamConfig team = gameCharacter.GetTeam();
            GameCharacter open = null, any = null;
            float openBest = float.MaxValue, anyBest = float.MaxValue;
            float reach = GuardRadius * GuardRadius;
            Vector3 here = transform.position;
            foreach (GameCharacter enemy in wave) {
                if (enemy == null || !WV_Combat.IsValidTarget(enemy, team))
                    continue;
                if ((enemy.transform.position - holdOrigin).sqrMagnitude > reach)
                    continue;
                float distance = (enemy.transform.position - here).sqrMagnitude;
                if (distance < anyBest) {
                    anyBest = distance;
                    any = enemy;
                }
                if (distance < openBest && CountChasing(enemy) < TroopsPerRaider) {
                    openBest = distance;
                    open = enemy;
                }
            }
            return open != null ? open : any;
        }

        int CountChasing(GameCharacter raider) {
            int chasing = 0;
            foreach (WV_TroopBrain other in all) {
                if (other != this && other.guardTarget == raider && other.IsEngaged)
                    chasing++;
            }
            return chasing;
        }

        bool HasArrived(Vector3 destination) {
            Vector3 offset = destination - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= ArrivalTolerance * ArrivalTolerance;
        }
    }
}
