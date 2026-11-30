using System;
using System.Collections.Generic;
using RyanAssets.Characters.Shared;
using RyanAssets.GameFeel;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>Tuning for <see cref="WV_BattleFeedback"/>, serialized on the client controller.</summary>
    [Serializable]
    public sealed class WV_BattleFeedbackTuning {
        [Tooltip("Effects further than this from the camera are skipped (m): nobody sees them, and a " +
                 "big battle across the valley should not cost frames here.")]
        [Min(10f)] public float effectsDistance = 240f;

        [Header("Hits")]
        [Tooltip("Flash colour on a soldier that is hit. HitFlash triples it, so a pale colour turns a " +
                 "soldier under fire white; a deep orange reads as a hit and keeps the body coloured.")]
        public Color hitFlashColor = new(0.6f, 0.3f, 0.18f, 1f);
        [Tooltip("How long a hit soldier glows (s). Short, so a soldier hit several times keeps its shape and colour.")]
        [Min(0.01f)] public float hitFlashSeconds = 0.08f;
        [Tooltip("Damage numbers show over the commander's selected units and troops, and over enemies " +
                 "within this distance of one of them (m), so the fight being watched reads in numbers " +
                 "while the rest of the valley stays quiet.")]
        [Min(0f)] public float selectedFightRadius = 32f;
        [Min(0.1f)] public float damageNumberSize = 1f;

        [Header("Deaths")]
        [Tooltip("Size of the dust a soldier goes down in: big enough to catch at the commander's zoom " +
                 "during a fight (at 1 it was gone before you saw it), dark so a whole wave falling never " +
                 "whitens the fight.")]
        [Min(0.1f)] public float soldierBurstScale = 1.4f;
        [Tooltip("How much of the soldier's height the dust rises over, from the feet (the robots are " +
                 "about 5.6 m tall).")]
        [Range(0.1f, 1f)] public float soldierBurstHeight = 0.6f;
        [Tooltip("Colour of that dust: a near-black earth brown, much darker than the dirt lane and " +
                 "the grass so it separates from both, and never white.")]
        public Color soldierBurstTint = new(0.22f, 0.19f, 0.16f, 1f);
        [Tooltip("Size of the sparks thrown from a falling soldier's chest.")]
        [Min(0.1f)] public float soldierSparkScale = 2.4f;
        [Tooltip("Spark colour when a wave enemy falls.")]
        public Color enemyDeathTint = new(1f, 0.45f, 0.35f, 1f);
        [Tooltip("Spark colour when one of the defenders' soldiers falls.")]
        public Color defenderDeathTint = new(0.6f, 0.9f, 1f, 1f);
        [Tooltip("Camera-shake radius of a destroyed vehicle (m).")]
        [Min(1f)] public float vehicleExplosionRadius = 50f;
        [Tooltip("Size of the smoke left over a destroyed building, per grid cell of its footprint.")]
        [Min(0.1f)] public float structureSmokeScale = 3f;
        [Tooltip("A building at or below this share of its health trails smoke from its roof.")]
        [Range(0f, 1f)] public float damagedSmokeHealth = 0.5f;
        [Tooltip("Seconds between smoke puffs over a badly damaged building.")]
        [Min(0.2f)] public float damagedSmokeInterval = 1.2f;
        [Tooltip("Size of the smoke over a badly damaged building, per grid cell of its footprint.")]
        [Min(0.1f)] public float damagedSmokeScale = 1.2f;

        [Header("Ruins")]
        [Tooltip("Burn mark left on the ground where a building falls, so a lost building leaves a scar " +
                 "rather than a clean patch of grass. The same mark the battlefield's wrecks sit on.")]
        public Material ruinScorch;
        [Tooltip("Width of the burn mark as a multiple of the building's footprint.")]
        [Min(0.1f)] public float ruinScorchScale = 2f;
        [Tooltip("How long a burn mark stays (s). A rebuilt building simply covers it.")]
        [Min(1f)] public float ruinSeconds = 90f;
        [Tooltip("Charred rubble pile laid on the burn mark: a one-metre pile, scaled to the building. " +
                 "Built by Ryan/War Valley/Rebuild Ruin Rubble.")]
        public GameObject ruinRubble;
        [Tooltip("Width of the rubble pile as a share of the burn mark's width.")]
        [Range(0.1f, 1f)] public float ruinRubbleScale = 0.45f;
        [Tooltip("Chance each chunk but the first is left out of a pile, so ruins differ.")]
        [Range(0f, 0.8f)] public float ruinRubbleDropChance = 0.3f;
        [Tooltip("How far each chunk may slide from its spot in the pile (share of the pile's width).")]
        [Range(0f, 0.3f)] public float ruinRubbleJitter = 0.08f;
        [Tooltip("Most burn marks on the map at once; the oldest goes first.")]
        [Min(1)] public int maxRuins = 24;

        [Header("Shells")]
        [Tooltip("Camera-shake radius of an artillery shell or a tank round (m).")]
        [Min(1f)] public float shellShakeRadius = 35f;
        [Tooltip("Size of a tank round's impact blast.")]
        [Min(0.1f)] public float tankImpactScale = 2.5f;
        [Range(0f, 1f)] public float tankShakeStrength = 0.35f;
        [Min(0.05f)] public float tankShakeSeconds = 0.3f;
        [Range(0f, 1f)] public float tankReportVolume = 0.7f;

        [Header("Construction")]
        [Tooltip("Size of each dust puff kicked up along the footprint's edge.")]
        [Min(0.1f)] public float constructionDustScale = 3f;
        [Tooltip("Puffs along each side of the footprint per grid cell it spans; a hangar kicks up a " +
                 "longer skirt of dust than a watchtower.")]
        [Min(1)] public int constructionDustPerCell = 2;
        [Tooltip("How far outside the footprint's edge the dust rises (m), so it frames the building " +
                 "rather than hiding it.")]
        [Min(0f)] public float constructionDustSpread = 1f;
        [Tooltip("Dirt-toned, a step lighter than the valley floor, so it reads as dust thrown up from " +
                 "the ground rather than cloud.")]
        public Color constructionDustTint = new(0.86f, 0.76f, 0.6f, 1f);
        [Tooltip("How hard a finished building settles: a squash on its model, as a fraction of its height.")]
        [Range(0f, 0.5f)] public float finishSquash = 0.12f;
        [Min(0.05f)] public float finishSquashSeconds = 0.4f;

        [Header("Fallbacks")]
        [Tooltip("Height used for the top of something with no collider to measure (m).")]
        [Min(0f)] public float fallbackHeight = 2f;
    }

    /// <summary>
    /// What the battle looks and sounds like on this client, on top of the replicated shots: vehicle
    /// rounds that blow up where they land, soldiers that flash when hit and go down in a puff,
    /// vehicles that explode and shake the camera, smoke over fallen buildings, damage numbers over the fight the
    /// commander is watching, and buildings that throw up dust when placed and settle with a thud
    /// when finished (they already rise out of the ground as they are built, in
    /// <see cref="WV_Constructable"/>).
    /// <para>
    /// Everything is a reaction to state the server already replicates - health, deaths, the
    /// construction flag, and the unit shot RPC - so nothing here can disagree with the game.
    /// </para>
    /// </summary>
    public sealed class WV_BattleFeedback {
        /// <summary>A finished building's build sound, pitched down so it reads as a settling thud.</summary>
        const float FinishedPitchSemitones = -3f;

        sealed class Tracked {
            public EntityBase Entity;
            public Action Unbind;
            /// <summary>When this building next puffs damage smoke (each keeps its own beat).</summary>
            public float NextSmoke;
        }

        readonly WV_BattleFeedbackTuning tuning;
        readonly WV_CommanderSelection selection;
        readonly Dictionary<EntityBase, Tracked> tracked = new();
        readonly Queue<GameObject> ruins = new();
        bool enabled;

        public WV_BattleFeedback(WV_BattleFeedbackTuning tuning, WV_CommanderSelection selection) {
            this.tuning = tuning ?? new WV_BattleFeedbackTuning();
            this.selection = selection;
        }

        public void Enable() {
            if (enabled)
                return;
            enabled = true;
            EntityBase.EntityAdded += HandleEntityAdded;
            EntityBase.EntityRemoved += HandleEntityRemoved;
            // Soldiers are not in the entity registry: characters publish their own roster.
            GameCharacter.GameCharacterAdded += HandleCharacterAdded;
            GameCharacter.GameCharacterRemoved += HandleEntityRemoved;
            WV_UnitAnimation.ShotShown += HandleShotShown;
            // Whatever already stands is adopted silently, so joining a round in progress does not
            // set off a dust storm over every building on the map.
            foreach (EntityBase entity in EntityBase.All)
                Track(entity, announce: false);
            foreach (List<GameCharacter> team in GameCharacter.TeamToCharacter.Values) {
                foreach (GameCharacter character in team)
                    Track(character, announce: false);
            }
        }

        public void Disable() {
            if (!enabled)
                return;
            enabled = false;
            EntityBase.EntityAdded -= HandleEntityAdded;
            EntityBase.EntityRemoved -= HandleEntityRemoved;
            GameCharacter.GameCharacterAdded -= HandleCharacterAdded;
            GameCharacter.GameCharacterRemoved -= HandleEntityRemoved;
            WV_UnitAnimation.ShotShown -= HandleShotShown;
            foreach (Tracked entry in tracked.Values)
                entry.Unbind?.Invoke();
            tracked.Clear();
            foreach (GameObject ruin in ruins) {
                if (ruin != null)
                    UnityEngine.Object.Destroy(ruin);
            }
            ruins.Clear();
        }

        /// <summary>
        /// Called every frame: a building at half health or less trails smoke from its roof, so the
        /// commander sees which part of the base is about to fall without reading a health bar.
        /// </summary>
        public void Tick() {
            if (!enabled)
                return;
            float now = Time.time;
            foreach (Tracked entry in tracked.Values) {
                if (now < entry.NextSmoke || entry.Entity is not StructureComponent)
                    continue;
                float damage = Damage(entry.Entity);
                if (damage <= 0f)
                    continue;
                // Each building keeps its own loose beat, so a battered base never puffs in lockstep.
                entry.NextSmoke = now + tuning.damagedSmokeInterval
                                  * UnityEngine.Random.Range(1f - SmokeBeatJitter, 1f + SmokeBeatJitter);
                Vector3 top = GetTop(entry.Entity);
                if (!IsWorthShowing(top))
                    continue;
                float cells = entry.Entity.TryGetComponent(out WV_Constructable site) ? Mathf.Sqrt(site.FootprintCells) : 1f;
                // The closer to falling, the thicker the plume.
                GameFx.Play(FxKind.Smoke, top, tuning.damagedSmokeScale * cells * Mathf.Lerp(1f, 1.8f, damage));
            }
        }

        /// <summary>Share either side of the smoke interval each building's beat may wander.</summary>
        const float SmokeBeatJitter = 0.35f;

        /// <summary>
        /// 0 while a standing building is above <see cref="WV_BattleFeedbackTuning.damagedSmokeHealth"/> of its
        /// health (or still rising), up to 1 as it nears zero.
        /// </summary>
        float Damage(EntityBase entity) {
            if (entity == null || entity.HealthComponent == null)
                return 0f;
            if (entity.TryGetComponent(out WV_Constructable site) && !site.IsOperational)
                return 0f;
            long max = entity.MaxHealth.Value, health = entity.Health.Value;
            float threshold = max * tuning.damagedSmokeHealth;
            if (max <= 0 || health <= 0 || health > threshold || threshold <= 0f)
                return 0f;
            return 1f - health / threshold;
        }

        // --- Tracking -----------------------------------------------------------

        void HandleEntityAdded(EntityBase entity) => Track(entity, announce: true);

        void HandleCharacterAdded(GameCharacter character) => Track(character, announce: false);

        void HandleEntityRemoved(EntityBase entity) {
            if (entity != null && tracked.Remove(entity, out Tracked entry))
                entry.Unbind?.Invoke();
        }

        void Track(EntityBase entity, bool announce) {
            if (entity == null || entity.HealthComponent == null || tracked.ContainsKey(entity))
                return;

            void OnHealthChanged(long previous, long next, bool asServer) {
                if (!asServer && next < previous && previous > 0)
                    HandleDamaged(entity, previous - next);
            }
            void OnDied(DamageType source, IEntity attacker) {
                if (source is not (DamageType.Reset or DamageType.Despawn))
                    HandleDied(entity);
            }

            entity.Health.OnChange += OnHealthChanged;
            entity.OnDied += OnDied;
            entity.TryGetComponent(out WV_Constructable constructable);
            if (constructable != null)
                constructable.Completed += PlayFinished;
            tracked.Add(entity, new Tracked {
                Entity = entity,
                Unbind = () => {
                    if (constructable != null)
                        constructable.Completed -= PlayFinished;
                    if (entity == null || entity.HealthComponent == null)
                        return;
                    entity.Health.OnChange -= OnHealthChanged;
                    entity.OnDied -= OnDied;
                }
            });

            if (announce && constructable != null && !constructable.IsOperational)
                PlayPlaced(constructable);
        }

        // --- Hits and deaths -----------------------------------------------------

        void HandleDamaged(EntityBase entity, long amount) {
            if (!IsWorthShowing(entity.transform.position))
                return;
            // Vehicles and buildings flash through their own owner colour; the robot soldiers do not.
            if (entity is GameCharacter character)
                HitFlash.On(character, tuning.hitFlashColor, tuning.hitFlashSeconds);
            if (IsInWatchedFight(entity))
                FloatingText.Damage(GetTop(entity), amount, tuning.damageNumberSize);
        }

        void HandleDied(EntityBase entity) {
            Vector3 position = entity.transform.position;
            if (!IsWorthShowing(position))
                return;
            switch (entity) {
                case WV_Unit unit:
                    GameFx.Explosion(GetCentre(entity), large: unit.Kind is WV_UnitKind.Tank or WV_UnitKind.Bomber,
                        tuning.vehicleExplosionRadius);
                    break;
                case GameCharacter:
                    Color side = IsWave(entity) ? tuning.enemyDeathTint : tuning.defenderDeathTint;
                    GameFx.Poof(position, (GetTop(entity).y - position.y) * tuning.soldierBurstHeight,
                        tuning.soldierBurstTint, tuning.soldierBurstScale);
                    GameFx.Play(FxKind.Sparks, GetCentre(entity), side, tuning.soldierSparkScale);
                    GameSfx.PlayAt(SfxCue.Kill, position);
                    break;
                case StructureComponent:
                    // The structure's shared ExplosionEffect throws its debris, and the kit gives that
                    // blast its boom and camera shake; this only adds smoke that hangs over the ruin.
                    float cells = entity.TryGetComponent(out WV_Constructable site) ? Mathf.Sqrt(site.FootprintCells) : 1f;
                    GameFx.Play(FxKind.Smoke, position, tuning.structureSmokeScale * cells);
                    LeaveRuin(position, cells * WV_Rules.GridSize * tuning.ruinScorchScale);
                    break;
            }
        }

        /// <summary>A flat burn mark on the ground where a building fell, removed after a while.</summary>
        void LeaveRuin(Vector3 position, float width) {
            if (tuning.ruinScorch == null)
                return;
            while (ruins.Count >= tuning.maxRuins) {
                GameObject oldest = ruins.Dequeue();
                if (oldest != null)
                    UnityEngine.Object.Destroy(oldest);
            }
            // A building's origin sits on its levelled pad; Terrain.activeTerrain can be another
            // map's terrain, so the origin is the ground height to trust.
            // An unscaled root holds the stretched burn quad and the rubble, so the chunks keep their shape.
            var ruin = new GameObject("Ruin");
            ruin.transform.position = position;
            var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mark.name = "Ruin Scorch";
            UnityEngine.Object.Destroy(mark.GetComponent<Collider>());
            mark.transform.SetParent(ruin.transform, false);
            mark.transform.SetPositionAndRotation(position + Vector3.up * 0.08f,
                Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f));
            mark.transform.localScale = new Vector3(width, width, 1f);
            var renderer = mark.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = tuning.ruinScorch;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            PileRubble(ruin.transform, position, width);
            ruins.Enqueue(ruin);
            UnityEngine.Object.Destroy(ruin, tuning.ruinSeconds);
        }

        /// <summary>
        /// The charred pile on the inner part of the burn, under the ruin's root so it goes with it. Every
        /// ruin shuffles the pile: a random turn, a mirror, a few chunks dropped and the rest nudged and
        /// tipped, so two ruins side by side never read as copies.
        /// </summary>
        void PileRubble(Transform root, Vector3 centre, float width) {
            if (tuning.ruinRubble == null)
                return;
            GameObject pile = UnityEngine.Object.Instantiate(tuning.ruinRubble, centre,
                Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), root);
            float scale = width * tuning.ruinRubbleScale;
            float mirror = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            pile.transform.localScale = new Vector3(scale * mirror, scale, scale);
            Transform chunks = pile.transform;
            for (int i = 0; i < chunks.childCount; i++) {
                Transform chunk = chunks.GetChild(i);
                // The first chunk is the heart of the pile and always stays.
                if (i > 0 && UnityEngine.Random.value < tuning.ruinRubbleDropChance) {
                    chunk.gameObject.SetActive(false);
                    continue;
                }
                Vector2 nudge = UnityEngine.Random.insideUnitCircle * tuning.ruinRubbleJitter;
                chunk.localPosition += new Vector3(nudge.x, 0f, nudge.y);
                chunk.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-12f, 12f), UnityEngine.Random.Range(0f, 360f),
                    UnityEngine.Random.Range(-12f, 12f)) * chunk.localRotation;
                chunk.localScale *= UnityEngine.Random.Range(0.85f, 1.15f);
            }
        }

        void HandleShotShown(WV_UnitAnimation shooter, Vector3 muzzle, Vector3 impact) {
            if (shooter == null || !IsWorthShowing(impact) || !shooter.TryGetComponent(out WV_Unit unit))
                return;
            switch (unit.Kind) {
                case WV_UnitKind.Artillery:
                    GameFx.Explosion(impact, large: false, tuning.shellShakeRadius);
                    break;
                case WV_UnitKind.Bomber:
                    GameFx.Explosion(impact, large: true, tuning.shellShakeRadius);
                    break;
                case WV_UnitKind.Tank:
                    GameFx.Play(FxKind.ExplosionSmall, impact, tuning.tankImpactScale);
                    GameSfx.PlayAt(SfxCue.Explosion, impact, tuning.tankReportVolume);
                    CameraShake.Explosion(impact, tuning.shellShakeRadius, tuning.tankShakeStrength, tuning.tankShakeSeconds);
                    break;
            }
        }

        /// <summary>
        /// True for something the commander has selected, or for an enemy close to it: the fight the
        /// commander is watching, which is where numbers help rather than clutter.
        /// </summary>
        bool IsInWatchedFight(EntityBase entity) {
            if (selection == null || selection.Count == 0)
                return false;
            if (entity is WV_Unit unit && selection.Contains(unit))
                return true;
            if (entity is GameCharacter character && selection.Contains(character))
                return true;
            if (!IsWave(entity))
                return false;

            Vector3 position = entity.transform.position;
            float radiusSquared = tuning.selectedFightRadius * tuning.selectedFightRadius;
            foreach (WV_Unit member in selection.Units) {
                if (member != null && (member.transform.position - position).sqrMagnitude <= radiusSquared)
                    return true;
            }
            foreach (GameCharacter member in selection.Troops) {
                if (member != null && (member.transform.position - position).sqrMagnitude <= radiusSquared)
                    return true;
            }
            return false;
        }

        static bool IsWave(EntityBase entity) =>
            entity.Team != null && entity.Team.realTeam == WV_Alliances.GetWaveSide();

        bool IsWorthShowing(Vector3 position) {
            Camera camera = Camera.main;
            return camera != null
                   && (camera.transform.position - position).sqrMagnitude <= tuning.effectsDistance * tuning.effectsDistance;
        }

        Vector3 GetCentre(Component entity) =>
            entity.TryGetComponent(out Collider body)
                ? body.bounds.center
                : entity.transform.position + Vector3.up * (tuning.fallbackHeight * 0.5f);

        Vector3 GetTop(Component entity) {
            if (!entity.TryGetComponent(out Collider body))
                return entity.transform.position + Vector3.up * tuning.fallbackHeight;
            Bounds bounds = body.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        // --- Construction -------------------------------------------------------

        void PlayPlaced(WV_Constructable site) {
            Vector3 position = site.transform.position;
            if (!IsWorthShowing(position))
                return;
            PlayDust(site);
            GameSfx.PlayAt(SfxCue.Build, position);
        }

        /// <summary>
        /// A skirt of dust kicked up at ground level all around the footprint's edge: more puffs the
        /// more cells the building covers, and the building itself left in view.
        /// </summary>
        void PlayDust(WV_Constructable site) {
            Transform root = site.transform;
            Bounds local = site.LocalPlacementBounds;
            Vector3 lossy = root.lossyScale;
            float halfX = Mathf.Abs(local.extents.x * lossy.x) + tuning.constructionDustSpread;
            float halfZ = Mathf.Abs(local.extents.z * lossy.z) + tuning.constructionDustSpread;
            Vector3 centre = root.TransformPoint(new Vector3(local.center.x, 0f, local.center.z));
            centre.y = root.position.y;
            int perSide = Mathf.Max(1, site.FootprintCells) * tuning.constructionDustPerCell;
            Vector3 right = root.right;
            Vector3 forward = root.forward;
            // Walk the four sides corner to corner; each side starts at its own corner, so the
            // corners are covered once.
            for (int side = 0; side < 4; side++) {
                for (int i = 0; i < perSide; i++) {
                    float t = Mathf.Lerp(-1f, 1f, i / (float)perSide);
                    Vector2 edge = side switch {
                        0 => new Vector2(t, -1f),
                        1 => new Vector2(1f, t),
                        2 => new Vector2(-t, 1f),
                        _ => new Vector2(-1f, -t)
                    };
                    Vector3 point = centre + right * (edge.x * halfX) + forward * (edge.y * halfZ);
                    GameFx.Play(FxKind.DustPuff, point, tuning.constructionDustTint, tuning.constructionDustScale);
                }
            }
        }

        /// <summary>A finished building settles into place in a cloud of dust.</summary>
        void PlayFinished(WV_Constructable site) {
            Vector3 position = site.transform.position;
            if (!IsWorthShowing(position))
                return;
            PlayDust(site);
            GameSfx.PlayAt(SfxCue.Build, position, 1f, GameSfx.Semitones(FinishedPitchSemitones));
            if (site.BuildingRoot != null)
                Punch.Squash(site.BuildingRoot, tuning.finishSquash, tuning.finishSquashSeconds);
        }
    }
}
