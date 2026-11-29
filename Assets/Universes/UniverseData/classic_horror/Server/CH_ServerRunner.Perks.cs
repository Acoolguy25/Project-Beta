using System.Collections.Generic;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Shop.Server;
using RyanAssets.Tools.Shared;

namespace Universes.UniverseData.classic_horror.Server {
    public sealed partial class CH_ServerRunner {
        ShopService<CH_SaveData> shop;
        /// <summary>The perks each investigator brought into the night, by their connection.</summary>
        readonly Dictionary<NetworkConnection, CH_PerkEffects> perks = new();
        readonly Dictionary<NetworkConnection, string> lanternSkinOf = new();
        readonly Dictionary<NetworkConnection, ToolFlashlightShared> flashlights = new();

        void CreateShop() {
            // Like every other game: buying a perk or beam puts it on straight away, when its slot has room.
            shop = new ShopService<CH_SaveData>(CH_Shop.Catalog, save => save.shop) { EquipOnPurchase = true };
            shop.LoadoutChanged += ApplyLoadout;
        }

        void DisposeShop() {
            if (shop == null) return;
            shop.LoadoutChanged -= ApplyLoadout;
            shop.Dispose();
            shop = null;
        }

        /// <summary>
        /// Puts what an investigator wears in the shop into play: their perks change their stamina, speed and how far he hears
        /// them from now on, and their beam takes its colour. Called when they join and whenever they change it.
        /// </summary>
        void ApplyLoadout(NetworkConnection connection) {
            if (connection == null || !connection.IsActive) return;
            perks[connection] = CH_PerkEffects.Combine(shop.Equipped(connection, CH_Shop.PerkSlot));
            IReadOnlyList<string> beam = shop.Equipped(connection, CH_Shop.LanternSlot);
            SetLanternSkin(connection, beam.Count > 0 ? beam[0] : CH_LanternSkins.Candle);
            if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) PreparePlayer(player);
        }

        void SetLanternSkin(NetworkConnection connection, string skinId) {
            lanternSkinOf[connection] = skinId;
            if (flashlights.TryGetValue(connection, out ToolFlashlightShared flashlight) && flashlight != null)
                flashlight.BeamColor.Value = CH_LanternSkins.BeamOf(skinId);
        }

        CH_PerkEffects PerkOf(NetworkConnection connection) =>
            connection != null && perks.TryGetValue(connection, out CH_PerkEffects effects) ? effects : CH_PerkEffects.Neutral;

        /// <summary>How far he hears <paramref name="character"/>'s footsteps compared with an investigator without a perk.</summary>
        public float HearingScaleOf(LocalCharacter character) => character == null ? 1f : PerkOf(character.Owner).HearingScale;

        /// <summary>How far he sees tonight compared with a still night (fog shortens it).</summary>
        public float SightScale => variant.SightScale;

        /// <summary>The lives an investigator starts a night with, perks included.</summary>
        int StartingLivesFor(NetworkConnection connection) => StartingLives + PerkOf(connection).ExtraLives;
    }
}
