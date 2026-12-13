using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>A perk a player brings into Classic rounds.</summary>
    public enum MM_Perk : byte {
        None,
        /// <summary>Murderer: the knife comes back sooner after a throw.</summary>
        Haste,
        /// <summary>Murderer: a drawn knife only gives you away up close, and the Heartbeat perk cannot hear you.</summary>
        Ninja,
        /// <summary>Murderer: every so often a ping shows where everyone is, through walls.</summary>
        SixthSense,
        /// <summary>Innocent and sheriff: a bigger coin bag.</summary>
        Lucky,
        /// <summary>Innocent: smoke bombs come back sooner and the burst of speed lasts longer.</summary>
        LightFeet,
        /// <summary>Innocent and sheriff: a heartbeat warns you when a murderer with the knife out is close.</summary>
        Heartbeat,
        /// <summary>Murderer: thrown knives fly much further.</summary>
        Longshot,
        /// <summary>Murderer: every kill gives a short burst of speed.</summary>
        Bloodlust,
        /// <summary>Innocent and sheriff: a bigger stamina bar that refills faster.</summary>
        Marathon,
    }

    /// <summary>Which of a player's two perks applies: the one they bring as murderer, or as everyone else.</summary>
    public enum MM_PerkSlot : byte { Murderer, Innocent }

    /// <summary>
    /// MM2-style perks for Classic, bought in the shop (<see cref="MM_ShopCatalog"/>). Each player wears one
    /// murderer perk and one innocent perk; the perk for the role they are dealt applies for the whole round
    /// (an innocent who becomes the hero keeps theirs). Pure rules shared by the server and the client.
    /// </summary>
    public static class MM_Perks {
        public readonly struct Definition {
            public readonly MM_Perk perk;
            public readonly MM_PerkSlot slot;
            public readonly string title;
            /// <summary>One line on what it does, for the shop card.</summary>
            public readonly string description;
            /// <summary>The UI theme icon (HudKit.Icon name).</summary>
            public readonly string icon;
            /// <summary>Gold it costs in the shop.</summary>
            public readonly int price;
            public readonly Color color;

            public Definition(MM_Perk perk, MM_PerkSlot slot, string title, string description, string icon, int price, Color color) {
                this.perk = perk;
                this.slot = slot;
                this.title = title;
                this.description = description;
                this.icon = icon;
                this.price = price;
                this.color = color;
            }
        }

        // The perk cards wear their role's colour from the shared palette.
        static readonly Color MurdererRed = MM_Text.RoleColor(MM_Role.Murderer);
        static readonly Color InnocentGreen = MM_Text.RoleColor(MM_Role.Innocent);
        static readonly Color Muted = new(0.62f, 0.66f, 0.72f);

        /// <summary>Every perk, indexed by <see cref="MM_Perk"/>. "None" stands for wearing no perk.</summary>
        public static readonly Definition[] All = {
            new(MM_Perk.None, MM_PerkSlot.Murderer, "No perk", "Nothing extra", "cancel", 0, Muted),
            new(MM_Perk.Haste, MM_PerkSlot.Murderer, "Haste", "Knife returns faster", "speed", 200, MurdererRed),
            new(MM_Perk.Ninja, MM_PerkSlot.Murderer, "Ninja", "Quiet knife", "visibility_off", 450, MurdererRed),
            new(MM_Perk.SixthSense, MM_PerkSlot.Murderer, "Sixth Sense", "See everyone, briefly", "visibility", 900, MurdererRed),
            new(MM_Perk.Lucky, MM_PerkSlot.Innocent, "Lucky", "Bigger coin bag", "paid", 120, InnocentGreen),
            new(MM_Perk.LightFeet, MM_PerkSlot.Innocent, "Light Feet", "Faster smoke, longer dash", "directions_run", 260, InnocentGreen),
            new(MM_Perk.Heartbeat, MM_PerkSlot.Innocent, "Heartbeat", "Feel the murderer near", "favorite", 600, InnocentGreen),
            new(MM_Perk.Longshot, MM_PerkSlot.Murderer, "Longshot", "Knife flies further", "my_location", 750, MurdererRed),
            new(MM_Perk.Bloodlust, MM_PerkSlot.Murderer, "Bloodlust", "Speed burst after a kill", "bolt", 1100, MurdererRed),
            new(MM_Perk.Marathon, MM_PerkSlot.Innocent, "Marathon", "More stamina, faster refill", "lungs", 380, InnocentGreen),
        };

        public static Definition Get(MM_Perk perk) => All[Mathf.Clamp((int)perk, 0, All.Length - 1)];

        /// <summary>The slot whose perk applies to a character dealt <paramref name="role"/> (the hero is an innocent who took the gun).</summary>
        public static MM_PerkSlot SlotFor(MM_Role role) => role == MM_Role.Murderer ? MM_PerkSlot.Murderer : MM_PerkSlot.Innocent;

        /// <summary>The perk that applies this round to a character dealt <paramref name="role"/>.</summary>
        public static MM_Perk ForRole(MM_Role role, MM_Perk murdererPerk, MM_Perk innocentPerk) => role switch {
            MM_Role.Murderer => murdererPerk,
            MM_Role.Innocent or MM_Role.Sheriff => innocentPerk,
            _ => MM_Perk.None,
        };

        /// <summary>
        /// Heartbeat strength (0 = silent, 1 = the murderer is right there) for a murderer this far away with the
        /// knife out. Silent beyond <paramref name="range"/>, full at <paramref name="near"/> or closer.
        /// </summary>
        public static float HeartbeatStrength(float distance, float near, float range) {
            if (range <= 0f || distance >= range)
                return 0f;
            if (distance <= near)
                return 1f;
            return 1f - (distance - near) / Mathf.Max(0.01f, range - near);
        }
    }
}
