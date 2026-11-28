using System;
using NUnit.Framework;

namespace Universes.UniverseData.hide_and_seek.Tests {
    /// <summary>
    /// Keeps the game's player-facing words short (Ryan, 2026-11-28: "everything should have less text"): unlock
    /// cards, ability blurbs, challenge lines, the daily twist and refusals stay a few words, not sentences.
    /// </summary>
    public sealed class HS_TextBudgetTests {
        /// <summary>Longest line a player reads at a glance on a card or a chip.</summary>
        const int MaxChars = 28;

        static void AssertShort(string text, string what) {
            Assert.That(text, Is.Not.Null.And.Not.Empty, what);
            Assert.That(text.Length, Is.LessThanOrEqualTo(MaxChars), $"{what}: \"{text}\" is {text.Length} characters");
            Assert.That(text.TrimEnd().EndsWith(".", StringComparison.Ordinal), Is.False, $"{what}: \"{text}\" reads like a sentence");
        }

        [Test]
        public void UnlockAndAbilityBlurbsAreAFewWords() {
            foreach (var unlock in HS_Retention.Unlocks) AssertShort(unlock.description, unlock.id);
            foreach (HS_Ability ability in Enum.GetValues(typeof(HS_Ability))) {
                var info = HS_Abilities.Info(ability);
                if (info.IsValid) AssertShort(info.Description, ability.ToString());
            }
        }

        [Test]
        public void ChallengeLinesAreAFewWords() {
            foreach (var challenge in HS_Retention.Challenges) AssertShort(challenge.Describe(), challenge.id);
        }

        [Test]
        public void TheDailyTwistAndRefusalsAreShort() {
            foreach (HS_RoundEvent kind in Enum.GetValues(typeof(HS_RoundEvent)))
                if (kind != HS_RoundEvent.None) AssertShort(HS_Daily.Describe(kind), kind.ToString());
            foreach (HS_Phase phase in Enum.GetValues(typeof(HS_Phase)))
            foreach (HS_Role role in Enum.GetValues(typeof(HS_Role))) {
                string refusal = HS_Rules.TauntRefusal(phase, role, 0f, 0);
                if (refusal != null) AssertShort(refusal, $"taunt {phase}/{role}");
                foreach (HS_Ability ability in Enum.GetValues(typeof(HS_Ability)))
                foreach (bool unlocked in new[] { false, true }) {
                    string use = HS_Abilities.Refusal(phase, role, ability, unlocked, 5f);
                    if (use != null) AssertShort(use, $"ability {ability} {phase}/{role}/{unlocked}");
                }
                foreach (bool open in new[] { false, true }) {
                    string door = HS_Doors.Refusal(phase, role, open);
                    if (door != null) AssertShort(door, $"door {phase}/{role}/{open}");
                }
            }
        }
    }
}
