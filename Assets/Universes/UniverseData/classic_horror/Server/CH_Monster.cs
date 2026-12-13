using System.Collections.Generic;
using RyanAssets.Characters.Server;
using RyanAssets.Characters.Shared;
using RyanAssets.Server.ServerCore;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Globals;
using RyanAssets.Tools.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace Universes.UniverseData.classic_horror.Server {
    /// <summary>
    /// Father Crane's hunt, layered over LocalNPC navigation. He patrols towards the investigators, sees in a cone ahead
    /// of him (much further when your flashlight is on), hears footsteps through walls and always hears his own bell.
    /// A chase aims where his quarry is going, lunges when close, and does not give up the moment he loses sight: he
    /// keeps going where they were heading, then sweeps the area, opening hiding places he watched someone climb into.
    /// When nobody has been near him for a while he rises out of the water somewhere closer.
    /// </summary>
    public sealed class CH_Monster : MonoBehaviour {
        public enum Mode { Patrol, Chase, Search, OpenHidingPlace, Feed, Held }

        const float ThinkInterval = 0.1f;
        const float NavigationRadius = 0.25f, NavigationHeight = 1.9f;
        const float SamplePositionRadius = 3f;
        /// <summary>A noise over water or a wall is investigated at the nearest walkable ground within this distance.</summary>
        const float NoiseSnapRadius = 12f;
        /// <summary>How far above or below a wanted spot a NavMesh point may be and still count as the same floor.</summary>
        const float SameFloorHeight = 0.5f;
        /// <summary>How far above or below a steering target its NavMesh point may be (a step, a slope) before it counts as another floor.</summary>
        const float SteerFloorTolerance = 1.2f;
        // Behaviour constants. Balance numbers (speeds, senses, timings a designer tunes) live in CH_MonsterTuning; these
        // shape how he moves and are not meant to be tuned per map.
        /// <summary>His footstep sounds play this much faster than a walking investigator's: a heavy, quick stride.</summary>
        const float FootstepPace = 2.2f;
        /// <summary>Seconds into the night before his first taunt.</summary>
        const float FirstTauntDelay = 8f;
        /// <summary>Within this distance he goes straight at the quarry instead of leading them, and repaths every think.</summary>
        const float DirectChaseDistance = 4f;
        /// <summary>A strike lands within the tuning's strike distance; he starts the swing this much further out.</summary>
        const float StrikeWindup = 0.6f;
        /// <summary>Longest he extrapolates a lost quarry's run, in seconds.</summary>
        const float GuessHorizon = 2.5f;
        /// <summary>Hiding places this close to his search path may be rattled.</summary>
        const float RattleRadius = 4f;
        /// <summary>A sweep point, patrol point or wardrobe door counts as reached within these distances.</summary>
        const float SweepPointReach = 1.5f, PatrolPointReach = 2f, HidingPlaceReach = 1.6f;
        /// <summary>Longest walk to one patrol point before he picks another, and how widely around an investigator he picks it.</summary>
        const float PatrolLegSeconds = 22f, PatrolScatter = 16f;
        /// <summary>After a stare (the bell grab, a drag-out), the share of his lunge cooldown he also waits before lunging.</summary>
        const float HeadStartLungeShare = 0.5f;
        static readonly Vector3 HitboxSize = new(0.5f, 1.9f, 0.5f), HitboxCenter = new(0, 0.95f, 0);

        CH_ServerRunner runner;
        CH_MonsterTuning tuning;
        LocalNPC locomotion;
        NavMeshAgent agent;
        GameCharacter entity;
        System.Random random;

        /// <summary>His networked body.</summary>
        public GameCharacter Entity => entity != null ? entity : entity = GetComponent<GameCharacter>();
        int obstacleMask;

        readonly Dictionary<LocalCharacter, Vector3> previousPositions = new();
        readonly Dictionary<LocalCharacter, float> speeds = new();
        /// <summary>When he last saw each investigator: hiding right after means he watched them go in.</summary>
        readonly Dictionary<LocalCharacter, float> lastSeen = new();
        readonly List<LocalCharacter> stale = new();
        readonly List<Vector3> sweepPoints = new();
        // The sweep point he is walking to, so a new leg gets a new path at once (not after he stops at the last one).
        Vector3? sweepHeading;

        public Mode State { get; private set; } = Mode.Patrol;
        public LocalCharacter Quarry { get; private set; }
        public bool IsChasing => State == Mode.Chase;
        /// <summary>Chasing, sweeping, or on his way to drag someone out: the chase music keeps playing.</summary>
        public bool IsHunting => State is Mode.Chase or Mode.Search or Mode.OpenHidingPlace;
        public int Catches { get; private set; }
        public int ChasesStarted { get; private set; }
        public int ChasesEscaped { get; private set; }

        Vector3 lastKnownPosition, lastKnownVelocity, patrolPoint;
        float lostAt = -1f, searchUntil, heldUntil, feedUntil, calmUntil, nextThink, lastThink;
        /// <summary>He has caught someone and will take the voice back to the choir once he has stood over them.</summary>
        bool retreatPending;
        float lungeUntil, nextLunge, nextAttack, nextTaunt, nextRepath, lastSensedAnyone, nextRelocate, patrolUntil;
        float progressCheckAt;
        Vector3 progressPosition;
        int tauntIndex;
        bool suspended;
        CH_HidingSpot targetHidingPlace;
        LocalCharacter hidingQuarry;
        float openingGivesUpAt;
        // Reused for reachability checks, which run outside the per-frame path.
        NavMeshPath probePath, steerPath;
        readonly HashSet<CH_HidingSpot> checkedHidingPlaces = new();

        public void Initialize(CH_ServerRunner owner, LocalNPC npc, int seed, CH_MonsterTuning hunt) {
            runner = owner;
            locomotion = npc;
            tuning = hunt;
            agent = npc.agent;
            entity = GetComponent<GameCharacter>();
            random = new System.Random(seed ^ 0x5eed);
            locomotion.AutomaticTargeting = false;
            agent.radius = NavigationRadius;
            agent.height = NavigationHeight;
            agent.acceleration = 40f;
            agent.angularSpeed = 540f;
            agent.stoppingDistance = CH_MonsterTuning.AgentStoppingDistance;
            agent.autoBraking = false;
            agent.autoRepath = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            if (TryGetComponent(out BoxCollider hitbox)) {
                hitbox.size = HitboxSize;
                hitbox.center = HitboxCenter;
            }
            if (TryGetComponent(out CharacterAnimator animator)) animator.FootstepPaceMultiplier = FootstepPace;
            locomotion.SetTargetingType(NPCTargetingType.External);
            obstacleMask = ~LayerMask.GetMask("Character", "LocalCharacter", "Ignore Raycast", "UI", "Water");
            lastThink = Time.time;
            lastSensedAnyone = Time.time;
            nextRelocate = Time.time + tuning.relocateCooldown;
            nextTaunt = Time.time + FirstTauntDelay;
            progressPosition = transform.position;
        }

        /// <summary>Freezes him where he stands (a cutscene, a scare on someone's screen).</summary>
        public void Hold(float seconds) {
            heldUntil = Mathf.Max(heldUntil, Time.time + seconds);
            Stop();
        }

        public void Release() => heldUntil = 0f;

        /// <summary>Stops him for a scene or the end of the night. He forgets the hunt, so no chase carries across.</summary>
        public void Suspend() {
            suspended = true;
            Stop();
            ForgetQuarry();
            targetHidingPlace = null;
            hidingQuarry = null;
            retreatPending = false;
            State = Mode.Patrol;
            patrolUntil = 0f;
        }

        public void Resume() { suspended = false; lastThink = Time.time; lastSensedAnyone = Time.time; }

        /// <summary>
        /// Finds where he could stand near <paramref name="spot"/> (on the same floor, within <paramref name="reach"/> m)
        /// with a whole path to <paramref name="target"/>. A NavMesh island (a table top, an altar's back panel) does not count.
        /// </summary>
        public bool TryFindStandingSpot(Vector3 spot, Vector3 target, float reach, out Vector3 standing) {
            standing = spot;
            probePath ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, reach, agent.areaMask) || Mathf.Abs(hit.position.y - spot.y) > SameFloorHeight)
                return false;
            if (!NavMesh.CalculatePath(hit.position, target, agent.areaMask, probePath) || probePath.status != NavMeshPathStatus.PathComplete)
                return false;
            standing = hit.position;
            return true;
        }

        /// <summary>Puts him somewhere new at once (a cutscene's end, the director), forgetting the chase.</summary>
        public void Warp(Vector3 position) {
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, SamplePositionRadius, agent.areaMask) && agent.enabled)
                agent.Warp(hit.position);
            ForgetQuarry();
            State = Mode.Patrol;
            patrolUntil = 0f;
            progressPosition = transform.position;
        }

        /// <summary>
        /// Chases <paramref name="target"/> wherever they are (the bell is lifted, a hiding place is torn open). With
        /// <paramref name="afterSeconds"/> he first stands and stares that long, and neither lunges nor strikes until it is over.
        /// </summary>
        public void Hunt(LocalCharacter target, float afterSeconds = 0f) {
            if (target == null || target.IsDead) return;
            BeginChase(target);
            lastKnownPosition = target.transform.position;
            if (afterSeconds <= 0f) return;
            Hold(afterSeconds);
            nextAttack = Time.time + afterSeconds;
            // The start of the run is theirs: no lunge until this share of his lunge cooldown has passed too.
            nextLunge = Time.time + afterSeconds + tuning.lungeCooldown * HeadStartLungeShare;
        }

        void Stop() {
            if (agent != null && agent.enabled && agent.isOnNavMesh) {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }

        void Update() {
            if (runner == null || suspended || !runner.Hunting) return;
            if (Time.time < heldUntil) { Stop(); State = Mode.Held; return; }
            if (Time.time < nextThink) return;
            float elapsed = Mathf.Max(0.02f, Time.time - lastThink);
            lastThink = Time.time;
            nextThink = Time.time + ThinkInterval;
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (State == Mode.Held) State = Quarry != null ? Mode.Chase : Mode.Patrol;
            if (State == Mode.Feed) {
                if (Time.time < feedUntil) { Stop(); return; }
                State = Mode.Patrol;
                patrolUntil = 0f;
            }
            // Checked apart from the Feed state: a scare's Hold can replace that state while he stands over the catch.
            if (retreatPending && Time.time >= feedUntil) {
                retreatPending = false;
                RetreatAfterCatch();
            }

            TrackMovement(elapsed);
            LocalCharacter sensed = Sense(out float sensedDistance, out bool sensedVisible);
            if (sensed != null) lastSensedAnyone = Time.time;
            WatchHidingPlaces();

            if (State == Mode.OpenHidingPlace) {
                // Someone in plain sight matters more than a wardrobe.
                if (sensed != null && sensedVisible && !runner.IsHidden(sensed)) {
                    targetHidingPlace = null;
                    hidingQuarry = null;
                    BeginChase(sensed);
                    Chase(sensed, sensedDistance, sensedVisible);
                } else {
                    OpenHidingPlace();
                }
                CheckProgress();
                return;
            }
            if (sensed != null) {
                if (Quarry != sensed || State != Mode.Chase) BeginChase(sensed);
                Chase(sensed, sensedDistance, sensedVisible);
            } else if (State == Mode.Chase && Quarry != null) {
                Pursue();
            } else if (State == Mode.Search) {
                Sweep();
            } else {
                Patrol();
            }
            Taunt();
            CheckProgress();
        }

        // ---- Senses --------------------------------------------------------------------------------------------------

        void TrackMovement(float elapsed) {
            foreach (var character in LocalCharacter.Characters.Values) {
                if (character == null) continue;
                Vector3 position = character.transform.position;
                float speed = previousPositions.TryGetValue(character, out Vector3 previous)
                    ? Vector3.Distance(Flat(previous), Flat(position)) / elapsed : 0f;
                previousPositions[character] = position;
                // A little smoothing, so one jittery tick is not a sprint.
                speeds[character] = speeds.TryGetValue(character, out float old) ? Mathf.Lerp(old, speed, 0.5f) : speed;
            }
            stale.Clear();
            foreach (var pair in previousPositions) if (pair.Key == null || !pair.Key.IsSpawned) stale.Add(pair.Key);
            foreach (var character in stale) { previousPositions.Remove(character); speeds.Remove(character); lastSeen.Remove(character); }
        }

        bool IsEligible(LocalCharacter character) =>
            character != null && !character.IsDead && !character.IsProtected(entity, DamageType.Melee) && !runner.IsHidden(character);

        Vector3 Eye => entity.CharacterCamera != null ? entity.CharacterCamera.position : transform.position + Vector3.up * 1.8f;

        static Vector3 EyeOf(LocalCharacter character) =>
            character.CharacterCamera != null ? character.CharacterCamera.position : character.transform.position + Vector3.up * 1.6f;

        /// <summary>The investigator he notices most (closest, his current quarry first), or null.</summary>
        LocalCharacter Sense(out float bestDistance, out bool bestVisible) {
            LocalCharacter best = null;
            bestDistance = float.MaxValue;
            bestVisible = false;
            Vector3 eye = Eye;
            foreach (var character in LocalCharacter.Characters.Values) {
                if (!IsEligible(character)) continue;
                Vector3 target = EyeOf(character);
                float distance = Vector3.Distance(eye, target);
                bool chasing = character == Quarry && State == Mode.Chase;
                bool lit = IsLit(character);
                bool bell = runner.IsCarryingBell(character);
                bool clear = distance < tuning.SightRange(true, true) * runner.SightScale && WorldInteraction.CanReach(eye, target, distance + 0.5f, obstacleMask);
                bool seen = clear && distance < tuning.SightRange(lit, chasing) * runner.SightScale
                    && (chasing || distance < tuning.closeSenseRadius || tuning.InSightCone(transform.forward, target - eye));
                speeds.TryGetValue(character, out float speed);
                float hearing = CH_Night.HeardFrom(runner.IsHidden(character), tuning.HearingRange(speed, bell) * runner.HearingScaleOf(character), runner.PuzzleNoiseOf(character), runner.HushHearingOf(speed));
                bool heard = distance < hearing;
                bool close = distance < tuning.closeSenseRadius;
                if (!seen && !heard && !close) continue;
                if (seen || (close && clear)) lastSeen[character] = Time.time;
                // Keep the chase on the same person: anyone else must be clearly closer to steal it.
                float score = distance - (character == Quarry ? 6f : 0f) - (bell ? 4f : 0f);
                if (score >= bestDistance) continue;
                bestDistance = score;
                best = character;
                bestVisible = seen || (close && clear);
            }
            if (best != null) bestDistance = Vector3.Distance(eye, EyeOf(best));
            return best;
        }

        static bool IsLit(LocalCharacter character) {
            var light = ServerTool.Instance != null ? ServerTool.Instance.GetTool(character.NetworkObject, ToolEnum.Flashlight) as ToolFlashlightShared : null;
            return light != null && light.IsIlluminating;
        }

        /// <summary>Someone who climbs into a hiding place right after he saw them was watched going in.</summary>
        void WatchHidingPlaces() {
            if (State == Mode.OpenHidingPlace) return;
            foreach (var character in LocalCharacter.Characters.Values) {
                if (character == null || character.IsDead || !runner.IsHidden(character)) continue;
                if (!lastSeen.TryGetValue(character, out float seenAt)) continue;
                CH_HidingSpot spot = runner.HidingPlaceOf(character);
                if (spot == null || Time.time - seenAt > tuning.sawHideSeconds || runner.HiddenSince(character) < seenAt - 0.05f) continue;
                // He saw that.
                lastSeen.Remove(character);
                if (BeginOpening(spot, character)) return;
                // He cannot get to it: he waits nearby for them to come out.
                lastKnownPosition = spot.Exit;
                lastKnownVelocity = Vector3.zero;
                BeginSearch();
                return;
            }
        }

        // ---- Chase -----------------------------------------------------------------------------------------------------

        /// <summary>Starts a chase, or turns an existing one on a new quarry (which is not a new chase).</summary>
        void BeginChase(LocalCharacter target) {
            bool newChase = State != Mode.Chase;
            bool newQuarry = Quarry != target;
            Quarry = target;
            State = Mode.Chase;
            lostAt = -1f;
            checkedHidingPlaces.Clear();
            if (newQuarry) nextRepath = 0f;
            if (!newChase) return;
            ChasesStarted++;
            runner.OnChaseStarted(target);
        }

        void Chase(LocalCharacter target, float distance, bool visible) {
            lostAt = -1f;
            Vector3 position = target.transform.position;
            Vector3 velocity = previousPositions.ContainsKey(target) && speeds.TryGetValue(target, out float speed)
                ? Flat(position - lastKnownPosition).normalized * speed : Vector3.zero;
            if (lastKnownPosition != Vector3.zero) lastKnownVelocity = Vector3.Lerp(lastKnownVelocity, velocity, 0.5f);
            lastKnownPosition = position;

            bool bell = runner.IsCarryingBell(target);
            float pace = tuning.ChaseSpeed(runner.Act, bell, runner.LivingInvestigators);
            if (!bell) pace = tuning.ClosingPace(pace, distance);
            if (visible && distance < tuning.lungeRange && distance > tuning.strikeDistance && Time.time >= nextLunge) {
                lungeUntil = Time.time + tuning.lungeSeconds;
                nextLunge = Time.time + tuning.lungeCooldown;
            }
            if (Time.time < lungeUntil) pace = tuning.lungeSpeed;

            // Close in on where they are going, not where they were; right on top of them, go straight for them.
            Vector3 aim = distance < DirectChaseDistance ? position : position + lastKnownVelocity * tuning.predictionSeconds;
            Steer(aim, pace, Time.time >= nextRepath || distance < DirectChaseDistance, position);

            if (visible && distance < tuning.strikeDistance + StrikeWindup && Time.time >= nextAttack
                && Vector3.Distance(Flat(transform.position), Flat(position)) < tuning.strikeDistance) {
                nextAttack = Time.time + tuning.attackCooldown;
                Strike(target);
                return;
            }
            if (visible) runner.OnCloseEncounter(target, distance);
        }

        void Strike(LocalCharacter target) {
            Catches++;
            target.TakeDamage(System.Math.Max(1L, target.Health.Value), DamageType.Melee, (IEntity)entity);
            if (!target.IsDead) return;
            ForgetQuarry();
            State = Mode.Feed;
            feedUntil = Time.time + tuning.feedSeconds;
            retreatPending = tuning.calmAfterCatchSeconds > 0f;
            Stop();
        }

        /// <summary>He is calm after a catch: he wanders the village rather than heading for anyone (he still hunts whoever he senses).</summary>
        public bool IsCalm => Time.time < calmUntil;

        /// <summary>
        /// He has taken a voice: he sinks and comes up at the search spot furthest from everyone (out of their sight), and for
        /// <see cref="CH_MonsterTuning.calmAfterCatchSeconds"/> he patrols the village at random instead of towards the crew.
        /// Without this he walked from the catch straight to the respawn and caught the same player again and again.
        /// </summary>
        /// <remarks>
        /// Runs once per catch, not per frame: a NavMesh sample and an <see cref="AnyoneCanSee"/> sight test (a raycast per
        /// living investigator) for each search spot, a few dozen spots in all.
        /// </remarks>
        void RetreatAfterCatch() {
            calmUntil = Time.time + tuning.calmAfterCatchSeconds;
            retreatCandidates.Clear();
            Transform[] spots = runner.Map.searchLocations;
            if (spots != null)
                foreach (Transform spot in spots)
                    if (spot != null && NavMesh.SamplePosition(spot.position, out NavMeshHit hit, SamplePositionRadius, agent.areaMask) && !AnyoneCanSee(hit.position))
                        retreatCandidates.Add(hit.position);
            retreatInvestigators.Clear();
            foreach (var character in LocalCharacter.Characters.Values)
                if (character != null && !character.IsDead) retreatInvestigators.Add(character.transform.position);
            int pick = CH_Retreat.Pick(retreatCandidates, retreatInvestigators, tuning.retreatMinimumDistance);
            if (pick < 0) { runner.OnRetreated(transform.position, false); return; }
            Warp(retreatCandidates[pick]);
            runner.OnRetreated(retreatCandidates[pick], true);
        }

        readonly List<Vector3> retreatCandidates = new(), retreatInvestigators = new();

        /// <summary>He has lost every sense of them: he keeps going where they were heading, then sweeps.</summary>
        void Pursue() {
            if (lostAt < 0f) lostAt = Time.time;
            float lostFor = Time.time - lostAt;
            if (lostFor > tuning.memorySeconds || Quarry == null || Quarry.IsDead) {
                BeginSearch();
                return;
            }
            Vector3 guess = lastKnownPosition + lastKnownVelocity * Mathf.Min(lostFor + tuning.predictionSeconds, GuessHorizon);
            float pace = tuning.ChaseSpeed(runner.Act, false, runner.LivingInvestigators);
            Steer(guess, tuning.ClosingPace(pace, Vector3.Distance(transform.position, guess)), Time.time >= nextRepath, lastKnownPosition);
        }

        void BeginSearch() {
            // Only a living quarry got away; a catch or a death in the lake is not an escape.
            LocalCharacter escaped = Quarry != null && !Quarry.IsDead ? Quarry : null;
            if (escaped != null) ChasesEscaped++;
            ForgetQuarry();
            State = Mode.Search;
            searchUntil = Time.time + tuning.searchSeconds;
            sweepPoints.Clear();
            sweepHeading = null;
            for (int i = 0; i < 4; i++) {
                Vector2 offset = RandomInCircle() * tuning.searchRadius;
                Vector3 candidate = lastKnownPosition + lastKnownVelocity.normalized * (tuning.searchRadius * 0.4f) + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, SamplePositionRadius, agent.areaMask)) sweepPoints.Add(hit.position);
            }
            runner.OnChaseLost(escaped);
        }

        /// <summary>
        /// A noise he did not see the source of (a missed engine strike, a wrong note, a lock clanking): he goes to where it
        /// came from and sweeps the area. It never interrupts a chase, a catch, a stare or a wardrobe he is on his way to.
        /// </summary>
        public void Investigate(Vector3 at, float seconds) {
            if (suspended || State is Mode.Chase or Mode.OpenHidingPlace or Mode.Held or Mode.Feed || agent == null || !agent.enabled) return;
            lastKnownPosition = at;
            lastKnownVelocity = Vector3.zero;
            State = Mode.Search;
            searchUntil = Time.time + seconds;
            sweepPoints.Clear();
            sweepHeading = null;
            checkedHidingPlaces.Clear();
            // The noise itself first, then round about it.
            if (NavMesh.SamplePosition(at, out NavMeshHit source, NoiseSnapRadius, agent.areaMask)) sweepPoints.Add(source.position);
            for (int i = 0; i < 3; i++) {
                Vector2 offset = RandomInCircle() * (tuning.searchRadius * 0.5f);
                if (NavMesh.SamplePosition(at + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, SamplePositionRadius, agent.areaMask)) sweepPoints.Add(hit.position);
            }
        }

        void Sweep() {
            if (Time.time > searchUntil) {
                State = Mode.Patrol;
                patrolUntil = 0f;
                return;
            }
            // Passing a hiding place close to where he lost someone, he may rattle it open. He only ever looks inside one he
            // saw someone climb into (WatchHidingPlaces), so this is a scare for whoever hides nearby, never a catch.
            CH_HidingSpot near = runner.NearestHidingPlace(transform.position, RattleRadius);
            if (near != null && runner.OccupantOf(near) == null && checkedHidingPlaces.Add(near)
                && random.NextDouble() < tuning.checkHidingChance && BeginOpening(near, null))
                return;
            while (sweepPoints.Count > 0 && Flat(sweepPoints[0] - transform.position).sqrMagnitude < SweepPointReach * SweepPointReach)
                sweepPoints.RemoveAt(0);
            Vector3 point = sweepPoints.Count > 0 ? sweepPoints[0] : lastKnownPosition;
            // Each leg starts from where he is, walking: the path to the next point replaces the old one straight away.
            bool newLeg = sweepHeading != point;
            sweepHeading = point;
            Steer(point, tuning.searchSpeed, newLeg);
        }

        /// <summary>Heads for a hiding place he can actually walk to, with a deadline; false if there is no complete path.</summary>
        bool BeginOpening(CH_HidingSpot spot, LocalCharacter quarry) {
            probePath ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(spot.Exit, out NavMeshHit hit, SamplePositionRadius, agent.areaMask)
                || !agent.CalculatePath(hit.position, probePath) || probePath.status != NavMeshPathStatus.PathComplete) return false;
            targetHidingPlace = spot;
            hidingQuarry = quarry;
            openingGivesUpAt = Time.time + tuning.openHidingGiveUpSeconds;
            State = Mode.OpenHidingPlace;
            // The tell: whoever is inside hears that he knows, and can still bolt before he gets there.
            if (quarry != null) runner.OnHidingPlaceTargeted(spot, quarry);
            return true;
        }

        /// <summary>
        /// Walks to a hiding place and pulls it open. Someone he watched climb in is torn out in front of him: his face
        /// fills their screen, he holds for <see cref="CH_MonsterTuning.dragOutHoldSeconds"/>, then the chase is on.
        /// Anyone else inside (they hid after he set off) only hears the door rattle.
        /// </summary>
        void OpenHidingPlace() {
            if (targetHidingPlace == null) { State = Mode.Patrol; return; }
            if (Time.time > openingGivesUpAt) {
                targetHidingPlace = null;
                hidingQuarry = null;
                State = Mode.Search;
                return;
            }
            Vector3 front = targetHidingPlace.Exit;
            float pace = hidingQuarry != null ? tuning.ChaseSpeed(runner.Act, false, runner.LivingInvestigators) : tuning.searchSpeed;
            if (Flat(front - transform.position).sqrMagnitude > HidingPlaceReach * HidingPlaceReach) {
                Steer(front, pace, Time.time >= nextRepath);
                return;
            }
            CH_HidingSpot spot = targetHidingPlace;
            LocalCharacter watched = hidingQuarry;
            targetHidingPlace = null;
            hidingQuarry = null;
            LocalCharacter inside = runner.OccupantOf(spot);
            if (inside == null || inside != watched || inside.IsDead) {
                runner.OnHidingPlaceOpened(spot, null);
                State = Mode.Search;
                return;
            }
            runner.OnHidingPlaceOpened(spot, inside);
            Hunt(inside, tuning.dragOutHoldSeconds + runner.DragOutBonusOf(inside));
        }

        void ForgetQuarry() {
            Quarry = null;
            lostAt = -1f;
            lungeUntil = 0f;
        }

        // ---- Patrol and the director --------------------------------------------------------------------------------------

        void Patrol() {
            if (TryRelocate()) return;
            bool arrived = Flat(patrolPoint - transform.position).sqrMagnitude < PatrolPointReach * PatrolPointReach;
            // A new leg replaces whatever path he still holds (the end of a chase, a feed), or he would stand on it.
            bool newLeg = arrived || Time.time > patrolUntil;
            if (newLeg) PickPatrolPoint();
            Steer(patrolPoint, tuning.patrolSpeed, newLeg);
        }

        void PickPatrolPoint() {
            patrolUntil = Time.time + PatrolLegSeconds;
            Vector3 candidate;
            LocalCharacter someone = IsCalm ? null : RandomLivingInvestigator();
            if (someone != null && random.NextDouble() < tuning.patrolTowardInvestigators) {
                Vector2 offset = RandomInCircle() * PatrolScatter;
                candidate = someone.transform.position + new Vector3(offset.x, 0f, offset.y);
            } else {
                Transform[] spots = runner.Map.searchLocations;
                Transform spot = spots != null && spots.Length > 0 ? spots[random.Next(spots.Length)] : null;
                candidate = spot != null ? spot.position : runner.Map.monsterSpawn.position;
            }
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, SamplePositionRadius * 2f, agent.areaMask)) patrolPoint = hit.position;
            else patrolPoint = runner.Map.monsterSpawn.position;
        }

        /// <summary>Nobody near for a long while: he rises out of the water closer to someone, out of their sight.</summary>
        bool TryRelocate() {
            if (IsCalm || Time.time < nextRelocate || Time.time - lastSensedAnyone < tuning.relocateAfterSeconds) return false;
            LocalCharacter someone = RandomLivingInvestigator();
            if (someone == null || NearestInvestigatorDistance(transform.position) < tuning.relocateWhenFurtherThan) return false;
            nextRelocate = Time.time + tuning.relocateCooldown;
            // He comes up out of the water where he can (the first attempts insist on the waterline), anywhere dark if not.
            for (int attempt = 0; attempt < RelocateAttempts; attempt++) {
                bool shoreOnly = attempt < RelocateAttempts / 2;
                float angle = (float)(random.NextDouble() * Mathf.PI * 2f);
                float radius = Mathf.Lerp(tuning.relocateDistance.x, tuning.relocateDistance.y, (float)random.NextDouble());
                Vector3 candidate = someone.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, SamplePositionRadius, agent.areaMask)) continue;
                if (shoreOnly && !NearWater(hit.position)) continue;
                if (NearestInvestigatorDistance(hit.position) < tuning.relocateDistance.x * 0.8f || AnyoneCanSee(hit.position)) continue;
                probePath ??= new NavMeshPath();
                if (!NavMesh.CalculatePath(hit.position, someone.transform.position, agent.areaMask, probePath) || probePath.status != NavMeshPathStatus.PathComplete) continue;
                agent.Warp(hit.position);
                progressPosition = hit.position;
                patrolPoint = someone.transform.position;
                patrolUntil = Time.time + PatrolLegSeconds;
                lastSensedAnyone = Time.time;
                runner.OnRelocated(hit.position, shoreOnly);
                return true;
            }
            return false;
        }

        const int RelocateAttempts = 32;
        const float WaterlineSearchRadius = 5f;

        /// <summary>Whether open water (ground below the lake's surface) lies within a few steps of <paramref name="point"/>.</summary>
        bool NearWater(Vector3 point) {
            float water = runner.Map.waterLevel;
            for (int i = 0; i < 8; i++) {
                Vector3 probe = point + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * WaterlineSearchRadius + Vector3.up * 6f;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit ground, 20f, obstacleMask, QueryTriggerInteraction.Ignore)
                    && ground.point.y < water - 0.2f) return true;
            }
            return false;
        }

        bool AnyoneCanSee(Vector3 point) {
            Vector3 head = point + Vector3.up * 1.8f;
            foreach (var character in LocalCharacter.Characters.Values) {
                if (character == null || character.IsDead) continue;
                Vector3 eye = EyeOf(character);
                if (Vector3.Distance(eye, head) < 70f && WorldInteraction.CanReach(eye, head, 70f, obstacleMask)) return true;
            }
            return false;
        }

        LocalCharacter RandomLivingInvestigator() {
            LocalCharacter pick = null;
            int seen = 0;
            foreach (var character in LocalCharacter.Characters.Values) {
                if (!IsEligible(character)) continue;
                if (random.Next(++seen) == 0) pick = character;
            }
            return pick;
        }

        float NearestInvestigatorDistance(Vector3 point) {
            float nearest = float.MaxValue;
            foreach (var character in LocalCharacter.Characters.Values)
                if (character != null && !character.IsDead) nearest = Mathf.Min(nearest, Vector3.Distance(point, character.transform.position));
            return nearest;
        }

        // ---- Movement ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Heads for <paramref name="destination"/> (or, if he cannot walk all the way there, <paramref name="fallback"/>).
        /// Paths are worked out at once and handed to the agent whole: a pending path request, or a predicted point that
        /// lands on a porch roof he cannot reach, used to leave him standing still for a moment in the middle of a chase.
        /// </summary>
        void Steer(Vector3 destination, float speed, bool repath, Vector3? fallback = null) {
            locomotion.SetTargetingType(NPCTargetingType.External);
            agent.speed = speed * (entity != null ? entity.Build.Speed : 1f);
            agent.isStopped = false;
            if (!repath && agent.hasPath && !agent.isPathStale) return;
            nextRepath = Time.time + tuning.repathInterval;
            if (TrySetPath(destination) || (fallback.HasValue && TrySetPath(fallback.Value))) return;
            // Nowhere he can walk all the way to (they are on a roof, in the lake): get as near as the NavMesh allows.
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, SamplePositionRadius, agent.areaMask))
                agent.SetDestination(hit.position);
        }

        /// <summary>Sets a whole path to <paramref name="point"/> on its own floor, at once; false if there is none.</summary>
        bool TrySetPath(Vector3 point) {
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, SamplePositionRadius, agent.areaMask)
                || Mathf.Abs(hit.position.y - point.y) > SteerFloorTolerance) return false;
            steerPath ??= new NavMeshPath();
            return agent.CalculatePath(hit.position, steerPath) && steerPath.status == NavMeshPathStatus.PathComplete && agent.SetPath(steerPath);
        }

        /// <summary>Hunting and getting nowhere (a doorframe, a crate): he forces his way along his path.</summary>
        void CheckProgress() {
            if (Time.time < progressCheckAt) return;
            bool moving = State is Mode.Chase or Mode.Search or Mode.OpenHidingPlace;
            if (moving && agent.hasPath && agent.remainingDistance > 1.5f
                && Flat(transform.position - progressPosition).sqrMagnitude < 0.3f * 0.3f) {
                Vector3[] corners = agent.path.corners;
                Vector3 next = corners.Length > 1 ? corners[1] : agent.destination;
                Vector3 nudge = transform.position + Flat(next - transform.position).normalized * tuning.stuckNudge;
                if (NavMesh.SamplePosition(nudge, out NavMeshHit hit, 1.5f, agent.areaMask)) agent.Warp(hit.position);
                agent.SetDestination(agent.destination);
            }
            progressPosition = transform.position;
            progressCheckAt = Time.time + tuning.stuckSeconds;
        }

        void Taunt() {
            if (!IsHunting || Time.time < nextTaunt) return;
            nextTaunt = Time.time + tuning.tauntInterval * (0.8f + 0.4f * (float)random.NextDouble());
            string line = Quarry != null && runner.IsCarryingItem(Quarry) && tauntIndex % 3 == 0
                ? "carry_1" : CH_Story.Taunts[tauntIndex % CH_Story.Taunts.Length];
            tauntIndex++;
            runner.SpeakFromMonster(line);
        }

        Vector2 RandomInCircle() {
            float angle = (float)(random.NextDouble() * Mathf.PI * 2f);
            float radius = Mathf.Sqrt((float)random.NextDouble());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);
    }
}
