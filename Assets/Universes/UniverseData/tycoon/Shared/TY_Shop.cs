using System.Collections.Generic;
using System.Linq;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>
    /// The tycoon's shop catalog (for the shared shop kit): brick skins, trails and abilities, paid with account gold.
    /// The cosmetics and ability numbers live in <see cref="TY_Cosmetics"/> and <see cref="TY_Abilities"/>; this only
    /// presents them as shop items. Item ids are what the save stores, so only ever append or rename with care.
    /// </summary>
    public static class TY_Shop {
        public const string BrickSlot = "brick", TrailSlot = "trail", AbilitySlot = "ability";
        const string AbilityPrefix = "ability_";

        /// <summary>Level each ability opens at on the tycoon's account level track (the shop locks it until then).</summary>
        static readonly int[] AbilityLevels = { 2, 6, 4, 8 };

        public static readonly ShopCatalog Catalog = Build();

        public static string AbilityItem(TY_AbilityId id) => AbilityPrefix + id.ToString().ToLowerInvariant();

        static ShopCatalog Build() {
            var items = new List<ShopItem>();
            foreach (TY_BrickSkin skin in TY_Cosmetics.BrickSkins)
                items.Add(new ShopItem(skin.id, BrickSlot, skin.name, "Brick look", "", skin.price) { Tint = SwatchOf(skin), EquippedByDefault = skin.price == 0 });
            foreach (TY_Trail trail in TY_Cosmetics.Trails)
                items.Add(new ShopItem(trail.id, TrailSlot, trail.name, "Footsteps", "", trail.price) { Tint = trail.tint.a > 0f ? trail.tint : new Color(0.55f, 0.58f, 0.66f), EquippedByDefault = trail.price == 0 });
            foreach (TY_Ability ability in TY_Abilities.All)
                items.Add(new ShopItem(AbilityItem(ability.id), AbilitySlot, ability.name, Describe(ability), ability.icon, ability.costs) { MinLevel = AbilityLevels[(int)ability.id] });
            return new ShopCatalog(new[] {
                new ShopSlot(BrickSlot, "Bricks", "star"),
                new ShopSlot(TrailSlot, "Trails", "directions_run"),
                new ShopSlot(AbilitySlot, "Skills", "bolt", TY_Abilities.All.Length),
            }, items);
        }

        static Color SwatchOf(TY_BrickSkin skin) => skin.stages.Length > 1 ? skin.stages[1] : new Color(0.85f, 0.45f, 0.3f);

        static string Describe(TY_Ability ability) => ability.id switch {
            TY_AbilityId.Dash => "Q: speed burst",
            TY_AbilityId.Overdrive => "E: bonus income",
            TY_AbilityId.Magnet => "Gold coins come to you",
            _ => "Gold coins come sooner",
        };

        /// <summary>The cosmetic index (into <see cref="TY_Cosmetics"/>) of the item a slot wears, 0 when it wears none.</summary>
        public static int BrickIndex(IReadOnlyList<string> worn) => IndexOf(worn, TY_Cosmetics.BrickSkins.Select(s => s.id));
        public static int TrailIndex(IReadOnlyList<string> worn) => IndexOf(worn, TY_Cosmetics.Trails.Select(t => t.id));

        static int IndexOf(IReadOnlyList<string> worn, IEnumerable<string> ids) {
            int i = 0;
            foreach (string id in ids) {
                for (int w = 0; w < worn.Count; w++) if (worn[w] == id) return i;
                i++;
            }
            return 0;
        }
    }
}
