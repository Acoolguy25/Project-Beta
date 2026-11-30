using NUnit.Framework;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>How hard soldiers hit buildings, so the first waves cannot raze a base before its squad arrives.</summary>
    public sealed class WV_StructureDamageTests {
        [Test]
        public void SoldierHit_OnABuilding_IsScaledDown() {
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: true, structureTarget: true), Is.EqualTo(20));
        }

        [Test]
        public void VehicleHits_AndHitsOnSoldiers_AreUnchanged() {
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: false, structureTarget: true), Is.EqualTo(100));
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: true, structureTarget: false), Is.EqualTo(100));
        }

        [Test]
        public void ATinyHit_StillCounts() {
            Assert.That(WV_Combat.ScaleForTarget(1, infantryAttacker: true, structureTarget: true), Is.EqualTo(1));
        }

        [Test]
        public void FirstWave_NeedsTimeToRazeTheSmallestBuilding() {
            // Wave 1: three knifemen, 100 per hit, one hit a second; the smallest finished building has 450 HP.
            const int raiders = 3;
            const long hit = 100;
            const float hitsPerSecond = 1f;
            const long smallestBuilding = 450;
            float seconds = smallestBuilding / (raiders * hitsPerSecond * WV_Combat.ScaleForTarget(hit, true, true));
            Assert.That(seconds, Is.GreaterThanOrEqualTo(7f), "the squad guarding the flag needs a few seconds to arrive");
        }
    }
}
