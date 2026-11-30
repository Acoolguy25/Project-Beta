using NUnit.Framework;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>Where an unordered army gathers, and how a commander's buildings carry their colour.</summary>
    public sealed class WV_DefendersTests {
        [Test]
        public void FormationSlots_NeverStandCloserThanTheSpacing() {
            const float spacing = 3f;
            var slots = new Vector3[40];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = WV_Rules.FormationOffset(i, spacing);
            Assert.That(slots[0], Is.EqualTo(Vector3.zero), "the first troop takes the rally point itself");
            for (int a = 0; a < slots.Length; a++) {
                Assert.That(slots[a].y, Is.EqualTo(0f), "slots lie on the ground plane");
                for (int b = a + 1; b < slots.Length; b++)
                    Assert.That(Vector3.Distance(slots[a], slots[b]), Is.GreaterThanOrEqualTo(spacing - 1e-3f),
                        $"slots {a} and {b} overlap");
            }
        }

        [Test]
        public void FormationSlots_AtTheRealSpacing_KeepOwnMarkerRingsApart() {
            // A full squad (the largest a building musters, and then some) laid out at the game's own
            // spacing: no two troops' rings, at their largest, may touch or overlap.
            const int squad = 19;
            const float ringGap = 0.5f;
            var slots = new Vector3[squad];
            for (int i = 0; i < squad; i++)
                slots[i] = WV_Rules.FormationOffset(i, WV_Rules.FormationSpacing);
            for (int a = 0; a < squad; a++) {
                for (int b = a + 1; b < squad; b++)
                    Assert.That(Vector3.Distance(slots[a], slots[b]), Is.GreaterThanOrEqualTo(WV_Rules.OwnMarkerMaxDiameter + ringGap),
                        $"the rings of slots {a} and {b} touch");
            }
        }

        [Test]
        public void GroupOrders_KeepOwnMarkerRingsApart() {
            // A large move order (30 units) fans out with no two rings touching.
            const int total = 30;
            const float ringGap = 0.5f;
            var spots = new Vector3[total];
            for (int i = 0; i < total; i++)
                spots[i] = WV_Rules.GetGroupDestination(Vector3.zero, i, total);
            for (int a = 0; a < total; a++) {
                for (int b = a + 1; b < total; b++)
                    Assert.That(Vector3.Distance(spots[a], spots[b]), Is.GreaterThanOrEqualTo(WV_Rules.OwnMarkerMaxDiameter + ringGap),
                        $"the rings of units {a} and {b} touch");
            }
        }

        [Test]
        public void FormationSlot_OfAFallenTroop_IsReusedFirst() {
            bool[] taken = { true, false, true };
            Assert.That(WV_Rules.FirstFreeSlot(taken.Length, i => taken[i]), Is.EqualTo(1));
            Assert.That(WV_Rules.FirstFreeSlot(2, _ => true), Is.EqualTo(2), "a full formation grows outward");
        }

        [Test]
        public void FormationSlots_FillTheInnerRingFirst() {
            for (int i = 1; i <= 6; i++)
                Assert.That(WV_Rules.FormationOffset(i, 2f).magnitude, Is.EqualTo(2f).Within(1e-3f));
            Assert.That(WV_Rules.FormationOffset(7, 2f).magnitude, Is.EqualTo(4f).Within(1e-3f));
        }

        [Test]
        public void FreshTroops_GatherBesideTheFlag_OnTheBuildingsSide() {
            var flag = new Vector3(100f, 50f, 100f);
            var barracks = new Vector3(160f, 53f, 100f);
            Vector3 point = WV_Rules.FlagGuardPoint(flag, barracks, 14f);
            Assert.That(point.x, Is.EqualTo(114f).Within(1e-3f), "14 m out from the flag, toward the barracks");
            Assert.That(point.z, Is.EqualTo(100f).Within(1e-3f));
            Assert.That(point.y, Is.EqualTo(flag.y), "at the flag's height, not the building's");
        }

        [Test]
        public void BuildingInsideTheGuardDistance_KeepsItsTroopsAtTheBuilding() {
            var flag = Vector3.zero;
            var hut = new Vector3(0f, 0f, 6f);
            Assert.That(WV_Rules.FlagGuardPoint(flag, hut, 14f).z, Is.EqualTo(6f).Within(1e-3f),
                "never sent past the building, out the far side");
        }

        [Test]
        public void BuildingOnTheFlag_StillGetsAPoint() {
            Vector3 point = WV_Rules.FlagGuardPoint(Vector3.one, Vector3.one, 14f);
            Assert.That(float.IsNaN(point.x), Is.False);
        }

        [Test]
        public void RoofPaint_IsSofterThanTheUiColour() {
            for (int client = 0; client < 4; client++) {
                Color.RGBToHSV(WV_Rules.GetCommanderUIColor(client), out _, out float uiSaturation, out float uiValue);
                Color.RGBToHSV(WV_Rules.GetCommanderPaintColor(client), out _, out float saturation, out float value);
                Assert.That(saturation, Is.LessThanOrEqualTo(uiSaturation * 0.65f), $"commander {client}: paint, not neon");
                Assert.That(value, Is.LessThan(uiValue));
            }
        }
    }
}
