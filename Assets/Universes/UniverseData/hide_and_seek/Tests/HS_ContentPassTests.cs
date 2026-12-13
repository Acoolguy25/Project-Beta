using System.Collections.Generic;
using NUnit.Framework;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Tests {
    /// <summary>The 2026-12 content pass: hats, taunt sounds, more trails and titles, and the Midnight event.</summary>
    public sealed class HS_ContentPassTests {
        [Test]
        public void HatsAndTauntsHaveUniqueIdsAcrossTheWholeCatalog() {
            var seen = new HashSet<string>();
            foreach (ShopItem item in HS_Shop.Catalog.Items) Assert.IsTrue(seen.Add(item.id), item.id);
            foreach (HS_HatInfo hat in HS_Cosmetics.Hats) Assert.IsTrue(HS_Shop.Catalog.TryGet(hat.Id, out _), hat.Id);
            foreach (HS_TauntInfo taunt in HS_Cosmetics.Taunts) Assert.IsTrue(HS_Shop.Catalog.TryGet(taunt.Id, out _), taunt.Id);
        }

        [Test]
        public void OnlyTheStartersAreFreeAndTheyAreWornFromTheStart() {
            foreach (HS_HatInfo hat in HS_Cosmetics.Hats)
                Assert.That(hat.Price == 0, Is.EqualTo(hat.Id == HS_Cosmetics.NoHat), hat.Id);
            foreach (HS_TauntInfo taunt in HS_Cosmetics.Taunts) {
                Assert.That(taunt.Price == 0, Is.EqualTo(taunt.Id == HS_Cosmetics.ClassicTaunt), taunt.Id);
                Assert.That(taunt.Clips, Is.Not.Empty, taunt.Id);
            }
            var save = new HS_SaveData();
            save.Validate();
            CollectionAssert.Contains(save.shop.equipped, HS_Cosmetics.NoHat);
            CollectionAssert.Contains(save.shop.equipped, HS_Cosmetics.ClassicTaunt);
        }

        [Test]
        public void AnOlderSaveGetsTheNewStartersInTheNewSlots() {
            // A save from before hats and taunts: already seeded, a trail worn.
            var save = JsonUtility.FromJson<HS_SaveData>(
                "{\"shop\":{\"items\":[{\"id\":\"trail_candy\",\"rank\":1}],\"equipped\":[\"trail_candy\"],\"seeded\":true}}");
            save.Validate();
            CollectionAssert.Contains(save.shop.equipped, "trail_candy");
            CollectionAssert.Contains(save.shop.equipped, HS_Cosmetics.NoHat, "an empty one-item slot takes its free item");
            CollectionAssert.Contains(save.shop.equipped, HS_Cosmetics.ClassicTaunt);
        }

        [Test]
        public void AnUnknownTauntPlaysTheClassic() {
            Assert.That(HS_Cosmetics.TauntOrClassic(null).Id, Is.EqualTo(HS_Cosmetics.ClassicTaunt));
            Assert.That(HS_Cosmetics.TauntOrClassic("").Id, Is.EqualTo(HS_Cosmetics.ClassicTaunt));
            Assert.That(HS_Cosmetics.TauntOrClassic("taunt_gone").Id, Is.EqualTo(HS_Cosmetics.ClassicTaunt));
            Assert.That(HS_Cosmetics.TauntOrClassic("taunt_owl").Name, Is.EqualTo("Owl"));
        }

        [Test]
        public void EveryShopCardHasADescriptionThatFits() {
            foreach (ShopItem item in HS_Shop.Catalog.Items) {
                Assert.That(item.description, Is.Not.Empty, item.id);
                // The card shows about two lines (~50 characters).
                Assert.That(item.description.Length, Is.LessThanOrEqualTo(50), item.id);
            }
        }

        [Test]
        public void HatPicturesAreNamedAfterTheirItem() {
            Assert.That(HS_Shop.HatPicture("hat_pot"), Is.EqualTo("hs_hat_pot"));
            Assert.That(HS_Shop.Catalog.TryGet(HS_Cosmetics.NoHat, out ShopItem none), Is.True);
            Assert.That(none.IconIsPicture, Is.False, "No Hat shows a plain icon, not a picture");
        }

        [Test]
        public void MidnightPaysTheShutInAndPingsTheOpen() {
            Assert.That(HS_RoundEnd.AtMidnight(true, true, false), Is.EqualTo(HS_RoundEnd.MidnightFate.Paid));
            Assert.That(HS_RoundEnd.AtMidnight(true, true, true), Is.EqualTo(HS_RoundEnd.MidnightFate.Paid), "a blended hider in a closet is still in a closet");
            Assert.That(HS_RoundEnd.AtMidnight(true, false, false), Is.EqualTo(HS_RoundEnd.MidnightFate.Pinged));
            Assert.That(HS_RoundEnd.AtMidnight(true, false, true), Is.EqualTo(HS_RoundEnd.MidnightFate.Nothing), "blending is its own hiding");
            Assert.That(HS_RoundEnd.AtMidnight(false, true, false), Is.EqualTo(HS_RoundEnd.MidnightFate.Nothing), "seekers and found hiders");
            Assert.That(HS_RoundEnd.AtMidnight(false, false, false), Is.EqualTo(HS_RoundEnd.MidnightFate.Nothing));
        }

        [Test]
        public void MidnightIsARealEventWithItsOwnDay() {
            var tuning = new HS_EventTuning();
            tuning.Validate();
            Assert.That(tuning.SecondsOf(HS_RoundEvent.Midnight), Is.GreaterThan(0));
            Assert.That(tuning.WeightOf(HS_RoundEvent.Midnight), Is.GreaterThan(0f));
            CollectionAssert.Contains(HS_RoundEvents.All, HS_RoundEvent.Midnight);
            Assert.That(HS_Daily.Title(HS_RoundEvent.Midnight), Is.EqualTo("Witching Hour"));
            Assert.That(HS_Daily.Bonus(HS_RoundEvent.Midnight), Is.Not.Empty);
            Assert.That((byte)HS_RoundEvent.Midnight, Is.EqualTo(6), "event values travel as bytes: only append");
        }

        [Test]
        public void MidnightSavesRepair() {
            var save = new HS_SaveData { midnightsSafe = -3 };
            save.Validate();
            Assert.That(save.midnightsSafe, Is.Zero);
            var old = JsonUtility.FromJson<HS_SaveData>("{\"roundsPlayed\":3}");
            old.Validate();
            Assert.That(old.midnightsSafe, Is.Zero);
        }
    }
}
