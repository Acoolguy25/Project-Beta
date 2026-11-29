using System.Collections.Generic;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>
    /// Hide and Seek's shop (the shared shop kit, account gold): perks that tilt a round a little, trails behind a
    /// dash or rush, and titles before a name. Built from the perk and cosmetic tables, so each price lives in one place.
    /// </summary>
    public static class HS_Shop {
        public const string HiderPerkSlot = "perk_hider", SeekerPerkSlot = "perk_seeker", AnyPerkSlot = "perk_any",
            TrailSlot = "trail", TitleSlot = "title";

        public static readonly ShopCatalog Catalog = Build();

        static ShopCatalog Build() {
            var slots = new List<ShopSlot> {
                new(HiderPerkSlot, "Hider", "ghost"),
                new(SeekerPerkSlot, "Seeker", "magnifier"),
                new(AnyPerkSlot, "Both", "star"),
                new(TrailSlot, "Trail", "local_fire_department"),
                new(TitleSlot, "Title", "crowned_skull"),
            };
            var items = new List<ShopItem>();
            foreach (HS_PerkInfo perk in HS_Perks.All)
                items.Add(new ShopItem(perk.Id, HS_Perks.SlotOf(perk.Side), perk.Name, perk.Short, perk.Icon, perk.Price) { Tint = new Color(1f, 0.7f, 0.25f) });
            foreach (HS_TrailInfo trail in HS_Cosmetics.Trails)
                items.Add(new ShopItem(trail.Id, TrailSlot, trail.Name, "Trail behind Dash and Rush", "", trail.Price) { Tint = trail.Color });
            foreach (HS_TitleInfo title in HS_Cosmetics.Titles)
                items.Add(new ShopItem(title.Id, TitleSlot, title.Name, "Shown before your name", "pentagram", title.Price) { Tint = new Color(0.8f, 0.85f, 1f) });
            return new ShopCatalog(slots, items);
        }
    }
}
