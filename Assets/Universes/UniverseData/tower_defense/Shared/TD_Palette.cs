using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>
    /// The colour each tower and enemy is identified by, shared by the world (tower trims, shots) and
    /// the HUD (shop cards, wave preview), so a frost tower is the same blue everywhere.
    /// </summary>
    public static class TD_Palette {
        static readonly Color[] Towers = {
            new(1f, 0.78f, 0.25f),   // Gunner
            new(1f, 0.5f, 0.24f),    // Cannon
            new(0.45f, 0.83f, 1f),   // Frost
            new(0.93f, 0.33f, 0.4f), // Sniper
            new(0.62f, 0.5f, 1f),    // Tesla
            new(0.36f, 0.56f, 1f),   // Artillery (the Mortar kind): a team blue, as no enemy is painted (they are army green and desert tan)
            new(1f, 0.4f, 0.55f),    // Missiles
            new(0.3f, 1f, 0.8f),     // Laser
            new(0.55f, 0.85f, 0.35f), // Supply Depot: money green
        };

        /// <summary>
        /// The enemy army's one backing colour (drone bursts and other enemy-side effects): the rust of their hull
        /// paint, so the HUD repeats the world instead of a rainbow of per-kind colours.
        /// </summary>
        public static readonly Color Hostile = new(0.78f, 0.42f, 0.32f);

        static readonly Color[] Enemies = {
            new(0.72f, 0.85f, 0.45f), // Scout
            new(0.95f, 0.75f, 0.35f), // APC
            new(0.95f, 0.5f, 0.3f),   // Tank
            new(0.55f, 0.75f, 1f),    // Chopper
            new(0.9f, 0.3f, 0.35f),   // Heavy Tank
            new(0.4f, 0.85f, 0.95f),  // Shield Tank
            new(0.45f, 0.95f, 0.6f),  // Medic
            new(0.85f, 0.55f, 0.95f), // Carrier
            new(1f, 0.92f, 0.45f),    // Drone
            new(1f, 0.55f, 0.2f),     // Raider
            new(0.75f, 0.45f, 0.95f), // Juggernaut
            new(0.35f, 0.95f, 0.85f), // Gunship
            new(1f, 0.72f, 0.3f),     // Sky Fortress (amber: its war-red hull stands out on the tinted portrait backing)
            new(0.95f, 0.45f, 0.85f), // Jammer (the magenta of its jamming field)
        };

        /// <summary>A Jammer's field and the static on the towers it silences.</summary>
        public static readonly Color Jam = new(0.95f, 0.45f, 0.85f);

        /// <summary>Energy shields (bubbles, the shield bar, the break flash).</summary>
        public static readonly Color Shield = new(0.4f, 0.85f, 1f);
        /// <summary>Medic heal sparkles and the healed popup.</summary>
        public static readonly Color Heal = new(0.4f, 1f, 0.55f);
        /// <summary>Star ratings (filled; empty stars use the theme's muted colour).</summary>
        public static readonly Color Star = new(1f, 0.82f, 0.25f);

        /// <summary>Accent per mode (vote cards, the wave title, the result card).</summary>
        static readonly Color[] Modes = {
            new(0.45f, 0.85f, 0.5f), // Normal
            new(0.95f, 0.38f, 0.32f), // Hard
            new(0.68f, 0.5f, 1f),    // Endless
        };

        /// <summary>Accent per ability (pills, the strike marker, the shockwave).</summary>
        static readonly Color[] Abilities = {
            new(1f, 0.55f, 0.25f), // Airstrike
            new(0.45f, 0.75f, 1f), // EMP
            new(1f, 0.85f, 0.2f), // Overclock
            new(0.4f, 0.9f, 0.5f), // Repair
            new(1f, 0.42f, 0.12f), // Napalm
        };

        public static readonly Color HealthHigh = new(0.35f, 0.9f, 0.45f);
        public static readonly Color HealthMid = new(1f, 0.8f, 0.25f);
        public static readonly Color HealthLow = new(0.95f, 0.3f, 0.3f);

        /// <summary>Elite forms: First (the action key's choice) glows amber, Second violet, on every tower.</summary>
        public static readonly Color EliteFirst = new(1f, 0.62f, 0.16f), EliteSecond = new(0.72f, 0.42f, 1f);

        public static Color Elite(TD_TowerPath path) => path == TD_TowerPath.Second ? EliteSecond : EliteFirst;

        public static Color Tower(TD_TowerKind kind) => Towers[(int)kind];
        public static Color Enemy(TD_EnemyKind kind) => Enemies[(int)kind];
        public static Color Mode(TD_Difficulty mode) => Modes[(int)mode];
        public static Color Ability(TD_Ability ability) => Abilities[(int)ability];

        static readonly Color[] Maps = {
            new(0.5f, 0.85f, 0.45f), // Meadow
            new(1f, 0.72f, 0.3f),    // Switchback
            new(0.45f, 0.8f, 1f),    // Spiral
        };

        /// <summary>The accent of a map's card on the map vote.</summary>
        public static Color Map(TD_MapId map) => Maps[Mathf.Clamp((int)map, 0, Maps.Length - 1)];

        /// <summary>Green when healthy, amber at half, red when nearly destroyed.</summary>
        public static Color Health(float fraction) => fraction > 0.5f
            ? Color.Lerp(HealthMid, HealthHigh, (fraction - 0.5f) * 2f)
            : Color.Lerp(HealthLow, HealthMid, fraction * 2f);

        /// <summary>Icon file names (in UI/Icons, without "td_" or extension) per tower and enemy.</summary>
        public static string TowerIcon(TD_TowerKind kind) => "tower_" + kind.ToString().ToLowerInvariant();
        public static string EnemyIcon(TD_EnemyKind kind) => "enemy_" + kind.ToString().ToLowerInvariant();
        public static string ModeIcon(TD_Difficulty mode) => "mode_" + mode.ToString().ToLowerInvariant();
        public static string AbilityIcon(TD_Ability ability) => "ability_" + ability.ToString().ToLowerInvariant();
    }
}
