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
        static readonly int[] AbilityLevels = { 2, 6, 4, 8, 5, 10 };

        public static readonly ShopCatalog Catalog = Build();

        public static string AbilityItem(TY_AbilityId id) => AbilityPrefix + id.ToString().ToLowerInvariant();

        static ShopCatalog Build() {
            var items = new List<ShopItem>();
            foreach (TY_BrickSkin skin in TY_Cosmetics.BrickSkins)
                // The tab already says these are brick looks: the card shows the brick itself (TY_ShopAuthoring renders it), no caption.
                items.Add(new ShopItem(skin.id, BrickSlot, skin.name, "", PictureOf(skin), skin.price) {
                    Tint = PictureBackdrop, IconIsPicture = true, EquippedByDefault = skin.price == 0,
                });
            foreach (TY_Trail trail in TY_Cosmetics.Trails)
                // Each trail shows its own swoosh picture and "None" a quiet "no" sign (TY_TrailPictures draws them all).
                items.Add(new ShopItem(trail.id, TrailSlot, trail.name, "", PictureOf(trail), trail.price) {
                    Tint = PictureBackdrop, IconIsPicture = true, EquippedByDefault = trail.price == 0,
                });
            foreach (TY_Ability ability in TY_Abilities.All)
                items.Add(new ShopItem(AbilityItem(ability.id), AbilitySlot, ability.name, Describe(ability), ability.icon, ability.costs) { Tint = SkillBackdrop, AlwaysActive = true, MinLevel = AbilityLevels[(int)ability.id] });
            return new ShopCatalog(new[] {
                new ShopSlot(BrickSlot, "Bricks", "star"),
                new ShopSlot(TrailSlot, "Trails", "directions_run"),
                new ShopSlot(AbilitySlot, "Skills", "bolt", TY_Abilities.All.Length),
            }, items);
        }

        /// <summary>The swatch behind a brick picture: a dark tile, so every brick colour (white candy, deep void) stands out.</summary>
        static readonly Color PictureBackdrop = new(0.13f, 0.15f, 0.2f);

        /// <summary>The swatch behind a skill's glyph: a deep blue tile (white glyph), not the kit's default white square.</summary>
        static readonly Color SkillBackdrop = new(0.2f, 0.29f, 0.52f);

        /// <summary>Icon name of a brick skin's picture (UI/Pictures/Skins/&lt;name&gt;.png, drawn by TY_ShopAuthoring).</summary>
        public static string PictureOf(in TY_BrickSkin skin) => "picture_" + skin.id;

        /// <summary>Icon name of a trail's picture (drawn by TY_TrailPictures, beside the brick pictures).</summary>
        public static string PictureOf(in TY_Trail trail) => "picture_" + trail.id;

        static string Describe(TY_Ability ability) => ability.id switch {
            TY_AbilityId.Dash => "Q: speed burst",
            TY_AbilityId.Overdrive => "E: bonus income",
            TY_AbilityId.Magnet => "Gold coins come to you",
            TY_AbilityId.Radar => "Gold coins come sooner",
            TY_AbilityId.LuckyCharm => "More lucky bricks",
            TY_AbilityId.GoldenTouch => "Gold coins pay more",
            _ => "",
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
