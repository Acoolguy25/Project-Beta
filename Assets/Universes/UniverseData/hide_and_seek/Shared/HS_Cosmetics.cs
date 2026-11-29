using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>A trail left behind a dash or a rush: its id (never rename one that shipped), name, colour and price.</summary>
    public readonly struct HS_TrailInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly Color Color;
        public readonly int Price;

        public HS_TrailInfo(string id, string name, Color color, int price) {
            Id = id;
            Name = name;
            Color = color;
            Price = price;
        }
    }

    /// <summary>A name title shown before the player's name on the MVP line and the results.</summary>
    public readonly struct HS_TitleInfo {
        public readonly string Id;
        public readonly string Name;
        public readonly int Price;

        public HS_TitleInfo(string id, string name, int price) {
            Id = id;
            Name = name;
            Price = price;
        }
    }

    /// <summary>The shop's cosmetics: trails and titles. Pure data shared by the server (who validates) and the clients (who paint).</summary>
    public static class HS_Cosmetics {
        public static readonly HS_TrailInfo[] Trails = {
            new("trail_candy", "Candy", new Color(1f, 0.45f, 0.75f), 120),
            new("trail_frost", "Frost", new Color(0.55f, 0.85f, 1f), 150),
            new("trail_toxic", "Toxic", new Color(0.5f, 1f, 0.25f), 180),
            new("trail_ember", "Ember", new Color(1f, 0.45f, 0.1f), 220),
            new("trail_royal", "Royal", new Color(0.6f, 0.35f, 1f), 280),
            new("trail_gold", "Gold", new Color(1f, 0.82f, 0.25f), 450),
        };

        public static readonly HS_TitleInfo[] Titles = {
            new("title_sneaky", "Sneaky", 100),
            new("title_sleuth", "Sleuth", 100),
            new("title_night_owl", "Night Owl", 150),
            new("title_closet_cat", "Closet Cat", 200),
            new("title_pumpkin_king", "Pumpkin King", 300),
            new("title_shadow", "Shadow", 400),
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
