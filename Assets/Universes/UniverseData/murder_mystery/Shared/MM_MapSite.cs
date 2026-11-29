using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// The root of one map in murder_mystery_start. Every map lives in the scene at once, far apart; only the
    /// one being played is active, so its NavMesh (a NavMeshSurface under the root), lamps, coins and
    /// spawns are the only ones the server sees, and clients only draw and light that one.
    /// <see cref="Show"/> switches maps and applies the map's night (fog and ambient light), which is
    /// scene-wide, so each map carries its own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MM_MapSite : MonoBehaviour {
        [Tooltip("Which map this root holds.")]
        public MM_MapId id;

        [Tooltip("The map's picture on the map vote (rendered by Ryan > Murder Mystery > Render Map Previews).")]
        public Sprite preview;

        [Header("Night (applied when the map is shown)")]
        public Color fogColor = new(0.05f, 0.06f, 0.09f);
        [Min(0f)] public float fogDensity = 0.004f;
        public Color ambientSky = new(0.16f, 0.18f, 0.26f);
        public Color ambientEquator = new(0.12f, 0.11f, 0.12f);
        public Color ambientGround = new(0.06f, 0.05f, 0.05f);
        [Tooltip("The sky behind the map (a skybox material). Empty leaves the scene's sky as it is.")]
        public Material sky;
        [Tooltip("The scene's moonlight (the one directional light) is set to this colour and intensity on this map.")]
        public Color moonColor = new(0.62f, 0.7f, 0.95f);
        [Min(0f)] public float moonIntensity = 0.35f;

        static readonly List<MM_MapSite> sites = new();

        /// <summary>The map being played (the Mansion until a map is shown).</summary>
        public static MM_MapId Current { get; private set; } = MM_MapId.Mansion;

        /// <summary>Raised after <see cref="Show"/> switched maps (not when the map was already showing).</summary>
        public static event Action<MM_MapId> Shown;

        void Awake() {
            if (!sites.Contains(this))
                sites.Add(this);
        }

        void OnDestroy() => sites.Remove(this);

        /// <summary>
        /// Every map root in the loaded scenes, active or not. Inactive roots never ran Awake, so the scene is
        /// searched once when a root is missing from the list.
        /// </summary>
        static IReadOnlyList<MM_MapSite> Sites() {
            sites.RemoveAll(site => site == null);
            if (sites.Count < MM_Maps.Count)
                foreach (MM_MapSite site in FindObjectsByType<MM_MapSite>(FindObjectsInactive.Include))
                    if (!sites.Contains(site))
                        sites.Add(site);
            return sites;
        }

        /// <summary>The root that holds <paramref name="map"/>, or null when the scene has none.</summary>
        public static MM_MapSite Find(MM_MapId map) {
            foreach (MM_MapSite site in Sites())
                if (site.id == map)
                    return site;
            return null;
        }

        /// <summary>
        /// Makes <paramref name="map"/> the one being played: its root on, every other map's off, and its night
        /// applied. Returns false (and changes nothing) when the scene has no root for it.
        /// </summary>
        public static bool Show(MM_MapId map) {
            MM_MapSite target = Find(map);
            if (target == null) {
                Debug.LogWarning($"[MM] The scene has no root for map {map}; staying on {Current}.");
                return false;
            }
            bool changed = map != Current || !target.gameObject.activeSelf;
            foreach (MM_MapSite site in Sites())
                if (site.gameObject.activeSelf != (site == target))
                    site.gameObject.SetActive(site == target);
            target.ApplyNight();
            Current = map;
            if (changed)
                Shown?.Invoke(map);
            return true;
        }

        /// <summary>Puts this map's fog, ambient light, sky and moon into the scene's render settings.</summary>
        public void ApplyNight() {
            RenderSettings.fog = fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            if (sky != null)
                RenderSettings.skybox = sky;
            Light moon = RenderSettings.sun != null ? RenderSettings.sun : FindMoon();
            if (moon != null) {
                moon.color = moonColor;
                moon.intensity = moonIntensity;
            }
        }

        static Light FindMoon() {
            foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (light.type == LightType.Directional)
                    return light;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() {
            sites.Clear();
            Current = MM_MapId.Mansion;
            Shown = null;
        }
    }
}
