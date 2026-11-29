using NUnit.Framework;

namespace Universes.UniverseData.murder_mystery.Tests {
    public class MM_MapTests {
        [Test]
        public void EveryMapHasAnEntryInItsOwnSlot() {
            Assert.That(MM_Maps.Count, Is.EqualTo(System.Enum.GetValues(typeof(MM_MapId)).Length));
            for (int i = 0; i < MM_Maps.Count; i++) {
                Assert.That((int)MM_Maps.All[i].id, Is.EqualTo(i));
                Assert.That(MM_Maps.All[i].name, Is.Not.Empty);
            }
        }

        [Test]
        public void TheVoteWinnerIsPlayed() {
            Assert.That(MM_Maps.Choose(MM_MapId.Mansion, (int)MM_MapId.Hotel), Is.EqualTo(MM_MapId.Hotel));
            Assert.That(MM_Maps.Choose(MM_MapId.Mansion, (int)MM_MapId.Mansion), Is.EqualTo(MM_MapId.Mansion));
        }

        [Test]
        public void NoVotesOrATieMovesToTheNextMap() {
            Assert.That(MM_Maps.Choose(MM_MapId.Mansion, -1), Is.EqualTo(MM_MapId.Hotel));
            Assert.That(MM_Maps.Choose(MM_MapId.Hotel, -1), Is.EqualTo(MM_MapId.Mansion));
        }

        [Test]
        public void APinnedMapBeatsTheVote() {
            Assert.That(MM_Maps.Choose(MM_MapId.Mansion, (int)MM_MapId.Mansion, (int)MM_MapId.Hotel), Is.EqualTo(MM_MapId.Hotel));
        }

        [Test]
        public void AnOutOfRangeVoteOrPinIsIgnored() {
            Assert.That(MM_Maps.Choose(MM_MapId.Hotel, 99, 42), Is.EqualTo(MM_MapId.Mansion));
            Assert.That(MM_Maps.IsValid(-1), Is.False);
            Assert.That(MM_Maps.IsValid(MM_Maps.Count), Is.False);
        }

        [Test]
        public void VoteOptionsAreTheMapNamesInOrder() {
            string[] options = MM_Maps.VoteOptions();
            Assert.That(options, Has.Length.EqualTo(MM_Maps.Count));
            Assert.That(options[(int)MM_MapId.Hotel], Is.EqualTo(MM_Maps.NameOf(MM_MapId.Hotel)));
        }
    }
}
