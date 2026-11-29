using System;
using System.Collections.Generic;

namespace RyanAssets.Shop {
    /// <summary>One purchased item and the rank the player holds in it.</summary>
    [Serializable]
    public sealed class ShopEntry {
        public string id;
        public int rank;

        public ShopEntry() { }

        public ShopEntry(string id, int rank) {
            this.id = id;
            this.rank = rank;
        }
    }

    /// <summary>
    /// What a player owns and has equipped in one game's shop. A game embeds it as ONE public field of
    /// its existing <c>&lt;Prefix&gt;_SaveData : ProgressData</c> (saved in the same backend document, no
    /// migration) and repairs it from Validate:
    /// <code>
    /// public ShopInventorySave shop = new();
    /// public override void Validate() { ShopRules.Repair(Catalog, shop = shop ?? new()); }
    /// </code>
    /// Plain public fields only (the progress codec saves public fields). Only the server writes it.
    /// Free items are never stored: <see cref="ShopRules.RankOf"/> reports them as rank 1.
    /// </summary>
    [Serializable]
    public sealed class ShopInventorySave {
        public List<ShopEntry> items = new();
        /// <summary>Equipped item ids, oldest first.</summary>
        public List<string> equipped = new();
        /// <summary>The starter items (<see cref="ShopItem.EquippedByDefault"/>) were put on once; never again.</summary>
        public bool seeded;
    }
}
