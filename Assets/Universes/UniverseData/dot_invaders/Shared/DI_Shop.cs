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
        public const string FlairSlot = "flair";

        // One tile colour per kind of effect, so a tab of perks reads as different items at a glance.
        static readonly Color AbilityTint = new(1f, 0.79f, 0.29f);
        static readonly Color TroopsTint = new(0.44f, 0.82f, 0.55f);
        static readonly Color SpeedTint = new(0.31f, 0.82f, 0.91f);
        static readonly Color DefenceTint = new(0.56f, 0.66f, 1f);
        static readonly Color AttackTint = new(1f, 0.48f, 0.42f);
        static readonly Color ProductionTint = new(0.76f, 0.6f, 1f);

        static readonly Color NeutralTint = new(0.85f, 0.88f, 0.92f);
        static readonly Color BlitzTint = new(0.45f, 0.95f, 1f);

        // Declared after the tile colours: static fields initialise in text order, and Build reads them.
        public static readonly ShopCatalog Catalog = Build();

        /// <summary>The shop slot a skin of <paramref name="slot"/> is sold in.</summary>
        public static string SlotOf(DI_SkinSlot slot) => slot switch {
            DI_SkinSlot.Trail => TrailSlot,
            DI_SkinSlot.Flair => FlairSlot,
            _ => ShapeSlot,
        };

        static ShopCatalog Build() {
            var slots = new[] {
                new ShopSlot(AbilitySlot, "Abilities", "bolt"),
                new ShopSlot(PerkSlot, "Perks", "star"),
                new ShopSlot(TrailSlot, "Trails", "sprint"),
                new ShopSlot(ShapeSlot, "Shapes", "hub"),
                new ShopSlot(FlairSlot, "Flair", "celebration"),
            };
            var items = new List<ShopItem>();
            foreach (DI_PerkDefinition perk in DI_Perks.All) {
                if (!perk.IsShopPerk)
                    continue;
                string slot = perk.Effects.ability != DI_AbilityKind.None ? AbilitySlot : PerkSlot;
                items.Add(new ShopItem(perk.Id, slot, perk.Title, perk.Description, perk.Icon, perk.Price) { Tint = TintOf(perk.Effects) });
            }
            foreach (DI_SkinDefinition skin in DI_Skins.All)
                items.Add(new ShopItem(skin.Id, SlotOf(skin.Slot), skin.Title, skin.Description, skin.Icon, skin.Price) { Tint = TintOf(skin) });
            return new ShopCatalog(slots, items);
        }

        /// <summary>Trails and flairs show their own accent (a prismatic trail and shapes stay neutral).</summary>
        static Color TintOf(DI_SkinDefinition skin) =>
            skin.Slot == DI_SkinSlot.Shape || skin.Prismatic ? NeutralTint : skin.Accent;

        static Color TintOf(DI_PerkEffects effects) {
            if (effects.ability == DI_AbilityKind.Blitz) return BlitzTint;
            if (effects.ability != DI_AbilityKind.None) return AbilityTint;
            if (effects.startTroops > 0) return TroopsTint;
            if (effects.moveSpeed > 1f) return SpeedTint;
            if (effects.defence > 1f) return DefenceTint;
            if (effects.clash > 1f || effects.siege > 1f) return AttackTint;
            return ProductionTint;
        }
    }
}
