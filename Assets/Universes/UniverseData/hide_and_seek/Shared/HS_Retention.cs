using System;
using System.Collections.Generic;
using RyanAssets.Retention;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>
    /// Hide and Seek's level track and daily challenges for the shared retention kit: the abilities are
    /// the unlocks (one per side to start, the second keys in the first evening, the third keys on day
    /// two and three), then their upgrades, then perks that change how a round plays (a pair of decoys,
    /// more taunts) and two cosmetics. The track ends at the last unlock (<see cref="MaxLevel"/>), so no
    /// level is dead. The challenge pool asks for a different way of playing each day.
    /// </summary>
    public static class HS_Retention {
        /// <summary>Unlock ids. Never rename one that shipped (games check them by id).</summary>
        public static class UnlockIds {
            public const string Dash = "dash", Rush = "rush", Decoy = "decoy", Radar = "radar", Blend = "blend", Flashlight = "flashlight";
            public const string DashPlus = "dash_plus", RushPlus = "rush_plus", DecoyPlus = "decoy_plus", RadarPlus = "radar_plus",
                BlendPlus = "blend_plus", FlashlightPlus = "flashlight_plus", QuickRecovery = "quick_recovery";
            public const string DecoyPair = "decoy_pair", TauntMaster = "taunt_master", GhostTrail = "ghost_trail", ManorLegend = "manor_legend";
        }

        /// <summary>Stat keys the server reports to the kit (<c>Count</c> unless noted).</summary>
        public static class Stats {
            public const string Rounds = "rounds", Survived = "survived", Tags = "tags", CloseCalls = "close_calls", BraveTaunts = "brave_taunts",
                Abilities = "abilities", Wins = "wins", Mvp = "mvp", LastHider = "last_hider", HiddenSeconds = "hidden_seconds", FirstFind = "first_find",
                Bluffs = "bluffs", RoomsSearched = "rooms_searched", Pumpkins = "pumpkins", Snuffed = "snuffed", Taunts = "taunts";
            /// <summary>Reported with <c>Reach</c>: the player's points in one round.</summary>
            public const string RoundPoints = "round_points";

            public static readonly string[] All = { Rounds, Survived, Tags, CloseCalls, BraveTaunts, Abilities, Wins, Mvp, LastHider, HiddenSeconds, FirstFind, RoundPoints, Bluffs, RoomsSearched, Pumpkins, Snuffed, Taunts };
        }

        /// <summary>
        /// The level track's unlocks, at most three levels apart up to the last one. With about eight rounds a
        /// day the second keys come on day one, Blend In early on day two and the Flashlight on day three
        /// (<c>HS_RetentionTests.PacingSpreadsTheUnlocksOverManyRounds</c> prints the day and round of each).
        /// </summary>
        public static readonly UnlockDefinition[] Unlocks = {
            new(1, UnlockIds.Dash, "Dash", "Hider speed burst", "sprint"),
            new(1, UnlockIds.Rush, "Rush", "Seeker speed burst", "speed"),
            new(2, UnlockIds.Decoy, "Decoy", "Fake taunt", "campaign"),
            new(3, UnlockIds.Radar, "Radar", "Sense hiders", "radio"),
            new(5, UnlockIds.DashPlus, "Dash+", "Better Dash", "sprint"),
            new(7, UnlockIds.RushPlus, "Rush+", "Better Rush", "speed"),
            new(8, UnlockIds.Blend, "Blend In", "Fade out", "ghost"),
            new(10, UnlockIds.DecoyPlus, "Decoy+", "Better Decoy", "campaign"),
            new(12, UnlockIds.Flashlight, "Flashlight", "Blind and reveal", "bolt"),
            new(14, UnlockIds.RadarPlus, "Radar+", "Better Radar", "radio"),
            new(16, UnlockIds.BlendPlus, "Blend+", "Better Blend", "ghost"),
            new(18, UnlockIds.FlashlightPlus, "Flashlight+", "Better Flashlight", "bolt"),
            new(20, UnlockIds.QuickRecovery, "Quick Recovery", "Tools recharge 20% faster", "hourglass"),
            new(22, UnlockIds.DecoyPair, "Decoy Pair", "Two decoys", "megaphone"),
            new(24, UnlockIds.TauntMaster, "Taunt Master", "+2 taunts", "hearing"),
            new(26, UnlockIds.GhostTrail, "Ghost Trail", "Glowing trail", "local_fire_department"),
            new(MaxLevel, UnlockIds.ManorLegend, "Manor Legend", "Legend title", "crowned_skull"),
        };

        /// <summary>The track's last level: the last unlock, so every level up to the cap brings something.</summary>
        public const int MaxLevel = 28;

        /// <summary>Taunts a round that Taunt Master adds to <see cref="HS_Rules.TauntsPerRound"/>.</summary>
        public const int TauntMasterExtra = 2;

        /// <summary>The title Manor Legend puts before a player's name on MVP lines.</summary>
        public const string LegendTitle = "Manor Legend";

        /// <summary>Daily challenge pool (three a day). None needs an ability a new player does not have.</summary>
        public static readonly ChallengeDefinition[] Challenges = {
            new("play_rounds_4", Stats.Rounds, 4, 90, 20, "Play rounds"),
            new("survive_2", Stats.Survived, 2, 120, 30, "Survive rounds") { shortText = "Survived x{target}" },
            new("tag_4", Stats.Tags, 4, 110, 25, "Tag hiders"),
            new("close_calls_3", Stats.CloseCalls, 3, 110, 25, "Close calls") { shortText = "Close calls x{target}" },
            new("brave_taunts_3", Stats.BraveTaunts, 3, 100, 20, "Brave taunts") { shortText = "Brave taunts x{target}" },
            new("abilities_10", Stats.Abilities, 10, 90, 20, "Use tools") { shortText = "Abilities x{target}" },
            new("win_3", Stats.Wins, 3, 120, 30, "Win rounds"),
            new("round_points_150", Stats.RoundPoints, 150, 120, 30, "Points in a round") { shortText = "{target}-point round" },
            new("mvp_1", Stats.Mvp, 1, 130, 35, "Be MVP"),
            new("last_hider_1", Stats.LastHider, 1, 120, 30, "Be last hider") { shortText = "Last hider" },
            new("hidden_240", Stats.HiddenSeconds, 240, 100, 20, "Seconds hidden") { shortText = "Hidden {target}s" },
            new("first_find_2", Stats.FirstFind, 2, 110, 25, "First finds") { shortText = "First finds x{target}" },
            new("bluffs_2", Stats.Bluffs, 2, 120, 30, "Closet bluffs") { shortText = "Closet bluffs x{target}" },
            new("search_rooms_15", Stats.RoomsSearched, 15, 90, 20, "Search rooms") { shortText = "Rooms searched x{target}" },
            new("pumpkins_5", Stats.Pumpkins, 5, 110, 25, "Grab pumpkins") { shortText = "Pumpkins x{target}" },
            new("pumpkins_10", Stats.Pumpkins, 10, 160, 40, "Grab many pumpkins") { shortText = "Pumpkins x{target}" },
            new("snuff_4", Stats.Snuffed, 4, 100, 25, "Snuff pumpkins") { shortText = "Snuffed x{target}" },
            new("taunts_6", Stats.Taunts, 6, 90, 20, "Taunt the seekers") { shortText = "Taunts x{target}" },
            new("tag_8", Stats.Tags, 8, 160, 40, "Tag many hiders") { shortText = "Tags x{target}" },
            new("win_5", Stats.Wins, 5, 170, 45, "Win many rounds") { shortText = "Wins x{target}" },
            new("survive_4", Stats.Survived, 4, 160, 40, "Survive many rounds") { shortText = "Survived x{target}" },
        };

        static Dictionary<string, int> unlockLevels;

        /// <summary>
        /// The kit rules for this game (build once on the server; the client only reads <see cref="Unlocks"/>).
        /// The level cap is held at <see cref="MaxLevel"/>: levels past the last unlock would give nothing.
        /// </summary>
        public static RetentionRules Rules(RetentionTuning tuning) {
            RetentionTuning capped = (tuning ?? new RetentionTuning()).Clone();
            capped.levels.maxLevel = Math.Min(capped.levels.maxLevel, MaxLevel);
            return new RetentionRules(HS_SaveData.Universe, capped, Unlocks, Challenges);
        }

        /// <summary>The level that unlocks <paramref name="unlockId"/>, or 0 for an unknown id.</summary>
        public static int UnlockLevel(string unlockId) {
            if (unlockLevels == null) {
                var levels = new Dictionary<string, int>();
                foreach (UnlockDefinition unlock in Unlocks) levels[unlock.id] = unlock.level;
                unlockLevels = levels;
            }
            return unlockId != null && unlockLevels.TryGetValue(unlockId, out int level) ? level : 0;
        }
    }
}
