using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>After a catch he comes up again far from everyone, never beside the crew.</summary>
    public sealed class CH_RetreatTests {
        static Vector3 At(float x, float z = 0f) => new(x, 0f, z);

        [Test] public void HeRisesWhereTheNearestInvestigatorIsFurthest() {
            var spots = new[] { At(10), At(200), At(120, 120) };
            var crew = new[] { At(0), At(190) };
            Assert.AreEqual(2, CH_Retreat.Pick(spots, crew, 60f), "The far spot beside one investigator loses to one away from both.");
        }

        [Test] public void NowhereFarEnoughMeansHeStays() {
            Assert.AreEqual(-1, CH_Retreat.Pick(new[] { At(30), At(-40) }, new[] { At(0) }, 60f));
            Assert.AreEqual(-1, CH_Retreat.Pick(new Vector3[0], new[] { At(0) }, 60f));
        }

        [Test] public void TheBreatherOutlastsTheRespawnShield() {
            var tuning = new CH_MonsterTuning();
            // A caught investigator comes back shielded (CH_ServerRunner.OnCharacterAdded); the calm has to cover that and the
            // walk back to the crew, or he is waiting for them again.
            Assert.Greater(tuning.calmAfterCatchSeconds, CH_Night.RespawnShieldSeconds + tuning.feedSeconds);
            Assert.Greater(tuning.retreatMinimumDistance, tuning.sprintHearingRange, "He comes up out of earshot of a sprint.");
        }

        [Test] public void WithNobodyLeftAnySpotWillDo() {
            Assert.AreEqual(0, CH_Retreat.Pick(new[] { At(5), At(6) }, new Vector3[0], 60f));
        }
    }
}
