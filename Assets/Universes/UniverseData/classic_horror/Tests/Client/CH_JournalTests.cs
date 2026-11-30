using NUnit.Framework;
using Universes.UniverseData.classic_horror.Client;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>The field journal opens on what is new, starts each night on its first page, and never cries wolf.</summary>
    public sealed class CH_JournalTests {
        const string Book = "THE CHOIR BOOK / Singers met: 1 of 5", Page = "PAGE II / The ferry will bring more.";

        [Test] public void TheFirstPagesOfANightAreNoNews() {
            var pages = new CH_JournalPages();
            Assert.IsFalse(pages.Set(new[] { "TONIGHT / Nothing yet.", Book }, announce: true), "Opening the night is not an announcement.");
            Assert.AreEqual(0, pages.Open(), "The reader starts on tonight's first page.");
            Assert.IsFalse(pages.HasUnread);
        }

        [Test] public void APageInsertedAheadIsWhatOpens() {
            var pages = new CH_JournalPages();
            pages.Set(new[] { "TONIGHT / MARA  Check the houses.", Book }, announce: true);
            pages.Open();
            pages.Turn(1);
            Assert.IsTrue(pages.Set(new[] { Page, "TONIGHT / MARA  Check the houses.", Book }, announce: true), "A sermon page is news.");
            Assert.AreEqual(0, pages.Open(), "The new page heads the journal, so that is where it opens, not at the end.");
        }

        [Test] public void AGrowingLogPageCountsAsNew() {
            var pages = new CH_JournalPages();
            pages.Set(new[] { "TONIGHT / one", Book }, announce: true);
            pages.Open();
            Assert.IsTrue(pages.Set(new[] { "TONIGHT / one\ntwo", Book }, announce: true));
            Assert.AreEqual(0, pages.Open());
        }

        [Test] public void TonightsPageStaysNewWhenTheSaveBringsItToo() {
            var pages = new CH_JournalPages();
            pages.Set(new[] { "TONIGHT / one", Book }, announce: true);
            pages.Open();
            Assert.IsTrue(pages.Set(new[] { Page, "TONIGHT / one", Book }, announce: true), "The page message announces it.");
            Assert.IsFalse(pages.Set(new[] { Page, "TONIGHT / one", Book, Page + " (book)" }, announce: false), "The save's silent update...");
            Assert.IsTrue(pages.HasUnread, "...does not count tonight's page as read.");
            Assert.AreEqual(0, pages.Open(), "The journal opens on it.");
        }

        [Test] public void TheReaderKeepsTheirPageWhenOneIsInsertedAhead() {
            var pages = new CH_JournalPages();
            pages.Set(new[] { "TONIGHT / one", Book }, announce: true);
            pages.Open();
            pages.Turn(1);
            pages.Set(new[] { Page, "TONIGHT / one", Book }, announce: true);
            Assert.AreEqual(2, pages.Current, "Still on the Choir Book, now one page further in.");
        }

        [Test] public void ASilentUpdateIsReadAlready() {
            var pages = new CH_JournalPages();
            pages.Set(new[] { "TONIGHT / one" }, announce: true);
            pages.Open();
            Assert.IsFalse(pages.Set(new[] { "TONIGHT / one", Book }, announce: false), "The Choir Book arriving from the save is no news.");
            Assert.IsFalse(pages.HasUnread);
        }

        [Test] public void ANewNightStartsOnPageOneWithNoBadgeLeftOver() {
            var pages = new CH_JournalPages();
            string[] first = { "TONIGHT / a", "TONIGHT / b", "TONIGHT / c", "TONIGHT / d", Book };
            pages.Set(first, announce: true);
            pages.Open();
            pages.Turn(3);
            Assert.AreEqual(3, pages.Current);
            pages.NewNight();
            Assert.AreEqual(0, pages.Current, "Last night's page is not where tonight opens.");
            Assert.IsFalse(pages.Set(new[] { "TONIGHT / Nothing yet.", Book }, announce: true), "Tonight's first page is no news either.");
            Assert.AreEqual(0, pages.Open());
            pages.Turn(10);
            Assert.AreEqual(1, pages.Current, "Turning stops at the last page.");
            pages.Turn(-10);
            Assert.AreEqual(0, pages.Current);
        }

        [Test] public void TheLockReadsInWordsFromSilentToCatching() {
            Assert.AreEqual("Silent", CH_PuzzlePanel.LockReadout(false, 0.1f, 0.7f, 0.35f));
            Assert.AreEqual("Faint", CH_PuzzlePanel.LockReadout(false, 0.5f, 0.7f, 0.35f));
            Assert.AreEqual("Near", CH_PuzzlePanel.LockReadout(false, 0.9f, 0.7f, 0.35f));
            Assert.AreEqual("Catching", CH_PuzzlePanel.LockReadout(true, 0.2f, 0.7f, 0.35f), "Catching wins whatever the warmth.");
        }
    }
}
