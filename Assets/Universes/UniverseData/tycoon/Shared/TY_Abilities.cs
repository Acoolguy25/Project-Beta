using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>The abilities a player can buy: two they trigger and the rest work on their own. Saved and sent by value: append only.</summary>
    public enum TY_AbilityId : byte { Dash, Overdrive, Magnet, Radar, LuckyCharm, GoldenTouch }

    /// <summary>A player's level in each ability (0 = not bought). Plain fields: FishNet generates the serializer.</summary>
    public struct TY_AbilityLevels {
        public byte dash, overdrive, magnet, radar;
        /// <summary>Appended 2026-12.</summary>
        public byte luckyCharm, goldenTouch;
    }

    public readonly struct TY_Ability {
        public readonly TY_AbilityId id;
        public readonly string name;
        public readonly string icon;
        public readonly bool active;
        public readonly int maxLevel;
        /// <summary>Gems for each level (index 0 buys level 1).</summary>
        public readonly int[] costs;

        public TY_Ability(TY_AbilityId id, string name, string icon, bool active, params int[] costs) {
            this.id = id; this.name = name; this.icon = icon; this.active = active; this.costs = costs; maxLevel = costs.Length;
        }
    }

    /// <summary>
    /// Ability rules, shared so the server applies them and the HUD shows the same numbers.
    /// Dash and Overdrive are triggered (keys Q and E) and then recharge; the others are always on.
    /// </summary>
    public static class TY_Abilities {
        public static readonly TY_Ability[] All = {
            new(TY_AbilityId.Dash, "Brick Dash", "bolt", true, 120, 260, 520),
            new(TY_AbilityId.Overdrive, "Overdrive", "local_fire_department", true, 200, 420, 800),
            new(TY_AbilityId.Magnet, "Coin Magnet", "paid", false, 100, 240, 480),
            new(TY_AbilityId.Radar, "Coin Radar", "explore", false, 100, 240, 480),
            new(TY_AbilityId.LuckyCharm, "Lucky Charm", "auto_awesome", false, 160, 340, 680),
            new(TY_AbilityId.GoldenTouch, "Golden Touch", "pan_tool", false, 140, 300, 600),
        };

        public static TY_Ability Get(TY_AbilityId id) => All[(int)id];

        public static int Level(this TY_AbilityLevels levels, TY_AbilityId id) => id switch {
            TY_AbilityId.Dash => levels.dash,
            TY_AbilityId.Overdrive => levels.overdrive,
            TY_AbilityId.Magnet => levels.magnet,
            TY_AbilityId.Radar => levels.radar,
            TY_AbilityId.LuckyCharm => levels.luckyCharm,
            TY_AbilityId.GoldenTouch => levels.goldenTouch,
            _ => 0,
        };

        public static TY_AbilityLevels WithLevel(this TY_AbilityLevels levels, TY_AbilityId id, int level) {
            byte v = (byte)Mathf.Clamp(level, 0, Get(id).maxLevel);
            switch (id) {
                case TY_AbilityId.Dash: levels.dash = v; break;
                case TY_AbilityId.Overdrive: levels.overdrive = v; break;
                case TY_AbilityId.Magnet: levels.magnet = v; break;
                case TY_AbilityId.Radar: levels.radar = v; break;
                case TY_AbilityId.LuckyCharm: levels.luckyCharm = v; break;
                case TY_AbilityId.GoldenTouch: levels.goldenTouch = v; break;
            }
            return levels;
        }

        // ---------------------------------------------------------------- numbers (level 1..3)
        /// <summary>Dash: seconds of speed-up, its speed multiplier, and the recharge.</summary>
        public static float DashSeconds(int level) => 1.2f + 0.4f * level;
        public static float DashSpeed(int level) => 1.8f + 0.2f * level;
        public static float DashCooldown(int level) => 14f - 2f * level;

        /// <summary>Overdrive: seconds of boosted income, the multiplier, and the recharge.</summary>
        public static float OverdriveSeconds(int level) => 8f + 4f * level;
        public static float OverdriveMultiplier(int level) => 1.5f + 0.25f * level;
        public static float OverdriveCooldown(int level) => 150f - 15f * level;

        /// <summary>Magnet: how far (metres) from a gold coin it already counts as grabbed.</summary>
        public static float MagnetRange(int level) => level <= 0 ? 0f : 2f + 2f * level;

        /// <summary>Radar: share of the wait between gold coins that is saved.</summary>
        public static float RadarFactor(int level) => 1f - 0.12f * Mathf.Clamp(level, 0, 3);

        /// <summary>Lucky Charm: share of the wait between lucky bricks that is kept (lower = lucky bricks come sooner).</summary>
        public static float LuckyWaitFactor(int level) => 1f - 0.15f * Mathf.Clamp(level, 0, 3);

        /// <summary>Golden Touch: what a grabbed gold coin pays, times the usual reward.</summary>
        public static float GoldenTouchMultiplier(int level) => 1f + 0.3f * Mathf.Clamp(level, 0, 3);

        public static float Cooldown(TY_AbilityId id, int level) => id == TY_AbilityId.Dash ? DashCooldown(level) : OverdriveCooldown(level);

        /// <summary>Seconds a triggered ability runs once used (Dash's burst, Overdrive's boost).</summary>
        public static float ActiveSeconds(TY_AbilityId id, int level) => id == TY_AbilityId.Dash ? DashSeconds(level) : OverdriveSeconds(level);

        /// <summary>
        /// Seconds the triggered ability still runs, from the seconds until it is ready again: it was used
        /// <c>Cooldown - readyIn</c> seconds ago, and runs for <see cref="ActiveSeconds"/> of those.
        /// </summary>
        public static float ActiveLeft(TY_AbilityId id, int level, float readyIn) =>
            level <= 0 || readyIn <= 0f ? 0f : Mathf.Max(0f, ActiveSeconds(id, level) - (Cooldown(id, level) - readyIn));
    }
}
