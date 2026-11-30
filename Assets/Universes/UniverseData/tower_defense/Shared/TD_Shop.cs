using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>
    /// Tower Defense's shop: tower skins (a coloured ring at the foot of every tower you build, seen by
    /// everyone), two bought abilities with ranks (Overclock, Repair) and two perks (Head Start,
    /// Scrap Dealer). Shared, so client and server read the same catalog. Item ids are saved with the
    /// player: never rename a shipped one.
    /// </summary>
    public static class TD_Shop {
        public const string SkinSlot = "skin", AbilitySlot = "ability", PerkSlot = "perk";

        public const string DefaultSkin = "skin_standard";
        public const string HeadStartItem = "perk_head_start", ScrapItem = "perk_scrap";

        /// <summary>Team cash added at the start of a game per rank of Head Start.</summary>
        public const int HeadStartCashPerRank = 25;
        /// <summary>Extra sell-back rate per rank of Scrap Dealer.</summary>
        public const float ScrapRefundPerRank = 0.04f;

        /// <summary>A tower skin: the item id and the colour of the ring it puts at the tower's foot.</summary>
        public readonly struct Skin {
            public readonly string id;
            public readonly Color color;
            public Skin(string id, Color color) { this.id = id; this.color = color; }
        }

        /// <summary>Index 0 is "no ring" (the standard look). The index travels on the wire (<see cref="TD_TowerSnap.skin"/>): APPEND-ONLY.</summary>
        public static readonly Skin[] Skins = {
            new(DefaultSkin, Color.clear),
            new("skin_arctic", new Color(0.55f, 0.85f, 1f)),
            new("skin_crimson", new Color(0.95f, 0.22f, 0.25f)),
            new("skin_neon", new Color(0.35f, 1f, 0.55f)),
            new("skin_royal", new Color(0.62f, 0.4f, 1f)),
            new("skin_ember", new Color(1f, 0.55f, 0.12f)),
        };

        static readonly int[] SkinPrices = { 0, 150, 150, 300, 300, 500 };
        static readonly string[] SkinTitles = { "Standard", "Arctic", "Crimson", "Neon", "Royal", "Ember" };
        /// <summary>One line per skin on its shop card: what the ring under the builder's towers looks like.</summary>
        static readonly string[] SkinBlurbs = {
            "Plain steel ring under your towers",
            "Ice-blue ring under your towers",
            "Blood-red ring under your towers",
            "Glowing green ring under your towers",
            "Violet ring fit for a commander",
            "Molten orange ring under your towers",
        };

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var items = new System.Collections.Generic.List<ShopItem>();
            for (int i = 0; i < Skins.Length; i++)
                items.Add(new ShopItem(Skins[i].id, SkinSlot, SkinTitles[i], SkinBlurbs[i], "", SkinPrices[i]) {
                    Tint = i == 0 ? new Color(0.8f, 0.8f, 0.85f) : Skins[i].color,
                    EquippedByDefault = i == 0,
                });
            items.Add(new ShopItem(TD_Abilities.OverclockItem, AbilitySlot, "Overclock", "Every tower fires faster for a while", "speed", 250, 400, 600) { Tint = TD_Palette.Ability(TD_Ability.Overclock) });
            items.Add(new ShopItem(TD_Abilities.RepairItem, AbilitySlot, "Repair", "Restores base health", "shield", 250, 400, 600) { Tint = TD_Palette.Ability(TD_Ability.Repair) });
            items.Add(new ShopItem(HeadStartItem, PerkSlot, "Head Start", $"+${HeadStartCashPerRank} team cash per rank at the start", "paid", 200, 350, 500) { Tint = new Color(1f, 0.85f, 0.25f) });
            items.Add(new ShopItem(ScrapItem, PerkSlot, "Scrap Dealer", "Towers you sell pay back more", "refresh", 200, 350, 500) { Tint = new Color(0.6f, 0.9f, 0.6f) });
            return new ShopCatalog(new[] {
                new ShopSlot(SkinSlot, "Skins", "star", 1),
                new ShopSlot(AbilitySlot, "Abilities", "bolt", 2),
                new ShopSlot(PerkSlot, "Perks", "trending_up", 2),
            }, items);
        }

        /// <summary>The skin index of an item id (0 for unknown ids).</summary>
        public static int SkinIndex(string itemId) {
            for (int i = 0; i < Skins.Length; i++)
                if (Skins[i].id == itemId) return i;
            return 0;
        }

        /// <summary>Overclock: seconds it lasts at <paramref name="rank"/> (1..3).</summary>
        public static float OverclockSeconds(int rank) => TD_Abilities.Get(TD_Ability.Overclock).boostSeconds * (1f + 0.35f * Mathf.Max(0, rank - 1));

        /// <summary>Repair: base health restored at <paramref name="rank"/> (1..3).</summary>
        public static int RepairAmount(int rank) => Mathf.RoundToInt(TD_Abilities.Get(TD_Ability.Repair).amount * (1f + 0.5f * Mathf.Max(0, rank - 1)));

        /// <summary>Team cash Head Start adds at the start of a game at <paramref name="rank"/> (0 = not equipped).</summary>
        public static int HeadStartCash(int rank) => Mathf.Max(0, rank) * HeadStartCashPerRank;

        /// <summary>Sell-back rate bonus of Scrap Dealer at <paramref name="rank"/> (0 = not equipped).</summary>
        public static float ScrapRefundBonus(int rank) => Mathf.Max(0, rank) * ScrapRefundPerRank;
    }
}
