using RyanAssets.Retention;

namespace Universes.UniverseData.obby {
    /// <summary>
    /// Sky Obby's side of the shared retention kit: the level unlock table, the daily challenge pool
    /// and the stat keys the server reports. Shared, so the client draws the same unlocks the server
    /// announces. Obby unlocks are cosmetic (trails, flags, finish effects) plus one helper (the star
    /// radar), so a new player and a veteran race the same course on equal terms.
    /// </summary>
    public static class OB_Retention {
        public const string Universe = "obby";

        // ---------------------------------------------------------------- unlock ids (never rename a shipped id)
        public const string CloudTrailUnlock = "cloud_trail";
        public const string StarRadarUnlock = "star_radar";
        public const string GoldFlagsUnlock = "gold_flags";
        public const string SparkTrailUnlock = "spark_trail";
        public const string ConfettiFinishUnlock = "confetti_finish";
        public const string RainbowTrailUnlock = "rainbow_trail";
        public const string CometTrailUnlock = "comet_trail";
        public const string ChampionTrailUnlock = "champion_trail";

        public static readonly UnlockDefinition[] Unlocks = {
            new(2, CloudTrailUnlock, "Cloud Trail", "Puffs of cloud follow your steps.", "cloud"),
            new(4, StarRadarUnlock, "Star Radar", "Missing stars glow.", "star"),
            new(6, GoldFlagsUnlock, "Gold Flags", "Your checkpoint flags fly gold.", "flying_flag"),
            new(8, SparkTrailUnlock, "Spark Trail", "Electric sparks crackle behind you.", "bolt"),
            new(10, ConfettiFinishUnlock, "Finish Fireworks", "Fireworks burst as you cross the line.", "celebration"),
            new(13, RainbowTrailUnlock, "Rainbow Trail", "A full rainbow streams behind you.", "auto_awesome"),
            new(17, CometTrailUnlock, "Comet Trail", "A blazing comet tail follows you.", "local_fire_department"),
            new(22, ChampionTrailUnlock, "Champion's Gold", "Molten gold streams behind you.", "laurels_trophy"),
        };

        // ---------------------------------------------------------------- stat keys (free-form, reported by the server)
        public const string CheckpointsStat = "checkpoints";
        public const string CoinsStat = "coins";
        public const string StarsStat = "stars";
        public const string FinishStat = "finish";
        public const string SilverStat = "silver_or_better";
        public const string GoldStat = "gold";
        /// <summary>Highest tier reached in one race, as 1 (Basic) to 6 (Extreme).</summary>
        public const string TierStat = "tier";
        public const string CleanTierStat = "clean_tier";
        public const string PerfectTierStat = "perfect_tier";
        public const string GravityStat = "gravity_stages";
        public const string LavaStat = "lava_escapes";
        public const string PodiumStat = "podium";
        /// <summary>Flight stages cleared (Boost Rings, Cannon Shot, Cannon Relay; see OB_CourseGenerator.IsFlight). The key predates cannons: kept for saved progress.</summary>
        public const string RingsStat = "ring_chains";
        /// <summary>Trapeze or Lift Shaft stages cleared.</summary>
        public const string RidesStat = "sky_rides";
        /// <summary>Ghost Path or Rope Bridge stages cleared (blocks that vanish under you).</summary>
        public const string VanishStat = "vanishing_paths";
        /// <summary>Spring Tower, Donut Stairs or Beat Stairs stages cleared (the sky towers).</summary>
        public const string TowersStat = "sky_towers";
        /// <summary>"?" blocks bumped (power-ups collected).</summary>
        public const string PowerUpsStat = "power_ups";
        /// <summary>Hazards a Bubble Shield blocked.</summary>
        public const string ShieldSavesStat = "shield_saves";

        /// <summary>The daily pool: one entry per stat key, so every day's three challenges ask for different things.</summary>
        public static readonly ChallengeDefinition[] Challenges = {
            new("checkpoints_30", CheckpointsStat, 30, 110, 25, "{target} checkpoints"),
            new("coins_15", CoinsStat, 15, 110, 30, "{target} coins"),
            new("stars_3", StarsStat, 3, 150, 40, "{target} stars"),
            new("finish_1", FinishStat, 1, 160, 40, "Finish once"),
            new("silver_1", SilverStat, 1, 180, 45, "Silver or better"),
            new("gold_1", GoldStat, 1, 240, 70, "Win gold"),
            new("tier_5", TierStat, 5, 140, 35, "Reach Insane"),
            new("clean_tier_2", CleanTierStat, 2, 140, 35, "{target} tiers, no falls"),
            new("perfect_tier_1", PerfectTierStat, 1, 170, 45, "Perfect a tier"),
            new("gravity_6", GravityStat, 6, 120, 30, "{target} gravity stages"),
            new("lava_3", LavaStat, 3, 130, 35, "Outrun lava {target}x"),
            new("podium_1", PodiumStat, 1, 150, 40, "Top 3 finish"),
            new("rings_2", RingsStat, 2, 120, 30, "{target} sky flights"),
            new("rides_3", RidesStat, 3, 120, 30, "{target} rides"),
            new("vanish_3", VanishStat, 3, 130, 35, "{target} vanishing paths"),
            new("towers_2", TowersStat, 2, 130, 35, "{target} towers"),
            new("power_ups_4", PowerUpsStat, 4, 110, 30, "Bump {target} ? blocks"),
            new("shield_saves_2", ShieldSavesStat, 2, 130, 35, "{target} shield saves"),
        };

        public static RetentionRules Rules(RetentionTuning tuning) => new(Universe, tuning, Unlocks, Challenges);

        /// <summary>The level that unlocks <paramref name="unlockId"/> (1 for an empty or unknown id).</summary>
        public static int LevelOf(string unlockId) {
            if (string.IsNullOrEmpty(unlockId)) return 1;
            foreach (var unlock in Unlocks)
                if (unlock.id == unlockId) return unlock.level;
            return 1;
        }

        /// <summary>Whether a player of <paramref name="level"/> owns <paramref name="unlockId"/>.</summary>
        public static bool Owns(int level, string unlockId) => level >= LevelOf(unlockId);
    }
}
