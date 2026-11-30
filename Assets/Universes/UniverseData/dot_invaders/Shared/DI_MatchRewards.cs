using System;
using System.Collections.Generic;
using RyanAssets.Retention;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>What one player did in a finished match, as the rewards see it.</summary>
    public struct DI_MatchResult {
        public bool won;
        /// <summary>1-based place among <see cref="teamCount"/> teams.</summary>
        public int placement;
        public int teamCount;
        public int captures;
        public int eliminations;
        /// <summary>Bounties the player's troops claimed.</summary>
        public int bounties;
        /// <summary>The match took the player into a rank above any they held before.</summary>
        public bool newRank;
        public string rankName;
    }

    /// <summary>
    /// XP and gold for a finished match, paid through the retention kit's summary card. Serialized on the
    /// server runner; <see cref="Lines"/> is pure so the amounts can be tested.
    /// </summary>
    [Serializable]
    public sealed class DI_MatchRewards {
        [Tooltip("Paid for every match the player is still in at the end.")]
        [Min(0)] public int matchXp = 25;
        [Tooltip("Gold for every match the player is still in at the end, so a loss still saves toward the shop.")]
        [Min(0)] public int matchGold = 15;
        [Min(0)] public int victoryXp = 100;
        [Min(0)] public int victoryGold = 50;
        [Tooltip("For each team the player finished ahead of.")]
        [Min(0)] public int teamBeatenXp = 15;
        [Min(0)] public int teamBeatenGold = 8;
        [Min(0)] public int captureXp = 3;
        [Tooltip("Most XP captures pay in one match.")]
        [Min(0)] public int captureXpCap = 60;
        [Tooltip("Gold per capture, up to this many captures.")]
        [Min(0)] public int captureGold = 1;
        [Min(0)] public int captureGoldCap = 20;
        [Tooltip("For each team whose last base the player took.")]
        [Min(0)] public int eliminationXp = 20;
        [Min(0)] public int eliminationGold = 10;
        [Tooltip("For each bounty the player's troops claimed.")]
        [Min(0)] public int bountyXp = 25;
        [Min(0)] public int bountyGold = 5;
        [Tooltip("Reaching a rank the player never held before.")]
        [Min(0)] public int newRankXp = 50;
        [Min(0)] public int newRankGold = 25;

        public List<RewardLine> Lines(in DI_MatchResult result) {
            var lines = new List<RewardLine>();
            if (result.won)
                lines.Add(new RewardLine("Victory", victoryXp, victoryGold));
            int beaten = Mathf.Max(0, result.teamCount - result.placement);
            // The card's title already says where you finished, so the line only counts the teams beaten.
            if (beaten > 0)
                lines.Add(new RewardLine("Outlasted", beaten * teamBeatenXp, beaten * teamBeatenGold, beaten));
            lines.Add(new RewardLine("Played", matchXp, matchGold));
            if (result.captures > 0)
                lines.Add(new RewardLine("Captures", Mathf.Min(captureXpCap, result.captures * captureXp),
                    Mathf.Min(captureGoldCap, result.captures * captureGold), result.captures));
            if (result.eliminations > 0)
                lines.Add(new RewardLine("Eliminations", result.eliminations * eliminationXp, result.eliminations * eliminationGold, result.eliminations));
            if (result.bounties > 0)
                lines.Add(new RewardLine("Bounties", result.bounties * bountyXp, result.bounties * bountyGold, result.bounties));
            if (result.newRank)
                lines.Add(new RewardLine($"Rank {result.rankName}", newRankXp, newRankGold));
            return lines;
        }

        /// <summary>
        /// The summary card's headline: the placement ("1st of 5"), since the banner before it already said
        /// victory or defeat and the reward lines name the win.
        /// </summary>
        public static string Title(in DI_MatchResult result, bool draw) =>
            draw && result.placement == 1 ? "Draw" :
            result.placement > 0 ? $"{DI_Rating.Ordinal(result.placement)} of {result.teamCount}" :
            result.won ? "Victory" : "Match over";
    }
}
