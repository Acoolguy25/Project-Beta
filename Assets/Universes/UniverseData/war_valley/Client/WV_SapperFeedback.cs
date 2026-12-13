using System;
using System.Collections.Generic;
using FishNet.Transporting;
using RyanAssets.Characters.Shared;
using RyanAssets.GameFeel;
using RyanAssets.Shared.Component;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>Tuning for <see cref="WV_SapperFeedback"/>, serialized on the client controller.</summary>
    [Serializable]
    public sealed class WV_SapperFeedbackTuning {
        [Tooltip("Colour of the blinking charge on a sapper's back, and of its blast's sparks.")]
        public Color chargeColor = new(1f, 0.25f, 0.12f, 1f);
        [Tooltip("Seconds between two blinks of a sapper's charge.")]
        [Min(0.1f)] public float blinkInterval = 0.45f;
        [Tooltip("Size of one blink.")]
        [Min(0.1f)] public float blinkScale = 2.2f;
        [Tooltip("Where the charge sits on the body, as a share of the sapper's height.")]
        [Range(0f, 1.2f)] public float chargeHeight = 0.72f;
        [Tooltip("Camera-shake radius of a sapper's blast (m).")]
        [Min(1f)] public float blastShakeRadius = 60f;
        [Tooltip("Blinks further than this from the camera are skipped (m).")]
        [Min(10f)] public float effectsDistance = 240f;
    }

    /// <summary>
    /// Makes sappers (<see cref="WV_Sappers"/>) readable before they arrive: the charge on every sapper
    /// blinks red, and its blast goes off with a big explosion where the server set it off. Sappers are
    /// told apart by the display name the server gives them.
    /// </summary>
    public sealed class WV_SapperFeedback {
        readonly WV_SapperFeedbackTuning tuning;
        readonly List<GameCharacter> sappers = new();
        readonly HashSet<GameCharacter> watched = new();
        float nextBlink;
        bool enabled;

        public WV_SapperFeedback(WV_SapperFeedbackTuning tuning) {
            this.tuning = tuning ?? new WV_SapperFeedbackTuning();
        }

        public void Enable() {
            if (enabled)
                return;
            enabled = true;
            GameCharacter.GameCharacterAdded += Watch;
            GameCharacter.GameCharacterRemoved += Forget;
            foreach (List<GameCharacter> team in GameCharacter.TeamToCharacter.Values) {
                foreach (GameCharacter character in team)
                    Watch(character);
            }
        }

        public void Disable() {
            if (!enabled)
                return;
            enabled = false;
            GameCharacter.GameCharacterAdded -= Watch;
            GameCharacter.GameCharacterRemoved -= Forget;
            foreach (GameCharacter character in watched) {
                if (character != null)
                    character.DisplayNameChanged -= HandleNameChanged;
            }
            watched.Clear();
            sappers.Clear();
        }

        /// <summary>Every frame: one blink for every sapper in view, all on one beat so they read as a warning light.</summary>
        public void Tick(Camera camera) {
            if (!enabled || sappers.Count == 0 || Time.time < nextBlink)
                return;
            nextBlink = Time.time + tuning.blinkInterval;
            Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
            float range = tuning.effectsDistance * tuning.effectsDistance;
            for (int i = sappers.Count - 1; i >= 0; i--) {
                GameCharacter sapper = sappers[i];
                if (sapper == null || sapper.IsDead) {
                    sappers.RemoveAt(i);
                    continue;
                }
                Vector3 charge = ChargePoint(sapper);
                if (camera != null && (charge - eye).sqrMagnitude > range)
                    continue;
                GameFx.Play(FxKind.Sparks, charge, tuning.chargeColor, tuning.blinkScale);
            }
        }

        void Watch(GameCharacter character) {
            if (character == null || !watched.Add(character))
                return;
            // The name arrives with the spawn or a moment after it, so the sapper list follows the name.
            character.DisplayNameChanged += HandleNameChanged;
            Classify(character);
        }

        void Forget(GameCharacter character) {
            if (character == null)
                return;
            if (watched.Remove(character))
                character.DisplayNameChanged -= HandleNameChanged;
            sappers.Remove(character);
        }

        void HandleNameChanged(EntityBase entity) {
            if (entity is GameCharacter character)
                Classify(character);
        }

        void Classify(GameCharacter character) {
            bool sapper = character.DisplayName == WV_Sappers.DisplayName;
            if (sapper && !sappers.Contains(character))
                sappers.Add(character);
            else if (!sapper)
                sappers.Remove(character);
        }

        Vector3 ChargePoint(GameCharacter sapper) {
            Collider body = sapper.GetComponent<Collider>();
            float height = body != null ? body.bounds.size.y : 5f;
            return sapper.transform.position + Vector3.up * height * tuning.chargeHeight - sapper.transform.forward * 0.6f;
        }

        /// <summary>The server's <see cref="WV_SapperBlast"/>: a sapper blew up here.</summary>
        public void HandleBlast(WV_SapperBlast blast, Channel channel) {
            GameFx.Explosion(blast.position, large: true, radius: tuning.blastShakeRadius);
            GameFx.Play(FxKind.ShockwaveRing, blast.position, tuning.chargeColor, WV_Sappers.BlastRadius * 0.25f);
            GameSfx.PlayAt(SfxCue.ExplosionLarge, blast.position);
        }
    }
}
