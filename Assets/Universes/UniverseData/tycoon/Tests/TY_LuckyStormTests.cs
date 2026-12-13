using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Tests {
    public class TY_LuckyStormTests {
        [Test]
        public void StormBricksComeFarMoreOftenThanEverydayOnes() {
            var storm = new TY_LuckyStorm();
            var everyday = new TY_LuckyBricks();
            Assert.Less(storm.BrickWait(1f) * 4f, everyday.Wait(0f), "a storm drops several bricks in the time a plot normally waits for one");
            Assert.AreEqual(storm.brickInterval.x, storm.BrickWait(0f), 1e-4f);
        }

        [Test]
        public void StormOddsFavourTheRarerTiers() {
            var storm = new TY_LuckyStorm();
            var everyday = new TY_LuckyBricks();
            float stormGold = storm.weights.x / (storm.weights.x + storm.weights.y + storm.weights.z);
            float everydayGold = everyday.weights.x / (everyday.weights.x + everyday.weights.y + everyday.weights.z);
            Assert.Less(stormGold, everydayGold);
            Assert.AreEqual(TY_LuckyTier.Gold, storm.Roll(0f));
            Assert.AreEqual(TY_LuckyTier.Cosmic, storm.Roll(1f));
        }

        [Test]
        public void RunsForItsDurationThenWaitsAtLeastTheShortestInterval() {
            var storm = new TY_LuckyStorm { interval = new Vector2(100f, 200f), duration = 25f };
            storm.Schedule(0f, 0f);
            Assert.AreEqual(TY_EventChange.Started, storm.Tick(100f, 0f, true));
            Assert.AreEqual(5f, storm.Remaining(120f), 1e-4f);
            Assert.AreEqual(TY_EventChange.Ended, storm.Tick(125f, 0f, true));
            Assert.AreEqual(225f, storm.NextAt, 1e-4f);
        }

        [Test]
        public void ValidateRepairsBrokenTuning() {
            var storm = new TY_LuckyStorm { brickInterval = new Vector2(0f, -1f), weights = Vector3.zero, duration = 0f };
            storm.Validate();
            Assert.GreaterOrEqual(storm.brickInterval.x, 0.5f);
            Assert.GreaterOrEqual(storm.brickInterval.y, storm.brickInterval.x);
            Assert.AreEqual(TY_LuckyTier.Gold, storm.Roll(0.5f));
            Assert.GreaterOrEqual(storm.duration, 1f);
        }
    }
}
