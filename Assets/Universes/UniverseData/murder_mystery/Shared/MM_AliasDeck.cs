using System;
using System.Collections.Generic;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// The aliases every character plays under, dealt like a deck: <see cref="Shuffle"/> at the start of a round,
    /// then <see cref="Next"/> for each character, so two characters only share a name once every alias is taken.
    /// A deck that runs out reshuffles itself. Pure (no Unity), so the tests can prove the deal.
    /// </summary>
    public sealed class MM_AliasDeck {
        /// <summary>The alias dealt when the list has no names at all.</summary>
        public const string FallbackAlias = "Guest";

        readonly string[] names;
        readonly Func<int, int, int> range;
        int next;

        /// <param name="list">One alias per line; blank lines and surrounding spaces are dropped, and so are repeats.</param>
        /// <param name="range">Returns a whole number from the first argument up to, not including, the second.</param>
        public MM_AliasDeck(string list, Func<int, int, int> range) {
            this.range = range ?? throw new ArgumentNullException(nameof(range));
            List<string> unique = new();
            HashSet<string> seen = new(StringComparer.Ordinal);
            if (list != null)
                foreach (string line in list.Split('\n')) {
                    string name = line.Trim();
                    if (name.Length > 0 && seen.Add(name))
                        unique.Add(name);
                }
            names = unique.ToArray();
            Shuffle();
        }

        /// <summary>How many different aliases the deck holds.</summary>
        public int Count => names.Length;

        /// <summary>Puts every alias back and shuffles the deck (Fisher-Yates).</summary>
        public void Shuffle() {
            for (int i = names.Length - 1; i > 0; i--) {
                int j = range(0, i + 1);
                (names[i], names[j]) = (names[j], names[i]);
            }
            next = 0;
        }

        /// <summary>The next alias. Repeats only after every alias was dealt since the last shuffle.</summary>
        public string Next() {
            if (names.Length == 0)
                return FallbackAlias;
            if (next >= names.Length)
                Shuffle();
            return names[next++];
        }
    }
}
