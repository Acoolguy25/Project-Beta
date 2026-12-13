using FishNet.Connection;
using RyanAssets.Shop.Server;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Server {
    /// <summary>
    /// What a player bought in the shop and has equipped: the perk changes numbers (see <see cref="HS_Perks"/>),
    /// the trail, title and taunt sound are cosmetics other players see and hear (the hat travels through the
    /// shop kit's loadouts, so the server never touches it).
    /// </summary>
    public sealed partial class HS_ServerRunner {
        ShopService<HS_SaveData> shop;

        /// <summary>The equipped perk's effect for the side this player plays now (no change when nothing works).</summary>
        HS_PerkEffect PerkOf(NetworkConnection c) {
            bool seeker = Seeks(RoleOf(c));
            return HS_Perks.EffectOf(EquippedId(c, HS_Shop.AnyPerkSlot), EquippedId(c, seeker ? HS_Shop.SeekerPerkSlot : HS_Shop.HiderPerkSlot), seeker);
        }

        /// <summary>Seconds between two uses, with the Quick Recovery unlock and the equipped perk.</summary>
        float CooldownOf(NetworkConnection c, HS_Ability ability, bool upgraded, bool quickRecovery) =>
            abilityTuning.Cooldown(ability, upgraded, quickRecovery) * PerkOf(c).cooldown;

        /// <summary>The equipped trail's colour, or a clear colour (alpha 0) when none is.</summary>
        Color TrailTintOf(NetworkConnection c) =>
            HS_Cosmetics.TryTrail(EquippedId(c, HS_Shop.TrailSlot), out HS_TrailInfo trail) ? trail.Color : default;

        /// <summary>The equipped taunt sound's id (empty before the shop has loaded: clients then play the Classic).</summary>
        string TauntIdOf(NetworkConnection c) => EquippedId(c, HS_Shop.TauntSlot);

        string EquippedId(NetworkConnection c, string slot) {
            if (shop == null) return string.Empty;
            var worn = shop.Equipped(c, slot);
            return worn != null && worn.Count > 0 ? worn[0] : string.Empty;
        }
    }
}
