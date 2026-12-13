using NUnit.Framework;
using RyanAssets.Progress;
using RyanAssets.Shop;

namespace Universes.UniverseData.classic_horror.Tests {
    public sealed class CH_ShopTests {
        [Test] public void EveryPerkInTheShopDoesSomething() {
            int perks = 0;
            foreach (ShopItem item in CH_Shop.Catalog.InSlot(CH_Shop.PerkSlot)) {
                perks++;
                Assert.AreNotEqual(CH_PerkEffects.Neutral, CH_PerkEffects.Of(item.id), item.id);
                Assert.Greater(item.prices[0], 0, "Perks are earned, not given.");
            }
            Assert.AreEqual(6, perks);
        }

        [Test] public void EveryBeamHasAColourAndTheCandleIsFree() {
            Assert.IsTrue(CH_Shop.Catalog.TryGet(CH_LanternSkins.Candle, out ShopItem candle));
            Assert.IsTrue(candle.IsFree);
            foreach (ShopItem item in CH_Shop.Catalog.InSlot(CH_Shop.LanternSlot))
                if (!item.IsFree) Assert.Greater(CH_LanternSkins.BeamOf(item.id).a, 0f, item.id);
        }

        [Test] public void EveryCardHasAVisibleTileAndIcon() {
            foreach (string slot in new[] { CH_Shop.PerkSlot, CH_Shop.KeepsakeSlot, CH_Shop.LanternSlot })
                foreach (ShopItem item in CH_Shop.Catalog.InSlot(slot)) {
                    Assert.AreEqual(1f, item.Tint.a, $"{item.id}: an invisible tile (the catalog read its colours before they were set).");
                    Assert.IsTrue(item.GlyphTint.HasValue && item.GlyphTint.Value.a > 0f, $"{item.id}: an invisible icon.");
                    Assert.IsFalse(string.IsNullOrEmpty(item.icon), item.id);
                    // The card prints two lines of description (about 25 characters each) and cuts the rest.
                    Assert.LessOrEqual(item.description.Length, 50, $"{item.id}: \"{item.description}\" is cut off on its card.");
                }
        }

        [Test] public void TwoPerksStackAndNothingStacksToNothing() {
            CH_PerkEffects both = CH_PerkEffects.Combine(new[] { CH_PerkIds.SecondWind, CH_PerkIds.LastBreath });
            Assert.AreEqual(1.3f, both.StaminaScale, 1e-4f);
            Assert.AreEqual(1, both.ExtraLives);
            Assert.AreEqual(1f, CH_PerkEffects.Combine(null).StaminaScale);
            Assert.AreEqual(1f, CH_PerkEffects.Combine(new[] { "perk_unknown" }).HearingScale);
        }

        [Test] public void TheCheapestPerkIsWithinAnEscapesGold() {
            int cheapest = int.MaxValue;
            foreach (ShopItem item in CH_Shop.Catalog.InSlot(CH_Shop.PerkSlot)) cheapest = System.Math.Min(cheapest, item.prices[0]);
            Assert.LessOrEqual(cheapest, 120, "One night should nearly buy a first perk.");
        }

