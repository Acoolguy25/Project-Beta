using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>Player-called powers, unlocked by level. A wire enum: APPEND-ONLY.</summary>
    public enum TD_Ability : byte { Airstrike, Emp, Overclock, Repair, Napalm }

    public readonly struct TD_AbilityStats {
        public readonly string name;
        public readonly string unlockId;
        /// <summary>Waves between two uses by the same player (1 = once every wave).</summary>
        public readonly int cooldownWaves;
        /// <summary>Airstrike: damage at wave 1 before the wave's health scale (it grows with the enemies). Napalm: damage per second, the same way.</summary>
        public readonly float damage;
        /// <summary>Airstrike: blast radius around the lead enemy (metres).</summary>
        public readonly float radius;
        /// <summary>EMP: seconds every enemy stands still.</summary>
        public readonly float stunSeconds;
        public readonly string blurb;
        /// <summary>Overclock: seconds every tower fires faster. Napalm: seconds the road burns.</summary>
        public readonly float boostSeconds;
        /// <summary>Overclock: fire rate multiplier while it lasts. Repair: base health restored. Napalm: metres of road it sets alight.</summary>
        public readonly float amount;

        public TD_AbilityStats(string name, string unlockId, int cooldownWaves, float damage, float radius, float stunSeconds, string blurb, float boostSeconds = 0f, float amount = 0f) {
            this.boostSeconds = boostSeconds; this.amount = amount;
            this.name = name; this.unlockId = unlockId; this.cooldownWaves = cooldownWaves; this.damage = damage;
            this.radius = radius * TD_Rules.WorldScale; this.stunSeconds = stunSeconds; this.blurb = blurb;
        }
    }

    /// <summary>
    /// Airstrike (a jet bombs the enemies nearest the base) and EMP (everything stops and loses its
    /// shield). Each player has their own, recharging by waves; the server checks every use.
    /// </summary>
    public static class TD_Abilities {
        public const int Count = 5;

        /// <summary>Shop item ids of the abilities bought rather than unlocked by level (never rename a shipped id).</summary>
        public const string OverclockItem = "ability_overclock", RepairItem = "ability_repair", NapalmItem = "ability_napalm";

        static readonly TD_AbilityStats[] Abilities = {
            new("Airstrike", TD_Retention.AirstrikeUnlock, 1, 260f, 11f, 0f, "Bombs the lead enemies"),
            new("EMP Blast", TD_Retention.EmpUnlock, 3, 0f, 0f, 3f, "Stuns all, strips shields"),
            new("Overclock", OverclockItem, 2, 0f, 0f, 0f, "Towers fire faster", boostSeconds: 8f, amount: 1.6f),
            new("Repair", RepairItem, 3, 0f, 0f, 0f, "Restores base health", amount: 25f),
            // Burns the last stretch of road before the base: a wall of fire for whatever gets that far (ground only).
            new("Napalm", NapalmItem, 2, 55f, 0f, 0f, "Sets the road by the base alight", boostSeconds: 6f, amount: NapalmDesignLength * TD_Rules.WorldScale),
        };

        /// <summary>Napalm's strip of road, in design metres (one long leg of road on every map).</summary>
        const float NapalmDesignLength = 40f;

        /// <summary>Napalm stops this many metres short of the base, so the flames read as a line in front of it.</summary>
        public const float NapalmBaseGap = 3f;

        public static TD_AbilityStats Get(TD_Ability ability) => Abilities[(int)ability];

        /// <summary>True for abilities bought in the shop (their <see cref="TD_AbilityStats.unlockId"/> is a shop item id) rather than unlocked by level.</summary>
        public static bool IsBought(TD_Ability ability) => ability >= TD_Ability.Overclock;

        public static bool IsValid(TD_Ability ability) => (int)ability < Abilities.Length;

        /// <summary>
        /// Each Airstrike after the first in a wave does this share of the one before (and each EMP stuns this
        /// share as long): abilities are per player but the army is not, so four players calling four strikes
        /// a wave must not flatten Hard. One player alone is never affected.
        /// </summary>
        public const float RepeatFalloff = 0.6f;

        /// <summary>Share of full power for the <paramref name="earlier"/>+1-th use of an ability in one wave (1 for the first).</summary>
        public static float RepeatScale(int earlier) => Mathf.Pow(RepeatFalloff, Mathf.Max(0, earlier));

        /// <summary>Airstrike damage in <paramref name="wave"/> of <paramref name="mode"/>: it keeps pace with enemy health.</summary>
        public static float StrikeDamage(int wave, TD_Difficulty mode) => Get(TD_Ability.Airstrike).damage * TD_Rules.HealthScale(wave, mode);

        /// <summary>Napalm's damage per second in <paramref name="wave"/> of <paramref name="mode"/> at shop <paramref name="rank"/> (1..3).</summary>
        public static float NapalmDps(int wave, TD_Difficulty mode, int rank) =>
            Get(TD_Ability.Napalm).damage * TD_Rules.HealthScale(wave, mode) * (1f + 0.35f * Mathf.Max(0, rank - 1));

        /// <summary>Seconds Napalm burns at shop <paramref name="rank"/> (1..3).</summary>
        public static float NapalmSeconds(int rank) => Get(TD_Ability.Napalm).boostSeconds + 1.5f * Mathf.Max(0, rank - 1);

        /// <summary>The road distances (from, to) Napalm burns on the current map: the stretch just before the base.</summary>
        public static Vector2 NapalmStretch() {
            float end = TD_Rules.LaneTrack.Length - NapalmBaseGap;
            return new Vector2(Mathf.Max(0f, end - Get(TD_Ability.Napalm).amount), end);
        }

        /// <summary>
        /// Whether a player who last used <paramref name="ability"/> in <paramref name="lastWave"/> (0 = never)
        /// may use it in <paramref name="wave"/>.
        /// </summary>
        public static bool Ready(TD_Ability ability, int lastWave, int wave) => lastWave <= 0 || wave - lastWave >= Get(ability).cooldownWaves;

        /// <summary>Waves until it is ready again (0 = ready now).</summary>
        public static int WavesLeft(TD_Ability ability, int lastWave, int wave) =>
            Ready(ability, lastWave, wave) ? 0 : Get(ability).cooldownWaves - (wave - lastWave);
    }
}
