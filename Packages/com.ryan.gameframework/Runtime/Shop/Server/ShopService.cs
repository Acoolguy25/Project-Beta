using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using FishNet.Transporting;
using RyanAssets.DataService;
using RyanAssets.Progress;
using RyanAssets.Server.ServerCore;
using UnityEngine;

namespace RyanAssets.Shop.Server {
    /// <summary>
    /// Server side of the shop kit for one game. Players spend their account gold (the one in the top
    /// bar, saved with the account) on <see cref="ShopItem"/>s; what they own and wear is kept in the
    /// <see cref="ShopInventorySave"/> block of the game's own <typeparamref name="TSave"/> document, so it
    /// is saved per game with the rest of their progress.
    /// <para>
    /// The game's server runner creates one in Awake and disposes it in OnDestroy. It then asks the
    /// service what a player has (<see cref="Rank"/>, <see cref="Equipped"/>, <see cref="IsEquipped"/>)
    /// and listens to <see cref="LoadoutChanged"/> to apply it. The client only sends requests; every
    /// purchase is checked here. A player whose document did not load can browse but not buy.
    /// </para>
    /// </summary>
    /// <example><code>
    /// shop = new ShopService&lt;WV_SaveData&gt;(WV_ShopCatalog.Catalog, save =&gt; save.shop) { LevelOf = LevelFor };
    /// shop.LoadoutChanged += ApplyLoadout;                  // conn changed what they wear
    /// string banner = shop.Equipped(conn, "banner")[0];     // read it any time
    /// shop.Dispose();                                       // OnDestroy
    /// </code></example>
    public sealed class ShopService<TSave> : IDisposable where TSave : ProgressData, new() {
        const float RequestIntervalSeconds = 0.1f;

        readonly ShopCatalog catalog;
        readonly Func<TSave, ShopInventorySave> select;
        readonly Dictionary<int, string[]> loadouts = new();
        readonly Dictionary<int, float> nextRequest = new();
        bool disposed;

        /// <summary>The player's level for items that need one; null means no item is level-locked.</summary>
        public Func<NetworkConnection, int> LevelOf { get; set; }
        /// <summary>When true, a successful buy also equips the item in the same save, so one click buys and wears it.</summary>
        public bool EquipOnPurchase { get; set; }
        /// <summary>A player bought a rank (connection, item, the rank now held).</summary>
        public event Action<NetworkConnection, ShopItem, int> Purchased;
        /// <summary>A player's equipped items changed (also on their first sync).</summary>
        public event Action<NetworkConnection> LoadoutChanged;

        public ShopCatalog Catalog => catalog;

        public ShopService(ShopCatalog catalog, Func<TSave, ShopInventorySave> select) {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.select = select ?? throw new ArgumentNullException(nameof(select));
            InstanceFinder.ServerManager.RegisterBroadcast<ShopRequest>(OnRequest, true);
            InstanceFinder.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        }

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            if (InstanceFinder.ServerManager == null) return;
            InstanceFinder.ServerManager.UnregisterBroadcast<ShopRequest>(OnRequest);
            InstanceFinder.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        }

        // ---------------------------------------------------------------- reading

        /// <summary>The rank the player holds in an item (0 = not owned, free items count as 1).</summary>
        public int Rank(NetworkConnection conn, string itemId) {
            if (!catalog.TryGet(itemId, out ShopItem item)) return 0;
            return PlayerProgress.TryGet(conn, out TSave data) ? ShopRules.RankOf(select(data), item) : (item.IsFree ? 1 : 0);
        }

        /// <summary>What the player wears in a slot, oldest first; empty when nothing (or their save is not loaded).</summary>
        public IReadOnlyList<string> Equipped(NetworkConnection conn, string slot) =>
            conn != null && PlayerProgress.TryGet(conn, out TSave data)
                ? ShopRules.Equipped(catalog, select(data), slot)
                : new List<string>();

        public bool IsEquipped(NetworkConnection conn, string itemId) {
            if (!catalog.TryGet(itemId, out ShopItem item)) return false;
            foreach (string id in Equipped(conn, item.slot))
                if (id == itemId) return true;
            return false;
        }

        /// <summary>
        /// Gives <paramref name="conn"/> an item for something they did (an <see cref="ShopItem.EarnedBy"/> reward), saving it
        /// and telling their client. Equips it too when <paramref name="equip"/> and its slot has room. Returns whether it
        /// was new; false when it was already owned or their save is not loaded.
        /// </summary>
        public bool Grant(NetworkConnection conn, string itemId, bool equip = false) {
            if (conn == null || !catalog.TryGet(itemId, out ShopItem item) || !PlayerData.TryGetPlayerData(conn, out PlayerData player)) return false;
            bool granted = false;
            PlayerProgress.Modify<TSave>(player, data => {
                ShopInventorySave save = select(data);
                granted = ShopRules.Grant(catalog, save, item.id);
                if (granted && equip && ShopRules.Equipped(catalog, save, item.slot).Count < catalog.Slot(item.slot).capacity)
                    ShopRules.TryEquip(catalog, save, item.id);
            });
            if (!granted) return false;
            SendInventory(conn);
            PublishLoadout(conn);
            return true;
        }

