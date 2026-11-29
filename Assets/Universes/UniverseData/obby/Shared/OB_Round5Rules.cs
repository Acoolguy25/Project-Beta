using System;
using UnityEngine;

namespace Universes.UniverseData.obby {
    // Tunables of the round-5 "sky tower" mechanics (2026-11-29): Spring Tower, Donut Stairs and Beat Stairs.
    // Same convention as OB_MechanicRules.cs: an OB_Span runs from the gentlest value at difficulty 0 to the
    // hardest at 1, and every shipped value is the field's default.

    /// <summary>Spring Tower: springs and ledges stacked into a tall climb, each ledge the next spring's base.</summary>
    [Serializable]
    public sealed class OB_SpringTowerTuning {
        [Tooltip("Springs (floors of the tower).")]
        public OB_Span floors = new(2f, 4f);
        [Tooltip("Height each spring throws you above its ledge, metres.")]
        public OB_Span rise = new(5f, 8f);
        [Tooltip("Ledge width and depth, metres (depth leaves room to walk to the next spring).")]
        public OB_Span ledgeWidth = new(5f, 3.2f);
        [Min(3f)] public float ledgeDepth = 6f;
        [Tooltip("Spring distance forward of the ledge's centre, and ledge edge past the spring, metres.")]
        [Min(0f)] public float springForward = 0.5f, padReach = 2.2f;
        [Tooltip("A spring throws this far above the ledge it serves, metres.")]
        [Min(0f)] public float overshoot = 2.5f;
        [Tooltip("Sideways jink of each ledge, metres.")]
        [Min(0f)] public float jink = 1.5f;
        [Tooltip("Par seconds for each spring.")]
        [Min(0f)] public float parPerFloor = 4f;
    }

    /// <summary>Donut Stairs: a staircase of blocks that drop away soon after you land.</summary>
    [Serializable]
    public sealed class OB_DonutTuning {
        public OB_Span steps = new(6f, 10f);
        public OB_Span size = new(2.6f, 1.8f);
        [Tooltip("Rise of each step, as a share of the tier's highest rise (always climbing).")]
        public Vector2 riseShare = new(0.45f, 0.8f);
        [Tooltip("Sideways jink either way, metres.")]
        [Min(0f)] public float jink = 1.2f;
        [Tooltip("Seconds a block holds after it is touched (kept long enough to run across).")]
        public OB_Span fuse = new(1.6f, 0.7f);
        [Tooltip("Gap bias on the tier's tension (negative: shorter).")]
        public float tension = -0.15f;
        [Min(0.1f)] public float thickness = 0.6f;
    }

    /// <summary>Beat Stairs: pink and blue blocks swapping on the beat, climbing as they go.</summary>
    [Serializable]
    public sealed class OB_BeatStairsTuning {
        public OB_Span steps = new(5f, 9f);
        public OB_Span size = new(2.8f, 2f);
        [Tooltip("Seconds per beat cycle.")]
        public OB_Span period = new(4.8f, 2.6f);
        [Tooltip("Rise of each step, as a share of the tier's highest rise (always climbing).")]
        public Vector2 riseShare = new(0.35f, 0.7f);
        [Min(0f)] public float jink = 1.2f;
        public float tension = -0.15f;
        [Min(0.1f)] public float thickness = 0.8f;
        [Tooltip("Par per step, as a share of the cycle (waiting for the beat).")]
        [Min(0f)] public float parShare = 0.25f;
    }
}
