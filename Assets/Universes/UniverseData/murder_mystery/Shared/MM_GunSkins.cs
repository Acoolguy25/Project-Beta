using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// Gun skins for sheriffs and heroes, bought in the shop and equipped separately from the knife. Everyone
    /// sees a sheriff's gun in the colour of the skin its owner wears. Pure data shared by server and client.
    /// </summary>
    public static class MM_GunSkins {
        public readonly struct Skin {
            public readonly string name;
            public readonly int price;
            public readonly Color tint;
            public readonly float glow;

            public Skin(string name, int price, Color tint, float glow) {
                this.name = name;
                this.price = price;
                this.tint = tint;
                this.glow = glow;
            }
        }

        /// <summary>Index 0 is the plain gun everyone starts with.</summary>
        public static readonly Skin[] All = {
            new("Standard", 0, Color.white, 0f),
            new("Ocean", 90, new Color(0.25f, 0.6f, 1f), 0f),
            new("Rose", 200, new Color(1f, 0.45f, 0.7f), 0.2f),
            new("Gold", 450, new Color(1f, 0.78f, 0.2f), 0.4f),
            new("Emerald", 800, new Color(0.2f, 0.85f, 0.5f), 0.7f),
            new("Void", 1500, new Color(0.55f, 0.2f, 1f), 1.1f),
            new("Sunfire", 2500, new Color(1f, 0.4f, 0.1f), 1.5f),
            new("Glacier", 3500, new Color(0.6f, 0.9f, 1f), 1.4f),
            new("Midnight", 5000, new Color(0.12f, 0.16f, 0.45f), 1.2f),
            new("Celestial", 8000, new Color(1f, 0.93f, 0.7f), 2f),
        };

        public static Skin Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    }
}
