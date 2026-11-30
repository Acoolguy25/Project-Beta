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
        public const string MurdererPerkSlot = "perk_murderer";
        public const string InnocentPerkSlot = "perk_innocent";

        /// <summary>The perk cards' icon plate before the role's colour is washed in (the theme's inset surface).</summary>
        static readonly Color PerkPlate = new Color32(0x1B, 0x1E, 0x28, 0xFF);
        /// <summary>How much of the perk's colour tints its plate (0..1).</summary>
        const float PerkPlateWash = 0.2f;

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new List<ShopSlot> {
                new(MurdererPerkSlot, "Murderer perk", "dagger", 1) { Accent = MM_Text.RoleColor(MM_Role.Murderer) },
                new(InnocentPerkSlot, "Innocent perk", "innocent", 1) { Accent = MM_Text.RoleColor(MM_Role.Innocent) },
                new(KnifeSlot, "Knife", "dagger", 1),
                new(GunSlot, "Gun", "pistol", 1),
                new(SmokeSlot, "Smoke", "visibility_off", 1),
            };
            var items = new List<ShopItem>();
            foreach (MM_Perks.Definition perk in MM_Perks.All) {
                if (perk.perk == MM_Perk.None)
                    continue;
                items.Add(new ShopItem(PerkId(perk.perk), perk.slot == MM_PerkSlot.Murderer ? MurdererPerkSlot : InnocentPerkSlot,
                    perk.title, perk.description, perk.icon, perk.price) {
                    // A perk is an ability, not a colour: a dark plate washed with the role's colour, the icon in it
                    // full strength (a solid red slab per card was the loudest thing on screen).
                    Tint = Color.Lerp(PerkPlate, perk.color, PerkPlateWash),
                    GlyphTint = perk.color,
                });
            }
            for (int i = 0; i < MM_KnifeSkins.All.Length; i++) {
                MM_KnifeSkins.Skin skin = MM_KnifeSkins.All[i];
                items.Add(new ShopItem(KnifeId(i), KnifeSlot, skin.name, "Your knife's look", string.Empty, skin.price) { Tint = skin.tint });
            }
            for (int i = 0; i < MM_GunSkins.All.Length; i++) {
                MM_GunSkins.Skin skin = MM_GunSkins.All[i];
                items.Add(new ShopItem(GunId(i), GunSlot, skin.name, "Your gun's look", string.Empty, skin.price) { Tint = skin.tint });
            }
            for (int i = 0; i < MM_SmokeStyles.All.Length; i++) {
                MM_SmokeStyles.Style style = MM_SmokeStyles.All[i];
                items.Add(new ShopItem(SmokeId(i), SmokeSlot, style.name, "Your smoke bomb's colour", string.Empty, style.price) { Tint = style.color });
            }
            return new ShopCatalog(slots, items);
        }

        // Ids use the skin's list position, so the lists above may only grow at the end.
        public static string PerkId(MM_Perk perk) => "perk." + MM_Perks.Get(perk).title.Replace(' ', '_').ToLowerInvariant();
        public static string KnifeId(int index) => "knife." + MM_KnifeSkins.Get(index).name.ToLowerInvariant();
        public static string GunId(int index) => "gun." + MM_GunSkins.Get(index).name.ToLowerInvariant();
        public static string SmokeId(int index) => "smoke." + MM_SmokeStyles.Get(index).name.Replace(' ', '_').ToLowerInvariant();

        /// <summary>The index in <see cref="MM_KnifeSkins.All"/> of the equipped knife id, or 0.</summary>
        public static byte KnifeIndex(string itemId) => IndexOf(itemId, KnifeId, MM_KnifeSkins.All.Length);
        public static byte GunIndex(string itemId) => IndexOf(itemId, GunId, MM_GunSkins.All.Length);
        public static byte SmokeIndex(string itemId) => IndexOf(itemId, SmokeId, MM_SmokeStyles.All.Length);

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
