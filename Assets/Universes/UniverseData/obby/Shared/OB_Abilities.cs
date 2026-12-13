using System;
using UnityEngine;

namespace Universes.UniverseData.obby {
    /// <summary>
    /// What a player's shop abilities do in a race, as plain numbers. Pure: built from the owned ranks
    /// (<see cref="OB_AbilityIds"/>), so the server applies them and tests check them without a scene.
    /// Every ability helps a little and none skips a stage, so a veteran and a newcomer still race the same course.
    /// </summary>
    public readonly struct OB_AbilityEffects {
        /// <summary>Most ranks an ability can reach (shared by the shop catalog and the effects).</summary>
        public const int MaxRank = 3;

        /// <summary>Extra seconds Cloud Boots last, per rank of Long Boots.</summary>
        public const float BootsSecondsPerRank = 4f;
        /// <summary>Extra coin pickup reach as a share of the base radius, per rank of Coin Magnet.</summary>
        public const float CoinReachPerRank = 0.5f;
        /// <summary>Chance a bumped block also hands out a Bubble Shield, per rank of Lucky Blocks.</summary>
        public const float BonusShieldPerRank = 0.2f;
        /// <summary>Extra seconds Rainbow Rush lasts, per rank of Long Rush.</summary>
        public const float RushSecondsPerRank = 1.5f;

        public readonly bool startShield;
        public readonly float bootsBonusSeconds;
        public readonly float coinReachScale;
        public readonly float bonusShieldChance;
        public readonly float rushBonusSeconds;

        public OB_AbilityEffects(int headStart, int longBoots, int coinMagnet, int luckyBlocks, int longRush = 0) {
            startShield = headStart > 0;
            bootsBonusSeconds = Clamp(longBoots) * BootsSecondsPerRank;
            coinReachScale = 1f + Clamp(coinMagnet) * CoinReachPerRank;
            bonusShieldChance = Clamp(luckyBlocks) * BonusShieldPerRank;
            rushBonusSeconds = Clamp(longRush) * RushSecondsPerRank;
        }

        /// <summary>No abilities owned.</summary>
        public static OB_AbilityEffects None => new(0, 0, 0, 0);

        static int Clamp(int rank) => Math.Clamp(rank, 0, MaxRank);

        /// <summary>Extra seconds a timed power lasts with these abilities (Long Boots for Cloud Boots, Long Rush for Rainbow Rush).</summary>
        public float BonusSeconds(OB_PowerUp power) => power switch {
            OB_PowerUp.Boots => bootsBonusSeconds,
            OB_PowerUp.Rush => rushBonusSeconds,
            _ => 0f
        };

        /// <summary>The coin pickup radius for a base radius.</summary>
        public float CoinRadius(float baseRadius) => baseRadius * coinReachScale;

        /// <summary>Whether a bumped block that gave <paramref name="power"/> also gives a Bubble Shield, from a 0..1 roll.</summary>
        public bool BonusShield(OB_PowerUp power, float roll) => power != OB_PowerUp.Shield && roll < bonusShieldChance;
    }

    /// <summary>Catalog ids of the abilities (never rename a shipped id: purchases are saved under them).</summary>
    public static class OB_AbilityIds {
        public const string HeadStart = "head_start";
        public const string LongBoots = "long_boots";
        public const string CoinMagnet = "coin_magnet";
        public const string LuckyBlocks = "lucky_blocks";
        public const string LongRush = "long_rush";
    }
}
