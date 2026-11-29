using System.Linq;
using NUnit.Framework;

namespace Universes.UniverseData.capture_the_flag.Tests {
    public sealed class CTF_ShopCatalogTests {
        [Test]
        public void TheTableIsConsistent() {
            Assert.DoesNotThrow(CTF_ShopCatalog.ValidateTable);
            foreach (var item in CTF_ShopCatalog.Items) {
                Assert.That(item.minLevel, Is.InRange(1, CTF_Retention.MaxLevel), item.id);
                Assert.That(CTF_ShopCatalog.Find(item.id), Is.SameAs(item));
            }
        }

        [Test]
        public void SoldGunsAndPerksMatchTheLoadoutTable() {
            foreach (var item in CTF_ShopCatalog.Items.Where(i => i.kind == CTF_ShopKind.Weapon))
                Assert.That(CTF_Loadouts.Get((CTF_Weapon)item.value).unlockId, Is.EqualTo(item.id), item.title);
            foreach (var item in CTF_ShopCatalog.Items.Where(i => i.kind == CTF_ShopKind.Perk))
                Assert.That(CTF_Loadouts.Get((CTF_Perk)item.value).unlockId, Is.EqualTo(item.id), item.title);
        }

        [Test]
        public void EveryCosmeticValueIsSoldOnce() {
            foreach (CTF_TracerSkin skin in System.Enum.GetValues(typeof(CTF_TracerSkin))) {
                int sold = CTF_ShopCatalog.Items.Count(i => i.kind == CTF_ShopKind.Tracer && i.value == (int)skin);
                Assert.That(sold, Is.LessThanOrEqualTo(1), skin.ToString());
            }
            Assert.That(CTF_ShopCatalog.Of(CTF_ShopKind.Trail, (int)CTF_TrailSkin.Default), Is.Null);
        }

        [Test]
        public void ShopGunsNeverOutrangeTheLevelTrackMarksman() {
            // Bought guns are sidegrades: at long range the top level-track gun still kills faster.
            var marksman = CTF_Loadouts.Get(CTF_Weapon.Marksman).stats;
            foreach (var w in new[] { CTF_Weapon.AssaultRifle, CTF_Weapon.MachinePistol }) {
                var stats = CTF_Loadouts.Get(w).stats;
                Assert.That(CTF_Loadouts.TimeToKill(stats, 200, 60f), Is.GreaterThan(CTF_Loadouts.TimeToKill(marksman, 200, 60f)), $"{w} at 60 m");
            }
        }
    }
}
