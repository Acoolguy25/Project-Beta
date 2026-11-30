using NUnit.Framework;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>How hard soldiers hit buildings, so the first waves cannot raze a base before its squad arrives.</summary>
    public sealed class WV_StructureDamageTests {
        // Rules read the round's active profile; every test starts and ends on the default one.
        [SetUp, TearDown]
        public void ResetProfile() => WV_DifficultyProfile.ResetActive();

        [Test]
        public void SoldierHit_OnABuilding_IsScaledDown() {
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: true, structureTarget: true, structureShare: 0.2f), Is.EqualTo(20));
        }

        [Test]
        public void HarderTiers_LetSoldiersHitBuildingsHarder_AndToughenTroopsLess() {
            var tuning = new WV_DifficultyTuning();
            WV_DifficultyProfile[] ladder = { tuning.Recruit, tuning.Veteran, tuning.Elite, tuning.Nightmare };
            for (int i = 1; i < ladder.Length; i++) {
                Assert.That(ladder[i].InfantryStructureDamage, Is.GreaterThan(ladder[i - 1].InfantryStructureDamage), ladder[i].DisplayName);
                Assert.That(ladder[i].DefenderHealthMultiplier, Is.LessThan(ladder[i - 1].DefenderHealthMultiplier), ladder[i].DisplayName);
                Assert.That(ladder[i].DefenderHealthMultiplier, Is.GreaterThanOrEqualTo(1f), "defenders never weaker than raiders");
            }
        }

        [Test]
        public void VehicleHits_AndHitsOnSoldiers_AreUnchanged() {
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: false, structureTarget: true, structureShare: 0.2f), Is.EqualTo(100));
            Assert.That(WV_Combat.ScaleForTarget(100, infantryAttacker: true, structureTarget: false, structureShare: 0.2f), Is.EqualTo(100));
        }

        [Test]
        public void ATinyHit_StillCounts() {
            Assert.That(WV_Combat.ScaleForTarget(1, infantryAttacker: true, structureTarget: true, structureShare: 0.2f), Is.EqualTo(1));
        }

        [Test]
        public void FirstWave_NeedsTimeToRazeTheSmallestBuilding() {
            // Wave 1's real size on Recruit, all of it knifing one building. A knife kills an equal
            // soldier in one hit (BaseHealth), about once a second. 450 HP is the smallest finished
            // building's health, walls aside (the Watchtower in WV_Authoring.Definitions, editor-only data).
            int raiders = WV_WavePlan.Build(1, new WV_WaveTuning()).TotalCount;
            long hit = WV_TroopCatalog.BaseHealth;
            const float hitsPerSecond = 1f;
            const long smallestBuilding = 450;
            float share = new WV_DifficultyTuning().Recruit.InfantryStructureDamage;
            float seconds = smallestBuilding / (raiders * hitsPerSecond * WV_Combat.ScaleForTarget(hit, true, true, share));
            Assert.That(raiders, Is.GreaterThanOrEqualTo(3), "wave 1 is a real raid, not a token pair");
            Assert.That(seconds, Is.GreaterThanOrEqualTo(7f), "the squad guarding the flag needs a few seconds to arrive");
        }
    }
}
