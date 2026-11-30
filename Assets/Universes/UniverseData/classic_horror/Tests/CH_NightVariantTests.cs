using NUnit.Framework;

namespace Universes.UniverseData.classic_horror.Tests {
    public sealed class CH_NightVariantTests {
        [Test] public void TheSameSeedIsAlwaysTheSameNight() {
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(CH_NightVariants.ForSeed(seed), CH_NightVariants.ForSeed(seed));
        }

        [Test] public void EveryVariantComesUpAndStillNightsAreMostCommon() {
            var counts = new int[CH_NightVariants.Count];
            for (int seed = 1; seed <= 2000; seed++) counts[(int)CH_NightVariants.ForSeed(seed)]++;
            foreach (int count in counts) Assert.Greater(count, 200, "Every variant should turn up regularly.");
            Assert.Greater(counts[(int)CH_NightVariant.Still], counts[(int)CH_NightVariant.Fog]);
        }

        [Test] public void AStillNightChangesNothingAndHarderNightsPayMore() {
            CH_VariantRules still = CH_NightVariants.Rules(CH_NightVariant.Still);
            Assert.AreEqual(1f, still.FogScale * still.SightScale * still.HushIntervalScale * still.HushSecondsScale * still.ScareIntervalScale * still.RewardScale);
            Assert.IsNull(CH_NightVariants.Title(CH_NightVariant.Still));
            foreach (var variant in new[] { CH_NightVariant.Fog, CH_NightVariant.Restless, CH_NightVariant.LongHush }) {
                Assert.Greater(CH_NightVariants.Rules(variant).RewardScale, 1f, variant.ToString());
                Assert.IsNotNull(CH_NightVariants.Title(variant));
            }
        }

        [Test] public void FogCostsHimSightButNeverMakesTheNightImpossible() {
            CH_VariantRules fog = CH_NightVariants.Rules(CH_NightVariant.Fog);
            Assert.Less(fog.SightScale, 1f);
            Assert.GreaterOrEqual(fog.SightScale, 0.6f);
            Assert.LessOrEqual(fog.FogScale, 2.2f, "A fog you cannot see a lantern through is not a night worth playing.");
        }

        [Test] public void OnlyTheFirstActCardCarriesTheNightsName() {
            StringAssert.Contains("FOG OFF THE WATER", CH_Story.ActCard(CH_Phase.Stranded, CH_NightVariant.Fog));
            StringAssert.DoesNotContain("FOG", CH_Story.ActCard(CH_Phase.Choir, CH_NightVariant.Fog));
            Assert.AreEqual("ACT I\nSTRANDED", CH_Story.ActCard(CH_Phase.Stranded));
        }
    }
}
