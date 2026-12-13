using System.Collections.Generic;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Server.ServerCore;
using RyanAssets.Shop.Server;
using RyanAssets.Tools.Shared;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Server {
    public sealed partial class CH_ServerRunner {
        ShopService<CH_SaveData> shop;
        /// <summary>What each investigator's kit and keepsake do together tonight, by their connection.</summary>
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
        /// Puts what an investigator wears in the shop into play: their kit and keepsake change their stamina, speed and how far
        /// he hears them from now on, and their beam takes its colour. Called when they join and whenever they change it. The
        /// first call after joining also hands over any book reward they had earned before it existed.
        /// </summary>
        void ApplyLoadout(NetworkConnection connection) {
            if (connection == null || !connection.IsActive) return;
            var carried = new List<string>(shop.Equipped(connection, CH_Shop.PerkSlot));
            carried.AddRange(shop.Equipped(connection, CH_Shop.KeepsakeSlot));
            perks[connection] = CH_PerkEffects.Combine(carried);
            IReadOnlyList<string> beam = shop.Equipped(connection, CH_Shop.LanternSlot);
            SetLanternSkin(connection, beam.Count > 0 ? beam[0] : CH_LanternSkins.Candle);
            if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) PreparePlayer(player);
            GrantKeepsakes(connection);
        }

        /// <summary>
        /// Gives an investigator the shop's reward for every story book they have finished (<see cref="CH_Shop.BookRewards"/>),
        /// once. A keepsake goes straight into an empty pocket; a beam waits on its card for them to pick it.
        /// </summary>
        void GrantKeepsakes(NetworkConnection connection) {
            if (shop == null || !PlayerProgress.TryGet(connection, out CH_SaveData save)) return;
            foreach ((CH_StoryBook book, string itemId) in CH_Shop.BookRewards)
                if (book.IsComplete(save.Found(book)) && shop.Grant(connection, itemId, equip: true))
                    Debug.Log($"[Drowned Choir] client {connection.ClientId} earned {itemId} for finishing {book.Title}");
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

        /// <summary>Seconds of head start when he tears open <paramref name="character"/>'s hiding place, on top of his own hold.</summary>
        public float DragOutBonusOf(LocalCharacter character) => character == null ? 0f : PerkOf(character.Owner).DragOutHoldBonus;

        /// <summary>The lives an investigator starts a night with, perks included.</summary>
        int StartingLivesFor(NetworkConnection connection) => StartingLives + PerkOf(connection).ExtraLives;
    }
}
