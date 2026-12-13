using System.Collections.Generic;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>
    /// Hide and Seek's shop (the shared shop kit, account gold): perks that tilt a round a little, hats on the robot's
    /// head, taunt sounds, trails behind a dash or rush, and titles before a name. Built from the perk and cosmetic
    /// tables, so each price lives in one place. Item ids are saved with the player: never rename a shipped one.
    /// </summary>
    public static class HS_Shop {
        public const string HiderPerkSlot = "perk_hider", SeekerPerkSlot = "perk_seeker", AnyPerkSlot = "perk_any",
            HatSlot = "hat", TauntSlot = "taunt", TrailSlot = "trail", TitleSlot = "title";

        /// <summary>Icon name of a hat's preview picture (Textures/Hats/&lt;id&gt;.png, rendered by HS_HatAuthoring).</summary>
        public static string HatPicture(string hatId) => "hs_" + hatId;

        /// <summary>The dark, faintly warm tile behind a hat's picture, so the model carries the colour.</summary>
        static readonly Color HatTile = new(0.16f, 0.13f, 0.12f);

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new List<ShopSlot> {
                new(HiderPerkSlot, "Hider", "ghost"),
                new(SeekerPerkSlot, "Seeker", "magnifier"),
                new(AnyPerkSlot, "Both", "star"),
                new(HatSlot, "Hats", "top_hat"),
                new(TauntSlot, "Taunts", "megaphone"),
                new(TrailSlot, "Trails", "local_fire_department"),
                new(TitleSlot, "Titles", "crowned_skull"),
            };
            var items = new List<ShopItem>();
            foreach (HS_PerkInfo perk in HS_Perks.All)
                items.Add(new ShopItem(perk.Id, HS_Perks.SlotOf(perk.Side), perk.Name, perk.Short, perk.Icon, perk.Price) { Tint = new Color(1f, 0.7f, 0.25f) });
            // Hats show the model itself (rendered pictures, see HatPicture); the free "No Hat" is worn from the start.
            foreach (HS_HatInfo hat in HS_Cosmetics.Hats) {
                bool none = hat.Id == HS_Cosmetics.NoHat;
                items.Add(new ShopItem(hat.Id, HatSlot, hat.Name, hat.Line, none ? "cancel" : HatPicture(hat.Id), hat.Price) {
                    Tint = HatTile, IconIsPicture = !none, MinLevel = hat.MinLevel, EquippedByDefault = none,
                });
            }
            foreach (HS_TauntInfo taunt in HS_Cosmetics.Taunts)
                items.Add(new ShopItem(taunt.Id, TauntSlot, taunt.Name, taunt.Line, "musical_notes", taunt.Price) {
                    Tint = taunt.Color, MinLevel = taunt.MinLevel, EquippedByDefault = taunt.Id == HS_Cosmetics.ClassicTaunt,
                });
            foreach (HS_TrailInfo trail in HS_Cosmetics.Trails)
                items.Add(new ShopItem(trail.Id, TrailSlot, trail.Name, trail.Line, "", trail.Price) { Tint = trail.Color });
            foreach (HS_TitleInfo title in HS_Cosmetics.Titles)
                items.Add(new ShopItem(title.Id, TitleSlot, title.Name, title.Line, "pentagram", title.Price) { Tint = new Color(0.8f, 0.85f, 1f), MinLevel = title.MinLevel });
            return new ShopCatalog(slots, items);
        }
    }
}