        // ---------------------------------------------------------------- requests

        void OnRequest(NetworkConnection conn, ShopRequest request, Channel channel) {
            if (conn == null || !conn.IsActive) return;
            float now = Time.unscaledTime;
            if (nextRequest.TryGetValue(conn.ClientId, out float allowed) && now < allowed) return;
            nextRequest[conn.ClientId] = now + RequestIntervalSeconds;

            var action = (ShopAction)request.action;
            if (action == ShopAction.Sync) {
                SendInventory(conn);
                PublishLoadout(conn);
                foreach (KeyValuePair<int, string[]> other in loadouts)
                    if (other.Key != conn.ClientId)
                        InstanceFinder.ServerManager.Broadcast(conn, new ShopLoadoutBroadcast { clientId = other.Key, equipped = other.Value }, true);
                return;
            }

            ShopResult result = Apply(conn, action, request.itemId, out ShopItem item, out int rank);
            InstanceFinder.ServerManager.Broadcast(conn, new ShopResultBroadcast {
                action = request.action, itemId = request.itemId ?? string.Empty, result = (byte)result
            }, true);
            if (result != ShopResult.Ok) return;
            SendInventory(conn);
            PublishLoadout(conn);
            if (action == ShopAction.Buy) Purchased?.Invoke(conn, item, rank);
        }

        ShopResult Apply(NetworkConnection conn, ShopAction action, string itemId, out ShopItem item, out int rank) {
            rank = 0;
            item = null;
            if (!catalog.TryGet(itemId, out item)) return ShopResult.UnknownItem;
            if (!PlayerData.TryGetPlayerData(conn, out PlayerData player)) return ShopResult.NotSaved;
            ShopResult result = ShopResult.NotSaved;
            ulong gold = player.gold.Value;
            ulong goldBefore = gold;
            int level = LevelOf != null ? LevelOf(conn) : int.MaxValue;
            int heldRank = 0;
            ShopItem shopItem = item;
            bool found = PlayerProgress.Modify<TSave>(player, data => {
                ShopInventorySave save = select(data);
                result = action switch {
                    ShopAction.Buy => ShopRules.TryBuy(catalog, save, itemId, ref gold, level),
                    ShopAction.Equip => ShopRules.TryEquip(catalog, save, itemId),
                    ShopAction.Unequip => ShopRules.TryUnequip(catalog, save, itemId),
                    _ => ShopResult.UnknownItem,
                };
                if (action == ShopAction.Buy && result == ShopResult.Ok && EquipOnPurchase
                    && !save.equipped.Contains(itemId))
                    ShopRules.TryEquip(catalog, save, itemId);
                heldRank = ShopRules.RankOf(save, shopItem);
            });
            if (!found) return ShopResult.NotSaved;
            rank = heldRank;
            if (result == ShopResult.Ok && gold != goldBefore) {
                player.gold.Value = gold;
                ServerPlayerSave.MarkDirty(conn);
            }
            return result;
        }

        // ---------------------------------------------------------------- sending

        void SendInventory(NetworkConnection conn) {
            // The save may still be loading right after connect: stay silent and the client asks again.
            if (!PlayerProgress.TryGet(conn, out TSave data)) return;
            ShopInventorySave save = select(data);
            var ids = new List<string>();
            var ranks = new List<byte>();
            foreach (ShopItem item in catalog.Items) {
                int rank = ShopRules.RankOf(save, item);
                if (rank <= 0) continue;
                ids.Add(item.id);
                ranks.Add((byte)Math.Min(rank, byte.MaxValue));
            }
            InstanceFinder.ServerManager.Broadcast(conn, new ShopInventoryBroadcast {
                ids = ids.ToArray(), ranks = ranks.ToArray(), equipped = save.equipped.ToArray()
            }, true);
        }

        /// <summary>Tells everyone what <paramref name="conn"/> wears now, if it changed since last time.</summary>
        void PublishLoadout(NetworkConnection conn) {
            string[] worn = PlayerProgress.TryGet(conn, out TSave data) ? select(data).equipped.ToArray() : Array.Empty<string>();
            if (loadouts.TryGetValue(conn.ClientId, out string[] before) && SameItems(before, worn)) return;
            loadouts[conn.ClientId] = worn;
            InstanceFinder.ServerManager.Broadcast(new ShopLoadoutBroadcast { clientId = conn.ClientId, equipped = worn }, true);
            LoadoutChanged?.Invoke(conn);
        }

        void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args) {
            if (args.ConnectionState != RemoteConnectionState.Stopped) return;
            nextRequest.Remove(conn.ClientId);
            if (!loadouts.Remove(conn.ClientId)) return;
            InstanceFinder.ServerManager.Broadcast(new ShopLoadoutBroadcast { clientId = conn.ClientId, equipped = Array.Empty<string>(), left = true }, true);
        }

        static bool SameItems(string[] a, string[] b) {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
