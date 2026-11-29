using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// What Mara sells between nights, for the gold an investigator earns delivering, singing and escaping: six perks (two
    /// can be carried) and the colour of the flashlight's beam. Identical on server and client. Never rename a shipped id: the
    /// save stores them.
    /// </summary>
    public static class CH_Shop {
        public const string PerkSlot = "perk", LanternSlot = "lantern";

        public static readonly ShopCatalog Catalog = new(
            new[] {
                new ShopSlot(PerkSlot, "Perks", "ghost", 2),
                new ShopSlot(LanternSlot, "Beam", "candle")
            },
            new[] {
                new ShopItem(CH_PerkIds.KeenEye, PerkSlot, "Keen Eye", "Things worth taking glow from further away.", "eye", 100),
                new ShopItem(CH_PerkIds.SecondWind, PerkSlot, "Second Wind", "A longer sprint before you tire.", "bolt", 120),
                new ShopItem(CH_PerkIds.FleetFoot, PerkSlot, "Fleet Foot", "You run a little faster.", "run", 180),
                new ShopItem(CH_PerkIds.MuffledHands, PerkSlot, "Muffled Hands", "He hears your work and mistakes from less far.", "shield", 200),
                new ShopItem(CH_PerkIds.QuietSoles, PerkSlot, "Quiet Soles", "He hears your steps from less far.", "ghost", 220),
                new ShopItem(CH_PerkIds.LastBreath, PerkSlot, "Last Breath", "One more life each night.", "skull", 300),

                Beam(CH_LanternSkins.Candle, "Candle", "The warm light you came with.", 0),
                Beam(CH_LanternSkins.Moon, "Moonlight", "Cold and pale.", 80),
                Beam(CH_LanternSkins.Marsh, "Marsh Light", "The green of things under the water.", 120),
                Beam(CH_LanternSkins.Ember, "Ember", "A dying fire.", 120),
                Beam(CH_LanternSkins.Violet, "Vigil", "Lit for the dead.", 160),
                Beam(CH_LanternSkins.Blood, "Blood Moon", "Red as the chapel doors.", 200),
                Beam(CH_LanternSkins.Gold, "Hymn Gold", "Brass and candle wax.", 250)
            });

        static ShopItem Beam(string id, string title, string description, int price) {
            Color tint = CH_LanternSkins.BeamOf(id);
            return new ShopItem(id, LanternSlot, title, description, string.Empty, price) { Tint = tint.a > 0f ? tint : new Color(1f, 0.82f, 0.5f) };
        }
    }
}
