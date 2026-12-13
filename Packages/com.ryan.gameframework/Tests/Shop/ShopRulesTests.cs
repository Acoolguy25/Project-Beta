using System.Linq;
using NUnit.Framework;

namespace RyanAssets.Shop.Tests {
    /// <summary>EditMode tests of the pure shop rules: buying ranks, equipping into slots, repairing saves.</summary>
    public class ShopRulesTests {
        static readonly ShopCatalog Catalog = new(
            new[] { new ShopSlot("skin", "Skins", "star"), new ShopSlot("ability", "Abilities", "bolt", 2) },
            new[] {
                new ShopItem("plain", "skin", "Plain", "", "", 0),
                new ShopItem("gold", "skin", "Gold", "", "", 100),
                new ShopItem("jade", "skin", "Jade", "", "", 250) { MinLevel = 5 },
                new ShopItem("strike", "ability", "Strike", "", "", 100, 200, 300),
                new ShopItem("repair", "ability", "Repair", "", "", 50),
                new ShopItem("rally", "ability", "Rally", "", "", 50),
                new ShopItem("crown", "skin", "Crown", "", "", 0) { EarnedBy = "Win once" },
            });

        static ShopInventorySave Fresh() {
            var save = new ShopInventorySave();
            ShopRules.Repair(Catalog, save);
            return save;
        }

        [Test]
        public void Repair_WearsTheFreeSkinAndOwnsIt() {
            ShopInventorySave save = Fresh();
            Assert.AreEqual(new[] { "plain" }, save.equipped.ToArray());
            Assert.AreEqual(1, ShopRules.RankOf(save, Catalog.TryGet("plain", out ShopItem plain) ? plain : null));
        }

