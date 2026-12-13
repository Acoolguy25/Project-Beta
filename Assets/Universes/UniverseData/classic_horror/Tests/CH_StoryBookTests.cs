using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>The story books (Crane's sermon book, Lily's drawings): one piece of each a night, read in order, kept by everyone present, never carried off.</summary>
    public sealed class CH_StoryBookTests {
        static CH_StoryBook Sermon => CH_StoryBooks.Sermon;
        static CH_StoryBook Lily => CH_StoryBooks.Lily;

        static CH_Night Night(int? page, int? drawing = null) {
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
                storyPieces = new[] {
                    page is int p ? new CH_Night.StoryPiece(CH_ItemKind.SermonPage, p, At(90)) : default,
                    drawing is int d ? new CH_Night.StoryPiece(CH_ItemKind.Drawing, d, At(95)) : default
                }.Where(piece => piece.kind != CH_ItemKind.Fuel).ToArray()
            });
            night.Enter(CH_Phase.Stranded);
            return night;
        }

        [Test] public void TheCrewReadsTheBookInOrder() {
            Assert.AreEqual(0, Sermon.PageForTonight(new[] { 0 }, 5), "A first night starts at page one.");
            Assert.AreEqual(3, Sermon.PageForTonight(new[] { 0b0111 }, 5));
            Assert.AreEqual(1, Sermon.PageForTonight(new[] { 0b1111, 0b0001 }, 5), "Nobody's next page is skipped.");
            Assert.AreEqual(2, Sermon.PageForTonight(new[] { 0b1011 }, 5), "A gap is filled before going on.");
            Assert.IsTrue(Sermon.IsValid(Sermon.PageForTonight(new int[0], 5)), "With nobody to read it, any page will do.");
        }

        [Test] public void AFinishedBookStillLeavesAPageOut() {
            int all = Sermon.AllPages;
            for (int seed = -20; seed < 20; seed++) {
                int page = Sermon.PageForTonight(new[] { all, all }, seed);
                Assert.IsTrue(Sermon.IsValid(page), $"seed {seed} gave page {page}");
            }
        }

        [Test] public void APageIsReadWhereItLiesAndThenGone() {
            CH_Night night = Night(4);
            CH_Night.Item page = night.PieceOf(CH_ItemKind.SermonPage);
            Assert.IsNotNull(page);
            Assert.AreEqual(CH_ItemState.Resting, page.State, "It lies out from the first act.");
            Assert.AreEqual(4, page.Page);
            Assert.IsFalse(night.IsObjective(page), "No arrow points at it.");
            Assert.IsFalse(night.CanTake(page));
            Assert.IsFalse(night.TryPickUp(1, page.Id, out _, out _), "A page is read, never carried.");
            Assert.IsTrue(night.TryRead(page.Id, out int read));
            Assert.AreEqual(4, read);
            Assert.AreEqual(CH_ItemState.Read, page.State);
            Assert.IsFalse(page.State.IsInWorld());
            Assert.IsFalse(night.TryRead(page.Id, out _), "It falls apart: nobody reads it twice.");
            night.Enter(CH_Phase.Choir);
            Assert.AreEqual(CH_ItemState.Read, page.State, "No act brings it back.");
        }

        [Test] public void ThePageIsReachedAtItsStakeNotAtItsFoot() {
            Vector3 foot = new(3f, 1f, 2f);
            Assert.AreEqual(foot.y + Sermon.ReachLift, CH_Night.ItemReachPoint(CH_ItemKind.SermonPage, foot).y, 1e-4f);
            Assert.AreEqual(foot.y + Lily.ReachLift, CH_Night.ItemReachPoint(CH_ItemKind.Drawing, foot).y, 1e-4f);
            Assert.AreEqual(foot.y + CH_Night.ItemReachLift, CH_Night.ItemReachPoint(CH_ItemKind.Fuel, foot).y, 1e-4f, "Other items are reached as before.");
        }

        [Test] public void OnlyAPageCanBeRead() {
            CH_Night night = Night(0);
            CH_Night.Item fuel = night.Items.First(item => item.Kind == CH_ItemKind.Fuel);
            Assert.IsFalse(night.TryRead(fuel.Id, out _));
            Assert.AreEqual(CH_ItemState.Resting, fuel.State);
        }

        [Test] public void ANightWithoutAPageHasNone() {
            Assert.IsNull(Night(null).PieceOf(CH_ItemKind.SermonPage));
            Assert.IsNull(Night(Sermon.Count).PieceOf(CH_ItemKind.SermonPage), "An index past the book is no page.");
        }

        [Test] public void NothingIsReadOnceTheNightIsOver() {
            CH_Night night = Night(2);
            night.Fail();
            Assert.IsFalse(night.TryRead(night.PieceOf(CH_ItemKind.SermonPage).Id, out _));
        }

        [Test] public void ANewPagePaysOnce() {
            var save = new CH_SaveData();
            Assert.IsTrue(save.ReadPage(Sermon, 5));
            Assert.IsFalse(save.ReadPage(Sermon, 5), "Reading a page again is no new page.");
            Assert.IsFalse(save.ReadPage(Sermon, -1));
            Assert.IsFalse(save.ReadPage(Sermon, Sermon.Count));
            Assert.IsFalse(save.ReadPage(null, 1));
            Assert.AreEqual(1 << 5, save.sermonPages);
            Assert.AreEqual(1 << 5, save.ToBroadcast().sermonPages, "The record carries the pages to the client.");
            Assert.IsTrue(save.ReadPage(Lily, 5), "The books are kept apart: Lily's drawing 6 is new.");
            Assert.AreEqual(1 << 5, save.lilyDrawings);
            Assert.AreEqual(1 << 5, save.ToBroadcast().Found(Lily));
            Assert.AreEqual(1 << 5, save.sermonPages);
        }

        [Test] public void ValidateDropsPagesThatDoNotExist() {
            var save = new CH_SaveData { sermonPages = -1, lilyDrawings = -1 };
            save.Validate();
            Assert.AreEqual(Sermon.AllPages, save.sermonPages);
            Assert.AreEqual(Lily.AllPages, save.lilyDrawings);
        }

        [Test] public void TheChoirBookShowsOnlyPagesRead() {
            List<string> none = CH_ChoirBook.Pages(0, 0, 0);
            Assert.IsFalse(none.Any(page => page.Contains(Sermon.Title.ToUpperInvariant())), "The book is a discovery: nothing before the first page.");
            List<string> two = CH_ChoirBook.Pages(0, 0, 0b101);
            Assert.AreEqual(CH_Story.SingerCount + 3, two.Count, "Two pages and the count line.");
            StringAssert.Contains("2 of 8", two[CH_Story.SingerCount], "The count heads the sermon section.");
            Assert.IsFalse(two.Any(page => page.Contains(Lily.Title.ToUpperInvariant())), "Lily's drawings stay a secret until one is seen.");
            List<string> drawn = CH_ChoirBook.Pages(0, 0, 0, 0b10);
            StringAssert.Contains("1 of 6", drawn[CH_Story.SingerCount]);
            StringAssert.Contains("DRAWING 2:", drawn.Last());
            StringAssert.Contains("PAGE I:", two[CH_Story.SingerCount + 1]);
            StringAssert.Contains("PAGE III:", two.Last());
            StringAssert.Contains("All 8", CH_ChoirBook.Pages(0, 0, Sermon.AllPages)[CH_Story.SingerCount]);
        }

        [Test] public void EveryPageFitsTheJournal() {
            for (int page = 0; page < Sermon.Count; page++) {
                string entry = Sermon.Entry(page);
                StringAssert.Contains(" / ", entry);
                Assert.Less(entry.Length, 320, "A page must fit the journal without scrolling.");
                Assert.AreEqual(page + 1, System.Array.IndexOf(new[] { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII" }, Sermon.Numeral(page)));
            }
            Assert.IsNull(Sermon.Entry(Sermon.Count));
            for (int page = 0; page < Lily.Count; page++) {
                Assert.Less(Lily.Entry(page).Length, 320, "A drawing's caption must fit the journal without scrolling.");
                Assert.AreEqual($"Drawing {page + 1}", Lily.Label(page));
            }
        }

        [Test] public void LilysDrawingWaitsForActTwoAndIsReadLikeAPage() {
            CH_Night night = Night(1, 3);
            CH_Night.Item drawing = night.PieceOf(CH_ItemKind.Drawing);
            Assert.AreEqual(CH_ItemState.Hidden, drawing.State, "It is put out with her music box, in Act II.");
            Assert.IsFalse(night.TryRead(drawing.Id, out _));
            night.Enter(CH_Phase.Choir);
            Assert.AreEqual(CH_ItemState.Resting, drawing.State);
            Assert.IsFalse(night.CanTake(drawing));
            Assert.IsFalse(night.IsObjective(drawing), "No arrow points at it.");
            Assert.IsTrue(night.TryRead(drawing.Id, out int read));
            Assert.AreEqual(3, read);
            Assert.AreEqual(CH_ItemState.Read, drawing.State);
            Assert.AreEqual(CH_ItemState.Resting, night.PieceOf(CH_ItemKind.SermonPage).State, "Reading one book leaves the other's piece alone.");
        }

        [Test] public void OnlyOnePiecePerBookLiesOut() {
            Pose At(float x) => new(new Vector3(x, 0f, 0f), Quaternion.identity);
            var layout = new CH_Night.Layout {
                boatPartSpots = new[] { At(10), At(20), At(30) }, relicSpots = new[] { At(40), At(50), At(60) }, musicBoxSpot = At(70), bellSpot = At(80),
                boatSlots = new[] { At(1), At(2), At(3), At(4) }, graves = Enumerable.Range(0, CH_Story.SingerCount).Select(i => At(100 + i)).ToArray(),
                lilyMarker = At(5), engine = At(6), bellLock = At(7),
                storyPieces = new[] { new CH_Night.StoryPiece(CH_ItemKind.Drawing, 0, At(90)), new CH_Night.StoryPiece(CH_ItemKind.Drawing, 1, At(91)),
                    new CH_Night.StoryPiece(CH_ItemKind.Fuel, 0, At(92)) }
            };
            var night = new CH_Night(3, layout);
            Assert.AreEqual(1, night.Items.Count(item => item.Kind == CH_ItemKind.Drawing));
            Assert.AreEqual(1, night.Items.Count(item => item.Kind == CH_ItemKind.Fuel), "A carried item is never a story piece.");
        }

        [Test] public void EveryPieceHasItsWritersVoiceLine() {
            var bank = UnityEditor.AssetDatabase.LoadAssetAtPath<CH_VoiceBank>("Assets/Universes/UniverseData/classic_horror/Data/VoiceBank.asset");
            Assert.IsNotNull(bank);
            foreach (CH_StoryBook book in CH_StoryBooks.All)
                for (int page = 0; page < book.Count; page++)
                    Assert.Greater(bank.Seconds(book.VoiceLine(page), 0f), 0.5f, $"{book.Title} {book.Label(page)}: {book.VoiceLine(page)} is not in the voice bank.");
            Assert.IsNull(Lily.VoiceLine(Lily.Count));
        }

        [Test] public void FinishingABookIsCompleteOnlyWithEveryPiece() {
            Assert.IsTrue(Lily.IsComplete(Lily.AllPages));
            Assert.IsFalse(Lily.IsComplete(Lily.AllPages & ~1));
            Assert.IsTrue(Sermon.IsComplete(-1), "Bits past the book do not matter.");
        }
    }
}
