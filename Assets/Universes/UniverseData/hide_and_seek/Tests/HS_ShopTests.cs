using NUnit.Framework;

namespace Universes.UniverseData.hide_and_seek.Tests {
    public sealed class HS_ShopTests {
        [Test]
        public void IdsAreUniqueAcrossTheCatalog() {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (HS_PerkInfo perk in HS_Perks.All) Assert.IsTrue(seen.Add(perk.Id), perk.Id);
            foreach (HS_TrailInfo trail in HS_Cosmetics.Trails) Assert.IsTrue(seen.Add(trail.Id), trail.Id);
            foreach (HS_TitleInfo title in HS_Cosmetics.Titles) Assert.IsTrue(seen.Add(title.Id), title.Id);
        }

        [Test]
        public void EveryItemHasAPrice() {
            foreach (HS_PerkInfo perk in HS_Perks.All) Assert.Greater(perk.Price, 0, perk.Id);
            foreach (HS_TrailInfo trail in HS_Cosmetics.Trails) Assert.Greater(trail.Price, 0, trail.Id);
            foreach (HS_TitleInfo title in HS_Cosmetics.Titles) Assert.Greater(title.Price, 0, title.Id);
        }

        [Test]
        public void APerkOnlyWorksOnItsSide() {
            Assert.AreEqual(1.5f, HS_Perks.EffectOf("pumpkin_pouch", false).pumpkinPoints);
            Assert.AreEqual(1f, HS_Perks.EffectOf("pumpkin_pouch", true).pumpkinPoints, "a hider perk does nothing for a seeker");
            Assert.AreEqual(0.5f, HS_Perks.EffectOf("sharp_nose", true).radarScatter);
            Assert.AreEqual(1f, HS_Perks.EffectOf("sharp_nose", false).radarScatter);
            Assert.AreEqual(1.1f, HS_Perks.EffectOf("lucky_charm", true).points);
            Assert.AreEqual(1.1f, HS_Perks.EffectOf("lucky_charm", false).points);
        }

        [Test]
        public void UnknownOrEmptyPerksChangeNothing() {
            Assert.AreEqual(1f, HS_Perks.EffectOf(null, false).points);
            Assert.AreEqual(1f, HS_Perks.EffectOf("", true).cooldown);
            Assert.AreEqual(1f, HS_Perks.EffectOf("gone", true).cooldown);
        }

        [Test]
        public void ScaledPointsRoundAndNeverVanish() {
            Assert.AreEqual(12, HS_Perks.Scale(8, 1.5f));
            Assert.AreEqual(1, HS_Perks.Scale(1, 0.1f), "a payment never rounds to nothing");
            Assert.AreEqual(0, HS_Perks.Scale(0, 2f));
        }

        [Test]
        public void TitlesGoBeforeTheName() {
            Assert.AreEqual("Sleuth Sam", HS_Cosmetics.WithTitle("title_sleuth", "Sam"));
            Assert.AreEqual("Sam", HS_Cosmetics.WithTitle("nope", "Sam"));
            Assert.AreEqual("Sam", HS_Cosmetics.WithTitle(null, "Sam"));
        }
    }
}