        [Test]
        public void Buy_SpendsGoldAndGrantsTheItem() {
            ShopInventorySave save = Fresh();
            ulong gold = 150;
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, "gold", ref gold));
            Assert.AreEqual(50UL, gold);
            Catalog.TryGet("gold", out ShopItem item);
            Assert.AreEqual(1, ShopRules.RankOf(save, item));
            Assert.AreEqual(ShopResult.MaxRank, ShopRules.TryBuy(Catalog, save, "gold", ref gold));
        }

        [Test]
        public void Buy_RefusesWithoutGoldAndChangesNothing() {
            ShopInventorySave save = Fresh();
            ulong gold = 99;
            Assert.AreEqual(ShopResult.NotEnoughGold, ShopRules.TryBuy(Catalog, save, "gold", ref gold));
            Assert.AreEqual(99UL, gold);
            Assert.IsFalse(save.items.Any(e => e.id == "gold"));
        }

        [Test]
        public void Buy_HonoursTheLevelLock() {
            ShopInventorySave save = Fresh();
            ulong gold = 1000;
            Assert.AreEqual(ShopResult.Locked, ShopRules.TryBuy(Catalog, save, "jade", ref gold, level: 4));
            Assert.AreEqual(1000UL, gold);
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, "jade", ref gold, level: 5));
        }

        [Test]
        public void Buy_RanksCostEachPriceInOrder() {
            ShopInventorySave save = Fresh();
            ulong gold = 600;
            for (int expected = 1; expected <= 3; expected++) {
                Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, "strike", ref gold));
                Catalog.TryGet("strike", out ShopItem item);
                Assert.AreEqual(expected, ShopRules.RankOf(save, item));
            }
            Assert.AreEqual(0UL, gold);
            Assert.AreEqual(ShopResult.MaxRank, ShopRules.TryBuy(Catalog, save, "strike", ref gold));
        }

        [Test]
        public void Buy_UnknownItemIsRefused() {
            ulong gold = 10;
            Assert.AreEqual(ShopResult.UnknownItem, ShopRules.TryBuy(Catalog, Fresh(), "nope", ref gold));
        }

        [Test]
        public void Equip_NeedsOwnershipAndReplacesInASingleSlot() {
            ShopInventorySave save = Fresh();
            Assert.AreEqual(ShopResult.NotOwned, ShopRules.TryEquip(Catalog, save, "gold"));
            ulong gold = 100;
            ShopRules.TryBuy(Catalog, save, "gold", ref gold);
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryEquip(Catalog, save, "gold"));
            Assert.AreEqual(new[] { "gold" }, ShopRules.Equipped(Catalog, save, "skin").ToArray());
        }

        [Test]
        public void Equip_FullSlotDropsTheOldest() {
            ShopInventorySave save = Fresh();
            ulong gold = 1000;
            foreach (string id in new[] { "strike", "repair", "rally" }) ShopRules.TryBuy(Catalog, save, id, ref gold);
            ShopRules.TryEquip(Catalog, save, "strike");
            ShopRules.TryEquip(Catalog, save, "repair");
            ShopRules.TryEquip(Catalog, save, "rally");
            Assert.AreEqual(new[] { "repair", "rally" }, ShopRules.Equipped(Catalog, save, "ability").ToArray());
        }

        [Test]
        public void Repair_PutsStarterItemsOnOnlyOnce() {
            var catalog = new ShopCatalog(new[] { new ShopSlot("ability", "Abilities", "bolt", 2) }, new[] {
                new ShopItem("rally", "ability", "Rally", "", "", 0, 100) { EquippedByDefault = true },
                new ShopItem("strike", "ability", "Strike", "", "", 100) });
            var save = new ShopInventorySave();
            ShopRules.Repair(catalog, save);
            Assert.AreEqual(new[] { "rally" }, save.equipped.ToArray());
            ShopRules.TryUnequip(catalog, save, "rally");
            ShopRules.Repair(catalog, save);
            Assert.IsEmpty(save.equipped);
        }

        [Test]
        public void Unequip_RemovesTheItem() {
            ShopInventorySave save = Fresh();
            ulong gold = 100;
            ShopRules.TryBuy(Catalog, save, "repair", ref gold);
            ShopRules.TryEquip(Catalog, save, "repair");
            ShopRules.TryUnequip(Catalog, save, "repair");
            Assert.IsEmpty(ShopRules.Equipped(Catalog, save, "ability"));
        }

        [Test]
        public void Repair_DropsGarbageAndClampsRanks() {
            var save = new ShopInventorySave();
            save.items.Add(new ShopEntry("gone", 1));
            save.items.Add(new ShopEntry("strike", 99));
            save.items.Add(new ShopEntry("strike", 1));
            save.items.Add(null);
            save.equipped.Add("gold");
            save.equipped.Add("strike");
            save.equipped.Add("strike");
            ShopRules.Repair(Catalog, save);
            Assert.AreEqual(1, save.items.Count);
            Assert.AreEqual(3, save.items[0].rank);
            Assert.AreEqual(new[] { "strike", "plain" }.OrderBy(x => x), save.equipped.OrderBy(x => x));
        }

        [Test]
        public void Catalog_RejectsABadItemList() {
            Assert.Throws<System.ArgumentException>(() => new ShopCatalog(new[] { new ShopSlot("a", "A", "") }, new[] {
                new ShopItem("x", "a", "X", "", "", 1), new ShopItem("x", "a", "Y", "", "", 1) }));
            Assert.Throws<System.ArgumentException>(() => new ShopCatalog(new[] { new ShopSlot("a", "A", "") }, new[] {
                new ShopItem("x", "missing", "X", "", "", 1) }));
        }

        [Test]
        public void EarnedItem_IsNeverFreeNorSoldButCanBeGranted() {
            ShopInventorySave save = Fresh();
            Catalog.TryGet("crown", out ShopItem crown);
            Assert.IsFalse(crown.IsFree, "an earned item is nobody's from the start");
            Assert.AreEqual(0, ShopRules.RankOf(save, crown));
            Assert.AreEqual(new[] { "plain" }, save.equipped.ToArray(), "an earned item is never the default skin");
            ulong gold = 10_000;
            Assert.AreEqual(ShopResult.Locked, ShopRules.TryBuy(Catalog, save, "crown", ref gold));
            Assert.AreEqual(10_000UL, gold);
            Assert.IsTrue(ShopRules.Grant(Catalog, save, "crown"));
            Assert.IsFalse(ShopRules.Grant(Catalog, save, "crown"), "granting twice changes nothing");
            Assert.AreEqual(1, ShopRules.RankOf(save, crown));
            Assert.AreEqual(ShopResult.MaxRank, ShopRules.TryBuy(Catalog, save, "crown", ref gold));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryEquip(Catalog, save, "crown"));
            Assert.IsFalse(ShopRules.Grant(Catalog, save, "nope"));
        }
    }
}
