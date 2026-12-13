using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>Colours for the smoke bomb's cloud, bought in the shop. Cosmetic only.</summary>
    public static class MM_SmokeStyles {
        public readonly struct Style {
            public readonly string name;
            /// <summary>A few words for the shop card.</summary>
            public readonly string description;
            public readonly int price;
            public readonly Color color;

            public Style(string name, string description, int price, Color color) {
                this.name = name;
                this.description = description;
                this.price = price;
                this.color = color;
            }
        }

        /// <summary>Index 0 is the grey cloud everyone starts with.</summary>
        public static readonly Style[] All = {
            new("Grey", "Plain smoke", 0, new Color(0.7f, 0.72f, 0.76f)),
            new("Bubblegum", "Sweet pink haze", 70, new Color(1f, 0.55f, 0.8f)),
            new("Toxic", "Acid green fog", 150, new Color(0.55f, 1f, 0.3f)),
            new("Sunset", "Warm orange puff", 300, new Color(1f, 0.55f, 0.2f)),
            new("Ice", "Frosty mist", 500, new Color(0.55f, 0.9f, 1f)),
            new("Violet", "Purple haze", 800, new Color(0.65f, 0.35f, 1f)),
            new("Gold dust", "Glittering gold", 1400, new Color(1f, 0.82f, 0.25f)),
            new("Crimson", "Blood-red cloud", 2000, new Color(0.9f, 0.2f, 0.25f)),
            new("Midnight", "Deep blue fog", 2800, new Color(0.22f, 0.26f, 0.55f)),
            new("Spectral", "Ghostly mint mist", 4000, new Color(0.7f, 1f, 0.9f)),
        };

        public static Style Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    }
}
