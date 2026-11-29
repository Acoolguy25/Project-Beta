using System;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>The maps a murder mystery round can be played on. Index-aligned with <see cref="MM_Maps.All"/>.</summary>
    public enum MM_MapId : byte {
        /// <summary>The old house on the hill: the original map.</summary>
        Mansion,
        /// <summary>Hotel Aurora: a ring of lobby, lounge, restaurant, kitchen, ballroom and guest rooms round a pool court.</summary>
        Hotel,
    }

    /// <summary>What players are told about a map: its name on the vote and the role card, and a one-line pitch.</summary>
    public readonly struct MM_MapInfo {
        public readonly MM_MapId id;
        public readonly string name, pitch;

        public MM_MapInfo(MM_MapId id, string name, string pitch) {
            this.id = id; this.name = name; this.pitch = pitch;
        }
    }

    /// <summary>
    /// The map list and how the next round's map is chosen (unit-tested in MM_MapTests). The server runs a
    /// map vote after the mode vote; when nobody votes or the vote ties, the next map in the list is played,
    /// so a quiet lobby still sees every map.
    /// </summary>
    public static class MM_Maps {
        public static readonly MM_MapInfo[] All = {
            new(MM_MapId.Mansion, "Mansion", "Dark halls and a secret room"),
            new(MM_MapId.Hotel, "Hotel Aurora", "A pool court ringed by lobby, kitchen and ballroom"),
        };

        /// <summary>The picture set the map vote names: each client registers the maps' previews under it.</summary>
        public const string VoteImageSet = "murder_mystery.maps";

        /// <summary>
        /// How long a new map's name holds the screen. The server waits this long after a map change before
        /// anyone spawns, and the client shows the name (over a dark backdrop) for the same time.
        /// </summary>
        public const float TitleSeconds = 2.4f;

        /// <summary>Hotel Aurora is drawn in plan metres and scaled by this (world units per metre): a 1.8 m person is the game's 5.6 m robot.</summary>
        public const float HotelPlanScale = 5.6f / 1.8f;

        public static int Count => All.Length;

        public static MM_MapInfo Info(MM_MapId id) => All[Clamp((int)id)];

        public static string NameOf(MM_MapId id) => Info(id).name;

        /// <summary>The vote's option labels, in <see cref="MM_MapId"/> order.</summary>
        public static string[] VoteOptions() => Array.ConvertAll(All, map => map.name);

        public static bool IsValid(int index) => index >= 0 && index < Count;

        /// <summary>The map after <paramref name="current"/> in the list, wrapping round.</summary>
        public static MM_MapId Next(MM_MapId current) => (MM_MapId)((Clamp((int)current) + 1) % Count);

        /// <summary>
        /// The map for the next round: the vote's winner when there is one (<paramref name="voteWinner"/> is the
        /// winning option, or -1 for no votes or a tie), otherwise the next map in the rotation, so the map
        /// still changes from round to round. <paramref name="pinned"/> (a map index, -1 for none) beats both.
        /// </summary>
        public static MM_MapId Choose(MM_MapId current, int voteWinner, int pinned = -1) {
            if (IsValid(pinned))
                return (MM_MapId)pinned;
            if (IsValid(voteWinner))
                return (MM_MapId)voteWinner;
            return Next(current);
        }

        static int Clamp(int index) => index < 0 ? 0 : index >= All.Length ? All.Length - 1 : index;
    }
}
