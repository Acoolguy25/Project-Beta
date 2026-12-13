using System;
using System.Collections.Generic;

namespace RyanAssets.Shop {
    /// <summary>Why a shop request did or did not go through; sent to the client as a byte.</summary>
    public enum ShopResult : byte {
        Ok = 0,
        UnknownItem = 1,
        NotEnoughGold = 2,
        /// <summary>The player's level is below the item's <see cref="ShopItem.MinLevel"/>, or the item is earned, not sold.</summary>
        Locked = 3,
        /// <summary>Already at the top rank.</summary>
        MaxRank = 4,
        /// <summary>Equipping an item that is not owned.</summary>
        NotOwned = 5,
        /// <summary>The player's save is not loaded, so nothing can be bought or kept.</summary>
        NotSaved = 6,
    }

    /// <summary>
    /// The shop's rules with no networking or storage, so they are unit tested in EditMode. Every
    /// method that takes a <see cref="ShopInventorySave"/> may change it; the server calls them inside
    /// the document's change.
    /// </summary>
    public static class ShopRules {
        /// <summary>The rank held in <paramref name="item"/>: 0 = not owned; free items are rank 1 for everyone.</summary>
        public static int RankOf(ShopInventorySave save, ShopItem item) {
            int stored = 0;
            if (save?.items != null) {
                foreach (ShopEntry entry in save.items) {
                    if (entry != null && entry.id == item.id) {
                        stored = entry.rank;
                        break;
                    }
                }
            }
            if (item.IsFree) stored = Math.Max(stored, 1);
            return Math.Min(stored, item.MaxRank);
        }

        public static bool Owns(ShopInventorySave save, ShopItem item) => RankOf(save, item) > 0;

        /// <summary>
        /// Buys the item's next rank for <paramref name="gold"/> (lowered by the price on success).
        /// <paramref name="level"/> is the player's level for <see cref="ShopItem.MinLevel"/>.
        /// </summary>
        public static ShopResult TryBuy(ShopCatalog catalog, ShopInventorySave save, string itemId, ref ulong gold, int level = int.MaxValue) {
            if (!catalog.TryGet(itemId, out ShopItem item)) return ShopResult.UnknownItem;
            int rank = RankOf(save, item);
            int price = item.NextPrice(rank);
            if (price < 0) return ShopResult.MaxRank;
            if (item.IsLockedFor(rank, level)) return ShopResult.Locked;
            if (gold < (ulong)price) return ShopResult.NotEnoughGold;
            gold -= (ulong)price;
            SetRank(save, item, rank + 1);
            return ShopResult.Ok;
        }

        /// <summary>
        /// Equips an owned item. A full slot drops its oldest equipped item. Equipping what is already
        /// equipped changes nothing.
        /// </summary>
        public static ShopResult TryEquip(ShopCatalog catalog, ShopInventorySave save, string itemId) {
            if (!catalog.TryGet(itemId, out ShopItem item)) return ShopResult.UnknownItem;
            if (!Owns(save, item)) return ShopResult.NotOwned;
            if (save.equipped.Contains(item.id)) return ShopResult.Ok;
            ShopSlot slot = catalog.Slot(item.slot);
            while (Equipped(catalog, save, item.slot).Count >= slot.capacity)
                save.equipped.Remove(Equipped(catalog, save, item.slot)[0]);
            save.equipped.Add(item.id);
            return ShopResult.Ok;
        }

        public static ShopResult TryUnequip(ShopCatalog catalog, ShopInventorySave save, string itemId) {
            if (!catalog.TryGet(itemId, out _)) return ShopResult.UnknownItem;
            save.equipped.Remove(itemId);
            return ShopResult.Ok;
        }

        /// <summary>The equipped items of a slot, oldest first.</summary>
        public static List<string> Equipped(ShopCatalog catalog, ShopInventorySave save, string slotId) {
            var result = new List<string>();
            foreach (string id in save.equipped)
                if (catalog.TryGet(id, out ShopItem item) && item.slot == slotId)
                    result.Add(id);
            return result;
        }

        /// <summary>
        /// Repairs a loaded save: drops unknown or repeated entries, clamps ranks, unequips what is not
        /// owned, trims slots over capacity, puts the starter items on once, and puts the first free item
        /// into every empty one-item slot (so the default skin is always worn).
        /// </summary>
        public static void Repair(ShopCatalog catalog, ShopInventorySave save) {
            save.items ??= new List<ShopEntry>();
            save.equipped ??= new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            save.items.RemoveAll(e => e == null || !catalog.TryGet(e.id, out _) || !seen.Add(e.id));
            foreach (ShopEntry entry in save.items) {
                catalog.TryGet(entry.id, out ShopItem item);
                entry.rank = Math.Clamp(entry.rank, 1, item.MaxRank);
            }
            var worn = new HashSet<string>(StringComparer.Ordinal);
            save.equipped.RemoveAll(id => !catalog.TryGet(id, out ShopItem item) || !Owns(save, item) || !worn.Add(id));
            if (!save.seeded) {
                save.seeded = true;
                foreach (ShopItem item in catalog.Items)
                    if (item.EquippedByDefault && item.IsFree && !save.equipped.Contains(item.id))
                        save.equipped.Add(item.id);
            }
            foreach (ShopSlot slot in catalog.Slots) {
                List<string> inSlot = Equipped(catalog, save, slot.id);
                for (int i = 0; i < inSlot.Count - slot.capacity; i++) save.equipped.Remove(inSlot[i]);
                if (slot.capacity != 1 || Equipped(catalog, save, slot.id).Count > 0) continue;
                foreach (ShopItem item in catalog.InSlot(slot.id)) {
                    if (!item.IsFree) continue;
                    save.equipped.Add(item.id);
                    break;
                }
            }
        }

        /// <summary>
        /// Gives an item without payment (an <see cref="ShopItem.EarnedBy"/> reward, say) at rank 1. Returns whether it was
        /// new: an item already owned, or an unknown id, changes nothing.
        /// </summary>
        public static bool Grant(ShopCatalog catalog, ShopInventorySave save, string itemId) {
            if (!catalog.TryGet(itemId, out ShopItem item) || RankOf(save, item) > 0) return false;
            SetRank(save, item, 1);
            return true;
        }

        static void SetRank(ShopInventorySave save, ShopItem item, int rank) {
            foreach (ShopEntry entry in save.items) {
                if (entry.id != item.id) continue;
                entry.rank = rank;
                return;
            }
            save.items.Add(new ShopEntry(item.id, rank));
        }
    }
}
