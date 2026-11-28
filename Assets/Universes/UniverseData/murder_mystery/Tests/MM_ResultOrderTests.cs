using NUnit.Framework;

namespace Universes.UniverseData.murder_mystery.Tests {
    public sealed class MM_ResultOrderTests {
        static MM_ResultEntry Entry(string name, MM_Role role, bool player = false, bool hero = false, int coins = 0) =>
            new() { name = name, role = role, isPlayer = player, hero = hero, coins = coins };

        [Test]
        public void BigRolesAndPlayersComeFirst() {
            MM_ResultEntry[] entries = {
                Entry("npc", MM_Role.Innocent), Entry("you", MM_Role.Innocent, player: true),
                Entry("hero", MM_Role.Sheriff, hero: true), Entry("killer", MM_Role.Murderer),
                Entry("sheriff", MM_Role.Sheriff), Entry("rich", MM_Role.Innocent, coins: 3),
            };
            Assert.That(MM_ResultOrder.Order(entries), Is.EqualTo(new[] { 3, 4, 2, 1, 5, 0 }));
        }

        [Test]
        public void EqualRanksKeepTheirOrder() {
            MM_ResultEntry[] entries = { Entry("a", MM_Role.Innocent), Entry("b", MM_Role.Innocent), Entry("c", MM_Role.Innocent) };
            Assert.That(MM_ResultOrder.Order(entries), Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void YourRowIsFoundByIndexEvenWhenAnNpcSharesYourName() {
            MM_ResultEntry[] entries = { Entry("Ada", MM_Role.Innocent), Entry("Ada", MM_Role.Innocent, player: true) };
            const int yourEntry = 1;
            int[] order = MM_ResultOrder.Order(entries);
            int yourRow = System.Array.IndexOf(order, yourEntry);
            Assert.That(yourRow, Is.EqualTo(0), "the player outranks the NPC that shares the name");
            Assert.That(entries[order[yourRow]].isPlayer, Is.True);
        }

        [Test]
        public void NoEntriesIsAnEmptyTable() {
            Assert.That(MM_ResultOrder.Order(null), Is.Empty);
        }
    }
}