        [Test] public void APurchaseAndTheLoadoutSurviveTheBackendRoundTrip() {
            var save = new CH_SaveData();
            ulong gold = 500;
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(CH_Shop.Catalog, save.shop, CH_PerkIds.SecondWind, ref gold));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryBuy(CH_Shop.Catalog, save.shop, CH_LanternSkins.Marsh, ref gold));
            Assert.AreEqual(500UL - 120 - 120, gold);
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryEquip(CH_Shop.Catalog, save.shop, CH_PerkIds.SecondWind));
            Assert.AreEqual(ShopResult.Ok, ShopRules.TryEquip(CH_Shop.Catalog, save.shop, CH_LanternSkins.Marsh));

            // What the backend stores, read back as the next session (a reconnect) loads it.
            var reloaded = ProgressCodec.Deserialize<CH_SaveData>(ProgressCodec.Serialize(save), save.LatestVersion);
            Assert.AreEqual(1, ShopRules.RankOf(reloaded.shop, Item(CH_PerkIds.SecondWind)));
            CollectionAssert.AreEqual(new[] { CH_PerkIds.SecondWind }, ShopRules.Equipped(CH_Shop.Catalog, reloaded.shop, CH_Shop.PerkSlot));
            CollectionAssert.AreEqual(new[] { CH_LanternSkins.Marsh }, ShopRules.Equipped(CH_Shop.Catalog, reloaded.shop, CH_Shop.LanternSlot));
            Assert.AreEqual(ShopResult.NotEnoughGold, ShopRules.TryBuy(CH_Shop.Catalog, reloaded.shop, CH_PerkIds.LastBreath, ref gold), "Gold is the account's, not the save's.");
        }

        [Test] public void ACandleBeamIsOwnedFromTheStartAndAPerkIsNot() {
            var save = new CH_SaveData();
            Assert.AreEqual(1, ShopRules.RankOf(save.shop, Item(CH_LanternSkins.Candle)));
            Assert.AreEqual(0, ShopRules.RankOf(save.shop, Item(CH_PerkIds.LastBreath)));
            ulong gold = 10;
            Assert.AreEqual(ShopResult.NotOwned, ShopRules.TryEquip(CH_Shop.Catalog, save.shop, CH_PerkIds.LastBreath));
            Assert.AreEqual(ShopResult.NotEnoughGold, ShopRules.TryBuy(CH_Shop.Catalog, save.shop, CH_PerkIds.LastBreath, ref gold));
        }

        [Test] public void EveryKeepsakeDoesSomethingAndOnlyOneFitsThePocket() {
            int keepsakes = 0;
            foreach (ShopItem item in CH_Shop.Catalog.InSlot(CH_Shop.KeepsakeSlot)) {
                keepsakes++;
                Assert.AreNotEqual(CH_PerkEffects.Neutral, CH_PerkEffects.Of(item.id), item.id);
                Assert.IsFalse(item.IsFree, $"{item.id}: keepsakes are bought or earned.");
            }
            Assert.AreEqual(4, keepsakes);
            Assert.AreEqual(1, CH_Shop.Catalog.Slot(CH_Shop.KeepsakeSlot).capacity);
            var save = new CH_SaveData();
            save.Validate();
            Assert.AreEqual(0, ShopRules.Equipped(CH_Shop.Catalog, save.shop, CH_Shop.KeepsakeSlot).Count, "The pocket starts empty.");
        }

        [Test] public void KeepsakesStackWithKit() {
            CH_PerkEffects all = CH_PerkEffects.Combine(new[] { CH_PerkIds.SecondWind, CH_PerkIds.Flask, CH_PerkIds.SaintMedal, CH_PerkIds.Rosary, CH_PerkIds.LilysRibbon });
            Assert.AreEqual(1.3f, all.StaminaScale, 1e-4f);
            Assert.AreEqual(1.35f, all.StaminaRegenScale, 1e-4f);
            Assert.AreEqual(4f, all.ShieldBonus, 1e-4f);
            Assert.AreEqual(2, all.ExtraWarnings);
            Assert.AreEqual(0.8f, all.DragOutHoldBonus, 1e-4f);
            Assert.AreEqual(1f, CH_PerkEffects.Neutral.StaminaRegenScale);
        }

        [Test] public void BookRewardsAreEarnedNeverSoldAndGivenOnce() {
            Assert.AreEqual(CH_StoryBooks.All.Length, CH_Shop.BookRewards.Length, "Every book earns something.");
            foreach ((CH_StoryBook book, string itemId) in CH_Shop.BookRewards) {
                ShopItem reward = Item(itemId);
                Assert.IsTrue(reward.IsEarned, itemId);
                StringAssert.Contains(book.Count.ToString(), reward.EarnedBy, "The lock says how many pieces it takes.");
                Assert.LessOrEqual(reward.EarnedBy.Length, 14, "The lock's label fits its button.");
                var save = new CH_SaveData();
                save.Validate();
                ulong gold = 100_000;
                Assert.AreEqual(ShopResult.Locked, ShopRules.TryBuy(CH_Shop.Catalog, save.shop, itemId, ref gold));
                Assert.IsTrue(ShopRules.Grant(CH_Shop.Catalog, save.shop, itemId));
                Assert.IsFalse(ShopRules.Grant(CH_Shop.Catalog, save.shop, itemId));
                var reloaded = ProgressCodec.Deserialize<CH_SaveData>(ProgressCodec.Serialize(save), save.LatestVersion);
                Assert.AreEqual(1, ShopRules.RankOf(reloaded.shop, reward), "The reward is saved with the account.");
            }
            Assert.AreNotEqual(CH_LanternSkins.BeamOf(CH_LanternSkins.Crane), CH_LanternSkins.BeamOf(CH_LanternSkins.Marsh));
        }

        static ShopItem Item(string id) {
            Assert.IsTrue(CH_Shop.Catalog.TryGet(id, out ShopItem item));
            return item;
        }
    }
}
