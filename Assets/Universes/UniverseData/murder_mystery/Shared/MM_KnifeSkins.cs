using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// Knife skins sold in the shop (<see cref="MM_ShopCatalog"/>). A murderer's knife (in the hand and in
    /// flight) wears the skin they have equipped, so everyone sees it.
    /// Pure data shared by the server (who decides) and the client (who paints).
    /// </summary>
    public static class MM_KnifeSkins {
        public readonly struct Skin {
            public readonly string name;
            /// <summary>Gold it costs in the shop.</summary>
            public readonly int price;
            /// <summary>Blade tint, and how strongly it glows (0 = not at all).</summary>
            public readonly Color tint;
            public readonly float glow;

            public Skin(string name, int price, Color tint, float glow) {
                this.name = name;
                this.price = price;
                this.tint = tint;
                this.glow = glow;
            }
        }

        /// <summary>In price order; index 0 is the knife everyone starts with.</summary>
        public static readonly Skin[] All = {
            new("Rusty", 0, Color.white, 0f),
            new("Crimson", 60, new Color(0.85f, 0.12f, 0.12f), 0f),
            new("Cobalt", 110, new Color(0.2f, 0.4f, 0.95f), 0f),
            new("Jade", 180, new Color(0.2f, 0.8f, 0.45f), 0.25f),
            new("Rose", 280, new Color(1f, 0.45f, 0.7f), 0.25f),
            new("Gilded", 400, new Color(1f, 0.78f, 0.2f), 0.35f),
            new("Toxic", 560, new Color(0.62f, 1f, 0.15f), 0.6f),
            new("Frost", 750, new Color(0.55f, 0.85f, 1f), 0.6f),
            new("Nightmare", 1200, new Color(0.62f, 0.25f, 1f), 1f),
            new("Inferno", 2000, new Color(1f, 0.42f, 0.08f), 1.4f),
            new("Prism", 3200, new Color(0.9f, 0.95f, 1f), 1.6f),
            new("Eclipse", 5000, new Color(0.08f, 0.02f, 0.2f), 1.8f),
            new("Bloodmoon", 6500, new Color(0.75f, 0.04f, 0.08f), 1.6f),
            new("Aurora", 8500, new Color(0.25f, 1f, 0.8f), 1.9f),
            new("Celestial", 12000, new Color(1f, 0.93f, 0.7f), 2.2f),
        };

        public static Skin Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    }
}
