using System;
using System.Collections.Generic;

namespace Universes.UniverseData.capture_the_flag {
    /// <summary>
    /// The roster board's rules (the HUD's <c>CTF_RosterBoard</c> draws them): everyone in the match,
    /// bots and players alike, by team, best first, with flags, eliminations and deaths.
    /// </summary>
    public static class CTF_Board {
        /// <summary>Best first: captures, then eliminations, then fewest deaths, then name.</summary>
        public static int Compare(in CTF_BotView a, in CTF_BotView b) {
            if (a.captures != b.captures) return b.captures.CompareTo(a.captures);
            if (a.kills != b.kills) return b.kills.CompareTo(a.kills);
            if (a.deaths != b.deaths) return a.deaths.CompareTo(b.deaths);
            return string.CompareOrdinal(a.name ?? "", b.name ?? "");
        }

        /// <summary>Fills <paramref name="into"/> with <paramref name="team"/>'s rows from both lists, sorted.</summary>
        public static void Rows(CTF_BotView[] bots, CTF_BotView[] players, CTF_Team team, List<CTF_BotView> into) {
            into.Clear();
            if (players != null) foreach (var p in players) if (p.team == team) into.Add(p);
            if (bots != null) foreach (var b in bots) if (b.team == team) into.Add(b);
            into.Sort((x, y) => Compare(x, y));
        }

        /// <summary>How many of <paramref name="count"/> rows the board shows (at most <paramref name="maxRows"/>); <paramref name="more"/> fold into "+N more".</summary>
        public static int Shown(int count, int maxRows, out int more) {
            int shown = Math.Min(Math.Max(0, count), Math.Max(1, maxRows));
            more = Math.Max(0, count - shown);
            return shown;
        }

        /// <summary>A row's name: "You" for your own, otherwise the name clipped to fit the column.</summary>
        public static string NameOf(in CTF_BotView row, int myId) => row.actorId == myId ? "You" : Clip(row.name, NameLength);

        /// <summary>Longest name the board's name column fits.</summary>
        public const int NameLength = 16;

        /// <summary><paramref name="name"/> cut to <paramref name="max"/> characters with an ellipsis; tags stripped of their angle brackets.</summary>
        public static string Clip(string name, int max) {
            if (string.IsNullOrEmpty(name)) return "?";
            name = name.Replace("<", "").Replace(">", "");
            return name.Length <= max ? name : name.Substring(0, Math.Max(1, max - 1)) + "…";
        }
    }
}
