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
        public const string FinishSlot = "finish";

        /// <summary>The free skin: a new random colour every join, as before the shop existed.</summary>
        public const string RandomSkin = "skin_random";
        /// <summary>The free trail: the best one the player's level has unlocked (<see cref="OB_Retention.Unlocks"/>).</summary>
        public const string LevelTrail = "trail_level";

        public const string BubbleTrail = "trail_bubble";
        public const string LeafTrail = "trail_leaf";
        public const string EmberTrail = "trail_ember";
        public const string NeonTrail = "trail_neon";
        public const string StarTrail = "trail_star";
        public const string FrostTrail = "trail_frost";
        public const string HeartTrail = "trail_heart";
        public const string GoldTrail = "trail_gold";

        /// <summary>The free finish show: the level's fireworks (<see cref="OB_Retention.ConfettiFinishUnlock"/>), nothing before.</summary>
        public const string LevelFinish = "finish_level";
        public const string FireworksFinish = "finish_fireworks";
        public const string HeartFinish = "finish_hearts";
        public const string CloudFinish = "finish_cloud";
        public const string GoldFinish = "finish_gold";
        public const string ThunderFinish = "finish_thunder";

        const string SkinPrefix = "skin_";

        /// <summary>One robot colour skin: its item id, shop name, card line, price and the colour the robot gets.</summary>
        readonly struct Colour {
            public readonly string id, title, line;
            public readonly int price;
            public readonly TeamColor team;
            public readonly Color tint;
            public Colour(string id, string title, string line, int price, TeamColor team, Color tint) {
                this.id = id; this.title = title; this.line = line; this.price = price; this.team = team; this.tint = tint;
            }
        }

        // Cheap colours first; the rarer the colour, the more it costs. Green is left out on purpose: it is the
        // innocent colour in other games and the random pick skips it too. Teal is left out too: its robot paint is
        // the same as Cyan's, so it would sell the same look twice (an owned "skin_teal" is simply no longer worn).
        static readonly Colour[] Colours = {
            new("skin_blue", "Blue", "Clear sky blue.", 120, TeamColor.Blue, new Color(0.25f, 0.5f, 1f)),
            new("skin_red", "Red", "Easy to spot mid-jump.", 120, TeamColor.Red, new Color(0.95f, 0.25f, 0.25f)),
            new("skin_orange", "Orange", "Desert sunset orange.", 120, TeamColor.Orange, new Color(1f, 0.6f, 0.15f)),
            new("skin_yellow", "Yellow", "Bright against the clouds.", 120, TeamColor.Yellow, new Color(1f, 0.85f, 0.2f)),
            new("skin_lime", "Lime", "Glows on the neon tier.", 200, TeamColor.Lime, new Color(0.6f, 0.95f, 0.2f)),
            new("skin_cyan", "Cyan", "Aurora blue from the ice.", 200, TeamColor.Cyan, new Color(0.3f, 0.9f, 1f)),
            new("skin_purple", "Purple", "Deep violet.", 200, TeamColor.Purple, new Color(0.65f, 0.35f, 0.95f)),
            new("skin_pink", "Pink", "Candy floss pink.", 300, TeamColor.Pink, new Color(1f, 0.5f, 0.75f)),
            new("skin_white", "White", "Spotless gloss white.", 300, TeamColor.White, new Color(0.95f, 0.95f, 0.95f)),
            new("skin_grey", "Steel", "Brushed metal plates.", 300, TeamColor.Grey, new Color(0.6f, 0.65f, 0.7f)),
            new("skin_black", "Midnight", "As dark as the neon sky.", 450, TeamColor.Black, new Color(0.15f, 0.15f, 0.2f)),
        };

        /// <summary>Icon name of a colour's preview picture (Textures/Skins/robot_&lt;colour&gt;.png, given to the shop by OB_Authoring).</summary>
        public static string SkinPicture(TeamColor team) => "robot_" + team.ToString().ToLowerInvariant();

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new[] {
                new ShopSlot(SkinSlot, "Skins", "smart_toy"),
                new ShopSlot(TrailSlot, "Trails", "gesture"),
                new ShopSlot(AbilitySlot, "Abilities", "bolt", 4),
                new ShopSlot(FinishSlot, "Finish", "celebration"),
            };
            var items = new System.Collections.Generic.List<ShopItem> {
                new(RandomSkin, SkinSlot, "Surprise", "A new colour every race.", "help", 0) { Tint = OB_Palette.Ink, EquippedByDefault = true },
            };
            // Each colour shows the robot itself in that colour (rendered pictures, see SkinPicture).
            // The picture sits on a dark tile washed with the colour, so the robot itself carries it.
            foreach (Colour c in Colours)
                items.Add(new ShopItem(c.id, SkinSlot, c.title, c.line, SkinPicture(c.team), c.price) {
                    Tint = Color.Lerp(Color.Lerp(OB_Palette.Ink, Color.black, 0.18f), c.tint, 0.22f), IconIsPicture = true
                });

            items.Add(new ShopItem(LevelTrail, TrailSlot, "Level Trail", "Wears the best trail your level unlocked.", "military_tech", 0) { Tint = OB_Palette.Gold, EquippedByDefault = true });
            items.Add(new ShopItem(BubbleTrail, TrailSlot, "Bubbles", "Floating soap bubbles.", "hub", 250) { Tint = new Color(0.6f, 0.9f, 1f) });
            items.Add(new ShopItem(LeafTrail, TrailSlot, "Leaves", "Leaves swirl as you run.", "eco", 250) { Tint = new Color(0.45f, 0.85f, 0.35f) });
            items.Add(new ShopItem(EmberTrail, TrailSlot, "Embers", "Sparks off your heels.", "local_fire_department", 400) { Tint = new Color(1f, 0.45f, 0.15f), MinLevel = 5 });
            items.Add(new ShopItem(NeonTrail, TrailSlot, "Neon", "A bright neon streak.", "bolt", 400) { Tint = new Color(1f, 0.3f, 0.85f), MinLevel = 5 });
            items.Add(new ShopItem(StarTrail, TrailSlot, "Stardust", "Glittering star dust.", "auto_awesome", 600) { Tint = new Color(1f, 0.95f, 0.6f), MinLevel = 10 });
            items.Add(new ShopItem(FrostTrail, TrailSlot, "Frost", "A frosty mist in your wake.", "ac_unit", 300) { Tint = new Color(0.8f, 0.93f, 1f) });
            items.Add(new ShopItem(HeartTrail, TrailSlot, "Hearts", "Leaves a little love behind.", "favorite", 300) { Tint = new Color(1f, 0.4f, 0.6f) });
            items.Add(new ShopItem(GoldTrail, TrailSlot, "Gold Dust", "Real gold, probably.", "monetization_on", 800) { Tint = OB_Palette.Gold, MinLevel = 15 });

            items.Add(new ShopItem(OB_AbilityIds.HeadStart, AbilitySlot, "Head Start", "Every race starts with a shield bubble.", "shield", 150) { Tint = OB_Palette.Gravity });
            items.Add(new ShopItem(OB_AbilityIds.LongBoots, AbilitySlot, "Long Boots", "Cloud Boots last longer.", "directions_run", 200, 400, 700) { Tint = OB_Palette.Lift });
            items.Add(new ShopItem(OB_AbilityIds.CoinMagnet, AbilitySlot, "Coin Magnet", "Pulls in coins from further away.", "paid", 200, 400, 700) { Tint = OB_Palette.Gold });
            items.Add(new ShopItem(OB_AbilityIds.LuckyBlocks, AbilitySlot, "Lucky Blocks", "Power-up blocks may also give a shield.", "help", 250, 500, 800) { Tint = OB_Palette.MushroomCap });
            items.Add(new ShopItem(OB_AbilityIds.LongRush, AbilitySlot, "Long Rush", "Rainbow Rush lasts longer.", "speed", 250, 500, 800) { Tint = new Color(1f, 0.45f, 0.85f) });

            // Finish shows: played over the finish line when you cross it, and seen by everyone racing.
            items.Add(new ShopItem(LevelFinish, FinishSlot, "Level Show", "The fireworks your level unlocked.", "emoji_events", 0) { Tint = OB_Palette.Gold, EquippedByDefault = true });
            items.Add(new ShopItem(FireworksFinish, FinishSlot, "Fireworks", "Rockets burst over the line.", "celebration", 300) { Tint = new Color(1f, 0.55f, 0.25f) });
            items.Add(new ShopItem(HeartFinish, FinishSlot, "Heart Burst", "A shower of pink hearts.", "favorite", 300) { Tint = new Color(1f, 0.4f, 0.6f) });
            items.Add(new ShopItem(CloudFinish, FinishSlot, "Cloud Burst", "Clouds puff up round the line.", "cloud", 450) { Tint = new Color(0.75f, 0.9f, 1f), MinLevel = 5 });
            items.Add(new ShopItem(GoldFinish, FinishSlot, "Gold Shower", "It rains coins.", "monetization_on", 600) { Tint = OB_Palette.Gold, MinLevel = 8 });
            items.Add(new ShopItem(ThunderFinish, FinishSlot, "Thunderclap", "Lightning strikes the line.", "bolt", 800) { Tint = new Color(0.45f, 0.75f, 1f), MinLevel = 12 });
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
