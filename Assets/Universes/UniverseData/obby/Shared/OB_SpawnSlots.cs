using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.obby {
    /// <summary>
    /// Where racers stand when they (re)spawn at a checkpoint: each racer keeps a slot, the slots sit side by side across
    /// the pad (left, right, further left, ...), and the row stands towards the back of the pad, so the stage ahead and
    /// the "?" block over the pad's front half are in front of the chase camera rather than above it.
    /// </summary>
    public static class OB_SpawnSlots {
        /// <summary>Course facing (yaw, degrees) at each stage's respawn point: the start's yaw, then each checkpoint pad's.</summary>
        public static float[] Facings(OB_CourseLayout layout, float startYaw) {
            var yaws = new float[layout.StageCount];
            for (int s = 0; s < yaws.Length; s++) yaws[s] = startYaw;
            foreach (var piece in layout.pieces)
                if (piece.kind == OB_PieceKind.CheckpointPad && piece.stage >= 0 && piece.stage < yaws.Length)
                    yaws[piece.stage] = piece.yaw;
            return yaws;
        }

        /// <summary>Slots side by side in one row; with more racers a second row stands in front of the first.</summary>
        public const int SlotsPerRow = 4;
        /// <summary>Rows on a pad: a racer past the last row shares a spot with the first (the server is set for ten racers).</summary>
        public const int Rows = 3;

        /// <summary>
        /// Offset of <paramref name="slot"/> from the respawn point, for a course facing <paramref name="yaw"/>: the back row
        /// stands <paramref name="back"/> behind the point, each further row <paramref name="spacing"/> nearer the front.
        /// </summary>
        public static Vector3 Offset(int slot, float yaw, float spacing, float back) {
            slot = Mathf.Max(0, slot) % (SlotsPerRow * Rows);
            int lane = slot % SlotsPerRow, row = slot / SlotsPerRow;
            float side = (lane % 2 == 0 ? -1f : 1f) * (lane / 2 + 0.5f) * spacing;
            return Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, 0f, row * spacing - back);
        }

        /// <summary>The lowest slot no racer holds (slots are kept for a racer's whole stay, so they never swap places).</summary>
        public static int FirstFree(IEnumerable<int> taken) {
            var used = new HashSet<int>(taken);
            int slot = 0;
            while (used.Contains(slot)) slot++;
            return slot;
        }
    }
}
