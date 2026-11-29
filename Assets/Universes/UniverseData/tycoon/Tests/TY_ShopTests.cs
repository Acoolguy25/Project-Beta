using System.Linq;
using NUnit.Framework;
using RyanAssets.Shop;

namespace Universes.UniverseData.tycoon.Tests {
    public sealed class TY_ShopTests {
        [Test]
        public void CatalogBuilds_AndEveryCosmeticAndAbilityIsAnItem() {
            ShopCatalog catalog = TY_Shop.Catalog;
            foreach (TY_BrickSkin skin in TY_Cosmetics.BrickSkins) Assert.IsTrue(catalog.TryGet(skin.id, out _), skin.id);
            foreach (TY_Trail trail in TY_Cosmetics.Trails) Assert.IsTrue(catalog.TryGet(trail.id, out _), trail.id);
            foreach (TY_Ability ability in TY_Abilities.All) Assert.IsTrue(catalog.TryGet(TY_Shop.AbilityItem(ability.id), out _), ability.name);
        }

        [Test]
        public void DefaultsAreFree_AndEverythingElseCosts() {
            Assert.AreEqual(0, TY_Cosmetics.BrickSkins[0].price);
            Assert.AreEqual(0, TY_Cosmetics.Trails[0].price);
            Assert.IsTrue(TY_Cosmetics.BrickSkins.Skip(1).All(s => s.price > 0));
            Assert.IsTrue(TY_Cosmetics.Trails.Skip(1).All(t => t.price > 0));
        }

        [Test]
        public void WornItemsMapBackToCosmeticIndices() {
            Assert.AreEqual(0, TY_Shop.BrickIndex(new string[0]));
            Assert.AreEqual(2, TY_Shop.BrickIndex(new[] { TY_Cosmetics.BrickSkins[2].id }));
            Assert.AreEqual(3, TY_Shop.TrailIndex(new[] { TY_Cosmetics.Trails[3].id }));
        }

        [Test]
        public void EverySkinHasAColourForEveryUpgradeStage() {
            foreach (TY_BrickSkin skin in TY_Cosmetics.BrickSkins.Skip(1)) Assert.GreaterOrEqual(skin.stages.Length, 4, skin.id);
        }

        [Test]
        public void AbilitiesGetBetterWithLevel() {
            for (int level = 1; level < 3; level++) {
                Assert.Greater(TY_Abilities.DashSeconds(level + 1), TY_Abilities.DashSeconds(level));
                Assert.Less(TY_Abilities.DashCooldown(level + 1), TY_Abilities.DashCooldown(level));
                Assert.Greater(TY_Abilities.OverdriveMultiplier(level + 1), TY_Abilities.OverdriveMultiplier(level));
                Assert.Greater(TY_Abilities.MagnetRange(level + 1), TY_Abilities.MagnetRange(level));
                Assert.Less(TY_Abilities.RadarFactor(level + 1), TY_Abilities.RadarFactor(level));
            }
            Assert.AreEqual(0f, TY_Abilities.MagnetRange(0));
            Assert.AreEqual(1f, TY_Abilities.RadarFactor(0));
        }
    }
}
