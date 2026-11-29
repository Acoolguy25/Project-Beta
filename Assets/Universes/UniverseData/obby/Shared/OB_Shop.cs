using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.obby {
    /// <summary>
    /// Sky Obby's shop: robot colours, trails and four small abilities, paid with account gold. Nothing
    /// here skips a stage, so a veteran and a newcomer still race the same course. Item ids are saved with
    /// the player: never rename a shipped one.
    /// </summary>
    public static class OB_Shop {
        public const string SkinSlot = "skin";
        public const string TrailSlot = "trail";
        public const string AbilitySlot = "ability";

        /// <summary>The free skin: a new random colour every join, as before the shop existed.</summary>
        public const string RandomSkin = "skin_random";
        /// <summary>The free trail: the best one the player's level has unlocked (<see cref="OB_Retention.Unlocks"/>).</summary>
        public const string LevelTrail = "trail_level";

        public const string BubbleTrail = "trail_bubble";
        public const string LeafTrail = "trail_leaf";
        public const string EmberTrail = "trail_ember";
        public const string NeonTrail = "trail_neon";
        public const string StarTrail = "trail_star";

        const string SkinPrefix = "skin_";

        /// <summary>One robot colour skin: its item id, shop name, price and the colour the robot gets.</summary>
        readonly struct Colour {
            public readonly string id, title;
            public readonly int price;
            public readonly TeamColor team;
            public readonly Color tint;
            public Colour(string id, string title, int price, TeamColor team, Color tint) {
                this.id = id; this.title = title; this.price = price; this.team = team; this.tint = tint;
            }
        }

        // Cheap colours first; the rarer the colour, the more it costs. Green is left out on purpose: it is the
        // innocent colour in other games and the random pick skips it too.
        static readonly Colour[] Colours = {
            new("skin_blue", "Blue", 120, TeamColor.Blue, new Color(0.25f, 0.5f, 1f)),
            new("skin_red", "Red", 120, TeamColor.Red, new Color(0.95f, 0.25f, 0.25f)),
            new("skin_orange", "Orange", 120, TeamColor.Orange, new Color(1f, 0.6f, 0.15f)),
            new("skin_yellow", "Yellow", 120, TeamColor.Yellow, new Color(1f, 0.85f, 0.2f)),
            new("skin_lime", "Lime", 200, TeamColor.Lime, new Color(0.6f, 0.95f, 0.2f)),
            new("skin_teal", "Teal", 200, TeamColor.Teal, new Color(0.1f, 0.7f, 0.65f)),
            new("skin_cyan", "Cyan", 200, TeamColor.Cyan, new Color(0.3f, 0.9f, 1f)),
            new("skin_purple", "Purple", 200, TeamColor.Purple, new Color(0.65f, 0.35f, 0.95f)),
            new("skin_pink", "Pink", 300, TeamColor.Pink, new Color(1f, 0.5f, 0.75f)),
            new("skin_white", "White", 300, TeamColor.White, new Color(0.95f, 0.95f, 0.95f)),
            new("skin_grey", "Steel", 300, TeamColor.Grey, new Color(0.6f, 0.65f, 0.7f)),
            new("skin_black", "Midnight", 450, TeamColor.Black, new Color(0.15f, 0.15f, 0.2f)),
        };

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new[] {
                new ShopSlot(SkinSlot, "Skins", "person"),
                new ShopSlot(TrailSlot, "Trails", "favorite"),
                new ShopSlot(AbilitySlot, "Abilities", "bolt", 4),
            };
            var items = new System.Collections.Generic.List<ShopItem> {
                new(RandomSkin, SkinSlot, "Surprise", "A new colour every race.", "help", 0) { Tint = OB_Palette.Paper, EquippedByDefault = true },
            };
            foreach (Colour c in Colours) items.Add(new ShopItem(c.id, SkinSlot, c.title, $"{c.title} paint for your robot.", "person", c.price) { Tint = c.tint });

            items.Add(new ShopItem(LevelTrail, TrailSlot, "Best unlocked", "Your highest level trail.", "military_tech", 0) { Tint = OB_Palette.Gold, EquippedByDefault = true });
            items.Add(new ShopItem(BubbleTrail, TrailSlot, "Bubbles", "Bubbles drift behind you.", "hub", 250) { Tint = new Color(0.6f, 0.9f, 1f) });
            items.Add(new ShopItem(LeafTrail, TrailSlot, "Leaves", "A swirl of leaves on the run.", "nature_people", 250) { Tint = new Color(0.45f, 0.85f, 0.35f) });
            items.Add(new ShopItem(EmberTrail, TrailSlot, "Embers", "Sparks fly off your heels.", "local_fire_department", 400) { Tint = new Color(1f, 0.45f, 0.15f), MinLevel = 5 });
            items.Add(new ShopItem(NeonTrail, TrailSlot, "Neon", "A bright neon streak.", "bolt", 400) { Tint = new Color(1f, 0.3f, 0.85f), MinLevel = 5 });
            items.Add(new ShopItem(StarTrail, TrailSlot, "Stardust", "Glittering stars behind you.", "star", 600) { Tint = new Color(1f, 0.95f, 0.6f), MinLevel = 10 });

            items.Add(new ShopItem(OB_AbilityIds.HeadStart, AbilitySlot, "Head Start", "Start every race with a bubble.", "shield", 150) { Tint = OB_Palette.Gravity });
            items.Add(new ShopItem(OB_AbilityIds.LongBoots, AbilitySlot, "Long Boots", "Cloud Boots last longer.", "directions_run", 200, 400, 700) { Tint = OB_Palette.Cloud });
            items.Add(new ShopItem(OB_AbilityIds.CoinMagnet, AbilitySlot, "Coin Magnet", "Coins come from further away.", "paid", 200, 400, 700) { Tint = OB_Palette.Gold });
            items.Add(new ShopItem(OB_AbilityIds.LuckyBlocks, AbilitySlot, "Lucky Blocks", "? blocks sometimes add a bubble.", "help", 250, 500, 800) { Tint = OB_Palette.MushroomCap });
            return new ShopCatalog(slots, items);
        }

        /// <summary>The robot colour of a skin item, or <see cref="TeamColor.None"/> for the random skin and anything else.</summary>
        public static TeamColor SkinColour(string itemId) {
            if (string.IsNullOrEmpty(itemId) || !itemId.StartsWith(SkinPrefix)) return TeamColor.None;
            foreach (Colour c in Colours)
                if (c.id == itemId) return c.team;
            return TeamColor.None;
        }
    }
}
