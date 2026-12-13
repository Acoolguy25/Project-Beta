using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>Which part of a troop a skin changes. A player equips one skin per slot.</summary>
    public enum DI_SkinSlot {
        /// <summary>The streak a troop leaves behind it.</summary>
        Trail = 0,
        /// <summary>The body of the troop.</summary>
        Shape = 1,
        /// <summary>The burst that goes off on a base the team captures.</summary>
        Flair = 2,
    }

    /// <summary>What a capture flair adds to the capture ring. Every player sees it, so each reads differently.</summary>
    public enum DI_FlairStyle {
        None = 0,
        /// <summary>A burst of paper confetti.</summary>
        Fireworks = 1,
        /// <summary>A crack of sparks and a second, wider ring.</summary>
        Thunder = 2,
        /// <summary>Gold coins popping out of the base.</summary>
        GoldRush = 3,
        /// <summary>A small fireball.</summary>
        Inferno = 4,
        /// <summary>Three rings rippling out in the team colour.</summary>
        Nova = 5,
    }

    /// <summary>
    /// A cosmetic skin sold in the shop. Skins never change a team's colour (every player must read who owns
    /// a troop or a base at a glance): trails fade out of the team colour or add an accent to it, shapes
    /// change the troop's silhouette, flairs add a burst to the team's captures.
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
        /// <summary>Trail: the accent the trail ends in (the team colour fills the start). Flair: its shop tile colour.</summary>
        public readonly Color Accent;
        /// <summary>Trail only: how many seconds of path the streak shows.</summary>
        public readonly float Seconds;
        /// <summary>Trail only: the accent cycles through the rainbow.</summary>
        public readonly bool Prismatic;
        /// <summary>Flair only: what goes off on a captured base.</summary>
        public readonly DI_FlairStyle Flair;
        /// <summary>The shop card's line.</summary>
        public readonly string Description;

        public DI_SkinDefinition(string id, DI_SkinSlot slot, string title, string icon, int price, string description,
            Color accent = default, float seconds = 0f, bool prismatic = false, DI_FlairStyle flair = DI_FlairStyle.None) {
            Id = id;
            Slot = slot;
            Title = title;
            Icon = icon;
            Price = price;
            Accent = accent;
            Seconds = seconds;
            Prismatic = prismatic;
            Flair = flair;
            Description = description;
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
        // Capture flairs
        public const string Fireworks = "flair_fireworks";
        public const string Thunder = "flair_thunder";
        public const string GoldRush = "flair_gold_rush";
        public const string Inferno = "flair_inferno";
        public const string Nova = "flair_nova";
        // Trails added with the flairs
        public const string Frost = "trail_frost";
        public const string Venom = "trail_venom";

        const string TrailLine = "Leaves a streak behind your troops.";
        const string ShapeLine = "Changes the shape of your troops.";

        static readonly DI_SkinDefinition[] all = {
            new(Comet, DI_SkinSlot.Trail, "Comet", "sprint", 150, TrailLine, new Color(1f, 1f, 1f), 0.55f),
            new(Embers, DI_SkinSlot.Trail, "Embers", "candle_light", 250, TrailLine, new Color(1f, 0.45f, 0.1f), 0.5f),
            new(Frost, DI_SkinSlot.Trail, "Frost", "snowflake", 300, "A cold blue streak behind your troops.", new Color(0.55f, 0.9f, 1f), 0.65f),
            new(Venom, DI_SkinSlot.Trail, "Venom", "eco", 350, "A toxic green streak behind your troops.", new Color(0.45f, 1f, 0.3f), 0.6f),
            new(Gilded, DI_SkinSlot.Trail, "Gilded", "star_medal", 400, TrailLine, new Color(1f, 0.82f, 0.25f), 0.7f),
            new(Void, DI_SkinSlot.Trail, "Void", "explore", 500, TrailLine, new Color(0.55f, 0.2f, 0.9f), 0.8f),
            new(Prism, DI_SkinSlot.Trail, "Prism", "gesture", 800, TrailLine, Color.white, 0.9f, prismatic: true),
            new(Cube, DI_SkinSlot.Shape, "Cube", "barracks", 200, ShapeLine),
            new(Diamond, DI_SkinSlot.Shape, "Diamond", "templar_shield", 300, ShapeLine),
            new(Pill, DI_SkinSlot.Shape, "Pill", "rally_troops", 300, ShapeLine),
            new(Coin, DI_SkinSlot.Shape, "Coin", "coins", 450, ShapeLine),
            new(Fireworks, DI_SkinSlot.Flair, "Fireworks", "celebration", 250, "Confetti bursts from every base you take.",
                new Color(1f, 0.6f, 0.85f), flair: DI_FlairStyle.Fireworks),
            new(Thunder, DI_SkinSlot.Flair, "Thunder", "bolt", 350, "Sparks crack and a wide ring rolls out.",
                new Color(0.55f, 0.8f, 1f), flair: DI_FlairStyle.Thunder),
            new(GoldRush, DI_SkinSlot.Flair, "Gold Rush", "paid", 450, "Gold coins spill out of every base you take.",
                new Color(1f, 0.82f, 0.25f), flair: DI_FlairStyle.GoldRush),
            new(Inferno, DI_SkinSlot.Flair, "Inferno", "local_fire_department", 550, "Each base you take goes up in a fireball.",
                new Color(1f, 0.5f, 0.2f), flair: DI_FlairStyle.Inferno),
            new(Nova, DI_SkinSlot.Flair, "Nova", "auto_awesome", 700, "Three rings ripple out in your colour.",
                new Color(0.72f, 0.58f, 1f), flair: DI_FlairStyle.Nova),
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

        /// <summary>
        /// The skin of <paramref name="slot"/> that <paramref name="teamId"/> wears, read from a snapshot's parallel
        /// skin arrays (<paramref name="teams"/> and that slot's <paramref name="ids"/>); null for the default look.
        /// </summary>
        public static DI_SkinDefinition OfTeam(int[] teams, string[] ids, int teamId, DI_SkinSlot slot) {
            int index = teams == null ? -1 : System.Array.IndexOf(teams, teamId);
            return index >= 0 && ids != null && index < ids.Length ? Find(ids[index], slot) : null;
        }

        /// <summary>The end colour of a trail at <paramref name="time"/> seconds (a prismatic one cycles; others are fixed).</summary>
        public static Color TrailAccent(DI_SkinDefinition skin, float time) =>
            skin.Prismatic ? Color.HSVToRGB(Mathf.Repeat(time * 0.35f, 1f), 0.7f, 1f) : skin.Accent;
    }
}
