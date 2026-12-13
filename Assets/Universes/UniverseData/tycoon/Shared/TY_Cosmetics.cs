using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>A look for the bricks riding a plot's belt: one colour per upgrade stage (raw, then each upgrader passed).</summary>
    public readonly struct TY_BrickSkin {
        public readonly string id, name;
        /// <summary>Account gold the shop asks for (0 = every player owns it).</summary>
        public readonly int price;
        public readonly Color[] stages;
        /// <summary>Glow strength added to the brick body (HDR emission), 0 = matte.</summary>
        public readonly float emission;

        public TY_BrickSkin(string id, string name, int price, float emission, params Color[] stages) {
            this.id = id; this.name = name; this.price = price; this.emission = emission; this.stages = stages;
        }

        /// <summary>The colour of a brick that has passed <paramref name="stage"/> upgraders.</summary>
        public Color Stage(int stage) => stages[Mathf.Clamp(stage, 0, stages.Length - 1)];
    }

    /// <summary>What a trail is drawn with (the client maps it to a game-feel effect; shared code stays client-free).</summary>
    public enum TY_TrailStyle : byte { Ribbon, Confetti }

    /// <summary>A trail of particles behind a plot owner's feet.</summary>
    public readonly struct TY_Trail {
        public readonly string id, name;
        public readonly int price;
        public readonly TY_TrailStyle style;
        public readonly Color tint;
        public readonly float scale;

        public TY_Trail(string id, string name, int price, TY_TrailStyle style, Color tint, float scale = 1.1f) {
            this.id = id; this.name = name; this.price = price; this.style = style; this.tint = tint; this.scale = scale;
        }
    }

    /// <summary>
    /// The tycoon's cosmetic catalog: brick skins and trails. Index 0 of each list is the free default.
    /// Indices are what the save and the wire carry, so only ever append.
    /// </summary>
    public static class TY_Cosmetics {
        static Color C(int hex) => new((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);

        public static readonly TY_BrickSkin[] BrickSkins = {
            // The classic look comes from the authored stage materials (no override): its stages are left empty.
            new("brick_classic", "Classic", 0, 0f),
            new("brick_candy", "Candy", 60, 0f, C(0xFF9EC7), C(0xFF6FAE), C(0xB28CFF), C(0xFFFFFF)),
            new("brick_ocean", "Ocean", 100, 0f, C(0x6FD3FF), C(0x2E9BFF), C(0x1F5FE0), C(0x9BFFF0)),
            new("brick_ruby", "Ruby", 150, 0.5f, C(0xFF6B6B), C(0xE0243F), C(0xB8002E), C(0xFF9AA8)),
            new("brick_emerald", "Emerald", 150, 0.5f, C(0x7DFFB0), C(0x25D26E), C(0x0E9F4F), C(0xD0FFE4)),
            new("brick_gold", "Gold", 250, 0.8f, C(0xFFE27A), C(0xFFC81E), C(0xFFA600), C(0xFFF6C8)),
            new("brick_neon", "Neon", 350, 1.6f, C(0x35F0FF), C(0xFF3DF2), C(0xB6FF1F), C(0xFFFFFF)),
            new("brick_void", "Void", 500, 1.2f, C(0x6A4DFF), C(0x3B1FA8), C(0x1A0E5A), C(0xC7B8FF)),
            // 2026-12: four more looks. Each still reads as a brick that gets richer at every upgrader.
            new("brick_cocoa", "Cocoa", 80, 0f, C(0xB07A52), C(0x8A5434), C(0x5E3420), C(0xF3DDBE)),
            new("brick_frost", "Frost", 200, 0.4f, C(0xE8F7FF), C(0xA9DDF7), C(0x6FC1EE), C(0xFFFFFF)),
            new("brick_lava", "Lava", 400, 1.4f, C(0x4A2C24), C(0xFF5A1F), C(0xFF8F1F), C(0xFFD23C)),
            new("brick_prism", "Prism", 650, 1f, C(0xFF5C7A), C(0xFFC23D), C(0x3DDC84), C(0x5AA8FF)),
        };

        public static readonly TY_Trail[] Trails = {
            new("trail_none", "None", 0, TY_TrailStyle.Ribbon, Color.clear),
            new("trail_sparks", "Sparks", 80, TY_TrailStyle.Ribbon, C(0xFFD94A)),
            new("trail_bubble", "Bubbles", 100, TY_TrailStyle.Ribbon, C(0x7FDBFF)),
            new("trail_ember", "Embers", 140, TY_TrailStyle.Ribbon, C(0xFF7A1F)),
            new("trail_mint", "Mint", 140, TY_TrailStyle.Ribbon, C(0x5CFFB1)),
            new("trail_rose", "Rose", 200, TY_TrailStyle.Ribbon, C(0xFF6FAE)),
            new("trail_violet", "Violet", 260, TY_TrailStyle.Ribbon, C(0xA070FF), 0.9f),
            new("trail_confetti", "Party", 400, TY_TrailStyle.Confetti, Color.white, 0.5f),
            // 2026-12: hues the list had no answer for yet (white, lime, deep blue, red), so no two swooshes look alike.
            new("trail_snow", "Snow", 160, TY_TrailStyle.Ribbon, C(0xF4F8FF)),
            new("trail_lime", "Lime", 180, TY_TrailStyle.Ribbon, C(0xB6FF1F)),
            new("trail_ocean", "Deep Sea", 240, TY_TrailStyle.Ribbon, C(0x2E6BFF), 1.2f),
            new("trail_crimson", "Crimson", 320, TY_TrailStyle.Ribbon, C(0xE0243F), 1.2f),
        };

        public static int BrickCount => BrickSkins.Length;
        public static int TrailCount => Trails.Length;

        public static TY_BrickSkin Brick(int index) => BrickSkins[Mathf.Clamp(index, 0, BrickSkins.Length - 1)];
        public static TY_Trail Trail(int index) => Trails[Mathf.Clamp(index, 0, Trails.Length - 1)];

        /// <summary>Whether skin <paramref name="index"/> of the brick list overrides the authored materials.</summary>
        public static bool OverridesBricks(int index) => index > 0 && index < BrickSkins.Length;
        public static bool HasTrail(int index) => index > 0 && index < Trails.Length;
    }
}
