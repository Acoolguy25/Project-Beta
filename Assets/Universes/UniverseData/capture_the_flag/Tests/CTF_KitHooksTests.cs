using NUnit.Framework;
#if !UNITY_SERVER
using RyanAssets.Client.ClientUI.NameTag;
#endif
using RyanAssets.Shared.Combat;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>The shared-kit hooks Flag Wars leans on: the tracer switch and the name chip's size.</summary>
    public sealed class CTF_KitHooksTests {
        [Test]
        public void TracerClaimsAreCountedSoOneOwnerCannotSwitchAnothersOff() {
            Assert.That(WeaponFireEffects.DrawDefaultTracer, Is.True);
            var first = WeaponFireEffects.SuppressDefaultTracer();
            var second = WeaponFireEffects.SuppressDefaultTracer();
            try {
                first.Dispose();
                Assert.That(WeaponFireEffects.DrawDefaultTracer, Is.False, "the second claim still holds");
                first.Dispose();
                Assert.That(WeaponFireEffects.DrawDefaultTracer, Is.False, "a claim released twice counts once");
                second.Dispose();
                Assert.That(WeaponFireEffects.DrawDefaultTracer, Is.True);
            } finally {
                // A failed assert must not leave the kit tracer switched off for the tests that follow.
                first.Dispose();
                second.Dispose();
            }
        }

#if !UNITY_SERVER // the name tags are client-only
        [Test]
        public void TheChipWrapsTheNameWithItsPadding() {
            var glyphs = new Bounds(new Vector3(2f, 1f, 0f), new Vector3(40f, 10f, 0f));
            Assert.That(NameTagManager.ChipLayout(glyphs, 6, new Vector2(0.5f, 0.2f), out Vector2 centre, out Vector2 size), Is.True);
            Assert.That(centre, Is.EqualTo(new Vector2(2f, 1f)));
            Assert.That(size.x, Is.EqualTo(50f).Within(1e-4f));
            Assert.That(size.y, Is.EqualTo(14f).Within(1e-4f));
        }

        [Test]
        public void NoChipForAnEmptyOrUnbuiltName() {
            // TextMeshPro reports bounds of about -4e9 before a mesh exists.
            var unbuilt = new Bounds(Vector3.zero, new Vector3(-4.3e9f, -4.3e9f, 0f));
            Assert.That(NameTagManager.ChipLayout(unbuilt, 0, Vector2.one, out _, out _), Is.False);
            Assert.That(NameTagManager.ChipLayout(new Bounds(Vector3.zero, new Vector3(30f, 8f, 0f)), 0, Vector2.one, out _, out _), Is.False);
            Assert.That(NameTagManager.ChipLayout(new Bounds(Vector3.zero, new Vector3(0f, 8f, 0f)), 3, Vector2.one, out _, out _), Is.False);
        }
#endif
    }
}
