using System;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Server {
    /// <summary>The Q-key gadgets' numbers, on the server runner so they can be balanced without code.</summary>
    [Serializable]
    public sealed class CTF_GadgetTuning {
        [Header("Dash")]
        [Tooltip("Seconds before the dash can be used again.")]
        [Min(1f)] public float dashCooldown = 9f;
        [Tooltip("Speed of the burst along the camera's flat facing (m/s; sprinting is 21). It fades in the air like a jump pad's.")]
        [Min(1f)] public float dashSpeed = 34f;
        [Tooltip("Upward speed of the burst, so it skims over kerbs and sandbag lips instead of digging into them.")]
        [Min(0f)] public float dashLift = 5f;
        [Tooltip("No dashing with a flag: the carrier's slowdown is the defenders' chance.")]
        public bool dashWithFlag = false;

        [Header("Med kit")]
        [Min(1f)] public float medKitCooldown = 24f;
        [Tooltip("Health given back at once (characters have 200).")]
        [Min(1)] public long medKitHeal = 80;

        [Header("Pulse")]
        [Min(1f)] public float pulseCooldown = 20f;
        [Tooltip("Enemies within this many metres are revealed to the user's whole team.")]
        [Min(1f)] public float pulseRadius = 38f;
        [Tooltip("Seconds the found enemies stay marked on the user's team's minimaps.")]
        [Min(0.5f)] public float pulseSeconds = 5f;

        [Header("Requests")]
        [Tooltip("Shortest time between two answered presses from one player (seconds).")]
        [Min(0f)] public float requestInterval = 0.2f;

        /// <summary>The base recharge of <paramref name="gadget"/> (before the Tinkerer perk).</summary>
        public float CooldownOf(CTF_Gadget gadget) => gadget switch {
            CTF_Gadget.Dash => dashCooldown,
            CTF_Gadget.MedKit => medKitCooldown,
            CTF_Gadget.Pulse => pulseCooldown,
            _ => 0f,
        };
    }
}
