using System;
using System.Collections.Generic;

namespace RyanAssets.Shop.Client {
    /// <summary>
    /// What this client knows about the shop: its own ranks and equipped items, and what every other
    /// player wears. Filled by <see cref="ShopPanel"/> from the server's broadcasts; games read it to
    /// paint skins (<see cref="EquippedBy"/>) and to show owned abilities (<see cref="RankOf"/>).
    /// </summary>
    public static class ShopState {
        static readonly Dictionary<string, int> ranks = new(StringComparer.Ordinal);
        static readonly Dictionary<int, string[]> loadouts = new();
        static string[] mine = Array.Empty<string>();

        /// <summary>True once the server has sent this player's inventory.</summary>
        public static bool Synced { get; private set; }
        /// <summary>My inventory changed (after a purchase or equip, and on the first sync).</summary>
        public static event Action InventoryChanged;
        /// <summary>A player's equipped items changed (client id; also fires for me).</summary>
        public static event Action<int> LoadoutChanged;

        public static int RankOf(string itemId) => itemId != null && ranks.TryGetValue(itemId, out int rank) ? rank : 0;
        public static bool IsEquipped(string itemId) => Array.IndexOf(mine, itemId) >= 0;
        public static IReadOnlyList<string> Equipped => mine;

        /// <summary>Items a player wears; empty when unknown. Pass the connection's client id.</summary>
        public static IReadOnlyList<string> EquippedBy(int clientId) =>
            loadouts.TryGetValue(clientId, out string[] worn) ? worn : Array.Empty<string>();

        /// <summary>The first equipped item of <paramref name="slot"/> worn by <paramref name="clientId"/>, or null.</summary>
        public static string EquippedIn(ShopCatalog catalog, int clientId, string slot) {
            foreach (string id in EquippedBy(clientId))
                if (catalog.TryGet(id, out ShopItem item) && item.slot == slot) return id;
            return null;
        }

        internal static void SetInventory(ShopInventoryBroadcast message) {
            ranks.Clear();
            for (int i = 0; i < message.ids.Length && i < message.ranks.Length; i++) ranks[message.ids[i]] = message.ranks[i];
            mine = message.equipped ?? Array.Empty<string>();
            Synced = true;
            InventoryChanged?.Invoke();
        }

        internal static void SetLoadout(ShopLoadoutBroadcast message) {
            if (message.left) loadouts.Remove(message.clientId);
            else loadouts[message.clientId] = message.equipped ?? Array.Empty<string>();
            LoadoutChanged?.Invoke(message.clientId);
        }

        /// <summary>Forgets everything (leaving a game).</summary>
        public static void Reset() {
            ranks.Clear();
            loadouts.Clear();
            mine = Array.Empty<string>();
            Synced = false;
        }
    }
}
