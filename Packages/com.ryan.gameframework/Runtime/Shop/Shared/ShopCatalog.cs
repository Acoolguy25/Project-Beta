using System;
using System.Collections.Generic;
using UnityEngine;

namespace RyanAssets.Shop {
    /// <summary>
    /// A group of items of which only <see cref="capacity"/> can be equipped at once: a game has a
    /// "skin" slot of capacity 1 and an "ability" slot of capacity 2, say.
    /// </summary>
    public sealed class ShopSlot {
        public readonly string id;
        public readonly string title;
        /// <summary>Theme icon name (see <c>Tools/UIIcons/icons.json</c>) for the tab.</summary>
        public readonly string icon;
        /// <summary>How many items of this slot can be equipped together (at least 1).</summary>
        public readonly int capacity;
        /// <summary>
        /// The tab's colour while it is open, or null for the theme accent. Give a slot whose items share
        /// a colour (a role's perks) that colour, so the open tab matches its cards.
        /// </summary>
        public Color? Accent { get; set; }

        public ShopSlot(string id, string title, string icon, int capacity = 1) {
            this.id = id;
            this.title = title;
            this.icon = icon;
            this.capacity = Mathf.Max(1, capacity);
        }
    }

    /// <summary>
    /// Something a player buys with account gold. An item with one price is bought once; with several
    /// it has ranks: rank N costs <c>prices[N - 1]</c> and each purchase moves the player up one rank.
    /// A first price of 0 makes rank 1 free, so everyone owns it from the start (the default skin).
    /// </summary>
    public sealed class ShopItem {
        public const int MaxIdLength = 48;

        /// <summary>Stable id saved with the player: never rename a shipped item.</summary>
        public readonly string id;
        public readonly string slot;
        public readonly string title;
        /// <summary>One short line, shown on hover only.</summary>
        public readonly string description;
        /// <summary>Theme icon name, or empty for a plain colour swatch (see <see cref="Tint"/>).</summary>
        public readonly string icon;
        /// <summary>Price of each rank, in account gold.</summary>
        public readonly int[] prices;
        /// <summary>The swatch or icon colour of the card.</summary>
        public Color Tint { get; set; } = Color.white;
        /// <summary>
        /// The icon is a full-colour picture of the item (a game's own render), not a theme glyph: the card shows it
        /// large and untinted over the <see cref="Tint"/> swatch.
        /// </summary>
        public bool IconIsPicture { get; set; }
        /// <summary>The icon's colour on its swatch, or null for black or white by the swatch's brightness (a beam colour on a dark tile, say).</summary>
        public Color? GlyphTint { get; set; }
        /// <summary>Player level (the game's own level track) needed to buy it; 0 = none.</summary>
        public int MinLevel { get; set; }
        /// <summary>
        /// A free item that a new player starts out wearing (a starter ability), on top of the first free
        /// item of every one-item slot, which is always worn when nothing else is.
        /// </summary>
        public bool EquippedByDefault { get; set; }
        /// <summary>
        /// Works as soon as it is owned, with nothing to equip (an ability bound to a fixed key): its card shows no
        /// equip button.
        /// </summary>
        public bool AlwaysActive { get; set; }
        /// <summary>
        /// Set for an item that is earned, not bought: a few words on how ("All 8 pages"), shown on its locked button until the
        /// game gives it with <see cref="ShopRules.Grant"/>. Null for an item that is sold. An earned item is never free.
        /// </summary>
        public string EarnedBy { get; set; }

        public ShopItem(string id, string slot, string title, string description, string icon, params int[] prices) {
            this.id = id;
            this.slot = slot;
            this.title = title;
            this.description = description;
            this.icon = icon ?? string.Empty;
            this.prices = prices != null && prices.Length > 0 ? prices : new[] { 0 };
        }

        public int MaxRank => prices.Length;
        public bool Ranked => prices.Length > 1;
        /// <summary>Owned from the start, without buying.</summary>
        public bool IsFree => prices[0] <= 0 && !IsEarned;
        /// <summary>Given by the game for something done (<see cref="EarnedBy"/>), never sold.</summary>
        public bool IsEarned => EarnedBy != null;

        /// <summary>Price of the next purchase when the player holds <paramref name="rank"/>; -1 at the top rank (and for an earned item once it is owned).</summary>
        public int NextPrice(int rank) => rank >= prices.Length ? -1 : prices[Mathf.Max(0, rank)];

        /// <summary>Whether a player holding <paramref name="rank"/> at <paramref name="level"/> may not buy the next rank yet: below its level, or earned and not given.</summary>
        public bool IsLockedFor(int rank, int level) => level < MinLevel || (IsEarned && rank <= 0);
    }

    /// <summary>
    /// One game's shop: its slots and items, identical on server and client (define it in the game's
    /// Shared folder as a static readonly field). Throws on a malformed list so mistakes show at startup.
    /// </summary>
    public sealed class ShopCatalog {
        readonly Dictionary<string, ShopItem> byId = new(StringComparer.Ordinal);
        readonly Dictionary<string, ShopSlot> slotsById = new(StringComparer.Ordinal);

        public IReadOnlyList<ShopSlot> Slots { get; }
        public IReadOnlyList<ShopItem> Items { get; }

        public ShopCatalog(IEnumerable<ShopSlot> slots, IEnumerable<ShopItem> items) {
            Slots = new List<ShopSlot>(slots ?? throw new ArgumentNullException(nameof(slots)));
            Items = new List<ShopItem>(items ?? throw new ArgumentNullException(nameof(items)));
            foreach (ShopSlot slot in Slots) {
                if (string.IsNullOrEmpty(slot.id) || !slotsById.TryAdd(slot.id, slot))
                    throw new ArgumentException($"Shop slot id '{slot.id}' is empty or repeated.");
            }
            foreach (ShopItem item in Items) {
                if (string.IsNullOrEmpty(item.id) || item.id.Length > ShopItem.MaxIdLength || !byId.TryAdd(item.id, item))
                    throw new ArgumentException($"Shop item id '{item.id}' is empty, too long or repeated.");
                if (!slotsById.ContainsKey(item.slot))
                    throw new ArgumentException($"Shop item '{item.id}' names the unknown slot '{item.slot}'.");
                for (int i = 0; i < item.prices.Length; i++) {
                    if (item.prices[i] < 0 || (i > 0 && item.prices[i] <= 0))
                        throw new ArgumentException($"Shop item '{item.id}' has an invalid price at rank {i + 1}.");
                }
            }
        }

        public bool TryGet(string id, out ShopItem item) {
            item = null;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out item);
        }

        public ShopSlot Slot(string id) => id != null && slotsById.TryGetValue(id, out ShopSlot slot) ? slot : null;

        /// <summary>The items of one slot, in catalog order.</summary>
        public IEnumerable<ShopItem> InSlot(string slotId) {
            foreach (ShopItem item in Items)
                if (item.slot == slotId)
                    yield return item;
        }
    }
}
