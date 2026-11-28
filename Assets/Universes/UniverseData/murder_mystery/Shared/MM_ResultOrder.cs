using System;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// The order of the results table: the murderers, the sheriff, the hero and real players first, the crowd of
    /// NPC innocents last. Works on indices into the broadcast's entries, so the receiving player's own row
    /// (<see cref="MM_ResultsBroadcast.yourEntry"/>) is found by position, never by a name an NPC could share.
    /// </summary>
    public static class MM_ResultOrder {
        public static int Rank(MM_ResultEntry entry) => entry.role switch {
            MM_Role.Murderer => 0,
            MM_Role.Sheriff => entry.hero ? 2 : 1,
            _ => entry.isPlayer ? 3 : entry.coins > 0 ? 4 : 5,
        };

        /// <summary>Indices into <paramref name="entries"/> in table order (stable for equal ranks).</summary>
        public static int[] Order(MM_ResultEntry[] entries) {
            entries ??= Array.Empty<MM_ResultEntry>();
            int[] order = new int[entries.Length];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            // Insertion sort: stable, allocation-free, and the table holds a couple of dozen rows at most.
            for (int i = 1; i < order.Length; i++) {
                int index = order[i];
                int rank = Rank(entries[index]);
                int j = i - 1;
                while (j >= 0 && Rank(entries[order[j]]) > rank) {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = index;
            }
            return order;
        }
    }
}
