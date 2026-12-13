using System;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// The bought elimination effects (<see cref="CTF_FinisherSkin"/>): what a player's kills end in, where the
    /// robot fell, for everyone. Each is a short mix of the shared kit's effects in the item's own colour
    /// (<see cref="CTF_ShopCatalog"/>), so the shop swatch and the burst always agree.
    /// </summary>
    [Serializable]
    public sealed class CTF_Finishers {
        [Tooltip("Height of the burst above the fallen robot's feet (its chest).")]
        [Min(0f)] public float height = 3f;
        [Tooltip("Overall size of every finisher.")]
        [Min(0.1f)] public float scale = 1.3f;
        [Tooltip("Size of the floor ring some finishers add (the kit ring is small at 1).")]
        [Min(0.1f)] public float ringScale = 3.2f;
        [Range(0f, 1f)] public float volume = 0.7f;
        [Tooltip("Deep Freeze's cloud: a stronger blue than the swatch, so it reads against a bright sky.")]
        public Color frostCloud = new(0.45f, 0.75f, 1f);
        [Tooltip("Gold Rush's coins: the kit's coins are gold already, so only a light tint.")]
        public Color coinTint = new(1f, 0.95f, 0.7f);

        /// <summary>Plays <paramref name="skin"/> at <paramref name="feet"/>. False for the default (the caller keeps its plain poof).</summary>
        public bool Play(CTF_FinisherSkin skin, Vector3 feet) {
            if (skin == CTF_FinisherSkin.Default) return false;
            var item = CTF_ShopCatalog.Of(CTF_ShopKind.Finisher, (int)skin);
            if (item == null) return false;
            Color tint = item.tint;
            Vector3 chest = feet + Vector3.up * height;
            switch (skin) {
                case CTF_FinisherSkin.Confetti:
                    GameFx.Play(FxKind.Confetti, chest, tint, scale);
                    GameSfx.PlayAt(SfxCue.Pickup, chest, volume, 1.3f);
                    break;
                case CTF_FinisherSkin.Sparks:
                    GameFx.Play(FxKind.Sparks, chest, tint, scale * 2.2f);
                    GameFx.Poof(feet, height * 1.4f, tint, scale * 0.45f);
                    GameFx.Play(FxKind.ShockwaveRingFarFade, feet, tint, ringScale * 0.6f);
                    GameSfx.PlayAt(SfxCue.Hit, chest, volume, 1.5f);
                    break;
                case CTF_FinisherSkin.Shockwave:
                    GameFx.Play(FxKind.ShockwaveRingFarFade, feet, tint, ringScale);
                    GameFx.Poof(feet, height * 1.6f, tint, scale * 0.6f);
                    GameSfx.PlayAt(SfxCue.Explosion, chest, volume * 0.6f, 1.4f);
                    break;
                case CTF_FinisherSkin.Frost:
                    // A cold cloud first: pale shards alone vanished against the sky.
                    GameFx.Poof(feet, height * 1.6f, frostCloud, scale * 0.7f);
                    GameFx.Play(FxKind.Sparks, chest, Color.white, scale * 1.6f);
                    GameFx.Play(FxKind.ShockwaveRingFarFade, feet, tint, ringScale * 0.7f);
                    GameSfx.PlayAt(SfxCue.Hit, chest, volume, 0.6f);
                    break;
                case CTF_FinisherSkin.GoldRush:
                    // The coin burst is already gold: a pale tint keeps it gold rather than orange.
                    GameFx.Play(FxKind.CoinBurst, chest, coinTint, scale * 1.3f);
                    GameFx.Play(FxKind.Sparks, chest, tint, scale);
                    GameSfx.PlayAt(SfxCue.Coin, chest, volume);
                    break;
                case CTF_FinisherSkin.Inferno:
                    GameFx.Play(FxKind.ExplosionSmall, chest, tint, scale);
                    GameFx.Play(FxKind.Smoke, feet, new Color(0.25f, 0.22f, 0.2f), scale);
                    GameSfx.PlayAt(SfxCue.Explosion, chest, volume);
                    break;
                default:
                    return false;
            }
            return true;
        }
    }
}
