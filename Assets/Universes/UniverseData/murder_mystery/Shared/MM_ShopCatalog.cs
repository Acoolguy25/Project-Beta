using System.Collections.Generic;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// Everything Murder Mystery sells, for the shared shop kit (<see cref="ShopCatalog"/>): knife skins, gun
    /// skins and smoke colours (cosmetics everyone sees), and the perks (abilities, one per role slot). Prices are
    /// account gold. Item ids are saved with each player: never rename a shipped one. The lists in
    /// <see cref="MM_KnifeSkins"/>, <see cref="MM_GunSkins"/>, <see cref="MM_SmokeStyles"/> and
    /// <see cref="MM_Perks"/> are the single source; this only turns them into shop items.
    /// </summary>
    public static class MM_ShopCatalog {
        public const string KnifeSlot = "knife";
        public const string GunSlot = "gun";
        public const string SmokeSlot = "smoke";
        public const string KillEffectSlot = "kill_effect";
        public const string MurdererPerkSlot = "perk_murderer";
        public const string InnocentPerkSlot = "perk_innocent";

        /// <summary>The perk cards' icon plate before the role's colour is washed in (the theme's inset surface).</summary>
        static readonly Color PerkPlate = new Color32(0x1B, 0x1E, 0x28, 0xFF);
        /// <summary>How much of the perk's colour tints its plate (0..1).</summary>
        const float PerkPlateWash = 0.2f;
        /// <summary>The same for skins and effects: a touch more, since their colour is the point.</summary>
        const float CosmeticPlateWash = 0.28f;
        /// <summary>Lowest HSV brightness of a cosmetic's glyph on its plate.</summary>
        const float MinGlyphValue = 0.6f;

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new List<ShopSlot> {
                new(MurdererPerkSlot, "Murderer perk", "assassin", 1) { Accent = MM_Text.RoleColor(MM_Role.Murderer) },
                new(InnocentPerkSlot, "Innocent perk", "innocent", 1) { Accent = MM_Text.RoleColor(MM_Role.Innocent) },
                new(KnifeSlot, "Knife", "dagger", 1),
                new(GunSlot, "Gun", "pistol", 1),
                new(SmokeSlot, "Smoke", "cloud", 1),
                new(KillEffectSlot, "Kill effect", "skull", 1),
            };
            var items = new List<ShopItem>();
            // The shop lists a tab in catalog order: perks go cheapest first (MM_Perks.All is in enum order, which only grows at the end).
            var perks = new List<MM_Perks.Definition>(MM_Perks.All);
            perks.RemoveAll(perk => perk.perk == MM_Perk.None);
            perks.Sort((a, b) => a.price != b.price ? a.price.CompareTo(b.price) : a.perk.CompareTo(b.perk));
            foreach (MM_Perks.Definition perk in perks) {
                items.Add(new ShopItem(PerkId(perk.perk), perk.slot == MM_PerkSlot.Murderer ? MurdererPerkSlot : InnocentPerkSlot,
                    perk.title, perk.description, perk.icon, perk.price) {
                    // A perk is an ability, not a colour: a dark plate washed with the role's colour, the icon in it
                    // full strength (a solid red slab per card was the loudest thing on screen).
                    Tint = Color.Lerp(PerkPlate, perk.color, PerkPlateWash),
                    GlyphTint = perk.color,
                });
            }
            // Skins and effects show their weapon's glyph in their colour on a dark plate, like the perks, so a card
            // reads as "a red knife" rather than a bare colour swatch; the line under the name says how it glows.
            for (int i = 0; i < MM_KnifeSkins.All.Length; i++) {
                MM_KnifeSkins.Skin skin = MM_KnifeSkins.All[i];
                items.Add(Cosmetic(KnifeId(i), KnifeSlot, skin.name, GlowLine(skin.glow, "Plain blade"), "dagger", skin.price, skin.tint));
            }
            for (int i = 0; i < MM_GunSkins.All.Length; i++) {
                MM_GunSkins.Skin skin = MM_GunSkins.All[i];
                items.Add(Cosmetic(GunId(i), GunSlot, skin.name, GlowLine(skin.glow, "Plain finish"), "pistol", skin.price, skin.tint));
            }
            for (int i = 0; i < MM_SmokeStyles.All.Length; i++) {
                MM_SmokeStyles.Style style = MM_SmokeStyles.All[i];
                items.Add(Cosmetic(SmokeId(i), SmokeSlot, style.name, style.description, "cloud", style.price, style.color));
            }
            for (int i = 0; i < MM_KillEffects.All.Length; i++) {
                MM_KillEffects.Effect effect = MM_KillEffects.All[i];
                items.Add(Cosmetic(KillEffectId(i), KillEffectSlot, effect.name, effect.description, effect.icon, effect.price, effect.color));
            }
            return new ShopCatalog(slots, items);
        }

        /// <summary>A cosmetic's card: <paramref name="icon"/> in <paramref name="color"/> on a plate washed with it.</summary>
        static ShopItem Cosmetic(string id, string slot, string title, string description, string icon, int price, Color color) =>
            new(id, slot, title, description, icon, price) {
                Tint = Color.Lerp(PerkPlate, color, CosmeticPlateWash),
                GlyphTint = Readable(color),
            };

        /// <summary>The card line for a skin that glows this much (<see cref="MM_KnifeSkins.Skin.glow"/>).</summary>
        static string GlowLine(float glow, string plain) => glow switch {
            <= 0f => plain,
            < 0.5f => "Faint glow",
            < 1.2f => "Glows",
            < 1.7f => "Bright glow",
            _ => "Blazing glow",
        };

        /// <summary>A glyph colour that stays visible on the dark plate: a very dark skin (Eclipse) is lifted, hue kept.</summary>
        static Color Readable(Color color) {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            return v >= MinGlyphValue ? color : Color.HSVToRGB(h, s, MinGlyphValue);
        }

        // Ids use the skin's list position, so the lists above may only grow at the end.
        public static string PerkId(MM_Perk perk) => "perk." + MM_Perks.Get(perk).title.Replace(' ', '_').ToLowerInvariant();
        public static string KnifeId(int index) => "knife." + MM_KnifeSkins.Get(index).name.ToLowerInvariant();
        public static string GunId(int index) => "gun." + MM_GunSkins.Get(index).name.ToLowerInvariant();
        public static string KillEffectId(int index) => "kill." + MM_KillEffects.Get(index).name.ToLowerInvariant();
        public static string SmokeId(int index) => "smoke." + MM_SmokeStyles.Get(index).name.Replace(' ', '_').ToLowerInvariant();

        /// <summary>The index in <see cref="MM_KnifeSkins.All"/> of the equipped knife id, or 0.</summary>
        public static byte KnifeIndex(string itemId) => IndexOf(itemId, KnifeId, MM_KnifeSkins.All.Length);
        public static byte GunIndex(string itemId) => IndexOf(itemId, GunId, MM_GunSkins.All.Length);
        public static byte SmokeIndex(string itemId) => IndexOf(itemId, SmokeId, MM_SmokeStyles.All.Length);
        public static byte KillEffectIndex(string itemId) => IndexOf(itemId, KillEffectId, MM_KillEffects.All.Length);

        /// <summary>The perk an equipped item id stands for, or None.</summary>
        public static MM_Perk PerkOf(string itemId) {
            if (string.IsNullOrEmpty(itemId))
                return MM_Perk.None;
            foreach (MM_Perks.Definition perk in MM_Perks.All)
                if (perk.perk != MM_Perk.None && PerkId(perk.perk) == itemId)
                    return perk.perk;
            return MM_Perk.None;
        }

        static byte IndexOf(string itemId, System.Func<int, string> idOf, int count) {
            if (string.IsNullOrEmpty(itemId))
                return 0;
            for (int i = 0; i < count; i++)
                if (idOf(i) == itemId)
                    return (byte)i;
            return 0;
        }
    }
}
