using System.Collections.Generic;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>
    /// What a War Valley commander can buy with account gold: armour paint for their robot, active
    /// commander abilities and passive standing orders. Identical on server and client; the server
    /// applies it (<c>WV_ServerShop</c>), the client draws it (<see cref="RyanAssets.Shop.Client.ShopPanel"/>).
    /// Item ids are saved with the player: never rename a shipped id.
    /// </summary>
    public static class WV_ShopCatalog {
        public const string PaintSlot = "paint";
        public const string AbilitySlot = "ability";
        public const string PerkSlot = "perk";

        /// <summary>Most abilities that can be equipped at once (one key each).</summary>
        public const int AbilitySlots = 2;
        /// <summary>Most standing orders that can be equipped at once.</summary>
        public const int PerkSlots = 2;

        /// <summary>Item id of the paint everyone owns: the robot keeps whatever colour it spawned with.</summary>
        public const string DefaultPaint = "paint_standard";

        /// <summary>Armour paints: item id, name, the robot colour it applies, price.</summary>
        static readonly (string id, string title, TeamColor color, int price)[] Paints = {
            ("paint_crimson", "Crimson", TeamColor.Red, 120),
            ("paint_cobalt", "Cobalt", TeamColor.Blue, 120),
            ("paint_ember", "Ember", TeamColor.Orange, 160),
            ("paint_violet", "Violet", TeamColor.Purple, 160),
            ("paint_frost", "Frost", TeamColor.Cyan, 200),
            ("paint_rose", "Rose", TeamColor.Pink, 200),
            ("paint_lime", "Lime", TeamColor.Lime, 240),
            ("paint_teal", "Teal", TeamColor.Teal, 240),
            ("paint_gold", "Gold", TeamColor.Yellow, 400),
            ("paint_steel", "Steel", TeamColor.Grey, 400),
            ("paint_onyx", "Onyx", TeamColor.Black, 600),
            ("paint_ivory", "Ivory", TeamColor.White, 600),
        };

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new[] {
                new ShopSlot(AbilitySlot, "Abilities", "bolt", AbilitySlots),
                new ShopSlot(PerkSlot, "Orders", "military_tech", PerkSlots),
                new ShopSlot(PaintSlot, "Paint", "crossed_swords"),
            };
            var items = new List<ShopItem>();
            foreach (WV_AbilityDefinition ability in WV_Abilities.All) {
                items.Add(new ShopItem(ability.ShopId, AbilitySlot, ability.Title, ability.Description, ability.Icon, ability.Prices) {
                    Tint = ability.Tint, EquippedByDefault = ability.Starter
                });
            }
            foreach (WV_PerkDefinition perk in WV_Perks.All) {
                items.Add(new ShopItem(perk.ShopId, PerkSlot, perk.Title, perk.Description, perk.Icon, perk.Prices) {
                    Tint = perk.Tint
                });
            }
            items.Add(new ShopItem(DefaultPaint, PaintSlot, "Standard", "Your robot's own colour", "", 0) {
                Tint = new Color(0.45f, 0.48f, 0.55f)
            });
            foreach ((string id, string title, TeamColor color, int price) in Paints)
                items.Add(new ShopItem(id, PaintSlot, title, "Paints your robot", "", price) { Tint = TeamConfig.TeamToColor(color) });
            return new ShopCatalog(slots, items);
        }

        /// <summary>The robot colour a paint item applies, or None for the standard paint and other items.</summary>
        public static TeamColor PaintColor(string itemId) {
            foreach ((string id, string _, TeamColor color, int _) in Paints)
                if (id == itemId) return color;
            return TeamColor.None;
        }
    }
}
