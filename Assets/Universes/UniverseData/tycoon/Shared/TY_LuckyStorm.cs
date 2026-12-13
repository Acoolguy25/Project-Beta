using System;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>
    /// The "Lucky storm" timed event: every ten minutes or so, for a short while, every plot's droppers rain lucky bricks
    /// (a few seconds apart instead of half a minute) and the rarer tiers come up more often. It never overlaps a rush
    /// hour, so the two events take turns being the thing to wait for. Every plot joins in, even before the first rebirth
    /// unlocks the everyday lucky bricks: a taste of what is coming.
    /// </summary>
    [Serializable]
    public sealed class TY_LuckyStorm : TY_TimedEvent {
        [Tooltip("Seconds between lucky bricks on a plot while the storm runs (random in this range).")]
        public Vector2 brickInterval = new(2.5f, 4.5f);
        [Tooltip("Relative odds of Gold, Diamond and Cosmic during the storm.")]
        public Vector3 weights = new(62f, 31f, 7f);

        public TY_LuckyStorm() {
            interval = new Vector2(480f, 780f);
            duration = 25f;
        }

        /// <summary>The wait before a plot's next storm brick, from a random <paramref name="roll"/> in 0..1.</summary>
        public float BrickWait(float roll) => Mathf.Lerp(brickInterval.x, brickInterval.y, Mathf.Clamp01(roll));

        /// <summary>The tier a random <paramref name="roll"/> in 0..1 lands on, with the storm's odds.</summary>
        public TY_LuckyTier Roll(float roll) => TY_LuckyBricks.Roll(weights, roll);

        public override void Validate() {
            base.Validate();
            brickInterval.x = Mathf.Max(0.5f, brickInterval.x);
            brickInterval.y = Mathf.Max(brickInterval.x, brickInterval.y);
            weights = Vector3.Max(weights, Vector3.zero);
            if (weights.x + weights.y + weights.z <= 0f) weights.x = 1f;
        }
    }
}
