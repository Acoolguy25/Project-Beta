using System.Linq;
using NUnit.Framework;
using RyanAssets.Shop;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>The Q gadgets, the finishers and the shop slots that sell them.</summary>
    public sealed class CTF_GadgetsTests {
        [Test]
        public void TheGadgetTableIsInEnumOrderAndEveryGadgetIsSold() {
            for (int i = 0; i < CTF_Gadgets.Definitions.Length; i++)
                Assert.That((int)CTF_Gadgets.Definitions[i].gadget, Is.EqualTo(i), "table in enum order");
            foreach (var d in CTF_Gadgets.Definitions.Skip(1)) {
                Assert.That(CTF_ShopCatalog.Catalog.TryGet(d.id, out ShopItem item), Is.True, d.title);
                Assert.That(item.slot, Is.EqualTo(CTF_ShopCatalog.SlotGadget), d.title);
                Assert.That(CTF_ShopCatalog.GadgetOf(d.id), Is.EqualTo(d.gadget));
            }
            Assert.That(CTF_ShopCatalog.GadgetOf(null), Is.EqualTo(CTF_Gadget.None));
            Assert.That(CTF_ShopCatalog.GadgetOf("tracer_cyan"), Is.EqualTo(CTF_Gadget.None));
        }

        [Test]
        public void EveryoneStartsWithTheDashOnQ() {
            var save = new ShopInventorySave();
            ShopRules.Repair(CTF_ShopCatalog.Catalog, save);
            Assert.That(save.equipped, Does.Contain(CTF_ShopCatalog.DefaultGadget));
            Assert.That(CTF_ShopCatalog.GadgetOf(CTF_ShopCatalog.DefaultGadget), Is.EqualTo(CTF_Gadget.Dash));
            // An old save (seeded before gadgets existed) is given the Dash too, because the slot holds one item.
            var old = new ShopInventorySave { seeded = true };
            ShopRules.Repair(CTF_ShopCatalog.Catalog, old);
            Assert.That(old.equipped, Does.Contain(CTF_ShopCatalog.DefaultGadget));
            Assert.That(old.equipped, Does.Contain(CTF_ShopCatalog.DefaultFinisher));
        }

        [Test]
        public void TheDashGoesAlongTheFlatViewAndSkimsUp() {
            Vector3 v = CTF_Gadgets.DashVelocity(new Vector3(0f, -0.8f, 0.6f), Vector3.right, 34f, 5f);
            Assert.That(v.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(v.z, Is.EqualTo(34f).Within(1e-3f), "looking down still dashes forward at full speed");
            Assert.That(v.y, Is.EqualTo(5f).Within(1e-4f));
            // Straight up: the body's facing decides.
            Vector3 up = CTF_Gadgets.DashVelocity(Vector3.up, Vector3.right, 34f, 5f);
            Assert.That(up.x, Is.EqualTo(34f).Within(1e-3f));
        }

        [Test]
        public void TheMedKitNeverOverheals() {
            Assert.That(CTF_Gadgets.Heal(50, 200, 80), Is.EqualTo(80));
            Assert.That(CTF_Gadgets.Heal(170, 200, 80), Is.EqualTo(30));
            Assert.That(CTF_Gadgets.Heal(200, 200, 80), Is.EqualTo(0));
        }

        [Test]
        public void TinkererShortensTheRechargeButNeverBelowASecond() {
            Assert.That(CTF_Gadgets.Cooldown(20f, 1f), Is.EqualTo(20f));
            Assert.That(CTF_Gadgets.Cooldown(20f, 0.65f), Is.EqualTo(13f).Within(1e-4f));
            Assert.That(CTF_Gadgets.Cooldown(1.2f, 0.3f), Is.EqualTo(1f));
            Assert.That(CTF_Gadgets.SecondsLeft(10f, 12f), Is.EqualTo(0f));
            Assert.That(CTF_Gadgets.SecondsLeft(10f, 7f), Is.EqualTo(3f));
        }

        [Test]
        public void EveryFinisherIsSoldOnceAndTheDefaultIsFree() {
            foreach (CTF_FinisherSkin skin in System.Enum.GetValues(typeof(CTF_FinisherSkin))) {
                int sold = CTF_ShopCatalog.Items.Count(i => i.kind == CTF_ShopKind.Finisher && i.value == (int)skin);
                Assert.That(sold, Is.EqualTo(skin == CTF_FinisherSkin.Default ? 0 : 1), skin.ToString());
            }
            Assert.That(CTF_ShopCatalog.FinisherOf(CTF_ShopCatalog.DefaultFinisher), Is.EqualTo(CTF_FinisherSkin.Default));
            Assert.That(CTF_ShopCatalog.FinisherOf("finisher_gold"), Is.EqualTo(CTF_FinisherSkin.GoldRush));
        }

        [Test]
        public void EveryDenialHasAShortReason() {
            foreach (CTF_GadgetDenial denial in System.Enum.GetValues(typeof(CTF_GadgetDenial))) {
                string text = CTF_Gadgets.DenialText(denial);
                if (denial == CTF_GadgetDenial.None) Assert.That(text, Is.Empty);
                else Assert.That(text.Length, Is.InRange(1, 20), denial.ToString());
            }
        }
    }
}
