using System.Collections.Generic;
using UnityEngine;

namespace RyanAssets.Shop.Client {
    /// <summary>
    /// Theme icons by name for the shop's cards and tabs. The authoring fills it with exactly the icons
    /// a game's catalog names, so a panel never carries the whole icon set.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopIcons : MonoBehaviour {
        [SerializeField] string[] names = new string[0];
        [SerializeField] Sprite[] sprites = new Sprite[0];
        [Tooltip("Shown for unknown or empty names.")]
        [SerializeField] Sprite fallback;

        Dictionary<string, Sprite> byName;

        public Sprite Get(string iconName) {
            if (byName == null) Build();
            return !string.IsNullOrEmpty(iconName) && byName.TryGetValue(iconName, out Sprite sprite) && sprite != null ? sprite : fallback;
        }

        /// <summary>True when this table holds a sprite for <paramref name="iconName"/> (not just the fallback).</summary>
        public bool Has(string iconName) {
            if (byName == null) Build();
            return !string.IsNullOrEmpty(iconName) && byName.TryGetValue(iconName, out Sprite sprite) && sprite != null;
        }

        public void Set(string[] iconNames, Sprite[] iconSprites, Sprite fallbackSprite) {
            names = iconNames ?? new string[0];
            sprites = iconSprites ?? new Sprite[0];
            fallback = fallbackSprite;
            byName = null;
        }

        void Build() {
            int count = Mathf.Min(names?.Length ?? 0, sprites?.Length ?? 0);
            byName = new Dictionary<string, Sprite>(count);
            for (int i = 0; i < count; i++)
                if (!string.IsNullOrEmpty(names[i])) byName[names[i]] = sprites[i];
        }
    }
}
