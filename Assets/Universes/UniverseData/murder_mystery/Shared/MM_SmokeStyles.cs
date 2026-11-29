using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>Colours for the smoke bomb's cloud, bought in the shop. Cosmetic only.</summary>
    public static class MM_SmokeStyles {
        public readonly struct Style {
            public readonly string name;
            public readonly int price;
            public readonly Color color;

            public Style(string name, int price, Color color) {
                this.name = name;
                this.price = price;
                this.color = color;
            }
        }

        /// <summary>Index 0 is the grey cloud everyone starts with.</summary>
        public static readonly Style[] All = {
            new("Grey", 0, new Color(0.7f, 0.72f, 0.76f)),
            new("Bubblegum", 70, new Color(1f, 0.55f, 0.8f)),
            new("Toxic", 150, new Color(0.55f, 1f, 0.3f)),
            new("Sunset", 300, new Color(1f, 0.55f, 0.2f)),
            new("Ice", 500, new Color(0.55f, 0.9f, 1f)),
            new("Violet", 800, new Color(0.65f, 0.35f, 1f)),
            new("Gold dust", 1400, new Color(1f, 0.82f, 0.25f)),
        };

        public static Style Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    }
}
