using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Universes.UniverseData.tower_defense.Tests {
    /// <summary>
    /// The 18 pads the first Tower Defense map had, as nearby grid cells: tests and the balance bot name a spot
    /// by its old number (design metres, before the world was scaled and the pads became a free grid).
    /// </summary>
    static class TD_TestCells {
        static readonly Vector2[] Design = {
            new(-61f, -24f), new(-79f, 6f), new(-53f, 19f), new(-53f, 37f), new(-45f, 4f), new(-27f, 14f), new(-18f, -21f), new(-18f, -39f), new(-9f, 2f),
            new(9f, 20f), new(17f, 49f), new(17f, 31f), new(25f, 0f), new(43f, -18f), new(52f, -35f), new(52f, -53f), new(61f, -20f), new(79f, -24f),
        };

        /// <summary>
        /// The cell index standing in for old pad <paramref name="legacy"/>: among the cells within a cell's reach of it,
        /// the one at the same distance from the road (so a tower there covers the same stretch of road as the old pad did).
        /// </summary>
        public static int At(int legacy) {
            if (TD_Rules.Map != TD_MapId.Meadow) return Ranked(legacy);
            var p = Design[legacy] * TD_Rules.WorldScale;
            var spot = new Vector3(p.x, 0f, p.y);
            float wanted = TD_Rules.DistanceToLane(spot);
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < TD_Rules.Slots.Length; i++) {
                float away = Vector3.Distance(TD_Rules.Slots[i], spot);
                if (away > TD_Rules.CellSize * 1.2f) continue;
                float score = Mathf.Abs(TD_Rules.DistanceToLane(TD_Rules.Slots[i]) - wanted) + away * 0.3f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best >= 0 ? best : TD_Rules.NearestCell(spot);
        }

        /// <summary>How the balance bots rank the first map's pads: best first (their greedy build order).</summary>
        static readonly int[] Preference = { 8, 6, 9, 5, 12, 13, 2, 7, 10, 4, 16, 11, 14, 0, 17, 1, 15, 3 };
        static readonly Dictionary<TD_MapId, int[]> bestCells = new();

        /// <summary>
        /// On the other maps the old pad numbers have no place: pad <paramref name="legacy"/> becomes the cell of the
        /// same rank (by how much road a Gunner there covers), with every pick at least two cells from the better ones.
        /// </summary>
        static int Ranked(int legacy) {
            if (!bestCells.TryGetValue(TD_Rules.Map, out var picks)) bestCells[TD_Rules.Map] = picks = BestCells(Preference.Length);
            int rank = System.Array.IndexOf(Preference, legacy);
            return picks[Mathf.Clamp(rank, 0, picks.Length - 1)];
        }

        static int[] BestCells(int count) {
            var track = TD_Rules.LaneTrack;
            float reach = TD_Rules.Range(TD_TowerKind.Gunner, 1);
            var score = new float[TD_Rules.Slots.Length];
            for (int i = 0; i < score.Length; i++)
                for (float d = 0f; d < track.Length; d += 0.5f) {
                    var p = track.Evaluate(d);
                    if ((new Vector2(p.x, p.z) - new Vector2(TD_Rules.Slots[i].x, TD_Rules.Slots[i].z)).sqrMagnitude <= reach * reach) score[i] += 0.5f;
                }
            var picks = new List<int>();
            foreach (int i in Enumerable.Range(0, score.Length).OrderByDescending(i => score[i])) {
                if (picks.Any(j => Vector3.Distance(TD_Rules.Slots[i], TD_Rules.Slots[j]) < TD_Rules.CellSize * 2f)) continue;
                picks.Add(i);
                if (picks.Count == count) break;
            }
            return picks.ToArray();
        }

        /// <summary>The cell closest to the road anywhere (for tests of minimum ranges).</summary>
        public static int NextToRoad() {
            int best = 0;
            for (int i = 1; i < TD_Rules.Slots.Length; i++)
                if (TD_Rules.DistanceToLane(TD_Rules.Slots[i]) < TD_Rules.DistanceToLane(TD_Rules.Slots[best])) best = i;
            return best;
        }
    }
}
