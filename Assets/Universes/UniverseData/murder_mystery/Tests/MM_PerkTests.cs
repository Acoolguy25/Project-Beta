using NUnit.Framework;

namespace Universes.UniverseData.murder_mystery.Tests {
    public sealed class MM_PerkTests {
        [Test]
        public void DefinitionsAreIndexedByPerk() {
            for (int i = 0; i < MM_Perks.All.Length; i++)
                Assert.That((int)MM_Perks.All[i].perk, Is.EqualTo(i), MM_Perks.All[i].title);
        }

        [Test]
        public void EveryPerkIsSoldInItsRoleSlot() {
            foreach (MM_Perks.Definition perk in MM_Perks.All) {
                if (perk.perk == MM_Perk.None)
                    continue;
                Assert.That(MM_ShopCatalog.Catalog.TryGet(MM_ShopCatalog.PerkId(perk.perk), out RyanAssets.Shop.ShopItem item), Is.True, perk.title);
                string slot = perk.slot == MM_PerkSlot.Murderer ? MM_ShopCatalog.MurdererPerkSlot : MM_ShopCatalog.InnocentPerkSlot;
                Assert.That(item.slot, Is.EqualTo(slot));
                Assert.That(item.prices[0], Is.GreaterThan(0));
                Assert.That(MM_ShopCatalog.PerkOf(item.id), Is.EqualTo(perk.perk));
            }
            Assert.That(MM_ShopCatalog.PerkOf(null), Is.EqualTo(MM_Perk.None));
        }

        [Test]
        public void RoleDecidesWhichPerkApplies() {
            Assert.That(MM_Perks.ForRole(MM_Role.Murderer, MM_Perk.Haste, MM_Perk.Lucky), Is.EqualTo(MM_Perk.Haste));
            Assert.That(MM_Perks.ForRole(MM_Role.Innocent, MM_Perk.Haste, MM_Perk.Lucky), Is.EqualTo(MM_Perk.Lucky));
            Assert.That(MM_Perks.ForRole(MM_Role.Sheriff, MM_Perk.Haste, MM_Perk.Lucky), Is.EqualTo(MM_Perk.Lucky));
            Assert.That(MM_Perks.ForRole(MM_Role.Spectator, MM_Perk.Haste, MM_Perk.Lucky), Is.EqualTo(MM_Perk.None));
        }

        [Test]
        public void HeartbeatGrowsAsTheMurdererClosesIn() {
            Assert.That(MM_Perks.HeartbeatStrength(30f, 6f, 24f), Is.EqualTo(0f));
            Assert.That(MM_Perks.HeartbeatStrength(24f, 6f, 24f), Is.EqualTo(0f));
            Assert.That(MM_Perks.HeartbeatStrength(15f, 6f, 24f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(MM_Perks.HeartbeatStrength(3f, 6f, 24f), Is.EqualTo(1f));
        }

        [Test]
        public void TuningAppliesPerks() {
            MM_ClassicTuning tuning = new();
            Assert.That(tuning.BagSizeFor(MM_Perk.Lucky), Is.EqualTo(tuning.coinBagSize + tuning.luckyExtraBagCoins));
            Assert.That(tuning.BagSizeFor(MM_Perk.Heartbeat), Is.EqualTo(tuning.coinBagSize));
            Assert.That(tuning.ThrowCooldownFor(MM_Perk.Haste), Is.LessThan(tuning.ThrowCooldownFor(MM_Perk.None)));
            Assert.That(tuning.SmokeCooldownFor(MM_Perk.LightFeet), Is.LessThan(tuning.smokeCooldownSeconds));
            Assert.That(tuning.SmokeBoostFor(MM_Perk.LightFeet), Is.GreaterThan(tuning.smokeBoostSeconds));
            Assert.That(tuning.StaminaMultiplierFor(MM_Perk.Marathon), Is.GreaterThan(1f));
            Assert.That(tuning.StaminaRegenMultiplierFor(MM_Perk.Marathon), Is.GreaterThan(1f));
            Assert.That(tuning.StaminaMultiplierFor(MM_Perk.Lucky), Is.EqualTo(1f));
            Assert.That(tuning.bloodlustSpeedMultiplier, Is.GreaterThan(1f));
        }
    }
}
