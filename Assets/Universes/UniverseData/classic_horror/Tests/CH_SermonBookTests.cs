using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>Crane's sermon book: one page a night, read in order, kept by everyone present, and never carried off.</summary>
    public sealed class CH_SermonBookTests {
        static CH_Night Night(int? page) {
            Pose At(float x) => new(new Vector3(x, 0f, 0f), Quaternion.identity);
            var night = new CH_Night(7, new CH_Night.Layout {
                boatPartSpots = new[] { At(10), At(20), At(30) },
                relicSpots = new[] { At(40), At(50), At(60) },
                musicBoxSpot = At(70),
                bellSpot = At(80),
                boatSlots = new[] { At(1), At(2), At(3), At(4) },
                graves = Enumerable.Range(0, CH_Story.SingerCount).Select(i => At(100 + i)).ToArray(),
                lilyMarker = At(5),
                engine = At(6),
                bellLock = At(7),
                sermonPage = page,
                sermonPageSpot = At(90)
            });
            night.Enter(CH_Phase.Stranded);
            return night;
        }

        [Test] public void TheCrewReadsTheBookInOrder() {
            Assert.AreEqual(0, CH_SermonBook.PageForTonight(new[] { 0 }, 5), "A first night starts at page one.");
            Assert.AreEqual(3, CH_SermonBook.PageForTonight(new[] { 0b0111 }, 5));
            Assert.AreEqual(1, CH_SermonBook.PageForTonight(new[] { 0b1111, 0b0001 }, 5), "Nobody's next page is skipped.");
            Assert.AreEqual(2, CH_SermonBook.PageForTonight(new[] { 0b1011 }, 5), "A gap is filled before going on.");
            Assert.IsTrue(CH_SermonBook.IsValid(CH_SermonBook.PageForTonight(new int[0], 5)), "With nobody to read it, any page will do.");
        }

        [Test] public void AFinishedBookStillLeavesAPageOut() {
            int all = CH_SermonBook.AllPages;
            for (int seed = -20; seed < 20; seed++) {
                int page = CH_SermonBook.PageForTonight(new[] { all, all }, seed);
                Assert.IsTrue(CH_SermonBook.IsValid(page), $"seed {seed} gave page {page}");
            }
        }

        [Test] public void APageIsReadWhereItLiesAndThenGone() {
            CH_Night night = Night(4);
            CH_Night.Item page = night.SermonPage;
            Assert.IsNotNull(page);
            Assert.AreEqual(CH_ItemState.Resting, page.State, "It lies out from the first act.");
            Assert.AreEqual(4, page.Page);
            Assert.IsFalse(night.IsObjective(page), "No arrow points at it.");
            Assert.IsFalse(night.CanTake(page));
            Assert.IsFalse(night.TryPickUp(1, page.Id, out _, out _), "A page is read, never carried.");
            Assert.IsTrue(night.TryRead(page.Id, out int read));
            Assert.AreEqual(4, read);
            Assert.AreEqual(CH_ItemState.Hidden, page.State);
            Assert.IsFalse(night.TryRead(page.Id, out _), "It falls apart: nobody reads it twice.");
            night.Enter(CH_Phase.Choir);
            Assert.AreEqual(CH_ItemState.Hidden, page.State, "No act brings it back.");
        }

        [Test] public void ThePageIsReachedAtItsStakeNotAtItsFoot() {
            Vector3 foot = new(3f, 1f, 2f);
            Assert.AreEqual(foot.y + CH_Night.SermonPageReachLift, CH_Night.ItemReachPoint(CH_ItemKind.SermonPage, foot).y, 1e-4f);
            Assert.AreEqual(foot.y + CH_Night.ItemReachLift, CH_Night.ItemReachPoint(CH_ItemKind.Fuel, foot).y, 1e-4f, "Other items are reached as before.");
        }

        [Test] public void OnlyAPageCanBeRead() {
            CH_Night night = Night(0);
            CH_Night.Item fuel = night.Items.First(item => item.Kind == CH_ItemKind.Fuel);
            Assert.IsFalse(night.TryRead(fuel.Id, out _));
            Assert.AreEqual(CH_ItemState.Resting, fuel.State);
        }

        [Test] public void ANightWithoutAPageHasNone() {
            Assert.IsNull(Night(null).SermonPage);
            Assert.IsNull(Night(CH_SermonBook.Count).SermonPage, "An index past the book is no page.");
        }

        [Test] public void NothingIsReadOnceTheNightIsOver() {
            CH_Night night = Night(2);
            night.Fail();
            Assert.IsFalse(night.TryRead(night.SermonPage.Id, out _));
        }

        [Test] public void ANewPagePaysOnce() {
            var save = new CH_SaveData();
            Assert.IsTrue(save.ReadSermonPage(5));
            Assert.IsFalse(save.ReadSermonPage(5), "Reading a page again is no new page.");
            Assert.IsFalse(save.ReadSermonPage(-1));
            Assert.IsFalse(save.ReadSermonPage(CH_SermonBook.Count));
            Assert.AreEqual(1 << 5, save.sermonPages);
            Assert.AreEqual(1 << 5, save.ToBroadcast().sermonPages, "The record carries the pages to the client.");
        }

        [Test] public void ValidateDropsPagesThatDoNotExist() {
            var save = new CH_SaveData { sermonPages = -1 };
            save.Validate();
            Assert.AreEqual(CH_SermonBook.AllPages, save.sermonPages);
        }

        [Test] public void TheChoirBookShowsOnlyPagesRead() {
            List<string> none = CH_ChoirBook.Pages(0, 0, 0);
            Assert.IsFalse(none.Any(page => page.Contains(CH_SermonBook.Title.ToUpperInvariant())), "The book is a discovery: nothing before the first page.");
            List<string> two = CH_ChoirBook.Pages(0, 0, 0b101);
            Assert.AreEqual(CH_Story.SingerCount + 3, two.Count, "Two pages and the count line.");
            StringAssert.Contains("2 of 8", two[CH_Story.SingerCount], "The count heads the sermon section.");
            StringAssert.Contains("PAGE I:", two[CH_Story.SingerCount + 1]);
            StringAssert.Contains("PAGE III:", two.Last());
            StringAssert.Contains("All 8", CH_ChoirBook.Pages(0, 0, CH_SermonBook.AllPages)[CH_Story.SingerCount]);
        }

        [Test] public void EveryPageFitsTheJournal() {
            for (int page = 0; page < CH_SermonBook.Count; page++) {
                string entry = CH_SermonBook.Entry(page);
                StringAssert.Contains(" / ", entry);
                Assert.Less(entry.Length, 320, "A page must fit the journal without scrolling.");
                Assert.AreEqual(page + 1, System.Array.IndexOf(new[] { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII" }, CH_SermonBook.Numeral(page)));
            }
            Assert.IsNull(CH_SermonBook.Entry(CH_SermonBook.Count));
        }
    }
}
