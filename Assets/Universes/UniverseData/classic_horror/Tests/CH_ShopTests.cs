using NUnit.Framework;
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
    }
}
