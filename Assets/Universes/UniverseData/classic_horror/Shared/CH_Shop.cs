using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// What Mara sells between nights, for the gold an investigator earns delivering, singing and escaping: six pieces of kit (two
    /// can be carried) and the colour of the flashlight's beam. Identical on server and client. Never rename a shipped id: the
    /// save stores them.
    /// </summary>
    public static class CH_Shop {
        public const string PerkSlot = "perk", LanternSlot = "lantern";

        // Declared before the catalog: static fields initialise in order, and the catalog reads these.
        /// <summary>The tile behind every icon: the HUD's dark card, so the shop stays in the night's palette.</summary>
        static readonly Color Tile = new(0.13f, 0.11f, 0.1f);
        /// <summary>A perk's glyph: the HUD's amber.</summary>
        static readonly Color PerkGlyph = new(0.86f, 0.62f, 0.32f);

        public static readonly ShopCatalog Catalog = new(
            new[] {
                new ShopSlot(PerkSlot, "Kit", "knapsack", 2),
                new ShopSlot(LanternSlot, "Torch glass", "flashlight")
            },
            new[] {
                Perk(CH_PerkIds.KeenEye, "Field Glasses", "Anything worth taking catches your eye from further off.", "binoculars", 100),
                Perk(CH_PerkIds.SecondWind, "Second Wind", "You can run longer before your chest gives out.", "lungs", 120),
                Perk(CH_PerkIds.FleetFoot, "Plimsolls", "You run a little faster.", "running_shoe", 180),
                Perk(CH_PerkIds.MuffledHands, "Felt Gloves", "He has to be closer to hear you work, or fumble.", "gloves", 200),
                Perk(CH_PerkIds.QuietSoles, "Crepe Soles", "He has to be closer to hear your steps.", "footsteps", 220),
                Perk(CH_PerkIds.LastBreath, "Holy Water", "From Crane's own font. One more life each night.", "holy_water", 300),

                Beam(CH_LanternSkins.Candle, "Clear Glass", "The plain beam you came with.", 0),
                Beam(CH_LanternSkins.Moon, "Moonlight", "Cold and pale.", 80),
                Beam(CH_LanternSkins.Marsh, "Marsh Light", "The green of things under the water.", 120),
                Beam(CH_LanternSkins.Ember, "Ember", "A dying fire.", 120),
                Beam(CH_LanternSkins.Violet, "Lenten Violet", "The colour the altar wore in Lent.", 160),
                Beam(CH_LanternSkins.Blood, "Sanctuary Lamp", "The red glass that burns beside the altar.", 200),
                Beam(CH_LanternSkins.Gold, "Hymn Gold", "Brass and candle wax.", 250)
            });

        static ShopItem Perk(string id, string title, string description, string icon, int price) =>
            new(id, PerkSlot, title, description, icon, price) { Tint = Tile, GlyphTint = PerkGlyph };

        /// <summary>A beam colour: the torch drawn in the colour it casts, on the dark tile.</summary>
        static ShopItem Beam(string id, string title, string description, int price) {
            Color beam = CH_LanternSkins.BeamOf(id);
            return new ShopItem(id, LanternSlot, title, description, "flashlight", price) { Tint = Tile, GlyphTint = beam.a > 0f ? beam : CH_LanternSkins.ClearGlass };
        }
    }
}
