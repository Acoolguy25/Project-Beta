using System;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>The "Rush hour" timed event: every few minutes every tycoon earns more for a short while.</summary>
    [Serializable]
    public sealed class TY_RushHour : TY_TimedEvent {
        [Tooltip("Income multiplier while a rush hour runs.")]
        [Min(1f)] public float multiplier = 2f;

        /// <summary>Income multiplier at <paramref name="now"/> (1 outside a rush hour).</summary>
        public float Multiplier(float now) => IsActive(now) ? multiplier : 1f;

        /// <summary>
        /// The server's whole event scale on top of the catalog's income: its tuning
        /// <paramref name="incomeScale"/> times a running rush hour.
        /// </summary>
        public double Scale(double incomeScale, float now) => incomeScale * Multiplier(now);

        public override void Validate() {
            base.Validate();
            multiplier = Mathf.Max(1f, multiplier);
        }
    }
}
