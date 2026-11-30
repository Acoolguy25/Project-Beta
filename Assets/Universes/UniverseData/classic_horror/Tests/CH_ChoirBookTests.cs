using NUnit.Framework;

namespace Universes.UniverseData.classic_horror.Tests {
    public sealed class CH_ChoirBookTests {
        [Test] public void ANewInvestigatorHasFiveSealedPages() {
            var pages = CH_ChoirBook.Pages(0, 0);
            Assert.AreEqual(CH_Story.SingerCount, pages.Count);
            foreach (string page in pages) StringAssert.Contains("Sing for them", page);
            Assert.AreEqual(0, CH_ChoirBook.PagesRead(0, 0));
        }

        [Test] public void AMetSingerOpensOnlyTheirOwnPage() {
            var pages = CH_ChoirBook.Pages(1 << 2, 0);
            StringAssert.StartsWith("RUTH ELLERY /", pages[2]);
            StringAssert.DoesNotContain("Sing for them", pages[2]);
            StringAssert.Contains("Sing for them", pages[0]);
            Assert.AreEqual(1, CH_ChoirBook.PagesRead(1 << 2, 0));
        }

        [Test] public void EndingsAddPagesAfterTheSingers() {
            int seen = (1 << CH_Story.EndingTrue) | (1 << CH_Story.EndingDrowned);
            var pages = CH_ChoirBook.Pages(0, seen);
            Assert.AreEqual(CH_Story.SingerCount + 2, pages.Count);
            Assert.AreEqual(2, CH_ChoirBook.PagesRead(0, seen));
        }

        [Test] public void TheContentsPageCountsWhatIsOpen() {
            string contents = CH_ChoirBook.Contents(0b10110, 1 << CH_Story.EndingTrue, 0b111);
            StringAssert.StartsWith(CH_ChoirBook.Title + " / ", contents);
            StringAssert.Contains("Crane's choir was five voices. Over your nights you have met three of them.", contents);
            StringAssert.Contains("three ways a night here can end, and you have seen one.", contents);
            StringAssert.Contains("Crane wrote eight pages of sermons, and three have come back to you.", contents);
        }

        [Test] public void AFreshBookSaysNoneRatherThanZero() {
            string contents = CH_ChoirBook.Contents(0, 0, 0);
            StringAssert.Contains("you have met none of them", contents);
            StringAssert.Contains("you have seen none", contents);
            StringAssert.Contains("none have come back to you", contents);
            StringAssert.DoesNotContain("0", contents);
        }

        [Test] public void EveryPageIsAHeadingAndText() {
            foreach (string page in CH_ChoirBook.Pages(31, 14)) {
                Assert.IsNotNull(page);
                StringAssert.Contains(" / ", page);
                Assert.Less(page.Length, 320, "A page must fit the journal without scrolling.");
            }
        }
    }
}
