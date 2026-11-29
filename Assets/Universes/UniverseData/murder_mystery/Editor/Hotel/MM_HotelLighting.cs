using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>The light a lit prop gives off, placed inside the model (plan metres, before the map scale).</summary>
    public readonly struct PropLight {
        /// <summary>Height of the light as a share of the model's height (inside the shade or lantern).</summary>
        public readonly float height;
        public readonly Color color;
        public readonly float range, intensity;

        public PropLight(float height, Color color, float range, float intensity) {
            this.height = height; this.color = color; this.range = range; this.intensity = intensity;
        }
    }

    /// <summary>
    /// How Hotel Aurora is lit: a clear, cold night outside (a pale moon over the pool court and the gardens)
    /// and warm lamplight inside, over a low ambient, so rooms read as pools of light with darker corners
    /// to hide in. Ranges and intensities are for the plan in metres: the builder multiplies ranges by the map
    /// scale and intensities by its square (point lights fall off with distance squared). Every light is a shadowless point light; the builder fails if any surface is reached by
    /// more lights than the renderer's per-object limit (<see cref="MaxLightsPerObject"/>), since URP drops
    /// the extra ones and lamp pools then pop as the camera moves.
    /// Tune here, then run Ryan > Murder Mystery > Build Hotel.
    /// </summary>
    public static class MM_HotelLighting {
        // ---- the night (MM_MapSite applies these when the hotel is shown)
        public static readonly Color FogColor = new(0.04f, 0.055f, 0.09f);
        /// <summary>Exponential squared fog density in world units: the far garden wall fades, the court does not.</summary>
        public const float FogDensity = 0.0055f;
        // Close to the mansion's: the robots' colours and the walls far from a lamp must still read.
        public static readonly Color AmbientSky = new(0.42f, 0.46f, 0.62f);
        public static readonly Color AmbientEquator = new(0.4f, 0.37f, 0.4f);
        public static readonly Color AmbientGround = new(0.25f, 0.22f, 0.24f);
        public static readonly Color MoonColor = new(0.66f, 0.74f, 1f);
        public const float MoonIntensity = 0.42f;

        /// <summary>The URP asset's additional-lights-per-object limit.</summary>
        public const int MaxLightsPerObject = 8;
        /// <summary>Floors and ceilings are cut into tiles no longer than this (plan metres) to stay under that limit.</summary>
        public const float MaxTile = 4f;
        /// <summary>The lawn and garden paths, whose lamps are further apart.</summary>
        public const float MaxLawnTile = 12f;

        // ---- room fills: a grid of dim ceiling lights in the big rooms
        public static readonly Color FillColor = new(1f, 0.83f, 0.62f);
        public const float FillIntensity = 1.5f;
        /// <summary>One fill light per this many plan metres of room, each way.</summary>
        public const float FillSpacing = 7f;
        public const float FillRange = 4.5f;
        /// <summary>How far below the ceiling a fill hangs.</summary>
        public const float FillDrop = 0.5f;

        static readonly Color Lamp = new(1f, 0.76f, 0.48f);
        static readonly Color Flame = new(1f, 0.62f, 0.3f);
        static readonly Color StreetLamp = new(1f, 0.85f, 0.62f);
        /// <summary>The pool's underwater glow.</summary>
        public static readonly Color PoolGlow = new(0.3f, 0.75f, 1f);
        public const float PoolGlowIntensity = 2.2f;
        public const float PoolGlowRange = 6f;

        /// <summary>The light a model gives off when it is placed with lit: true.</summary>
        public static bool TryGetPropLight(string model, out PropLight light) {
            light = model switch {
                "furniture/lamp_standing" => new PropLight(0.82f, Lamp, 5f, 3f),
                "furniture/lamp_table" => new PropLight(0.68f, Lamp, 3.6f, 2.2f),
                "halloween/lantern_standing" => new PropLight(0.75f, Flame, 4.5f, 2.4f),
                "halloween/lantern_hanging" => new PropLight(0.5f, Flame, 5f, 2.6f),
                "city/streetlight" => new PropLight(0.92f, StreetLamp, 7.5f, 3.4f),
                _ => default,
            };
            return light.range > 0f;
        }

        /// <summary>Like <see cref="TryGetPropLight"/>, but a plan that marks an unlightable model as lit is a mistake worth stopping for.</summary>
        public static PropLight PropLightFor(string model) =>
            TryGetPropLight(model, out PropLight light) ? light
                : throw new System.ArgumentException($"[MM] '{model}' is marked lit but has no light in {nameof(MM_HotelLighting)}.{nameof(TryGetPropLight)}.");
    }
}
