using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Universes.UniverseData.murder_mystery.Tests {
    public sealed class MM_AliasDeckTests {
        static MM_AliasDeck Deck(string list, int seed = 3) {
            Random rng = new(seed);
            return new MM_AliasDeck(list, rng.Next);
        }

        [Test]
        public void ARoundNeverDealsTheSameAliasTwice() {
            MM_AliasDeck deck = Deck("Ana\nBo\nCy\nDee\nEd\nFay\nGus\nHal");
            for (int round = 0; round < 50; round++) {
                deck.Shuffle();
                HashSet<string> dealt = new();
                for (int i = 0; i < deck.Count; i++)
                    Assert.That(dealt.Add(deck.Next()), Is.True, $"Round {round} dealt an alias twice.");
            }
        }

        [Test]
        public void BlankLinesSpacesAndRepeatsAreDropped() {
            MM_AliasDeck deck = Deck("Ana\r\n\r\n  Bo \nAna\n\n");
            Assert.That(deck.Count, Is.EqualTo(2));
            HashSet<string> dealt = new() { deck.Next(), deck.Next() };
            Assert.That(dealt, Is.EquivalentTo(new[] { "Ana", "Bo" }));
        }

        [Test]
        public void AnEmptyDeckReshufflesOrFallsBack() {
            MM_AliasDeck deck = Deck("Ana\nBo");
            for (int i = 0; i < 5; i++)
                Assert.That(deck.Next(), Is.EqualTo("Ana").Or.EqualTo("Bo"));
            Assert.That(Deck(string.Empty).Next(), Is.EqualTo(MM_AliasDeck.FallbackAlias));
            Assert.That(Deck(null).Next(), Is.EqualTo(MM_AliasDeck.FallbackAlias));
        }

        [Test]
        public void NamesThatSpellASwearWordAreLeftOut() {
            MM_AliasDeck deck = Deck("Shitorl\nAna\nVorSHITh");
            Assert.That(deck.Count, Is.EqualTo(1));
            Assert.That(deck.Next(), Is.EqualTo("Ana"));
        }
    }
}
