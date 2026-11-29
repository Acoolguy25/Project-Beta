using System.Collections.Generic;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>
    /// What the Dot Invaders shop sells, built from the perk and skin tables so a price or a name lives in
    /// one place. Perks and abilities are bought once and worn on top of the level perks; trails and
    /// shapes only change how a troop looks.
    /// </summary>
    public static class DI_Shop {
        public const string PerkSlot = "perk";
        public const string AbilitySlot = "ability";
        public const string TrailSlot = "trail";
        public const string ShapeSlot = "shape";

        public static readonly ShopCatalog Catalog = Build();

        /// <summary>The shop slot a skin of <paramref name="slot"/> is sold in.</summary>
        public static string SlotOf(DI_SkinSlot slot) => slot == DI_SkinSlot.Trail ? TrailSlot : ShapeSlot;

        static ShopCatalog Build() {
            var slots = new[] {
                new ShopSlot(AbilitySlot, "Abilities", "bolt"),
                new ShopSlot(PerkSlot, "Perks", "star_medal"),
                new ShopSlot(TrailSlot, "Trails", "sprint"),
                new ShopSlot(ShapeSlot, "Shapes", "barracks"),
            };
            var items = new List<ShopItem>();
            foreach (DI_PerkDefinition perk in DI_Perks.All) {
                if (!perk.IsShopPerk)
                    continue;
                string slot = perk.Effects.ability != DI_AbilityKind.None ? AbilitySlot : PerkSlot;
                items.Add(new ShopItem(perk.Id, slot, perk.Title, perk.Description, perk.Icon, perk.Price) { Tint = new Color(0.5f, 0.85f, 1f) });
            }
            foreach (DI_SkinDefinition skin in DI_Skins.All) {
                string description = skin.Slot == DI_SkinSlot.Trail ? "Leaves a streak behind your troops." : "Changes the shape of your troops.";
                items.Add(new ShopItem(skin.Id, SlotOf(skin.Slot), skin.Title, description, skin.Icon, skin.Price) {
                    Tint = skin.Slot == DI_SkinSlot.Trail && !skin.Prismatic ? skin.Accent : new Color(0.85f, 0.88f, 0.92f),
                });
            }
            return new ShopCatalog(slots, items);
        }
    }
}
