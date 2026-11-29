using NUnit.Framework;

namespace Universes.UniverseData.tycoon.Tests {
    public class TY_LuckyBrickTests {
        [Test]
        public void RollsFollowTheWeightsAndRarerTiersPayMore() {
            var lucky = new TY_LuckyBricks();
            Assert.AreEqual(TY_LuckyTier.Gold, lucky.Roll(0f));
            Assert.AreEqual(TY_LuckyTier.Cosmic, lucky.Roll(1f));
            float goldShare = lucky.weights.x / (lucky.weights.x + lucky.weights.y + lucky.weights.z);
            Assert.AreEqual(TY_LuckyTier.Diamond, lucky.Roll(goldShare + 0.01f));
            long gold = lucky.Reward(100, TY_LuckyTier.Gold), diamond = lucky.Reward(100, TY_LuckyTier.Diamond), cosmic = lucky.Reward(100, TY_LuckyTier.Cosmic);
            Assert.Less(gold, diamond);
            Assert.Less(diamond, cosmic);
            Assert.GreaterOrEqual(lucky.Reward(0, TY_LuckyTier.Gold), lucky.minimum, "a fresh plot still gets the floor");
        }

        [Test]
        public void TheyStartAtTheFirstRebirthAndStayASideBonus() {
            var lucky = new TY_LuckyBricks();
            Assert.IsFalse(lucky.UnlockedAt(0));
            Assert.IsTrue(lucky.UnlockedAt(1));
            Assert.That(lucky.IncomeShare, Is.InRange(0.05f, 0.3f), "a bonus on top of the factory, not a second factory");
        }

        [Test]
        public void ABrickRidesFromItsDropperToTheFurnace() {
            for (int i = 0; i < TY_Catalog.Count; i++) {
                if (TY_Catalog.Items[i].kind != TY_ItemKind.Dropper) continue;
                float seconds = TY_LuckyBricks.TravelSeconds(i);
                Assert.Greater(seconds, 0f, TY_Catalog.Items[i].name);
                Assert.LessOrEqual(seconds, TY_Catalog.BeltExit / TY_Catalog.BeltSpeed);
            }
        }
    }
}
