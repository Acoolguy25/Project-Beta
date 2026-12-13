using System;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>How rare (and how rich) a lucky brick is. Values travel over the wire: append only.</summary>
    public enum TY_LuckyTier : byte { None, Gold, Diamond, Cosmic }

    /// <summary>
    /// Lucky bricks: now and then one of the owner's droppers drops a shining brick instead of a plain one.
    /// Everyone sees it ride the belt; when it reaches the furnace the owner is paid seconds of income straight
    /// to their wallet. Rarer tiers pay much more. Serialized on the server runner; shared so the client draws
    /// the same tiers and the belt timing comes from one place.
    /// </summary>
    [Serializable]
    public sealed class TY_LuckyBricks {
        [Tooltip("Seconds between lucky bricks on a plot (random in this range).")]
        public Vector2 interval = new(30f, 55f);
        [Tooltip("Relative odds of Gold, Diamond and Cosmic.")]
        public Vector3 weights = new(76f, 21f, 3f);
        [Tooltip("Seconds of the plot's income a Gold, Diamond and Cosmic brick pays.")]
        public Vector3 incomeSeconds = new(4f, 14f, 60f);
        [Tooltip("Rebirths a player needs before lucky bricks drop on their plot: a reward of the first rebirth that leaves the first run's pace alone.")]
        [Min(0)] public int rebirths = 1;
        [Tooltip("Least a lucky brick pays (Gold; the rarer tiers pay this times their share of Gold's seconds).")]
        [Min(0)] public long minimum = 20;

        public void Validate() {
            interval.x = Mathf.Max(1f, interval.x);
            interval.y = Mathf.Max(interval.x, interval.y);
            weights = Vector3.Max(weights, Vector3.zero);
            if (weights.x + weights.y + weights.z <= 0f) weights.x = 1f;
            incomeSeconds = Vector3.Max(incomeSeconds, Vector3.one);
            minimum = Math.Max(0, minimum);
            rebirths = Math.Max(0, rebirths);
        }

        /// <summary>Whether lucky bricks drop for a player with <paramref name="playerRebirths"/>.</summary>
        public bool UnlockedAt(int playerRebirths) => playerRebirths >= rebirths;

        /// <summary>The average extra income lucky bricks add, as a share of the plot's income (0.18 = +18%); the pacing test uses it.</summary>
        public float IncomeShare {
            get {
                float total = weights.x + weights.y + weights.z;
                float seconds = (weights.x * incomeSeconds.x + weights.y * incomeSeconds.y + weights.z * incomeSeconds.z) / total;
                return seconds / ((interval.x + interval.y) * 0.5f);
            }
        }

        /// <summary>The wait before the next lucky brick, from a random <paramref name="roll"/> in 0..1.</summary>
        public float Wait(float roll) => Mathf.Lerp(interval.x, interval.y, Mathf.Clamp01(roll));

        /// <summary>The tier a random <paramref name="roll"/> in 0..1 lands on.</summary>
        public TY_LuckyTier Roll(float roll) => Roll(weights, roll);

        /// <summary>The tier a random <paramref name="roll"/> in 0..1 lands on, with relative odds <paramref name="tierWeights"/> (Gold, Diamond, Cosmic).</summary>
        public static TY_LuckyTier Roll(Vector3 tierWeights, float roll) {
            float total = tierWeights.x + tierWeights.y + tierWeights.z;
            float pick = Mathf.Clamp01(roll) * total;
            if (pick < tierWeights.x) return TY_LuckyTier.Gold;
            return pick < tierWeights.x + tierWeights.y ? TY_LuckyTier.Diamond : TY_LuckyTier.Cosmic;
        }

        public float Seconds(TY_LuckyTier tier) => tier switch {
            TY_LuckyTier.Diamond => incomeSeconds.y,
            TY_LuckyTier.Cosmic => incomeSeconds.z,
            _ => incomeSeconds.x,
        };

        /// <summary>What a lucky brick of <paramref name="tier"/> pays a plot earning <paramref name="incomePerSecond"/>.</summary>
        public long Reward(double incomePerSecond, TY_LuckyTier tier) {
            double floor = minimum * (double)Seconds(tier) / Mathf.Max(1f, incomeSeconds.x);
            double pay = Math.Max(floor, Math.Max(0d, incomePerSecond) * Seconds(tier));
            return (long)Math.Min(long.MaxValue / 4d, pay);
        }

        /// <summary>Display name of a tier, for the popup and the toast.</summary>
        public static string Name(TY_LuckyTier tier) => tier switch {
            TY_LuckyTier.Gold => "Gold Brick",
            TY_LuckyTier.Diamond => "Diamond Brick",
            TY_LuckyTier.Cosmic => "Cosmic Brick",
            _ => "Brick",
        };

        /// <summary>
        /// Seconds a brick dropped by <paramref name="dropper"/> rides before it falls into the furnace. The server pays
        /// a lucky brick after this long, so the cash lands as the brick the owner watched disappears.
        /// </summary>
        public static float TravelSeconds(int dropper) {
            float start = dropper >= 0 && dropper < TY_Catalog.Count ? TY_Catalog.BeltDistance(TY_Catalog.Items[dropper].itemPosition) : 0f;
            return Mathf.Max(0f, TY_Catalog.BeltExit - start) / TY_Catalog.BeltSpeed;
        }
    }
}
