using System.Linq;
using NUnit.Framework;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.obby.Tests {
    /// <summary>Sky Obby's shop: the catalog, what buying does and what abilities change in a race.</summary>
    public sealed class OB_ShopTests {
        static readonly ShopCatalog Catalog = OB_Shop.Catalog;

        [Test] public void CatalogIsWellFormedAndHasContent() {
            Assert.GreaterOrEqual(Catalog.InSlot(OB_Shop.SkinSlot).Count(), 10);
            Assert.GreaterOrEqual(Catalog.InSlot(OB_Shop.TrailSlot).Count(), 5);
            Assert.AreEqual(5, Catalog.InSlot(OB_Shop.AbilitySlot).Count());
            Assert.GreaterOrEqual(Catalog.InSlot(OB_Shop.FinishSlot).Count(), 5);
            Assert.AreEqual(1, Catalog.InSlot(OB_Shop.FinishSlot).Count(i => i.IsFree));
            Assert.AreEqual(1, Catalog.InSlot(OB_Shop.SkinSlot).Count(i => i.IsFree));
            Assert.AreEqual(1, Catalog.InSlot(OB_Shop.TrailSlot).Count(i => i.IsFree));
        }

        [Test] public void EverySkinColourExistsAndIsUnique() {
            var colours = Catalog.InSlot(OB_Shop.SkinSlot).Where(i => i.id != OB_Shop.RandomSkin).Select(i => OB_Shop.SkinColour(i.id)).ToList();
            Assert.IsTrue(colours.All(c => c != TeamColor.None));
            Assert.AreEqual(colours.Count, colours.Distinct().Count());
            Assert.AreEqual(TeamColor.None, OB_Shop.SkinColour(OB_Shop.RandomSkin));
        }

        [Test] public void AbilitiesNeverExceedTheirRankCap() {
            foreach (var item in Catalog.InSlot(OB_Shop.AbilitySlot))
                Assert.LessOrEqual(item.MaxRank, OB_AbilityEffects.MaxRank, item.id);
        }

        [Test] public void BuyingASkinCostsGoldOnceAndCanBeWorn() {
            var save = new ShopInventorySave();
            ulong gold = 500;
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, "skin_blue", ref gold));
            Assert.AreEqual(380UL, gold);
            Assert.AreEqual(ShopResult.MaxRank, ShopRules.TryBuy(Catalog, save, "skin_blue", ref gold));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryEquip(Catalog, save, "skin_blue"));
            CollectionAssert.AreEqual(new[] { "skin_blue" }, ShopRules.Equipped(Catalog, save, OB_Shop.SkinSlot));
        }

        [Test] public void LevelLockedTrailsNeedTheLevel() {
            var save = new ShopInventorySave();
            ulong gold = 5000;
            Assert.AreEqual(ShopResult.Locked, ShopRules.TryBuy(Catalog, save, OB_Shop.StarTrail, ref gold, level: 3));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, OB_Shop.StarTrail, ref gold, level: 10));
        }

        [Test] public void AbilityRanksBuyOneAtATime() {
            var save = new ShopInventorySave();
            ulong gold = 1500;
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, OB_AbilityIds.LongBoots, ref gold));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(Catalog, save, OB_AbilityIds.LongBoots, ref gold));
            Assert.AreEqual(900UL, gold);
            Assert.AreEqual(2, ShopRules.RankOf(save, Catalog.TryGet(OB_AbilityIds.LongBoots, out var item) ? item : null));
        }

        [Test] public void NoAbilitiesChangeNothing() {
            var none = OB_AbilityEffects.None;
            Assert.IsFalse(none.startShield);
            Assert.AreEqual(0f, none.bootsBonusSeconds);
            Assert.AreEqual(1.7f, none.CoinRadius(1.7f), 1e-4f);
            Assert.IsFalse(none.BonusShield(OB_PowerUp.Boots, 0f));
        }

        [Test] public void AbilitiesScaleWithRank() {
            var top = new OB_AbilityEffects(1, 3, 3, 3);
            Assert.IsTrue(top.startShield);
            Assert.AreEqual(12f, top.bootsBonusSeconds, 1e-4f);
            Assert.AreEqual(1.7f * 2.5f, top.CoinRadius(1.7f), 1e-4f);
            Assert.IsTrue(top.BonusShield(OB_PowerUp.Rush, 0.5f));
            Assert.IsFalse(top.BonusShield(OB_PowerUp.Rush, 0.7f));
            // A block that already gave a shield never adds a second one.
            Assert.IsFalse(top.BonusShield(OB_PowerUp.Shield, 0f));
            // Ranks above the cap are clamped.
            Assert.AreEqual(top.bootsBonusSeconds, new OB_AbilityEffects(1, 9, 9, 9).bootsBonusSeconds);
        }

        [Test] public void LongBootsAndLongRushEachLengthenTheirOwnPower() {
            var rules = new OB_PowerUpRules();
            var abilities = new OB_AbilityEffects(0, 2, 0, 0, 3);
            Assert.AreEqual(2 * OB_AbilityEffects.BootsSecondsPerRank, abilities.BonusSeconds(OB_PowerUp.Boots), 1e-4f);
            Assert.AreEqual(3 * OB_AbilityEffects.RushSecondsPerRank, abilities.BonusSeconds(OB_PowerUp.Rush), 1e-4f);
            Assert.AreEqual(0f, abilities.BonusSeconds(OB_PowerUp.Shield));
            Assert.AreEqual(0f, new OB_AbilityEffects(0, 3, 0, 0).BonusSeconds(OB_PowerUp.Rush), "Long Boots alone leaves the rush alone");

            var state = new OB_PowerState();
            state.Grant(OB_PowerUp.Boots, 10f, rules, abilities.BonusSeconds(OB_PowerUp.Boots));
            Assert.AreEqual(rules.bootsSeconds + 8f, state.BootsLeft(10f), 1e-4f);
            state.Grant(OB_PowerUp.Rush, 10f, rules, abilities.BonusSeconds(OB_PowerUp.Rush));
            Assert.AreEqual(rules.rushSeconds + 4.5f, state.RushLeft(10f), 1e-4f);
        }
    }
}
