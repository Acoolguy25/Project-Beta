using System.Collections.Generic;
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

        [Test]
        public void ARebirthDropsOnlyItsOwnPlotsRidingBricks() {
            var riding = new TY_RidingBricks<string>();
            riding.Add(new TY_RidingBrick<string>("ryan", 0, TY_LuckyTier.Cosmic, 12_600, 5f));
            riding.Add(new TY_RidingBrick<string>("ryan", 0, TY_LuckyTier.Gold, 800, 3f));
            riding.Add(new TY_RidingBrick<string>("guest", 1, TY_LuckyTier.Diamond, 2_900, 4f));
            riding.DropPlot(0);
            var arrived = new List<TY_RidingBrick<string>>();
            riding.TakeArrived(10f, arrived);
            Assert.AreEqual(1, arrived.Count, "the reborn plot's bricks are never paid");
            Assert.AreEqual("guest", arrived[0].owner);
            Assert.AreEqual(0, riding.Count);
        }

        [Test]
        public void BricksPayOnlyOnceTheyReachTheFurnace() {
            var riding = new TY_RidingBricks<string>();
            riding.Add(new TY_RidingBrick<string>("ryan", 0, TY_LuckyTier.Gold, 800, 3f));
            riding.Add(new TY_RidingBrick<string>("ryan", 0, TY_LuckyTier.Diamond, 2_900, 6f));
            var arrived = new List<TY_RidingBrick<string>>();
            riding.TakeArrived(4f, arrived);
            Assert.AreEqual(1, arrived.Count);
            Assert.AreEqual(TY_LuckyTier.Gold, arrived[0].tier);
            riding.TakeArrived(4.5f, arrived);
            Assert.AreEqual(0, arrived.Count, "nothing pays twice or early");
            riding.TakeArrived(6f, arrived);
            Assert.AreEqual(TY_LuckyTier.Diamond, arrived[0].tier);
        }
    }
}
