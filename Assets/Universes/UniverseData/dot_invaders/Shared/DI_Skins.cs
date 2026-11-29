using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>Which part of a troop a skin changes. A player equips one skin per slot.</summary>
    public enum DI_SkinSlot {
        /// <summary>The streak a troop leaves behind it.</summary>
        Trail = 0,
        /// <summary>The body of the troop.</summary>
        Shape = 1,
    }

    /// <summary>
    /// A cosmetic troop skin sold in the shop. Skins never change a team's colour (every player must read
    /// who owns a troop at a glance): trails fade out of the team colour or add an accent to it, shapes
    /// change the silhouette.
    /// </summary>
    public sealed class DI_SkinDefinition {
        /// <summary>Stable id: saved in the player's inventory and sent to every client.</summary>
        public readonly string Id;
        public readonly DI_SkinSlot Slot;
        public readonly string Title;
        /// <summary>Theme icon name.</summary>
        public readonly string Icon;
        /// <summary>Gold the skin costs.</summary>
        public readonly int Price;
        /// <summary>Trail only: the accent the trail ends in (the team colour fills the start).</summary>
        public readonly Color Accent;
        /// <summary>Trail only: how many seconds of path the streak shows.</summary>
        public readonly float Seconds;
        /// <summary>Trail only: the accent cycles through the rainbow.</summary>
        public readonly bool Prismatic;

        public DI_SkinDefinition(string id, DI_SkinSlot slot, string title, string icon, int price,
            Color accent = default, float seconds = 0f, bool prismatic = false) {
            Id = id;
            Slot = slot;
            Title = title;
            Icon = icon;
            Price = price;
            Accent = accent;
            Seconds = seconds;
            Prismatic = prismatic;
        }

        public override string ToString() => Id;
    }

    /// <summary>The skin table. The server checks ids against it, the shop lists it, the clients draw it.</summary>
    public static class DI_Skins {
        // Trails
        public const string Comet = "trail_comet";
        public const string Embers = "trail_embers";
        public const string Gilded = "trail_gilded";
        public const string Void = "trail_void";
        public const string Prism = "trail_prism";
        // Shapes
        public const string Cube = "shape_cube";
        public const string Diamond = "shape_diamond";
        public const string Pill = "shape_pill";
        public const string Coin = "shape_coin";

        static readonly DI_SkinDefinition[] all = {
            new(Comet, DI_SkinSlot.Trail, "Comet", "sprint", 150, new Color(1f, 1f, 1f), 0.55f),
            new(Embers, DI_SkinSlot.Trail, "Embers", "bolt", 250, new Color(1f, 0.45f, 0.1f), 0.5f),
            new(Gilded, DI_SkinSlot.Trail, "Gilded", "star_medal", 400, new Color(1f, 0.82f, 0.25f), 0.7f),
            new(Void, DI_SkinSlot.Trail, "Void", "explore", 500, new Color(0.55f, 0.2f, 0.9f), 0.8f),
            new(Prism, DI_SkinSlot.Trail, "Prism", "star_medal", 800, Color.white, 0.9f, prismatic: true),
            new(Cube, DI_SkinSlot.Shape, "Cube", "barracks", 200),
            new(Diamond, DI_SkinSlot.Shape, "Diamond", "templar_shield", 300),
            new(Pill, DI_SkinSlot.Shape, "Pill", "rally_troops", 300),
            new(Coin, DI_SkinSlot.Shape, "Coin", "star_medal", 450),
        };

        public static IReadOnlyList<DI_SkinDefinition> All => all;

        public static DI_SkinDefinition Find(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (DI_SkinDefinition skin in all)
                if (skin.Id == id) return skin;
            return null;
        }

        /// <summary>The skin if <paramref name="id"/> is a known skin of <paramref name="slot"/>, otherwise null (the default look).</summary>
        public static DI_SkinDefinition Find(string id, DI_SkinSlot slot) =>
            Find(id) is { } skin && skin.Slot == slot ? skin : null;

        /// <summary>The end colour of a trail at <paramref name="time"/> seconds (a prismatic one cycles; others are fixed).</summary>
        public static Color TrailAccent(DI_SkinDefinition skin, float time) =>
            skin.Prismatic ? Color.HSVToRGB(Mathf.Repeat(time * 0.35f, 1f), 0.7f, 1f) : skin.Accent;
    }
}
