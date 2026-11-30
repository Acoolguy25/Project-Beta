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
        /// <summary>
        /// The fog is the sky's horizon haze (<see cref="MM_MapWiring.NightHaze"/>): the meadow and the far garden wall
        /// fade into the horizon rather than into a darker band under it.
        /// </summary>
        public static readonly Color FogColor = MM_MapWiring.NightHaze;
        /// <summary>
        /// Exponential squared fog density in world units. The haze is lighter than it was (it is drawn to survive the
        /// night grade), so it is thinner: the meadow just past the garden wall still reads as grass, and only its far
        /// edge (<see cref="MM_HotelBuilder"/>'s field reach) melts into the horizon. The rooms stay clear.
        /// </summary>
        public const float FogDensity = 0.003f;
        // Close to the mansion's: the robots' colours and the walls far from a lamp must still read.
        public static readonly Color AmbientSky = new(0.42f, 0.46f, 0.62f);
        public static readonly Color AmbientEquator = new(0.4f, 0.37f, 0.4f);
        public static readonly Color AmbientGround = new(0.25f, 0.22f, 0.24f);
        /// <summary>
        /// A pale silver, not blue: at (0.66, 0.74, 1) it laid lavender rectangles on the floors through every window and
        /// door, and turned the pool court's warm plaster mauve. The sky and the fog keep it night.
        /// </summary>
        public static readonly Color MoonColor = new(0.84f, 0.84f, 0.9f);
        /// <summary>
        /// Enough that the roof and the garden still read from above (the meadow glows a little of its own), and dim enough
        /// that the patches it throws indoors stay faint (it was 0.8).
        /// </summary>
        public const float MoonIntensity = 0.55f;

        /// <summary>The URP asset's additional-lights-per-object limit.</summary>
        public const int MaxLightsPerObject = 8;
        /// <summary>Floors and ceilings are cut into tiles no longer than this (plan metres) to stay under that limit.</summary>
        public const float MaxTile = 3f;
        /// <summary>Ceilings are cut finer: the fills hang close under them, so each fill reaches more of the ceiling than of the floor.</summary>
        public const float MaxCeilingTile = 2.5f;
        /// <summary>The lawn and garden paths, whose lamps are further apart.</summary>
        public const float MaxLawnTile = 5f;

        // ---- room fills: a grid of dim ceiling lights in the big rooms
        public static readonly Color FillColor = new(1f, 0.83f, 0.62f);
        /// <summary>Dim and wide (with <see cref="FillRange"/>), so a ceiling pool fades out rather than ending in a ring.</summary>
        public const float FillIntensity = 1.2f;
        /// <summary>One fill light per this many plan metres of room, each way.</summary>
        public const float FillSpacing = 7f;
        public const float FillRange = 5.5f;
        /// <summary>How far below the ceiling a fill hangs: low enough that its pool on the ceiling spreads and softens.</summary>
        public const float FillDrop = 1.2f;

        // ---- the flush fixture over every fill, so its light has a visible source
        /// <summary>The fixture's warm glass (#FFD9A0).</summary>
        public static readonly Color FixtureColor = new(1f, 0.851f, 0.627f);
        /// <summary>How brightly the fixture's glass glows (HDR multiplier on <see cref="FixtureColor"/>).</summary>
        public const float FixtureGlow = 1.5f;
        /// <summary>
        /// The most <see cref="FixtureGlow"/> may be: past this the bloom flares into a hard star. The mansion's lamp
        /// glass is 1.2 (MM_Authoring's lamp glow), and a lamp is meant to be the brightest thing in a room.
        /// </summary>
        public const float MaxFixtureGlow = 2f;
        /// <summary>The fixture's glowing disc and the wooden rim round it (plan metres, flush to the ceiling).</summary>
        public const float FixtureDiameter = 0.7f, FixtureDepth = 0.05f, FixtureRimDiameter = 0.8f, FixtureRimDepth = 0.03f;
        /// <summary>A fixture or chandelier keeps this clear (plan metres, past its rim) of a column: in the ballroom one cut into a column's capital.</summary>
        public const float FixtureColumnClearance = 0.6f;
        /// <summary>
        /// A chandelier keeps this clear (plan metres, past its ring) of a column instead: it hangs down into the view, so
        /// at 0.6 m it still overlapped a column's capital on screen from anywhere near the column (the ballroom's views).
        /// Clear by this much it hangs over the open floor between the columns and the walls.
        /// </summary>
        public const float ChandelierColumnClearance = 1.5f;

        /// <summary>
        /// The small warm lights in front of the reception desk (<see cref="MM_HotelPlan.CounterLights"/>): short and dim,
        /// just enough that the desk's front trim reads (it faces away from every lamp), not a pool on the floor.
        /// </summary>
        public static readonly Color CounterLightColor = new(1f, 0.76f, 0.48f);
        public const float CounterLightRange = 1.5f, CounterLightIntensity = 0.6f;

        static readonly Color Lamp = new(1f, 0.76f, 0.48f);
        static readonly Color Flame = new(1f, 0.62f, 0.3f);
        /// <summary>
        /// The pool's underwater lights: a greyed teal that lights the tiles under the water. The water's colour is its
        /// own glow (MM_HotelMaterials' water), so these only add depth: at 1.1, 0.15 m over the tiles, the floor under
        /// each still blew out to a white hotspot, so they are dimmer and hang just under the surface.
        /// </summary>
        public static readonly Color PoolGlow = new(0.42f, 0.7f, 0.8f);
        public const float PoolGlowIntensity = 0.3f;
        public const float PoolGlowRange = 6f;
        /// <summary>How far above the pool's floor its lights hang (plan metres): just under the water, as far from the tiles as the pool allows.</summary>
        public const float PoolGlowAboveFloor = 0.24f;

        /// <summary>The light a model gives off when it is placed with lit: true.</summary>
        public static bool TryGetPropLight(string model, out PropLight light) {
            light = model switch {
                "furniture/lamp_standing" => new PropLight(0.82f, Lamp, 5f, 3f),
                "furniture/lamp_table" => new PropLight(0.68f, Lamp, 3.6f, 2.2f),
                "halloween/lantern_standing" => new PropLight(0.75f, Flame, 4.5f, 2.4f),
                "halloween/lantern_hanging" => new PropLight(0.5f, Flame, 5f, 2.6f),
                "halloween/post_lantern" => new PropLight(0.85f, Flame, 4.5f, 2.4f),
                _ => default,
            };
            return light.range > 0f;
        }

        /// <summary>A shadowless point light (URP's additional lights cast none here) under <paramref name="parent"/>.</summary>
        public static Light NewPointLight(string name, Transform parent, Vector3 localPosition, Color color, float range, float intensity) {
            GameObject go = new(name, typeof(Light));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            Light light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>Like <see cref="TryGetPropLight"/>, but a plan that marks an unlightable model as lit is a mistake worth stopping for.</summary>
        public static PropLight PropLightFor(string model) =>
            TryGetPropLight(model, out PropLight light) ? light
                : throw new System.ArgumentException($"[MM] '{model}' is marked lit but has no light in {nameof(MM_HotelLighting)}.{nameof(TryGetPropLight)}.");
    }
}
