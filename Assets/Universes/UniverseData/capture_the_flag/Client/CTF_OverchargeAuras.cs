using System;
using System.Collections.Generic;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Shows who is overcharged: embers rise off every overcharged robot (so you know which enemy hits
    /// harder before it hits you), and your own overcharge glows at the screen edge. The server decides
    /// the damage; this only follows the power-up broadcasts. An overcharge belongs to one body, so it
    /// ends when that body is gone (a death).
    /// </summary>
    [Serializable]
    public sealed class CTF_OverchargeAuras {
        [Tooltip("Matches CTF_Authoring.PowerUpColor(Overcharge).")]
        public Color color = new(1f, 0.48f, 0.12f);
        [Tooltip("Seconds between ember bursts on an overcharged robot.")]
        [Min(0.05f)] public float emberSeconds = 0.3f;
        [Min(0.1f)] public float emberScale = 0.8f;
        [Tooltip("Metres above the feet where the embers start (the robot is about 5.6 m tall).")]
        [Min(0f)] public float emberHeight = 2.8f;
        [Tooltip("Your own overcharge: a slow orange glow at the screen edge (an enemy carrying your flag shows over it). " +
                 "Strong enough to read over the low-health edge (at 0.5 x 0.22 it was lost against it), but not a grade over " +
                 "the whole view: the crosshair's ring already counts the time down.")]
        [Range(0f, 1f)] public float edgeStrength = 0.6f;
        [Tooltip("Most the edge glow covers (0-1 alpha) at the peak of its pulse.")]
        [Range(0f, 1f)] public float edgeMaxAlpha = 0.15f;
        [Tooltip("The edge's own colour: a deeper orange than the embers, so it does not read as the pink of a warm sky or the low-health red.")]
        public Color edgeColor = new(1f, 0.42f, 0f);
        [Min(0f)] public float edgePulsesPerSecond = 0.8f;

        struct Aura {
            public Transform body;
            public float until, seconds;
        }

        readonly Dictionary<int, Aura> auras = new();
        readonly List<int> ended = new();
        float nextEmbers;
        bool edgeOn;

        /// <summary>Actor <paramref name="actorId"/> took an overcharge lasting <paramref name="seconds"/>.</summary>
        public void Begin(int actorId, Transform body, float seconds) {
            if (body == null || seconds <= 0f) return;
            auras[actorId] = new Aura { body = body, until = Time.time + seconds, seconds = seconds };
        }

        public bool IsOvercharged(int actorId) => auras.ContainsKey(actorId);

        /// <summary>The share of <paramref name="actorId"/>'s overcharge still to run: 1 when it starts, 0 when it has none.</summary>
        public float ShareLeft(int actorId) =>
            auras.TryGetValue(actorId, out Aura aura) && aura.seconds > 0f ? Mathf.Clamp01((aura.until - Time.time) / aura.seconds) : 0f;

        /// <summary>Every overcharge ends (the match is over, or this client left).</summary>
        public void Clear() {
            auras.Clear();
            SetEdge(false);
        }

        /// <summary>
        /// Once per frame: drops ended overcharges (time up, or the body it belonged to is gone: <paramref name="bodyOf"/>
        /// no longer returns it) and puts embers on the rest. Your own body shows none (the camera is inside it).
        /// </summary>
        public void Tick(Func<int, Transform> bodyOf, int myId) {
            float now = Time.time;
            ended.Clear();
            foreach (var pair in auras)
                if (now >= pair.Value.until || pair.Value.body == null || bodyOf(pair.Key) != pair.Value.body) ended.Add(pair.Key);
            foreach (int id in ended) auras.Remove(id);
            SetEdge(auras.ContainsKey(myId));
            if (auras.Count == 0 || now < nextEmbers) return;
            nextEmbers = now + emberSeconds;
            foreach (var pair in auras) {
                if (pair.Key == myId) continue;
                Transform body = pair.Value.body;
                GameFx.Play(FxKind.Sparks, body.position + body.up * emberHeight, body.up, color, emberScale);
            }
        }

        void SetEdge(bool on) {
            if (on == edgeOn) return;
            edgeOn = on;
            if (on) CTF_EdgeVignette.Set(CTF_EdgeVignette.Source.Overcharge, edgeStrength, edgeColor, edgeMaxAlpha, edgePulsesPerSecond);
            else CTF_EdgeVignette.Clear(CTF_EdgeVignette.Source.Overcharge);
        }
    }
}
