using NUnit.Framework;

namespace Universes.UniverseData.murder_mystery.Tests {
    public sealed class MM_MilestoneTests {
        static int Stats(MM_Stat stat) => stat switch {
            MM_Stat.RoundsPlayed => 25,
            MM_Stat.Murders => 3,
            _ => 0,
        };

        [Test]
        public void ClaimDonePaysOnceAndOnlyFinishedChallenges() {
            ulong claimed = 0;
            ulong fresh = MM_Milestones.ClaimDone(ref claimed, Stats, out int reward);
            // First steps (3 rounds) and Regular (25 rounds).
            Assert.That(reward, Is.EqualTo(MM_Milestones.All[0].reward + MM_Milestones.All[1].reward));
            Assert.That(fresh, Is.EqualTo(0b11UL));
            Assert.That(MM_Milestones.ClaimDone(ref claimed, Stats, out int again), Is.EqualTo(0UL));
            Assert.That(again, Is.EqualTo(0));
        }

        [Test]
        public void ProgressIsCappedAtTheTarget() {
            Assert.That(MM_Milestones.Progress(0, Stats), Is.EqualTo(MM_Milestones.All[0].target));
        }

        [Test]
        public void ClosestPicksTheUnclaimedOneNearestDone() {
            ulong claimed = 0b11UL;
            int closest = MM_Milestones.Closest(claimed, Stats);
            Assert.That(MM_Milestones.All[closest].stat, Is.EqualTo(MM_Stat.Murders).Or.EqualTo(MM_Stat.RoundsPlayed));
            Assert.That(MM_Milestones.IsClaimed(claimed, closest), Is.False);
        }

        [Test]
        public void CatalogsStartWithAFreeDefaultAndPricesNeverDecrease() {
            Assert.That(MM_ShopCatalog.Catalog.Items.Count, Is.GreaterThan(20));
            Assert.That(MM_KnifeSkins.All[0].price, Is.EqualTo(0));
            Assert.That(MM_GunSkins.All[0].price, Is.EqualTo(0));
            Assert.That(MM_SmokeStyles.All[0].price, Is.EqualTo(0));
            for (int i = 1; i < MM_KnifeSkins.All.Length; i++)
                Assert.That(MM_KnifeSkins.All[i].price, Is.GreaterThan(MM_KnifeSkins.All[i - 1].price));
            for (int i = 1; i < MM_GunSkins.All.Length; i++)
                Assert.That(MM_GunSkins.All[i].price, Is.GreaterThan(MM_GunSkins.All[i - 1].price));
            for (int i = 1; i < MM_SmokeStyles.All.Length; i++)
                Assert.That(MM_SmokeStyles.All[i].price, Is.GreaterThan(MM_SmokeStyles.All[i - 1].price));
            Assert.That(MM_KillEffects.All[0].price, Is.EqualTo(0));
            for (int i = 1; i < MM_KillEffects.All.Length; i++)
                Assert.That(MM_KillEffects.All[i].price, Is.GreaterThan(MM_KillEffects.All[i - 1].price));
            Assert.That(MM_Milestones.All.Length, Is.LessThan(64));
        }

        [Test]
        public void LongshotFliesFurtherForMurderers() {
            MM_ClassicTuning tuning = new();
            Assert.That(tuning.ThrowRangeFor(MM_Perk.Longshot), Is.GreaterThan(tuning.ThrowRangeFor(MM_Perk.None)));
            Assert.That(tuning.ThrowRangeFor(MM_Perk.Haste), Is.EqualTo(tuning.throwRange));
        }
    }
}
