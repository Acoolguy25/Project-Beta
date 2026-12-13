using System;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag {
    /// <summary>The gadget on a player's Q key. Saved by shop id and sent over the wire: only ever append.</summary>
    public enum CTF_Gadget : byte { None, Dash, MedKit, Pulse }

    /// <summary>Why the server turned a gadget press down (the HUD says it under the slot). Only ever append.</summary>
    public enum CTF_GadgetDenial : byte { None, Recharging, NotNow, CarryingFlag, FullHealth, NoGadget }

    /// <summary>A gadget's name, look and the shop item that sells it.</summary>
    public sealed class CTF_GadgetDefinition {
        public readonly CTF_Gadget gadget;
        /// <summary>Shop item id (<see cref="CTF_ShopCatalog"/>); never rename a shipped one.</summary>
        public readonly string id;
        public readonly string title;
        public readonly string description;
        /// <summary>Theme icon name.</summary>
        public readonly string icon;
        /// <summary>The colour its slot, ring and effects use.</summary>
        public readonly Color color;

        public CTF_GadgetDefinition(CTF_Gadget gadget, string id, string title, string description, string icon, Color color) {
            this.gadget = gadget;
            this.id = id;
            this.title = title;
            this.description = description;
            this.icon = icon;
            this.color = color;
        }
    }

    /// <summary>
    /// The Q-key gadgets both sides agree on. The server decides every use (<c>CTF_ServerRunner.Gadgets.cs</c>)
    /// and its numbers live in <c>CTF_GadgetTuning</c>; this is only the table and the pure rules.
    /// </summary>
    public static class CTF_Gadgets {
        public const string DashId = "gadget_dash", MedKitId = "gadget_medkit", PulseId = "gadget_pulse";

        public static readonly CTF_GadgetDefinition[] Definitions = {
            new(CTF_Gadget.None, "", "No gadget", "Buy one in the shop", "lock", new Color(0.62f, 0.66f, 0.72f)),
            new(CTF_Gadget.Dash, DashId, "Dash", "Burst forward", "sonic_shoes", new Color(0.45f, 0.85f, 1f)),
            new(CTF_Gadget.MedKit, MedKitId, "Med Kit", "Patch yourself up", "medkit", new Color(0.35f, 1f, 0.5f)),
            new(CTF_Gadget.Pulse, PulseId, "Pulse", "Reveal nearby enemies", "radar_sweep", new Color(1f, 0.82f, 0.3f)),
        };

        public static CTF_GadgetDefinition Get(CTF_Gadget gadget) {
            int i = (int)gadget;
            return i >= 0 && i < Definitions.Length ? Definitions[i] : Definitions[0];
        }

        /// <summary>The gadget sold as shop item <paramref name="id"/>, or None.</summary>
        public static CTF_Gadget ById(string id) {
            if (string.IsNullOrEmpty(id)) return CTF_Gadget.None;
            foreach (var d in Definitions) if (d.id == id) return d.gadget;
            return CTF_Gadget.None;
        }

        /// <summary>Seconds until a gadget used at <paramref name="readyAt"/> is ready again at <paramref name="now"/> (0 when ready).</summary>
        public static float SecondsLeft(float readyAt, float now) => Math.Max(0f, readyAt - now);

        /// <summary>A cooldown after the Tinkerer perk's <paramref name="scale"/> (1 without it), never under a second.</summary>
        public static float Cooldown(float baseSeconds, float scale) => Math.Max(1f, baseSeconds * Mathf.Clamp(scale, 0.1f, 1f));

        /// <summary>
        /// The dash's launch: <paramref name="speed"/> m/s along the flat part of <paramref name="facing"/>
        /// (the body's forward when the camera looks straight up or down) plus <paramref name="lift"/> up,
        /// so it clears a kerb and never digs into the floor.
        /// </summary>
        public static Vector3 DashVelocity(Vector3 facing, Vector3 bodyForward, float speed, float lift) {
            Vector3 flat = new(facing.x, 0f, facing.z);
            if (flat.sqrMagnitude < 0.01f) flat = new Vector3(bodyForward.x, 0f, bodyForward.z);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
            return flat.normalized * speed + Vector3.up * lift;
        }

        /// <summary>The health a med kit gives back: <paramref name="amount"/>, but never past the maximum (0 at full health).</summary>
        public static long Heal(long health, long max, long amount) => Math.Max(0L, Math.Min(amount, max - health));

        /// <summary>Short reason for a denied press, shown under the slot.</summary>
        public static string DenialText(CTF_GadgetDenial denial) => denial switch {
            CTF_GadgetDenial.Recharging => "Recharging",
            CTF_GadgetDenial.CarryingFlag => "Not with the flag",
            CTF_GadgetDenial.FullHealth => "Full health",
            CTF_GadgetDenial.NoGadget => "Shop (P)",
            CTF_GadgetDenial.NotNow => "Not now",
            _ => "",
        };
    }
}
