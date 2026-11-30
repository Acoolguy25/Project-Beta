using System;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// The shared edge-only danger vignette (the centre of the view stays clear) has one setting; two
    /// things in Flag Wars want it: an enemy carrying your flag, one hit left, and your own overcharge
    /// (a soft orange glow). Each sets its own source here and the strongest one shows. A source may
    /// settle (<see cref="CTF_Rules.SettledEdge"/>): <see cref="Tick"/>, called every frame, eases it down.
    /// </summary>
    public static class CTF_EdgeVignette {
        public enum Source { FlagTaken, LowHealth, Overcharge }

        struct Want {
            public float strength, maxAlpha, pulses, settleSeconds, restingShare, since;
            public Color color;
        }

        static readonly Want[] wants = new Want[Enum.GetValues(typeof(Source)).Length];
        static float shownStrength = -1f;
        static int shownSource = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() {
            for (int i = 0; i < wants.Length; i++) wants[i] = default;
            shownStrength = -1f;
            shownSource = -1;
        }

        /// <param name="settleSeconds">0: holds <paramref name="strength"/>. Otherwise it eases to <paramref name="restingShare"/> of it over that long (restarting when it grows).</param>
        public static void Set(Source source, float strength, Color color, float maxAlpha, float pulsesPerSecond,
                               float settleSeconds = 0f, float restingShare = 1f) {
            strength = Mathf.Clamp01(strength);
            Want old = wants[(int)source];
            float since = strength > old.strength + 1e-4f ? Time.unscaledTime : old.since;
            wants[(int)source] = new Want {
                strength = strength, color = color, maxAlpha = maxAlpha, pulses = pulsesPerSecond,
                settleSeconds = settleSeconds, restingShare = restingShare, since = since,
            };
            Apply();
        }

        /// <summary>Eases settling sources; cheap when nothing changes.</summary>
        public static void Tick() => Apply();

        static float Current(in Want w) => CTF_Rules.SettledEdge(w.strength, Time.unscaledTime - w.since, w.settleSeconds, w.restingShare);

        public static void Clear(Source source) => Set(source, 0f, Color.clear, 0f, 0f);

        static void Apply() {
            int best = -1;
            float bestAlpha = 0f;
            for (int i = 0; i < wants.Length; i++) {
                float alpha = Current(wants[i]) * wants[i].maxAlpha;
                if (alpha <= bestAlpha) continue;
                bestAlpha = alpha;
                best = i;
            }
            float strength = best < 0 ? 0f : Current(wants[best]);
            // Skip the call when nothing visible changed (Tick runs every frame).
            if (best == shownSource && Mathf.Abs(strength - shownStrength) < 0.002f) return;
            shownSource = best;
            shownStrength = strength;
            if (best < 0) {
                ScreenFx.SetDanger(0f);
                return;
            }
            var w = wants[best];
            ScreenFx.SetDanger(strength, w.color, w.maxAlpha, w.pulses);
        }
    }
}
