using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using RyanAssets.Shop.Server;
using UnityEngine;

namespace Universes.UniverseData.obby.Server {
    // The shop (see OB_Shop): buying and wearing are handled by the shared ShopService; this applies what a player
    // wears (robot colour) and what their abilities do in the race.
    public sealed partial class OB_ServerRunner {
        ShopService<OB_SaveData> shop;

        void InitShop() {
            shop = new ShopService<OB_SaveData>(OB_Shop.Catalog, save => save.shop) { LevelOf = retention.LevelOf, EquipOnPurchase = true };
            shop.LoadoutChanged += OnLoadoutChanged;
        }

        /// <summary>Skin each player's robot wears now, so a loadout change that left the skin alone does not recolour it.</summary>
        readonly System.Collections.Generic.Dictionary<NetworkConnection, string> wornSkin = new();

        void OnLoadoutChanged(NetworkConnection connection) => ApplySkin(connection, false);

        /// <summary>
        /// Colours the player's robot with their skin. The random skin keeps the colour the robot spawned with, and
        /// switching back to it picks a new random colour. <paramref name="newCharacter"/>: the robot just spawned.
        /// </summary>
        void ApplySkin(NetworkConnection connection, bool newCharacter) {
            if (connection == null || shop == null) return;
            if (!LocalCharacter.Characters.TryGetValue(connection, out LocalCharacter character) || character == null) return;
            string skin = OnlyOne(shop.Equipped(connection, OB_Shop.SkinSlot)) ?? OB_Shop.RandomSkin;
            bool changed = !wornSkin.TryGetValue(connection, out string before) || before != skin;
            wornSkin[connection] = skin;
            if (!character.TryGetComponent(out RobotColor robot)) return;
            TeamColor colour = OB_Shop.SkinColour(skin);
            if (colour != TeamColor.None) {
                if (changed || newCharacter) robot.ApplyColor(colour);
            } else if (changed && !newCharacter) robot.ApplyRandomVariant();
        }

        static string OnlyOne(System.Collections.Generic.IReadOnlyList<string> ids) => ids.Count > 0 ? ids[0] : null;

        /// <summary>The effects of the abilities the player owns and has switched on.</summary>
        OB_AbilityEffects AbilitiesOf(NetworkConnection connection) {
            if (shop == null) return OB_AbilityEffects.None;
            return new OB_AbilityEffects(
                Ability(connection, OB_AbilityIds.HeadStart), Ability(connection, OB_AbilityIds.LongBoots),
                Ability(connection, OB_AbilityIds.CoinMagnet), Ability(connection, OB_AbilityIds.LuckyBlocks),
                Ability(connection, OB_AbilityIds.LongRush));
        }

        int Ability(NetworkConnection connection, string id) => shop.IsEquipped(connection, id) ? shop.Rank(connection, id) : 0;

        /// <summary>Head Start: the racer begins the race with a Bubble Shield.</summary>
        void GrantStartPowers(NetworkConnection connection, Runner runner) {
            if (!AbilitiesOf(connection).startShield) return;
            runner.power.Grant(OB_PowerUp.Shield, Time.time, PowerRules);
            BroadcastPower(connection, runner, OB_PowerEvent.Sync, OB_PowerUp.None, -1);
        }
    }
}
