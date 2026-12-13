using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// What Mara sells between nights, for the gold an investigator earns delivering, singing and escaping: six pieces of kit (two
    /// can be carried), a keepsake (one, kept in a pocket) and the colour of the flashlight's beam. Two things cannot be bought:
    /// Crane's Lamp and Lily's Ribbon are earned by finishing a story book (<see cref="CH_StoryBooks"/>). Identical on server and
    /// client. Never rename a shipped id: the save stores them.
    /// </summary>
    public static class CH_Shop {
        public const string PerkSlot = "perk", KeepsakeSlot = "keepsake", LanternSlot = "lantern";

        // Declared before the catalog: static fields initialise in order, and the catalog reads these.
        /// <summary>The tile behind every icon: the HUD's dark card, so the shop stays in the night's palette.</summary>
        static readonly Color Tile = new(0.13f, 0.11f, 0.1f);
        /// <summary>A perk's glyph: the HUD's amber.</summary>
        static readonly Color PerkGlyph = new(0.86f, 0.62f, 0.32f);
        /// <summary>A keepsake's glyph: tarnished silver, so the pocket reads apart from the kit.</summary>
        static readonly Color KeepsakeGlyph = new(0.78f, 0.8f, 0.84f);
        /// <summary>The earned ribbon is Lily's own red.</summary>
        static readonly Color RibbonGlyph = new(0.86f, 0.3f, 0.32f);

        public static readonly ShopCatalog Catalog = new(
            new[] {
                new ShopSlot(PerkSlot, "Kit", "knapsack", 2),
                new ShopSlot(KeepsakeSlot, "Keepsake", "saint_medal"),
                new ShopSlot(LanternSlot, "Torch glass", "flashlight")
            },
            new[] {
                Perk(CH_PerkIds.KeenEye, "Field Glasses", "Things worth taking catch your eye sooner.", "binoculars", 100),
                Perk(CH_PerkIds.SecondWind, "Second Wind", "You can run longer before your chest gives out.", "lungs", 120),
                Perk(CH_PerkIds.FleetFoot, "Plimsolls", "You run a little faster.", "running_shoe", 180),
                Perk(CH_PerkIds.MuffledHands, "Felt Gloves", "Your work and your fumbles carry less far.", "gloves", 200),
                Perk(CH_PerkIds.QuietSoles, "Crepe Soles", "He has to be closer to hear your steps.", "footsteps", 220),
                Perk(CH_PerkIds.LastBreath, "Holy Water", "From Crane's own font. One more life each night.", "holy_water", 300),

                Keepsake(CH_PerkIds.SaintMedal, "St Christopher", "Patron of travellers. Safe longer after a catch.", "saint_medal", 150),
                Keepsake(CH_PerkIds.Flask, "Mara's Flask", "Your breath comes back sooner after a run.", "water_flask", 170),
                Keepsake(CH_PerkIds.Rosary, "Agnes's Rosary", "Up close he flinches from it, twice more a night.", "prayer_beads", 240),
                new ShopItem(CH_PerkIds.LilysRibbon, KeepsakeSlot, "Lily's Ribbon", "Dragged from hiding, you get a longer start.", "bow_ribbon", 0) {
                    Tint = Tile, GlyphTint = RibbonGlyph, EarnedBy = $"All {CH_StoryBooks.Lily.Count} drawings"
                },

                Beam(CH_LanternSkins.Candle, "Clear Glass", "The plain beam you came with.", 0),
                Beam(CH_LanternSkins.Moon, "Moonlight", "Cold and pale.", 80),
                Beam(CH_LanternSkins.Marsh, "Marsh Light", "The green of things under the water.", 120),
                Beam(CH_LanternSkins.Ember, "Ember", "A dying fire.", 120),
                Beam(CH_LanternSkins.Violet, "Lenten Violet", "The colour the altar wore in Lent.", 160),
                Beam(CH_LanternSkins.Blood, "Sanctuary Lamp", "The red glass that burns beside the altar.", 200),
                Beam(CH_LanternSkins.Gold, "Hymn Gold", "Brass and candle wax.", 250),
                EarnedBeam(CH_LanternSkins.Crane, "Crane's Lamp", "The lamp he wrote his sermons by.", $"All {CH_StoryBooks.Sermon.Count} pages")
            });

        /// <summary>
        /// The earned items and the book that earns each: the server gives them when a book is finished (and to anyone who had
        /// already finished it before they existed).
        /// </summary>
        public static readonly (CH_StoryBook book, string itemId)[] BookRewards = {
            (CH_StoryBooks.Sermon, CH_LanternSkins.Crane),
            (CH_StoryBooks.Lily, CH_PerkIds.LilysRibbon)
        };

        static ShopItem Perk(string id, string title, string description, string icon, int price) =>
            new(id, PerkSlot, title, description, icon, price) { Tint = Tile, GlyphTint = PerkGlyph };

        static ShopItem Keepsake(string id, string title, string description, string icon, int price) =>
            new(id, KeepsakeSlot, title, description, icon, price) { Tint = Tile, GlyphTint = KeepsakeGlyph };

        static ShopItem EarnedBeam(string id, string title, string description, string earnedBy) {
            ShopItem beam = Beam(id, title, description, 0);
            beam.EarnedBy = earnedBy;
            return beam;
        }

        /// <summary>A beam colour: the torch drawn in the colour it casts, on the dark tile.</summary>
        static ShopItem Beam(string id, string title, string description, int price) {
            Color beam = CH_LanternSkins.BeamOf(id);
            return new ShopItem(id, LanternSlot, title, description, "flashlight", price) { Tint = Tile, GlyphTint = beam.a > 0f ? beam : CH_LanternSkins.ClearGlass };
        }
    }
}
