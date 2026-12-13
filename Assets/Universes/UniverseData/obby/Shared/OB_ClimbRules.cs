using System;
using UnityEngine;

namespace Universes.UniverseData.obby {
    // Tunables of the sky climbs: Shroom Tower, Cannon Relay, Ghost Stairs and Ice Slide. Each is built from a piece
    // that already exists (mushroom caps, cannons, ghost blocks, ice), shaped into a new route.
    // Same convention as OB_MechanicRules.cs: an OB_Span runs from the gentlest value at difficulty 0 to the
    // hardest at 1, and every shipped value is the field's default.

    /// <summary>Shroom Tower: bounce from cap to cap up a column of giant mushrooms.</summary>
    [Serializable]
    public sealed class OB_ShroomTowerTuning {
        public OB_Span caps = new(4f, 6f);
        [Tooltip("Cap diameter, metres.")]
        public OB_Span cap = new(4f, 2.8f);
        [Tooltip("Bounce height, metres.")]
        public OB_Span bounce = new(6f, 7.5f);
        [Tooltip("Each cap's rise over the one before, as a share of the bounce height.")]
        public Vector2 riseShare = new(0.3f, 0.55f);
        [Tooltip("Sideways jink either way, metres.")]
        [Min(0f)] public float jink = 2.5f;
        [Tooltip("Gap bias on the tier's tension (negative: shorter).")]
        public float tension = -0.2f;
        [Tooltip("Par per cap, as a share of a bounce's flight.")]
        [Min(0f)] public float parShare = 0.8f;
    }

    /// <summary>Cannon Relay: island to island by cannon, more shots and smaller islands than Cannon Shot.</summary>
    [Serializable]
    public sealed class OB_CannonRelayTuning {
        [Tooltip("Cannons fired in a row.")]
        public OB_Span shots = new(3f, 4f);
        [Tooltip("Island landing width as a share of Cannon Shot's at the same difficulty.")]
        [Range(0.5f, 1f)] public float targetShare = 0.8f;
        [Tooltip("Island sideways offset as a share of Cannon Shot's (each shot steers a little more).")]
        [Min(0f)] public float offsetShare = 1.2f;
    }

    /// <summary>Ghost Stairs: ghost blocks fading in one after another up a staircase.</summary>
    [Serializable]
    public sealed class OB_GhostStairsTuning {
        public OB_Span steps = new(5f, 8f);
        public OB_Span size = new(2.6f, 2f);
        [Tooltip("Rise of each step, as a share of the tier's highest rise (always climbing).")]
        public Vector2 riseShare = new(0.4f, 0.75f);
        [Tooltip("Seconds each ghost stays solid, and the overlap with the one before it.")]
        public OB_Span window = new(3f, 2.4f), overlap = new(1.6f, 1.2f);
        [Tooltip("Seconds from one appearance of a ghost to the next.")]
        public OB_Span period = new(5.5f, 4.5f);
        [Min(0f)] public float jink = 1.2f;
        public float tension = -0.2f;
        [Min(0.1f)] public float thickness = 0.8f;
        [Tooltip("Par per step as a share of the stride between appearances.")]
        [Min(0f)] public float parShare = 0.5f;
    }

    /// <summary>Ice Slide: icy sheets stepping DOWN the mountain; carry the slide's speed into every jump.</summary>
    [Serializable]
    public sealed class OB_IceSlideTuning {
        public OB_Span sheets = new(4f, 6f);
        public OB_Span width = new(4.2f, 2.8f);
        [Tooltip("Grip as a share of normal (1 = no ice).")]
        public OB_Span traction = new(0.18f, 0.1f);
        [Tooltip("Sheet length range, metres.")]
        public Vector2 length = new(9f, 13f);
        [Tooltip("Drop from one sheet to the next, metres (always down).")]
        public Vector2 drop = new(1.2f, 3f);
        [Tooltip("Sideways jink range (alternating sides), metres.")]
        public Vector2 jink = new(1f, 2.5f);
        [Tooltip("Share of the last sheet's offset pulled back toward the path's centre.")]
        [Range(0f, 1f)] public float centering = 0.35f;
        public float tension = -0.2f;
        [Min(0.1f)] public float thickness = 0.8f;
        [Tooltip("Par for a sheet, as a share of walking its length.")]
        [Min(0f)] public float parShare = 0.45f;
    }
}
