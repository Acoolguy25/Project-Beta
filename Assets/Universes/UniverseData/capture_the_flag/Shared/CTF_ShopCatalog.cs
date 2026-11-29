using System;
using System.Collections.Generic;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag {
    /// <summary>The colour a player's shots draw for everyone. Saved by id and sent over the wire: only ever append.</summary>
    public enum CTF_TracerSkin : byte { Default, Gold, Cyan, Crimson, Lime, Violet, Ghost }

    /// <summary>The look of the flag a player carries. Saved by id and sent over the wire: only ever append.</summary>
    public enum CTF_TrailSkin : byte { Default, Blaze, Frost, Toxic, Royal, Rose }

    /// <summary>What a shop item gives.</summary>
    public enum CTF_ShopKind : byte { Weapon, Perk, Tracer, Trail }

    /// <summary>One thing Flag Wars sells for gold: a gun, a perk or a cosmetic.</summary>
    public sealed class CTF_ShopItem {
        /// <summary>Stable id the player's purchase is saved under; never rename a shipped one.</summary>
        public readonly string id;
        public readonly CTF_ShopKind kind;
        public readonly string title;
        public readonly string description;
        /// <summary>Theme icon name.</summary>
        public readonly string icon;
        /// <summary>Gold price (the account's gold, which the top bar shows).</summary>
        public readonly int price;
        /// <summary>Flag Wars level needed before it can be bought (1 = from the start).</summary>
        public readonly int minLevel;
        /// <summary>Colour for cosmetics (the swatch in the shop); white for guns and perks.</summary>
        public readonly Color tint;
        /// <summary>The enum value inside its kind (<see cref="CTF_Weapon"/>, <see cref="CTF_Perk"/>, <see cref="CTF_TracerSkin"/> or <see cref="CTF_TrailSkin"/>).</summary>
        public readonly int value;

        public CTF_ShopItem(string id, CTF_ShopKind kind, int value, string title, string description, string icon, int price, int minLevel = 1, Color? tint = null) {
            this.id = id;
            this.kind = kind;
            this.value = value;
            this.title = title;
            this.description = description;
            this.icon = icon;
            this.price = price;
            this.minLevel = minLevel;
            this.tint = tint ?? Color.white;
        }
    }

    /// <summary>
    /// Everything Flag Wars sells. Guns and perks here have no level unlock of their own: the shop id is
    /// the unlock id the loadout checks (<see cref="CTF_Loadouts"/>). The level-track guns, perks and the
    /// two level cosmetics stay free unlocks and are not for sale. Prices assume about 25 to 60 gold a
    /// match plus 20 per flag captured and the daily challenges.
    /// </summary>
    public static class CTF_ShopCatalog {
        public const string AssaultRifle = "weapon_assault_rifle";
        public const string MachinePistol = "weapon_machine_pistol";
        public const string QuickHands = "perk_quick_hands";
        public const string IronSkin = "perk_iron_skin";
        public const string LongShot = "perk_long_shot";

        public static readonly CTF_ShopItem[] Items = {
            // ---- guns
            new(AssaultRifle, CTF_ShopKind.Weapon, (int)CTF_Weapon.AssaultRifle, "Assault Rifle", "Steady stream of fire", "bolt", 320, 4),
            new(MachinePistol, CTF_ShopKind.Weapon, (int)CTF_Weapon.MachinePistol, "Machine Pistol", "Fast and close", "sprint", 220, 2),
            // ---- perks
            new(QuickHands, CTF_ShopKind.Perk, (int)CTF_Perk.QuickHands, "Quick Hands", "Faster reload", "bolt", 150, 2),
            new(IronSkin, CTF_ShopKind.Perk, (int)CTF_Perk.IronSkin, "Iron Skin", "More health", "shield", 200, 3),
            new(LongShot, CTF_ShopKind.Perk, (int)CTF_Perk.LongShot, "Long Shot", "Longer range", "my_location", 180, 3),
            // ---- shot colours
            new("tracer_cyan", CTF_ShopKind.Tracer, (int)CTF_TracerSkin.Cyan, "Cyan Shots", "Cool blue tracers", "visibility", 90, 1, new Color(0.3f, 0.9f, 1f)),
            new("tracer_crimson", CTF_ShopKind.Tracer, (int)CTF_TracerSkin.Crimson, "Crimson Shots", "Blood red tracers", "favorite", 90, 1, new Color(1f, 0.2f, 0.25f)),
            new("tracer_lime", CTF_ShopKind.Tracer, (int)CTF_TracerSkin.Lime, "Lime Shots", "Toxic green tracers", "local_fire_department", 120, 5, new Color(0.6f, 1f, 0.2f)),
            new("tracer_violet", CTF_ShopKind.Tracer, (int)CTF_TracerSkin.Violet, "Violet Shots", "Deep purple tracers", "star", 160, 8, new Color(0.7f, 0.35f, 1f)),
            new("tracer_ghost", CTF_ShopKind.Tracer, (int)CTF_TracerSkin.Ghost, "Ghost Shots", "Thin white streaks", "crosshair", 260, 12, new Color(0.92f, 0.96f, 1f)),
            // ---- flag trails
            new("trail_blaze", CTF_ShopKind.Trail, (int)CTF_TrailSkin.Blaze, "Blaze Flag", "Fiery flag trail", "speed", 120, 2, new Color(1f, 0.5f, 0.1f)),
            new("trail_frost", CTF_ShopKind.Trail, (int)CTF_TrailSkin.Frost, "Frost Flag", "Icy flag trail", "flag", 140, 4, new Color(0.55f, 0.9f, 1f)),
            new("trail_toxic", CTF_ShopKind.Trail, (int)CTF_TrailSkin.Toxic, "Toxic Flag", "Acid green trail", "flag", 160, 6, new Color(0.45f, 1f, 0.25f)),
            new("trail_royal", CTF_ShopKind.Trail, (int)CTF_TrailSkin.Royal, "Royal Flag", "Purple and gold", "military_tech", 240, 10, new Color(0.75f, 0.4f, 1f)),
            new("trail_rose", CTF_ShopKind.Trail, (int)CTF_TrailSkin.Rose, "Rose Flag", "Pink petals trail", "favorite", 200, 7, new Color(1f, 0.5f, 0.75f)),
        };

        public const string SlotGun = "gun", SlotPerk = "perk", SlotTracer = "tracer", SlotTrail = "trail";
        public const string DefaultTracer = "tracer_default", DefaultTrail = "trail_default";

        /// <summary>The shared shop's view of <see cref="Items"/>: one slot per kind; the cosmetic slots start with a free default.</summary>
        public static readonly ShopCatalog Catalog = BuildCatalog();

        static ShopCatalog BuildCatalog() {
            var slots = new[] {
                new ShopSlot(SlotGun, "Guns", "my_location"),
                new ShopSlot(SlotPerk, "Perks", "bolt"),
                new ShopSlot(SlotTracer, "Shots", "crosshair"),
                new ShopSlot(SlotTrail, "Flags", "flag"),
            };
            var items = new List<ShopItem> {
                new(DefaultTracer, SlotTracer, "Standard Shots", "Each gun's own colour", "", 0) { Tint = new Color(1f, 0.88f, 0.5f), EquippedByDefault = true },
                new(DefaultTrail, SlotTrail, "Standard Flag", "Your team's colour", "", 0) { Tint = new Color(0.8f, 0.85f, 0.95f), EquippedByDefault = true },
            };
            foreach (var item in Items) {
                string slot = item.kind switch {
                    CTF_ShopKind.Weapon => SlotGun, CTF_ShopKind.Perk => SlotPerk, CTF_ShopKind.Tracer => SlotTracer, _ => SlotTrail
                };
                bool swatch = item.kind == CTF_ShopKind.Tracer || item.kind == CTF_ShopKind.Trail;
                items.Add(new ShopItem(item.id, slot, item.title, item.description, swatch ? "" : item.icon, item.price) {
                    Tint = item.tint, MinLevel = item.minLevel > 1 ? item.minLevel : 0
                });
            }
            return new ShopCatalog(slots, items);
        }

        /// <summary>The tracer skin worn when the shop slot holds <paramref name="itemId"/> (null or the default = none).</summary>
        public static CTF_TracerSkin TracerOf(string itemId) {
            var item = Find(itemId);
            return item != null && item.kind == CTF_ShopKind.Tracer ? (CTF_TracerSkin)item.value : CTF_TracerSkin.Default;
        }

        public static CTF_TrailSkin TrailOf(string itemId) {
            var item = Find(itemId);
            return item != null && item.kind == CTF_ShopKind.Trail ? (CTF_TrailSkin)item.value : CTF_TrailSkin.Default;
        }

        public static CTF_ShopItem Find(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var item in Items) if (item.id == id) return item;
            return null;
        }

        /// <summary>The item of <paramref name="kind"/> that gives enum value <paramref name="value"/>, or null (the free default).</summary>
        public static CTF_ShopItem Of(CTF_ShopKind kind, int value) {
            foreach (var item in Items) if (item.kind == kind && item.value == value) return item;
            return null;
        }

        /// <summary>The colour a tracer skin draws (the gun's own colour for <see cref="CTF_TracerSkin.Default"/>: alpha 0).</summary>
        public static Color TracerColor(CTF_TracerSkin skin, Color gunColor) {
            switch (skin) {
                case CTF_TracerSkin.Gold: return new Color(1f, 0.78f, 0.18f, 1f);
                case CTF_TracerSkin.Default: return gunColor;
                default:
                    var item = Of(CTF_ShopKind.Tracer, (int)skin);
                    return item == null ? gunColor : new Color(item.tint.r, item.tint.g, item.tint.b, 1f);
            }
        }

        /// <summary>The flag trail colour for <paramref name="skin"/>; <paramref name="fallback"/> (the old blaze) for the default.</summary>
        public static Color TrailColor(CTF_TrailSkin skin, Color fallback) {
            var item = Of(CTF_ShopKind.Trail, (int)skin);
            return item == null ? fallback : item.tint;
        }

        public static void ValidateTable() {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var item in Items) {
                if (item.price <= 0) throw new InvalidOperationException($"{item.id} has no price");
                if (!seen.Add(item.id)) throw new InvalidOperationException($"duplicate shop id {item.id}");
            }
        }
    }
}
