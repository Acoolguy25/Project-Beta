using FishNet.Broadcast;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>
    /// Sappers: wave runners carrying a demolition charge. They ignore soldiers, run for the nearest
    /// building (the flag once no building stands) and blow up beside it. Killing one first is the
    /// whole counterplay, so their charge is heavy and their bodies are a Speedy's.
    /// </summary>
    public static class WV_Sappers {
        /// <summary>The name over a sapper's head; the client marks every enemy with it.</summary>
        public const string DisplayName = "Sapper";
        /// <summary>The troop whose body and pace a sapper borrows.</summary>
        public const WV_TroopKind BodyKind = WV_TroopKind.Speedy;
        /// <summary>The first wave a Demolition theme may appear in.</summary>
        public const int FirstWave = 11;
        /// <summary>Share of a Demolition wave's runners that carry a charge, rounded up.</summary>
        public const float ShareOfRunners = 0.5f;

        /// <summary>Metres from the target's nearest surface at which the charge goes off.</summary>
        public const float TriggerDistance = 3f;
        /// <summary>Radius of the blast in metres.</summary>
        public const float BlastRadius = 10f;
        /// <summary>Damage to a building at the blast's centre; it falls to <see cref="EdgeShare"/> at the rim.</summary>
        public const float StructureDamage = 320f;
        /// <summary>Damage to a soldier or vehicle at the centre.</summary>
        public const float UnitDamage = 45f;
        public const float EdgeShare = 0.6f;

        /// <summary>Damage at <paramref name="distance"/> metres from the centre of a blast of <paramref name="centreDamage"/>.</summary>
        public static float DamageAt(float centreDamage, float distance) {
            float closeness = 1f - Mathf.Clamp01(distance / BlastRadius);
            return centreDamage * Mathf.Lerp(EdgeShare, 1f, closeness);
        }

        /// <summary>Sappers in a Demolition wave with <paramref name="runners"/> runners: half, at least one.</summary>
        public static int CountFor(int runners) =>
            runners <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(runners * ShareOfRunners), 1, runners);
    }

    /// <summary>A sapper's charge went off at <see cref="position"/>: every client plays the blast.</summary>
    public struct WV_SapperBlast : IBroadcast {
        public Vector3 position;
    }
}
