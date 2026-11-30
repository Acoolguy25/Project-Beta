using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// Which night this is: most are still, but some come with weather or a restless village. Chosen from the night's seed, so the
    /// server and the tests agree on it, and sent with the state so every client draws the same fog.
    /// </summary>
    public enum CH_NightVariant : byte {
        /// <summary>The Drowned Choir as written.</summary>
        Still = 0,
        /// <summary>Thick fog off the water: you see less and so does he, and the dark is closer.</summary>
        Fog = 1,
        /// <summary>The village is awake: scares and Hushes come much more often.</summary>
        Restless = 2,
        /// <summary>The choir keeps its silence longer each time: Hushes last half again as long.</summary>
        LongHush = 3
    }

    /// <summary>The numbers a <see cref="CH_NightVariant"/> changes. A scale of 1 changes nothing.</summary>
    public readonly struct CH_VariantRules {
        public readonly float FogScale, SightScale, HushIntervalScale, HushSecondsScale, ScareIntervalScale, RewardScale;

        /// <summary>A still night: nothing changes. (A struct's own <c>new()</c> is all zeros, so never use it as a rule set.)</summary>
        public static CH_VariantRules Still => new(1f);

        public CH_VariantRules(float fog = 1f, float sight = 1f, float hushInterval = 1f, float hushSeconds = 1f, float scareInterval = 1f, float reward = 1f) {
            FogScale = fog;
            SightScale = sight;
            HushIntervalScale = hushInterval;
            HushSecondsScale = hushSeconds;
            ScareIntervalScale = scareInterval;
            RewardScale = reward;
        }
    }

    public static class CH_NightVariants {
        public const int Count = 4;

        /// <summary>Four nights in ten are still; the rest share the others.</summary>
        public static CH_NightVariant ForSeed(int seed) {
            int roll = new System.Random(unchecked(seed * 31 + 0x5F37)).Next(10);
            return roll switch {
                < 4 => CH_NightVariant.Still,
                < 6 => CH_NightVariant.Fog,
                < 8 => CH_NightVariant.Restless,
                _ => CH_NightVariant.LongHush
            };
        }

        public static CH_VariantRules Rules(CH_NightVariant variant) => variant switch {
            CH_NightVariant.Fog => new CH_VariantRules(fog: 1.8f, sight: 0.75f, reward: 1.25f),
            CH_NightVariant.Restless => new CH_VariantRules(hushInterval: 0.6f, scareInterval: 0.6f, reward: 1.25f),
            CH_NightVariant.LongHush => new CH_VariantRules(hushSeconds: 1.5f, reward: 1.4f),
            _ => CH_VariantRules.Still
        };

        /// <summary>The line under the act card, or null on a still night.</summary>
        public static string Title(CH_NightVariant variant) => variant switch {
            CH_NightVariant.Fog => "FOG OFF THE WATER",
            CH_NightVariant.Restless => "THE VILLAGE IS AWAKE",
            CH_NightVariant.LongHush => "THE LONG HUSH",
            _ => null
        };
    }
}
