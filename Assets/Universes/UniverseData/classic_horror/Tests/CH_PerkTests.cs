using NUnit.Framework;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>The shop's perks stay a modest edge: none of them lets an investigator outrun or ignore Father Crane.</summary>
    public sealed class CH_PerkTests {
        static readonly string[] All = {
            CH_PerkIds.SecondWind, CH_PerkIds.FleetFoot, CH_PerkIds.QuietSoles,
            CH_PerkIds.MuffledHands, CH_PerkIds.LastBreath, CH_PerkIds.KeenEye
        };

        [Test] public void NoPerkChangesNothing() {
            foreach (string none in new[] { CH_PerkIds.None, null, "perk_unknown" }) {
                CH_PerkEffects effects = CH_PerkEffects.Of(none);
                Assert.AreEqual(1f, effects.StaminaScale);
                Assert.AreEqual(0f, effects.SprintBonus);
                Assert.AreEqual(1f, effects.HearingScale);
                Assert.AreEqual(1f, effects.WorkNoiseScale);
                Assert.AreEqual(0, effects.ExtraLives);
                Assert.AreEqual(1f, effects.GlowScale);
            }
        }

        [Test] public void EachPerkChangesExactlyOneThing() {
            foreach (string id in All) {
                CH_PerkEffects e = CH_PerkEffects.Of(id);
                int changed = (e.StaminaScale != 1f ? 1 : 0) + (e.SprintBonus != 0f ? 1 : 0) + (e.HearingScale != 1f ? 1 : 0)
                    + (e.WorkNoiseScale != 1f ? 1 : 0) + (e.ExtraLives != 0 ? 1 : 0) + (e.GlowScale != 1f ? 1 : 0);
                Assert.AreEqual(1, changed, id);
            }
        }

        [Test] public void NoSprintOutrunsTheLastActsChase() {
            var tuning = new CH_MonsterTuning();
            float sprint = CH_MonsterTuning.InvestigatorSprintSpeed + CH_PerkEffects.Of(CH_PerkIds.FleetFoot).SprintBonus;
            Assert.Less(tuning.chaseSpeedByAct.z, sprint, "A sprint must still beat his chase for a while.");
            Assert.Less(sprint - tuning.chaseSpeedByAct.z, 2.5f, "A perk must not turn a chase into a stroll.");
        }

        [Test] public void PerksStayWithinTheirLimits() {
            Assert.LessOrEqual(CH_PerkEffects.Of(CH_PerkIds.SecondWind).StaminaScale, 1.5f);
            Assert.GreaterOrEqual(CH_PerkEffects.Of(CH_PerkIds.QuietSoles).HearingScale, 0.6f);
            Assert.GreaterOrEqual(CH_PerkEffects.Of(CH_PerkIds.MuffledHands).WorkNoiseScale, 0.6f);
            Assert.AreEqual(1, CH_PerkEffects.Of(CH_PerkIds.LastBreath).ExtraLives);
        }
    }
}
