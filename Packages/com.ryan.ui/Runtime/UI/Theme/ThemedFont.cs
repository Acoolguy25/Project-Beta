using TMPro;
using UnityEngine;

namespace RyanAssets.UI {
    /// <summary>
    /// Remembers the font a text was baked with, so it can follow the active theme's font of the same weight
    /// (<see cref="UITheme.FontFor"/>) while a game's scoped theme is set, and go back to the baked font and material after.
    /// </summary>
    public sealed class ThemedFont {
        readonly TMP_Text text;
        readonly TMP_FontAsset bakedFont;
        readonly Material bakedMaterial;

        public ThemedFont(TMP_Text text) {
            this.text = text;
            bakedFont = text.font;
            bakedMaterial = text.fontSharedMaterial;
        }

        /// <summary>Sets the text in the active theme's font (its default material), or back in the baked font and material.</summary>
        public void Apply() {
            if (text == null) return;
            TMP_FontAsset font = UITheme.FontFor(bakedFont);
            if (text.font == font) return;
            text.font = font;
            text.fontSharedMaterial = font == bakedFont ? bakedMaterial : font.material;
        }
    }
}
