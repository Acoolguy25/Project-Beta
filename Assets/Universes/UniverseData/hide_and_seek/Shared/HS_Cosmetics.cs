using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>A trail left behind a dash or a rush: its id (never rename one that shipped), name, card line, colour and price.</summary>
    public readonly struct HS_TrailInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly string Line;
        public readonly Color Color;
        public readonly int Price;

        public HS_TrailInfo(string id, string name, string line, Color color, int price) {
            Id = id;
            Name = name;
            Line = line;
            Color = color;
            Price = price;
        }
    }

    /// <summary>A name title shown before the player's name on the MVP line and the results.</summary>
    public readonly struct HS_TitleInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly string Line;
        public readonly int Price;
        /// <summary>Hide and Seek level needed to buy it (1 = from the start).</summary>
        public readonly int MinLevel;

        public HS_TitleInfo(string id, string name, string line, int price, int minLevel = 1) {
            Id = id;
            Name = name;
            Line = line;
            Price = price;
            MinLevel = minLevel;
        }
    }

    /// <summary>
    /// A hat worn on the robot's head, seen by everyone (so a bright hat is a little easier to spot: wearing it
    /// is a dare). The model and how it sits are the client's business (HS_Hats, built by HS_HatAuthoring).
    /// </summary>
    public readonly struct HS_HatInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly string Line;
        public readonly int Price;
        public readonly int MinLevel;

        public HS_HatInfo(string id, string name, string line, int price, int minLevel = 1) {
            Id = id;
            Name = name;
            Line = line;
            Price = price;
            MinLevel = minLevel;
        }
    }

    /// <summary>
    /// A taunt sound: what everyone hears when the wearer taunts, and the colour of the ring and "!" that mark it.
    /// <see cref="Clips"/> names the sound files (one is picked per taunt).
    /// </summary>
    public readonly struct HS_TauntInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly string Line;
        public readonly Color Color;
        public readonly int Price;
        public readonly int MinLevel;
        public readonly string[] Clips;

        public HS_TauntInfo(string id, string name, string line, Color color, int price, int minLevel, params string[] clips) {
            Id = id;
            Name = name;
            Line = line;
            Color = color;
            Price = price;
            MinLevel = minLevel;
            Clips = clips;
        }
    }

    /// <summary>The shop's cosmetics: trails, titles, hats and taunts. Pure data shared by the server (who validates) and the clients (who paint).</summary>
    public static class HS_Cosmetics {
        public static readonly HS_TrailInfo[] Trails = {
            new("trail_candy", "Candy", "Pink sugar streak", new Color(1f, 0.45f, 0.75f), 120),
            new("trail_frost", "Frost", "Cold blue mist", new Color(0.55f, 0.85f, 1f), 150),
            new("trail_toxic", "Toxic", "Glowing green ooze", new Color(0.5f, 1f, 0.25f), 180),
            new("trail_ember", "Ember", "Sparks off your heels", new Color(1f, 0.45f, 0.1f), 220),
            new("trail_royal", "Royal", "Deep violet velvet", new Color(0.6f, 0.35f, 1f), 280),
            new("trail_moonlight", "Moonlight", "Pale silver glow", new Color(0.85f, 0.9f, 1f), 320),
            new("trail_blood_moon", "Blood Moon", "Dark crimson haze", new Color(0.85f, 0.12f, 0.2f), 380),
            new("trail_gold", "Gold", "Shining gold dust", new Color(1f, 0.82f, 0.25f), 450),
        };

        public static readonly HS_TitleInfo[] Titles = {
            new("title_sneaky", "Sneaky", "For quiet feet", 100),
            new("title_sleuth", "Sleuth", "For sharp eyes", 100),
            new("title_night_owl", "Night Owl", "Up past midnight", 150),
            new("title_closet_cat", "Closet Cat", "Lives behind doors", 200),
            new("title_pumpkin_king", "Pumpkin King", "Ruler of the patch", 300),
            new("title_bluffer", "Bluffer", "Empty closet, full grin", 300, 5),
            new("title_shadow", "Shadow", "Never seen, never found", 400),
            new("title_phantom", "Phantom", "Gone before you look", 600, 10),
        };

        /// <summary>The hat everyone starts with: none.</summary>
        public const string NoHat = "hat_none";

        public static readonly HS_HatInfo[] Hats = {
            new(NoHat, "No Hat", "Bare robot head", 0),
            new("hat_pot", "Cooking Pot", "Borrowed from the kitchen", 150),
            new("hat_cactus", "Cactus", "Prickly little friend", 150),
            new("hat_skull", "Skull", "Dug up in the garden", 250),
            new("hat_pumpkin", "Jack-o'-Lantern", "A grin that glows", 300),
            new("hat_harvest", "Harvest Moon", "The yellow lantern", 300),
            new("hat_candles", "Candle Crown", "Three tall church candles", 400, 5),
            new("hat_lampshade", "Lampshade", "Stand still. Be a lamp.", 450, 5),
            new("hat_skull_candle", "Ghost Lamp", "A skull with a light", 600, 10),
        };

        /// <summary>The free taunt everyone starts with: the original three calls.</summary>
        public const string ClassicTaunt = "taunt_classic";

        public static readonly HS_TauntInfo[] Taunts = {
            new(ClassicTaunt, "Classic", "The house call", new Color(1f, 0.72f, 0.2f), 0, 1, "taunt_1", "taunt_2", "taunt_3"),
            new("taunt_cuckoo", "Cuckoo", "Cuckoo! Cuckoo!", new Color(0.55f, 0.85f, 0.45f), 120, 1, "taunt_cuckoo"),
            new("taunt_owl", "Owl", "Hoo, hoo-hoo", new Color(0.75f, 0.6f, 0.4f), 150, 1, "taunt_owl"),
            new("taunt_squeak", "Squeaky Toy", "Squeak squeak", new Color(1f, 0.5f, 0.75f), 180, 1, "taunt_squeak"),
            new("taunt_whistle", "Wolf Whistle", "Over here!", new Color(0.55f, 0.85f, 1f), 220, 1, "taunt_whistle"),
            new("taunt_kazoo", "Kazoo", "Na na na-na na", new Color(1f, 0.85f, 0.3f), 300, 3, "taunt_kazoo"),
            new("taunt_ghost", "Ghost", "Wooooo...", new Color(0.8f, 0.9f, 1f), 350, 5, "taunt_ghost"),
            new("taunt_organ", "Pipe Organ", "Dun dun DUNNN", new Color(0.7f, 0.45f, 1f), 500, 8, "taunt_organ"),
        };

        public static bool TryTrail(string id, out HS_TrailInfo info) {
            foreach (HS_TrailInfo trail in Trails)
                if (trail.Id == id) {
                    info = trail;
                    return true;
                }
            info = default;
            return false;
        }

        public static bool TryHat(string id, out HS_HatInfo info) {
            foreach (HS_HatInfo hat in Hats)
                if (hat.Id == id) {
                    info = hat;
                    return true;
                }
            info = default;
            return false;
        }

        /// <summary>The taunt with <paramref name="id"/>, or the Classic one for an empty or unknown id (an older save, a removed item).</summary>
        public static HS_TauntInfo TauntOrClassic(string id) {
            foreach (HS_TauntInfo taunt in Taunts)
                if (taunt.Id == id) return taunt;
            return Taunts[0];
        }

        public static bool TryTitle(string id, out HS_TitleInfo info) {
            foreach (HS_TitleInfo title in Titles)
                if (title.Id == id) {
                    info = title;
                    return true;
                }
            info = default;
            return false;
        }

        /// <summary>The name with its title in front ("Sleuth Sam"); the name alone for an empty or unknown title.</summary>
        public static string WithTitle(string titleId, string name) =>
            TryTitle(titleId, out HS_TitleInfo title) ? $"{title.Name} {name}" : name;
    }
}
