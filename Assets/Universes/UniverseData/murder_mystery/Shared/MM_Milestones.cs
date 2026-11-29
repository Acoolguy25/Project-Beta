using System;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>What a challenge counts. Values are saved with the claimed bitmask order: only append.</summary>
    public enum MM_Stat : byte {
        RoundsPlayed,
        Wins,
        Survivals,
        Murders,
        ThrowKills,
        MurderersShot,
        GunsPickedUp,
        SmokeBombs,
        CoinsCollected,
        BestWinStreak,
    }

    /// <summary>
    /// Long-term goals that pay account gold: reach a number on one of the player's lifetime counters and the
    /// reward is paid once, at the end of the round that got them there. They keep the shop's next item within
    /// reach. Pure rules used by the server (who pays and saves) and the tests.
    /// </summary>
    public static class MM_Milestones {
        public readonly struct Definition {
            public readonly string title;
            public readonly MM_Stat stat;
            public readonly int target;
            public readonly int reward;
            /// <summary>The UI theme icon (HudKit.Icon name).</summary>
            public readonly string icon;

            public Definition(string title, MM_Stat stat, int target, int reward, string icon) {
                this.title = title;
                this.stat = stat;
                this.target = target;
                this.reward = reward;
                this.icon = icon;
            }
        }

        /// <summary>Claimed ones are saved as a bitmask of indexes, so only append (at most 63).</summary>
        public static readonly Definition[] All = {
            new("First steps", MM_Stat.RoundsPlayed, 3, 20, "play_arrow"),
            new("Regular", MM_Stat.RoundsPlayed, 25, 60, "play_arrow"),
            new("Veteran", MM_Stat.RoundsPlayed, 100, 200, "play_arrow"),
            new("Winner", MM_Stat.Wins, 5, 40, "emoji_events"),
            new("Champion", MM_Stat.Wins, 30, 150, "emoji_events"),
            new("Survivor", MM_Stat.Survivals, 10, 50, "favorite"),
            new("Hard to kill", MM_Stat.Survivals, 50, 180, "favorite"),
            new("Cutthroat", MM_Stat.Murders, 10, 50, "ghost"),
            new("Serial", MM_Stat.Murders, 60, 200, "ghost"),
            new("Sharpshooter", MM_Stat.ThrowKills, 10, 80, "my_location"),
            new("Lawman", MM_Stat.MurderersShot, 5, 60, "shield"),
            new("Hero", MM_Stat.GunsPickedUp, 5, 50, "shield"),
            new("Smoke show", MM_Stat.SmokeBombs, 15, 40, "visibility_off"),
            new("Pocketful", MM_Stat.CoinsCollected, 500, 60, "paid"),
            new("Hot streak", MM_Stat.BestWinStreak, 5, 100, "bolt"),
        };

        public static bool IsClaimed(ulong claimed, int index) => (claimed & (1UL << index)) != 0;

        /// <summary>Progress towards a challenge, capped at its target.</summary>
        public static int Progress(int index, Func<MM_Stat, int> stats) =>
            Math.Min(All[index].target, Math.Max(0, stats(All[index].stat)));

        public static bool IsDone(int index, Func<MM_Stat, int> stats) => Progress(index, stats) >= All[index].target;

        /// <summary>
        /// Marks every finished, unclaimed challenge as claimed and returns the bitmask of the ones just claimed
        /// (0 if none) with their total coin reward.
        /// </summary>
        public static ulong ClaimDone(ref ulong claimed, Func<MM_Stat, int> stats, out int reward) {
            ulong fresh = 0;
            reward = 0;
            for (int i = 0; i < All.Length; i++) {
                if (IsClaimed(claimed, i) || !IsDone(i, stats))
                    continue;
                fresh |= 1UL << i;
                reward += All[i].reward;
            }
            claimed |= fresh;
            return fresh;
        }

        /// <summary>The unclaimed challenge closest to done (largest share of its target), or -1 when all are claimed.</summary>
        public static int Closest(ulong claimed, Func<MM_Stat, int> stats) {
            int best = -1;
            float bestShare = -1f;
            for (int i = 0; i < All.Length; i++) {
                if (IsClaimed(claimed, i))
                    continue;
                float share = Progress(i, stats) / (float)All[i].target;
                if (share > bestShare) {
                    bestShare = share;
                    best = i;
                }
            }
            return best;
        }

        public static ulong Sanitize(ulong claimed) => All.Length >= 64 ? claimed : claimed & ((1UL << All.Length) - 1);
    }
}
