using NUnit.Framework;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>Where an unordered army gathers, and how a commander's buildings carry their colour.</summary>
    public sealed class WV_DefendersTests {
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
