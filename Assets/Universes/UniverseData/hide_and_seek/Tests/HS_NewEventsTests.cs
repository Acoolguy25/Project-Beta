using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Tests {
    /// <summary>The Freeze and Gold Rush map events (2026-11-29): their rules, tuning, hot-and-cold hint and saves.</summary>
    public sealed class HS_NewEventsTests {
        [Test]
        public void FreezeCountsSidewaysDriftOnly() {
            var from = new Vector3(10f, 2f, 10f);
            Assert.That(HS_RoundEnd.MovedDuringFreeze(from, from, 2.5f), Is.False, "stood still");
            Assert.That(HS_RoundEnd.MovedDuringFreeze(from, from + new Vector3(1.5f, 0f, 1.5f), 2.5f), Is.False, "a shuffle on the spot");
            Assert.That(HS_RoundEnd.MovedDuringFreeze(from, from + Vector3.up * 6f, 2.5f), Is.False, "a jump is not a move");
            Assert.That(HS_RoundEnd.MovedDuringFreeze(from, from + new Vector3(2.6f, 0f, 0f), 2.5f), Is.True, "walked off");
        }

        [Test]
        public void FreezePaysOnlyStillHidersASeekerCameNear() {
            Assert.That(HS_RoundEnd.HeldStillThroughFreeze(false, true, true), Is.True);
            Assert.That(HS_RoundEnd.HeldStillThroughFreeze(true, true, true), Is.False, "moved");
            Assert.That(HS_RoundEnd.HeldStillThroughFreeze(false, false, true), Is.False, "found meanwhile");
            Assert.That(HS_RoundEnd.HeldStillThroughFreeze(false, true, false), Is.False, "no seeker came near: a quiet corner pays nothing");
        }

        [Test]
        public void ASeekerIsNearWithinTheRangeOnly() {
            Assert.That(new HS_EventTuning().freezeNearRange, Is.LessThanOrEqualTo(30f), "near means a room or so, not across the house");
            var hider = new Vector3(0f, 0f, 0f);
            Assert.That(HS_RoundEnd.AnyWithin(hider, new List<Vector3>(), 40f), Is.False, "no seekers");
            Assert.That(HS_RoundEnd.AnyWithin(hider, new List<Vector3> { new(100f, 0f, 0f), new(30f, 0f, 20f) }, 40f), Is.True);
            Assert.That(HS_RoundEnd.AnyWithin(hider, new List<Vector3> { new(40f, 0f, 0f) }, 40f), Is.True, "the edge counts");
            Assert.That(HS_RoundEnd.AnyWithin(hider, new List<Vector3> { new(41f, 0f, 0f) }, 40f), Is.False);
        }

        [Test]
        public void EveryEventHasALengthAWeightAndADay() {
            var tuning = new HS_EventTuning();
            tuning.Validate();
            foreach (HS_RoundEvent kind in HS_RoundEvents.All) {
                Assert.That(tuning.SecondsOf(kind), Is.GreaterThan(0), kind.ToString());
                Assert.That(tuning.WeightOf(kind), Is.GreaterThan(0f), kind.ToString());
                Assert.That(HS_Daily.Title(kind), Is.Not.Empty, kind.ToString());
            }
            Assert.That(tuning.SecondsOf(HS_RoundEvent.None), Is.Zero);
            Assert.That(tuning.WeightOf(HS_RoundEvent.None), Is.Zero);
        }

        [Test]
        public void FreezeGraceAlwaysLeavesTimeToCatchMovers() {
            var tuning = new HS_EventTuning { freezeSeconds = 6, freezeGraceSeconds = 30f };
            tuning.Validate();
            Assert.That(tuning.freezeGraceSeconds, Is.LessThan(tuning.freezeSeconds));
        }

        [Test]
        public void AZeroWeightEventOnlyComesOnItsDay() {
            var tuning = new HS_EventTuning { chance = 1f, goldenWeight = 0f, featuredShare = 0f };
            var random = new System.Random(7);
            for (int i = 0; i < 500; i++)
                Assert.That(HS_RoundEvents.Pick(random, tuning, HS_RoundEvent.None), Is.Not.EqualTo(HS_RoundEvent.Golden));
            tuning.featuredShare = 1f;
            Assert.That(HS_RoundEvents.Pick(random, tuning, HS_RoundEvent.None, HS_RoundEvent.Golden), Is.EqualTo(HS_RoundEvent.Golden));
        }

        [Test]
        public void TheGoldPumpkinPaysDoubleOnGoldRushDay() {
            var scoring = new HS_ScoreTuning();
            Assert.That(HS_Daily.Pay(scoring.goldenPoints, HS_RoundEvent.Golden, HS_RoundEvent.Golden, HS_RoundEvent.Golden, 2), Is.EqualTo(scoring.goldenPoints * 2));
            Assert.That(HS_Daily.Pay(scoring.goldenPoints, HS_RoundEvent.Golden, HS_RoundEvent.Golden, HS_RoundEvent.Freeze, 2), Is.EqualTo(scoring.goldenPoints));
            Assert.That(scoring.goldenPoints, Is.GreaterThan(new HS_PumpkinTuning().collectPoints * 3), "worth more than a full bag's worth of grabs");
        }

        [Test]
        public void TheGoldPumpkinLightsFarFromEveryone() {
            var points = new List<Vector3> { new(0f, 0f, 0f), new(30f, 0f, 0f), new(100f, 0f, 0f) };
            var players = new List<Vector3> { new(5f, 0f, 0f) };
            int spot = HS_Pumpkins.PickSpot(points, new List<Vector3>(), players, 0f, new HS_EventTuning().goldenMinPlayerDistance, new System.Random(1));
            Assert.That(spot, Is.EqualTo(2));
        }

        [Test]
        public void HotAndColdFollowsDistance() {
            Assert.That(HS_Pumpkins.WarmthAt(10f, 25f, 60f), Is.EqualTo(HS_Warmth.Hot));
            Assert.That(HS_Pumpkins.WarmthAt(25f, 25f, 60f), Is.EqualTo(HS_Warmth.Hot), "the edge counts");
            Assert.That(HS_Pumpkins.WarmthAt(40f, 25f, 60f), Is.EqualTo(HS_Warmth.Warm));
            Assert.That(HS_Pumpkins.WarmthAt(90f, 25f, 60f), Is.EqualTo(HS_Warmth.Cold));
        }

        [Test]
        public void NewSaveFieldsRepairAndLoadFromOldDocuments() {
            var save = new HS_SaveData { goldenPumpkins = -1, goldenSnuffed = 2, freezesHeld = -5 };
            save.Validate();
            Assert.That(save.goldenPumpkins, Is.Zero);
            Assert.That(save.goldenSnuffed, Is.EqualTo(2));
            Assert.That(save.freezesHeld, Is.Zero);
            var old = JsonUtility.FromJson<HS_SaveData>("{\"roundsPlayed\":3,\"pumpkins\":2}");
            old.Validate();
            Assert.That(old.roundsPlayed, Is.EqualTo(3));
            Assert.That(old.goldenPumpkins + old.goldenSnuffed + old.freezesHeld, Is.Zero, "a document from before the events loads as zero");
        }
    }
}
