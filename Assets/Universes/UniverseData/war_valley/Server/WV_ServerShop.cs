using System;
using System.Collections.Generic;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using RyanAssets.Shop.Server;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>
    /// War Valley's side of the shared shop: what a commander's purchases do. Standing orders turn
    /// into <see cref="WV_CommanderModifiers"/> at the start of a round, the robot wears its paint,
    /// and <see cref="WV_ServerAbilities"/> asks it which abilities are equipped and at what rank.
    /// </summary>
    public sealed class WV_ServerShop : IDisposable {
        readonly ShopService<WV_SaveData> service;
        readonly Dictionary<int, LocalCharacter> characters = new();

        public ShopService<WV_SaveData> Service => service;

        /// <param name="levelOf">The commander's level in the retention track (for items that need one).</param>
        public WV_ServerShop(Func<NetworkConnection, int> levelOf) {
            service = new ShopService<WV_SaveData>(WV_ShopCatalog.Catalog, save => save.shop) { LevelOf = levelOf, EquipOnPurchase = true };
            service.LoadoutChanged += HandleLoadoutChanged;
        }

        public void Dispose() {
            service.LoadoutChanged -= HandleLoadoutChanged;
            service.Dispose();
            characters.Clear();
        }

        // ---------------------------------------------------------------- standing orders

        /// <summary>The bonuses of the orders <paramref name="connection"/> has equipped, at the ranks they hold.</summary>
        public WV_CommanderModifiers OrderBonuses(NetworkConnection connection) =>
            WV_Perks.Sum(service.Equipped(connection, WV_ShopCatalog.PerkSlot), id => service.Rank(connection, id));

        /// <summary>Extra starting funds from the equipped orders.</summary>
        public long OrderFunds(NetworkConnection connection) =>
            WV_Perks.StartingFunds(service.Equipped(connection, WV_ShopCatalog.PerkSlot), id => service.Rank(connection, id));

        // ---------------------------------------------------------------- paint

        /// <summary>A commander's robot spawned: remember it and dress it in their paint.</summary>
        public void CharacterAdded(NetworkConnection owner, LocalCharacter character) {
            if (owner == null || character == null) return;
            characters[owner.ClientId] = character;
            ApplyPaint(owner, character);
        }

        public LocalCharacter CharacterOf(int clientId) =>
            characters.TryGetValue(clientId, out LocalCharacter character) && character != null ? character : null;

        void HandleLoadoutChanged(NetworkConnection connection) {
            if (connection != null && characters.TryGetValue(connection.ClientId, out LocalCharacter character) && character != null)
                ApplyPaint(connection, character);
        }

        void ApplyPaint(NetworkConnection owner, LocalCharacter character) {
            IReadOnlyList<string> worn = service.Equipped(owner, WV_ShopCatalog.PaintSlot);
            if (worn.Count == 0) return;
            TeamColor color = WV_ShopCatalog.PaintColor(worn[0]);
            if (color == TeamColor.None) return;
            RobotColor paint = character.GetComponentInChildren<RobotColor>(true);
            if (paint != null) paint.ApplyColor(color);
        }
    }
}
