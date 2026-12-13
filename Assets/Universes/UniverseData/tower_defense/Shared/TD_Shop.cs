using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>
    /// Tower Defense's shop: tower skins (a coloured ring at the foot of every tower you build, seen by
    /// everyone; Prism cycles through the rainbow), three bought abilities with ranks (Overclock, Repair,
    /// Napalm) and four perks, two worn at a time (Head Start, Scrap Dealer, Long Barrels, Bounty Hunter).
    /// Shared, so client and server read the same catalog. Item ids are saved with the player: never
    /// rename a shipped one.
    /// </summary>
    public static class TD_Shop {
        public const string SkinSlot = "skin", AbilitySlot = "ability", PerkSlot = "perk";

        public const string DefaultSkin = "skin_standard";
        public const string HeadStartItem = "perk_head_start", ScrapItem = "perk_scrap";
        public const string LongBarrelsItem = "perk_long_barrels", BountyItem = "perk_bounty";
        /// <summary>The skin whose ring cycles through every hue (the client animates it; <see cref="Skin.color"/> is its resting colour).</summary>
        public const string PrismSkin = "skin_prism";
        /// <summary>Sparkle glyph on the Prism card: a flat swatch can't show that the ring cycles through every colour.</summary>
        const string PrismIcon = "auto_awesome";

        /// <summary>Team cash added at the start of a game per rank of Head Start.</summary>
        public const int HeadStartCashPerRank = 25;
        /// <summary>Extra sell-back rate per rank of Scrap Dealer.</summary>
        public const float ScrapRefundPerRank = 0.04f;
        /// <summary>Extra range per rank of Long Barrels, on towers the wearer builds.</summary>
        public const float LongBarrelsRangePerRank = 0.04f;
        /// <summary>Extra kill cash per rank of Bounty Hunter, on enemies the wearer's towers destroy.</summary>
        public const float BountyPerRank = 0.1f;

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
            new("skin_midnight", new Color(0.22f, 0.32f, 0.85f)),
            new("skin_toxic", new Color(0.78f, 1f, 0.12f)),
            new("skin_rose", new Color(1f, 0.52f, 0.72f)),
            new(PrismSkin, new Color(1f, 0.4f, 0.4f)),
        };

        static readonly int[] SkinPrices = { 0, 150, 150, 300, 300, 500, 300, 400, 400, 900 };
        static readonly string[] SkinTitles = { "Standard", "Arctic", "Crimson", "Neon", "Royal", "Ember", "Midnight", "Toxic", "Rose", "Prism" };
        /// <summary>One line per skin on its shop card: what the ring under the builder's towers looks like.</summary>
        static readonly string[] SkinBlurbs = {
            "Plain steel ring under your towers",
            "Ice-blue ring under your towers",
            "Blood-red ring under your towers",
            "Glowing green ring under your towers",
            "Violet ring fit for a commander",
            "Molten orange ring under your towers",
            "Deep navy ring under your towers",
            "Acid-green ring under your towers",
            "Soft pink ring under your towers",
            "Rainbow ring that never sits still",
        };

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var items = new System.Collections.Generic.List<ShopItem>();
            for (int i = 0; i < Skins.Length; i++)
                items.Add(new ShopItem(Skins[i].id, SkinSlot, SkinTitles[i], SkinBlurbs[i], Skins[i].id == PrismSkin ? PrismIcon : "", SkinPrices[i]) {
                    Tint = i == 0 ? new Color(0.8f, 0.8f, 0.85f) : Skins[i].color,
                    GlyphTint = Color.white,
                    EquippedByDefault = i == 0,
                });
            items.Add(new ShopItem(TD_Abilities.OverclockItem, AbilitySlot, "Overclock", "Every tower fires faster for a while", "speed", 250, 400, 600) { Tint = TD_Palette.Ability(TD_Ability.Overclock) });
            items.Add(new ShopItem(TD_Abilities.RepairItem, AbilitySlot, "Repair", "Restores base health", "shield", 250, 400, 600) { Tint = TD_Palette.Ability(TD_Ability.Repair) });
            items.Add(new ShopItem(HeadStartItem, PerkSlot, "Head Start", $"+${HeadStartCashPerRank} team cash per rank at the start", "paid", 200, 350, 500) { Tint = new Color(1f, 0.85f, 0.25f) });
            items.Add(new ShopItem(TD_Abilities.NapalmItem, AbilitySlot, "Napalm", "Burns the road by the base", "local_fire_department", 300, 450, 650) { Tint = TD_Palette.Ability(TD_Ability.Napalm) });
            items.Add(new ShopItem(ScrapItem, PerkSlot, "Scrap Dealer", "Towers you sell pay back more", "refresh", 200, 350, 500) { Tint = new Color(0.6f, 0.9f, 0.6f) });
            items.Add(new ShopItem(LongBarrelsItem, PerkSlot, "Long Barrels", $"+{Pct(LongBarrelsRangePerRank)}% range per rank on your towers", "binoculars", 250, 400, 600) { Tint = new Color(0.55f, 0.8f, 1f) });
            items.Add(new ShopItem(BountyItem, PerkSlot, "Bounty Hunter", $"+{Pct(BountyPerRank)}% kill cash per rank, your towers", "crosshair", 250, 400, 600) { Tint = new Color(1f, 0.7f, 0.3f) });
            return new ShopCatalog(new[] {
                new ShopSlot(SkinSlot, "Skins", "star", 1),
                new ShopSlot(AbilitySlot, "Abilities", "bolt", 2),
                new ShopSlot(PerkSlot, "Perks", "trending_up", 2),
            }, items);
        }

        static int Pct(float share) => Mathf.RoundToInt(share * 100f);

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

        /// <summary>Range bonus (a share) of Long Barrels at <paramref name="rank"/> (0 = not equipped).</summary>
        public static float LongBarrelsBonus(int rank) => Mathf.Max(0, rank) * LongBarrelsRangePerRank;

        /// <summary>Kill cash bonus (a share) of Bounty Hunter at <paramref name="rank"/> (0 = not equipped).</summary>
        public static float BountyBonus(int rank) => Mathf.Max(0, rank) * BountyPerRank;

        /// <summary>The ring colour of skin <paramref name="index"/> at <paramref name="time"/> seconds: Prism cycles its hue, the rest hold still.</summary>
        public static Color SkinColor(int index, float time) {
            if (index <= 0 || index >= Skins.Length) return Color.clear;
            if (Skins[index].id != PrismSkin) return Skins[index].color;
            return Color.HSVToRGB(Mathf.Repeat(time * PrismCyclesPerSecond, 1f), 0.75f, 1f);
        }

        /// <summary>Full hue cycles per second of the Prism ring: slow enough to read as a shimmer, not a strobe.</summary>
        const float PrismCyclesPerSecond = 0.25f;
    }
}
