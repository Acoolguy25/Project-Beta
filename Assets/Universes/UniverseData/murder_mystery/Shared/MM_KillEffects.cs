using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// The pieces a kill effect is made of. The client maps each to the shared game-feel kit's effect of the same
    /// name (the kit is client-only, so the server never sees it).
    /// </summary>
    public enum MM_KillFxPiece : byte { None, Sparks, Smoke, CoinBurst, Confetti, Heal, Explosion }

    /// <summary>
    /// Kill effects sold in the shop (<see cref="MM_ShopCatalog"/>): what a murderer's knife kill looks like to
    /// everyone who sees it. Each effect is a burst at the victim's chest, a ring on the floor and an optional
    /// lingering touch (smoke, coins, confetti), all from the shared game-feel kit (<see cref="MM_KillFxPiece"/>). Gun kills and NPC murderers
    /// keep the plain effect. Pure data shared by the server (who picks) and the client (who plays it).
    /// </summary>
    public static class MM_KillEffects {
        public readonly struct Effect {
            public readonly string name;
            /// <summary>A few words on the shop card, and the theme icon (HudKit.Icon name) drawn on it.</summary>
            public readonly string description, icon;
            /// <summary>Gold it costs in the shop.</summary>
            public readonly int price;
            /// <summary>Colour of the burst and the ring; the shop card wears it too.</summary>
            public readonly Color color;
            /// <summary>The burst at the victim's chest.</summary>
            public readonly MM_KillFxPiece burst;
            /// <summary>Size of the burst and of the ring, as a multiple of the HUD's plain kill effect.</summary>
            public readonly float burstScale, ringScale;
            /// <summary>Played as well, round the victim's feet (None for nothing).</summary>
            public readonly MM_KillFxPiece extra;
            public readonly float extraScale;
            /// <summary>Second ring a beat later (0 = one ring).</summary>
            public readonly float echoRingScale;

            public Effect(string name, string description, string icon, int price, Color color, MM_KillFxPiece burst, float burstScale = 1f, float ringScale = 1f,
                MM_KillFxPiece extra = MM_KillFxPiece.None, float extraScale = 0f, float echoRingScale = 0f) {
                this.name = name;
                this.description = description;
                this.icon = icon;
                this.price = price;
                this.color = color;
                this.burst = burst;
                this.burstScale = burstScale;
                this.ringScale = ringScale;
                this.extra = extra;
                this.extraScale = extraScale;
                this.echoRingScale = echoRingScale;
            }

            public bool HasExtra => extra != MM_KillFxPiece.None && extraScale > 0f;
        }

        /// <summary>The plain kill (index 0) wears the HUD's own kill colour; these are its defaults for the shop card.</summary>
        static readonly Color PlainRed = new(1f, 0.32f, 0.25f);

        /// <summary>In price order; index 0 is the effect everyone starts with. Ids are saved: only add at the end.</summary>
        public static readonly Effect[] All = {
            new("Classic", "Red sparks", "skull", 0, PlainRed, MM_KillFxPiece.Sparks),
            new("Ember", "Embers and smoke", "local_fire_department", 90, new Color(1f, 0.55f, 0.15f), MM_KillFxPiece.Sparks, 1.2f, 1f, MM_KillFxPiece.Smoke, 1.2f),
            new("Frostbite", "Icy burst, cold mist", "snowflake", 180, new Color(0.55f, 0.88f, 1f), MM_KillFxPiece.Sparks, 1.1f, 1.3f, MM_KillFxPiece.Smoke, 1.6f),
            new("Jackpot", "A shower of coins", "coins", 320, new Color(1f, 0.8f, 0.25f), MM_KillFxPiece.CoinBurst, 2.2f, 1f, MM_KillFxPiece.Sparks, 0.8f),
            new("Party", "Confetti pop", "celebration", 480, new Color(1f, 0.5f, 0.85f), MM_KillFxPiece.Confetti, 1.1f, 0.9f),
            new("Phantom", "Ghostly wisp, two rings", "ghost", 700, new Color(0.62f, 0.4f, 1f), MM_KillFxPiece.Smoke, 2.4f, 1.4f, MM_KillFxPiece.Sparks, 0.7f, 1.9f),
            new("Toxic", "Green fumes", "eco", 950, new Color(0.55f, 1f, 0.25f), MM_KillFxPiece.Heal, 1.6f, 1.5f, MM_KillFxPiece.Smoke, 1.8f),
            new("Supernova", "Blinding blast", "auto_awesome", 1600, new Color(1f, 0.92f, 0.65f), MM_KillFxPiece.Explosion, 1f, 1.8f, MM_KillFxPiece.Sparks, 1.4f, 2.6f),
        };

        public static Effect Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    }
}
