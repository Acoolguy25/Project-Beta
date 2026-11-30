using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Ryan > Murder Mystery > Wire Maps: gathers the mansion's pieces in murder_mystery_start (the map model,
    /// its lamps, backdrop and extra floor) under one root with an <see cref="MM_MapSite"/>, so the mansion can
    /// be switched off while another map is played. The moonlight moves out to the scene root, since every
    /// map shares it. Safe to run again: it only moves what is still loose.
    /// </summary>
    public static class MM_MapWiring {
        public const string MansionRootName = "Map Mansion";
        /// <summary>The scene roots that belong to the mansion: the model, the lamps and the backdrop the atmosphere pass adds, and a stray floor slab.</summary>
        static readonly string[] MansionParts = { "Map", "MM_Lamps", "MM_Backdrop", "Floor (1)" };
        /// <summary>Editor leftovers that were never part of a round (both are switched off): they go under the mansion too, out of the way.</summary>
        static readonly string[] MansionLeftovers = { "Capsule", "Camera" };

        const string NightSkyPath = MM_Authoring.Root + "/Materials/MM_NightSky.mat";
        /// <summary>The night sky's gradient, a half-float texture (so its dark blues have no 8-bit steps) the sky material maps round the world.</summary>
        const string NightSkyGradientPath = MM_Authoring.Root + "/Materials/MM_NightSkyGradient.asset";

        // ---- the night sky (sRGB scene colours): a hazy blue at the horizon, deepening to navy overhead, with a moon.
        // These are drawn for the grade every map is seen through (the HUD's WarmIndoor mood: ACES, +0.35 EV and a warm
        // white balance). ACES has a long toe: it crushes colours this dark to a fifth to a seventh of their linear value
        // and the warm balance takes more of the blue, so a zenith drawn at #13192E came out #03050E on screen and read as
        // flat black. The colours below are that much lighter, so on screen the zenith shows about #0A112B and the haze
        // about #161C38. The mood is the shared kit's (Packages/com.ryan.gameframework); the sky allows for it here
        // rather than every game's look changing.
        /// <summary>
        /// The night haze along the horizon. The hotel's fog is this same colour (<see cref="Hotel.MM_HotelLighting.FogColor"/>),
        /// so the meadow fades into the sky's horizon instead of a black band under a lighter sky.
        /// </summary>
        public static readonly Color NightHaze = new(0.16f, 0.19f, 0.34f);
        /// <summary>Straight up: deep navy, not black.</summary>
        static readonly Color NightZenith = new(0.12f, 0.155f, 0.29f);
        /// <summary>
        /// Below the horizon (seen past the edge of the ground, and from above): the haze itself, so where the meadow
        /// gives out it meets the same colour the fog has faded it to, never a band darker than the sky over it.
        /// </summary>
        static readonly Color NightGround = NightHaze;
        /// <summary>
        /// How the sky darkens with height: the blend from horizon to zenith follows the sine of the elevation to
        /// this power, so below 1 the haze stays low and most of the sky is the zenith's navy.
        /// </summary>
        const float NightSkyFalloff = 0.55f;
        /// <summary>The horizon fades into the ground over this many degrees below it, so there is no hard line.</summary>
        const float NightHorizonBlur = 4f;
        /// <summary>
        /// Rows from straight down to straight up and columns round, each about a third of a degree: fine enough for the
        /// moon's disc to stay round (the sky's own gradient would need only a few columns).
        /// </summary>
        const int NightSkyRows = 512, NightSkyColumns = 1024;

        // ---- the moon (degrees; an HDR colour, so its disc blooms a little under the grade)
        /// <summary>Where the moon stands: turned this far from north (+z) towards east (+x), and this high over the horizon.</summary>
        const float MoonAzimuth = 20f, MoonElevation = 24f;
        /// <summary>The moon's disc: its angular radius, and how far its edge softens.</summary>
        const float MoonRadius = 1.6f, MoonEdge = 0.35f;
        /// <summary>
        /// The disc's colour (a cool ivory, past 1 so it glows) and the halo round it: its colour at the rim and how far
        /// (degrees) it fades out. At (0.1, 0.11, 0.15) over 9 degrees the grade's toe swallowed it and the moon had no halo.
        /// </summary>
        static readonly Color MoonColor = new(1.6f, 1.55f, 1.4f), MoonHaloColor = new(0.38f, 0.38f, 0.46f);
        const float MoonHaloRadius = 12f;

        // ---- the stars: a sparse, fixed scatter of single texels (each about a third of a degree)
        /// <summary>The share of the sky's texels that hold a star.</summary>
        const float StarDensity = 0.0025f;
        /// <summary>Stars start this high (degrees) and reach full strength this many degrees higher: the horizon haze hides the low ones.</summary>
        const float StarMinElevation = 6f, StarFadeDegrees = 20f;
        /// <summary>A star's brightness (linear, added to the sky) runs from the first to the second, most of them faint.</summary>
        const float StarMinBrightness = 0.08f, StarMaxBrightness = 0.55f;
        /// <summary>A faint blue-white.</summary>
        static readonly Color StarColor = new(0.85f, 0.88f, 1f);
        /// <summary>Seeds for where the stars are and how bright each is, so a rerun draws the same sky.</summary>
        const int StarPlaceSeed = 17, StarBrightnessSeed = 29;
        /// <summary>The panoramic sky shader doubles its tint (unity_ColorSpaceDouble): mid grey leaves the gradient's colours as drawn.</summary>
        static readonly Color PanoramicNeutralTint = new(0.5f, 0.5f, 0.5f, 0.5f);
        /// <summary>
        /// The mansion's first vote-picture pose (world space; the mansion's root sits at the origin): the tiled hall by the
        /// distributor. Only for a mansion that has no view yet: Light Mansion frames the picture on a furnished spot it has
        /// dressed (<see cref="MM_MansionLighting"/>), and that view is kept.
        /// </summary>
        static readonly Vector3 MansionViewFrom = new(990f, 28f, 1005f), MansionViewAt = new(1012f, 19f, 1050f);

        [MenuItem("Ryan/Murder Mystery/Wire Maps")]
        public static void Wire() {
            MM_Authoring.EditInStartScene(scene => {
                MansionRoot(scene);
                return true;
            });
        }

        /// <summary>The mansion's root, made and filled on first use (see the class summary).</summary>
        internal static Transform MansionRoot(Scene scene) {
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(o => o.name == MansionRootName);
            if (root == null) {
                root = new GameObject(MansionRootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                MM_MapSite site = root.AddComponent<MM_MapSite>();
                site.id = MM_MapId.Mansion;
                CopyNight(site, scene);
                Undo.RegisterCreatedObjectUndo(root, "Murder mystery mansion root");
            }
            MM_MapSite mansion = root.GetComponent<MM_MapSite>();
            if (mansion.sky == null)
                mansion.sky = NightSky();
            if (root.transform.Find(MM_MapPreviews.ViewName) == null)
                MM_MapPreviews.PlaceView(root.transform, root.transform.InverseTransformPoint(MansionViewFrom), root.transform.InverseTransformPoint(MansionViewAt));
            foreach (GameObject part in scene.GetRootGameObjects())
                if (MansionParts.Contains(part.name) || MansionLeftovers.Contains(part.name))
                    Undo.SetTransformParent(part.transform, root.transform, true, "Gather the mansion");
            // Every map is lit by the same moon: keep it out of the mansion's root, or the hotel would have none.
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional)
                    Undo.SetTransformParent(light.transform, null, true, "Moonlight to the scene root");
            return root.transform;
        }

        /// <summary>
        /// The night sky every map shares (made on first use, updated on every call): a smooth gradient from a hazy
        /// blue horizon to deep navy overhead, so an open court or a window shows night instead of a day sky or a void.
        /// <para>
        /// It used to be Unity's procedural sky, which works its colour out per vertex of a coarse sphere and draws it
        /// in 8 bits. Now the gradient is worked out per row of a half-float lat-long texture, and the panoramic sky
        /// shader samples it per pixel, so the sky itself is smooth.
        /// </para>
        /// <para>
        /// The bands still seen in play are not the sky's: with the URP asset's Grading Mode on Low Dynamic Range, the
        /// grade is applied through an 8-bit lookup table of linear colour after tonemapping, so a dark blue's red and
        /// green come out in steps of 1/255 linear (0, 13, 22 in sRGB), and the vignette bends those steps into wavy
        /// bands. Dithering comes after the table and cannot hide a 13-level step. High Dynamic Range grading (a
        /// half-float, log-encoded table) removes them; here the gradient is kept gentle so it crosses few steps.
        /// </para>
        /// </summary>
        public static Material NightSky() {
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(NightSkyPath);
            Shader panoramic = Shader.Find("Skybox/Panoramic");
            if (sky == null) {
                sky = new Material(panoramic);
                AssetDatabase.CreateAsset(sky, NightSkyPath);
            }
            // The same asset (every map's site refers to it) changes shader in place.
            sky.shader = panoramic;
            sky.SetTexture("_MainTex", NightSkyGradient());
            // Latitude-longitude mapping over the whole sphere, as drawn.
            sky.SetFloat("_Mapping", 1f);
            sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            sky.SetFloat("_ImageType", 0f);
            sky.SetFloat("_MirrorOnBack", 0f);
            sky.SetFloat("_Layout", 0f);
            sky.SetFloat("_Rotation", 0f);
            sky.SetFloat("_Exposure", 1f);
            sky.SetColor("_Tint", PanoramicNeutralTint);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        /// <summary>
        /// The night sky's texture (see <see cref="NightSky"/>), drawn again on every call: lat-long, v 0 straight down and
        /// 1 straight up, u round the world as the panoramic shader reads it (u 0.25 looks north, +z).
        /// </summary>
        static Texture2D NightSkyGradient() {
            Texture2D gradient = AssetDatabase.LoadAssetAtPath<Texture2D>(NightSkyGradientPath);
            bool created = gradient == null;
            if (created)
                gradient = new Texture2D(NightSkyColumns, NightSkyRows, TextureFormat.RGBAHalf, false, true);
            else
                gradient.Reinitialize(NightSkyColumns, NightSkyRows, TextureFormat.RGBAHalf, false);
            gradient.name = "MM_NightSkyGradient";
            gradient.wrapModeU = TextureWrapMode.Repeat;
            gradient.wrapModeV = TextureWrapMode.Clamp;
            gradient.filterMode = FilterMode.Bilinear;
            Vector3 moon = Direction(MoonAzimuth * Mathf.Deg2Rad, MoonElevation * Mathf.Deg2Rad);
            Color moonDisc = MoonColor.linear, moonHalo = MoonHaloColor.linear;
            var pixels = new Color[NightSkyColumns * NightSkyRows];
            for (int row = 0; row < NightSkyRows; row++) {
                float elevation = ((row + 0.5f) / NightSkyRows - 0.5f) * 180f;
                Color sky;
                if (elevation >= 0f) {
                    float up = Mathf.Pow(Mathf.Sin(elevation * Mathf.Deg2Rad), NightSkyFalloff);
                    sky = Color.Lerp(NightHaze.linear, NightZenith.linear, up);
                } else {
                    sky = Color.Lerp(NightHaze.linear, NightGround.linear, Mathf.SmoothStep(0f, 1f, -elevation / NightHorizonBlur));
                }
                for (int column = 0; column < NightSkyColumns; column++) {
                    Color c = sky + Star(row, column, elevation, moon);
                    // Only rows near the moon's height can hold any of it.
                    if (Mathf.Abs(elevation - MoonElevation) < MoonHaloRadius) {
                        float away = Vector3.Angle(LookOf(column, elevation), moon);
                        if (away < MoonHaloRadius) {
                            float halo = 1f - away / MoonHaloRadius;
                            c += moonHalo * (halo * halo);
                            c = Color.Lerp(c, moonDisc, Mathf.SmoothStep(0f, 1f, (MoonRadius + MoonEdge - away) / (2f * MoonEdge)));
                        }
                    }
                    c.a = 1f;
                    pixels[row * NightSkyColumns + column] = c;
                }
            }
            gradient.SetPixels(pixels);
            gradient.Apply(false);
            if (created)
                AssetDatabase.CreateAsset(gradient, NightSkyGradientPath);
            else
                EditorUtility.SetDirty(gradient);
            return gradient;
        }

        /// <summary>The direction the sky texture's <paramref name="column"/> looks at <paramref name="elevation"/> (degrees).</summary>
        static Vector3 LookOf(int column, float elevation) {
            // The panoramic shader's longitude: u = 0.5 - atan2(z, x) / 2pi.
            float longitude = (0.5f - (column + 0.5f) / NightSkyColumns) * 2f * Mathf.PI;
            float lat = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(longitude) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(longitude) * Mathf.Cos(lat));
        }

        /// <summary>
        /// The star, if any, in the sky texture's texel at <paramref name="row"/> and <paramref name="column"/> (added to the
        /// sky there): a fixed scatter (<see cref="StarDensity"/>), faded in above the horizon haze and left out of the moon's halo.
        /// </summary>
        static Color Star(int row, int column, float elevation, Vector3 moon) {
            if (elevation < StarMinElevation || Hash01(column, row, StarPlaceSeed) >= StarDensity)
                return Color.clear;
            if (Vector3.Angle(LookOf(column, elevation), moon) < MoonHaloRadius)
                return Color.clear;
            float strength = Hash01(column, row, StarBrightnessSeed);
            float brightness = Mathf.Lerp(StarMinBrightness, StarMaxBrightness, strength * strength);
            float fade = Mathf.SmoothStep(0f, 1f, (elevation - StarMinElevation) / StarFadeDegrees);
            Color star = StarColor.linear * (brightness * fade);
            star.a = 0f;
            return star;
        }

        /// <summary>A fixed pseudo-random number in 0..1 for a texel and a seed (an integer hash, so the sky is the same on every run).</summary>
        static float Hash01(int x, int y, int seed) {
            unchecked {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>The world direction at <paramref name="azimuth"/> from north (+z) towards east (+x) and <paramref name="elevation"/> over the horizon (radians).</summary>
        static Vector3 Direction(float azimuth, float elevation) =>
            new(Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));

        /// <summary>
        /// How strongly every surface mirrors the scene's default reflection. The start scene has no baked lighting, so
        /// that reflection is Unity's default daytime sky: at full strength it put a pale blue sheen on the mansion's plaster
        /// (and washed the walls out in its vote picture). At night it is kept faint.
        /// </summary>
        const float NightReflectionIntensity = 0.2f;

        /// <summary>The scene-wide night settings every map shares (the start scene must be the active one): see <see cref="NightReflectionIntensity"/>.</summary>
        internal static void ApplySharedNight() {
            RenderSettings.reflectionIntensity = NightReflectionIntensity;
        }

        /// <summary>Keeps the mansion's look as it is: its site takes the scene's fog, ambient light and moon.</summary>
        static void CopyNight(MM_MapSite site, Scene scene) {
            site.fogColor = RenderSettings.fogColor;
            site.fogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
            site.ambientSky = RenderSettings.ambientSkyColor;
            site.ambientEquator = RenderSettings.ambientEquatorColor;
            site.ambientGround = RenderSettings.ambientGroundColor;
            Light moon = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true))
                .FirstOrDefault(light => light.type == LightType.Directional);
            if (moon != null) {
                site.moonColor = moon.color;
                site.moonIntensity = moon.intensity;
            }
        }

        /// <summary>The mansion's MM_MapSite (made by <see cref="MansionRoot"/> when missing).</summary>
        internal static MM_MapSite MansionSite(Scene scene) => MansionRoot(scene).GetComponent<MM_MapSite>();

        /// <summary>The agent type the mansion's NavMesh is baked for: the NPC robot's. Another map must match it.</summary>
        public static int AgentTypeOfMansion(Scene scene) {
            NavMeshSurface surface = MansionRoot(scene).GetComponentInChildren<NavMeshSurface>(true)
                ?? throw new System.InvalidOperationException("[MM] The mansion has no NavMeshSurface to copy the agent type from.");
            return surface.agentTypeID;
        }
    }
}
