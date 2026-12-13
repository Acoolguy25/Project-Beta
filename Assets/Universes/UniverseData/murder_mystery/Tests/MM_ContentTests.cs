using System.Collections.Generic;
using NUnit.Framework;
using RyanAssets.Shop;

namespace Universes.UniverseData.murder_mystery.Tests {
    /// <summary>The blackout's schedule and the shop's kill effects.</summary>
    public sealed class MM_ContentTests {
        [Test]
        public void NoBlackoutWhenTheRollMissesOrTheChanceIsZero() {
            Assert.That(MM_Blackout.PickStart(0f, 40f, 120f, 14f, 180f, 0f, 0.5f), Is.LessThan(0f));
            Assert.That(MM_Blackout.PickStart(0.45f, 40f, 120f, 14f, 180f, 0.45f, 0.5f), Is.LessThan(0f));
            Assert.That(MM_Blackout.PickStart(0.45f, 40f, 120f, 14f, 180f, 0.44f, 0.5f), Is.EqualTo(80f).Within(1e-3f));
        }

        [Test]
        public void BlackoutEndsBeforeTheClock() {
            // A 100 s hunt squeezes the window to 40..71 so the lights are back 15 s before the end.
            float latest = MM_Blackout.PickStart(1f, 40f, 120f, 14f, 100f, 0f, 1f);
            Assert.That(latest + 14f, Is.LessThanOrEqualTo(100f - MM_Blackout.EndsBeforeClock + 1e-3f));
            // Too short a hunt gets none.
            Assert.That(MM_Blackout.PickStart(1f, 40f, 120f, 14f, 60f, 0f, 0.5f), Is.LessThan(0f));
        }

        [Test]
        public void BlackoutCountsDownWhileDark() {
            Assert.That(MM_Blackout.SecondsLeft(-1f, 14f, 50f), Is.EqualTo(0f));
            Assert.That(MM_Blackout.SecondsLeft(40f, 14f, 39f), Is.EqualTo(0f));
            Assert.That(MM_Blackout.SecondsLeft(40f, 14f, 44f), Is.EqualTo(10f).Within(1e-4f));
            Assert.That(MM_Blackout.SecondsLeft(40f, 14f, 60f), Is.EqualTo(0f));
        }

        [Test]
        public void EveryKillEffectIsSoldAndRoundTrips() {
            for (int i = 0; i < MM_KillEffects.All.Length; i++) {
                string id = MM_ShopCatalog.KillEffectId(i);
                Assert.That(MM_ShopCatalog.Catalog.TryGet(id, out ShopItem item), Is.True, id);
                Assert.That(item.slot, Is.EqualTo(MM_ShopCatalog.KillEffectSlot));
                Assert.That(MM_ShopCatalog.KillEffectIndex(id), Is.EqualTo(i));
                Assert.That(MM_KillEffects.All[i].burst, Is.Not.EqualTo(MM_KillFxPiece.None), id);
            }
            Assert.That(MM_ShopCatalog.KillEffectIndex("kill.nonsense"), Is.EqualTo(0));
        }

        [Test]
        public void ShopIdsAreUnique() {
            HashSet<string> ids = new();
            foreach (ShopItem item in MM_ShopCatalog.Catalog.Items)
                Assert.That(ids.Add(item.id), Is.True, item.id);
        }
    }
}
