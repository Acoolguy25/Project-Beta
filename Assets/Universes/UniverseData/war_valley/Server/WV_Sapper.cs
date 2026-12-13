using System.Collections.Generic;
using FishNet;
using RyanAssets.Characters.Server;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>
    /// The demolition charge on a sapper (<see cref="WV_Sappers"/>). <see cref="WV_NPC"/> asks it what to
    /// chase instead of the flag; this component sets the charge off once the sapper stands beside its
    /// building, hurting everything of the commanders' around it, and removes the sapper with the blast.
    /// </summary>
    [RequireComponent(typeof(GameCharacter))]
    public sealed class WV_Sapper : MonoBehaviour {
        const float RetargetInterval = 1f;
        const int OverlapCapacity = 128;

        static readonly Collider[] Overlap = new Collider[OverlapCapacity];
        static readonly HashSet<EntityBase> Seen = new();

        GameCharacter character;
        EntityBase target;
        float nextRetarget;
        bool detonated;

        /// <summary>Arms <paramref name="npc"/> as a sapper. Call before its first frame, beside <see cref="WV_NPC"/>.</summary>
        public static WV_Sapper Attach(GameObject npc) => npc.AddComponent<WV_Sapper>();

        void Awake() {
            character = GetComponent<GameCharacter>();
        }

        /// <summary>
        /// Points <paramref name="npc"/> at the nearest standing building, re-checked every second so a
        /// sapper whose building fell runs on to the next one. The flag is the last target.
        /// </summary>
        public void Steer(LocalNPC npc) {
            if (detonated)
                return;
            if (target == null || target.IsDead || Time.time >= nextRetarget) {
                nextRetarget = Time.time + RetargetInterval;
                target = FindTarget();
            }
            if (target != null && !ReferenceEquals(npc.CurrentAttackEntityTarget, target))
                npc.TargetEntity(target);
        }

        void Update() {
            if (detonated || character.IsDead || target == null || target.IsDead)
                return;
            if (SurfaceDistance(target, transform.position) <= WV_Sappers.TriggerDistance)
                Detonate();
        }

        EntityBase FindTarget() {
            TeamConfig team = character.GetTeam();
            EntityBase best = null;
            float bestDistance = float.MaxValue;
            foreach (EntityBase entity in EntityBase.All) {
                if (entity == null || entity.IsDead || entity is WV_Flag)
                    continue;
                // Building sites and wall links are not worth a charge: a finished building is.
                if (!entity.TryGetComponent(out WV_Constructable site) || !site.IsOperational
                    || entity.TryGetComponent(out WV_DestructibleObstacle _))
                    continue;
                if (!WV_Combat.IsValidTarget(entity, team))
                    continue;
                float distance = (entity.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance) {
                    bestDistance = distance;
                    best = entity;
                }
            }
            if (best != null)
                return best;
            WV_Flag flag = WV_Flag.Instance;
            return flag != null && !flag.IsDead ? flag : null;
        }

        /// <summary>Metres from <paramref name="point"/> to the nearest collider surface of <paramref name="entity"/>.</summary>
        static float SurfaceDistance(EntityBase entity, Vector3 point) {
            float best = float.MaxValue;
            foreach (Collider collider in entity.GetComponentsInChildren<Collider>()) {
                if (!collider.enabled || collider.isTrigger)
                    continue;
                best = Mathf.Min(best, Vector3.Distance(ClosestPoint(collider, point), point));
            }
            return best == float.MaxValue ? Vector3.Distance(entity.transform.position, point) : best;
        }

        /// <summary>
        /// The nearest point of <paramref name="collider"/>. Physics can only answer that for primitive and
        /// convex colliders (for a concave building mesh it hands back the query point itself, which set
        /// every charge off on the spot); a concave mesh answers with its bounds.
        /// </summary>
        static Vector3 ClosestPoint(Collider collider, Vector3 point) =>
            collider is BoxCollider or SphereCollider or CapsuleCollider || collider is MeshCollider { convex: true }
                ? collider.ClosestPoint(point)
                : collider.bounds.ClosestPoint(point);

        void Detonate() {
            detonated = true;
            Vector3 centre = transform.position;
            TeamConfig team = character.GetTeam();
            Seen.Clear();
            int count = Physics.OverlapSphereNonAlloc(centre, WV_Sappers.BlastRadius, Overlap, WV_Combat.TargetMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                EntityBase entity = Overlap[i].GetComponentInParent<EntityBase>();
                if (entity == null || entity == character || !Seen.Add(entity) || !WV_Combat.IsValidTarget(entity, team))
                    continue;
                bool building = entity is WV_Flag || entity.TryGetComponent(out WV_Constructable _);
                float distance = Vector3.Distance(Flat(entity.transform.position), Flat(centre));
                float damage = WV_Sappers.DamageAt(building ? WV_Sappers.StructureDamage : WV_Sappers.UnitDamage, distance);
                entity.TakeDamage((long)Mathf.Max(1f, damage), DamageType.Explosion, (IEntity)character);
            }
            InstanceFinder.ServerManager.Broadcast(new WV_SapperBlast { position = centre }, true);
            // The sapper goes with its charge. It counts as defeated, but nobody is credited for it. The body is
            // removed in the same frame: a ragdoll waking up inside a clump of sappers flung its neighbours away.
            character.Kill(DamageType.Explosion, (IEntity)character);
            if (character.IsSpawned)
                character.Despawn();
        }

        static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);
    }
}
