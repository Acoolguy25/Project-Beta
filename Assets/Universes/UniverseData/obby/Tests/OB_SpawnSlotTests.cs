using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.obby.Tests {
    /// <summary>Spawn slots: racers stand side by side on the back half of their checkpoint pad.</summary>
    public sealed class OB_SpawnSlotTests {
        // The server's defaults (OB_ServerRunner.spawnSpacing and spawnBack).
        const float Spacing = 1.6f, Back = 2.2f;

        [Test] public void SlotsAlternateSidesAndNeverShareASpot() {
            var offsets = Enumerable.Range(0, 4).Select(s => OB_SpawnSlots.Offset(s, 0f, Spacing, Back)).ToList();
            Assert.Less(offsets[0].x, 0f);
            Assert.Greater(offsets[1].x, 0f);
            for (int a = 0; a < offsets.Count; a++)
                for (int b = a + 1; b < offsets.Count; b++)
                    Assert.GreaterOrEqual(Vector3.Distance(offsets[a], offsets[b]), Spacing - 0.001f, $"slots {a} and {b}");
        }

        [Test] public void EverySlotStaysOnThePad() {
            float half = OB_CourseGenerator.PadSize * 0.5f;
            foreach (float yaw in new[] { 0f, 35f, -90f })
                for (int s = 0; s < OB_SpawnSlots.SlotsPerRow * OB_SpawnSlots.Rows + 4; s++) {
                    Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * OB_SpawnSlots.Offset(s, yaw, Spacing, Back);
                    Assert.Less(Mathf.Abs(local.x), half - 0.4f, $"slot {s} at yaw {yaw} leaves the pad sideways");
                    Assert.Less(Mathf.Abs(local.z), half - 0.4f, $"slot {s} at yaw {yaw} leaves the pad front or back");
                }
        }

        [Test] public void TheFirstRowStandsBehindTheRespawnPoint() {
            for (int s = 0; s < OB_SpawnSlots.SlotsPerRow; s++)
                Assert.Less(OB_SpawnSlots.Offset(s, 0f, Spacing, Back).z, 0f, $"slot {s}");
        }

        [Test] public void TenRacersNeverShareASpot() {
            var offsets = Enumerable.Range(0, 10).Select(s => OB_SpawnSlots.Offset(s, 0f, Spacing, Back)).ToList();
            for (int a = 0; a < offsets.Count; a++)
                for (int b = a + 1; b < offsets.Count; b++)
                    Assert.GreaterOrEqual(Vector3.Distance(offsets[a], offsets[b]), Spacing - 0.001f, $"slots {a} and {b}");
        }

        [Test] public void NewRacersTakeTheLowestFreeSlot() {
            Assert.AreEqual(0, OB_SpawnSlots.FirstFree(new int[0]));
            Assert.AreEqual(1, OB_SpawnSlots.FirstFree(new[] { 0, 2 }));
            Assert.AreEqual(3, OB_SpawnSlots.FirstFree(new[] { 1, 0, 2 }));
        }

        [Test] public void FacingsFollowEachCheckpointPad() {
            var c = OB_CourseGenerator.Generate(4242, 24, OB_Movement.Default, new Vector3(0f, 100f, 9f), 12f, new Vector3(0f, 100f, -3f));
            float[] yaws = OB_SpawnSlots.Facings(c, 12f);
            Assert.AreEqual(12f, yaws[0]);
            foreach (var pad in c.pieces.Where(p => p.kind == OB_PieceKind.CheckpointPad))
                Assert.AreEqual(pad.yaw, yaws[pad.stage], $"stage {pad.stage}");
        }
    }
}
