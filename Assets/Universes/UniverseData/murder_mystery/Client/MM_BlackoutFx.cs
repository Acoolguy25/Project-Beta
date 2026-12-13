using System;
using System.Collections.Generic;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Client {
    /// <summary>
    /// What the blackout (<see cref="MM_Blackout"/>) looks and sounds like on this client: the map's lamps stutter
    /// and die, the moon and the ambient light sink, and a faint cool glow round your own character stands for eyes
    /// getting used to the dark (so you can still find a door, and a glowing knife skin stands out). Glowing lamp
    /// shades and ceiling fittings go dark with their lamps. When the power
    /// comes back the lamps stutter on again and everything is put back exactly as it was. Driven by the seconds
    /// left in each state broadcast, so a player who joins mid-blackout sees it too. Owned and ticked by
    /// <see cref="MM_ClientHUD"/>; its numbers are tunable on the HUD in the Inspector.
    /// </summary>
    [Serializable]
    public sealed class MM_BlackoutFx {
        [Tooltip("Lamps keep this much of their light while the power is out (0 = fully off).")]
        [Range(0f, 1f)] public float lampsLeft = 0.04f;
        [Tooltip("The ambient light keeps this much.")]
        [Range(0f, 1f)] public float ambientLeft = 0.4f;
        [Tooltip("The moon keeps this much.")]
        [Range(0f, 1f)] public float moonLeft = 0.55f;
        [Tooltip("Seconds the lamps stutter before they die, and again before they come back.")]
        [Min(0f)] public float flickerOutSeconds = 0.9f;
        [Min(0f)] public float flickerOnSeconds = 0.6f;
        [Tooltip("Flicker steps per second while the lamps stutter.")]
        [Min(1f)] public float flickerRate = 14f;
        [Tooltip("The glow round your own character in the dark: colour, intensity, range (metres) and height over the feet.")]
        public Color eyesColor = new(0.55f, 0.65f, 0.95f);
        [Min(0f)] public float eyesIntensity = 18f;
        [Min(0f)] public float eyesRange = 16f;
        [Min(0f)] public float eyesHeight = 4f;
        [Tooltip("Seconds the glow takes to fade in once the lamps are out.")]
        [Min(0.01f)] public float eyesFadeSeconds = 2.5f;
        public SfxSound powerDownSound = new(), powerUpSound = new();
        [Range(0f, 1f)] public float volume = 0.8f;

        enum Stage { Lit, FlickeringOut, Dark, FlickeringOn }

        readonly struct SavedLight {
            public readonly Light light;
            public readonly float intensity;
            public SavedLight(Light light) {
                this.light = light;
                intensity = light.intensity;
            }
        }

        readonly List<SavedLight> lamps = new();
        // Lamp shades and ceiling fittings glow through their material's emission; they go dark with a property
        // block on the renderer (never the shared material, which is an asset).
        readonly List<Renderer> glowing = new();
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock darkGlow;
        bool glowShown = true;
        Stage stage = Stage.Lit;
        float stageStartedAt;
        Color ambientSky, ambientEquator, ambientGround;
        Light moon;
        float moonIntensity;
        Light eyes;
        float eyesSince;

        public bool Dark => stage != Stage.Lit;

        /// <summary>Per frame: <paramref name="darkSeconds"/> is the blackout time left (0 = lights on); <paramref name="follow"/> is your character, if any.</summary>
        public void Tick(float darkSeconds, Transform follow) {
            float now = Time.unscaledTime;
            bool wantDark = darkSeconds > 0f;
            switch (stage) {
                case Stage.Lit when wantDark:
                    GoDark(now);
                    break;
                case Stage.FlickeringOut or Stage.Dark when !wantDark:
                    stage = Stage.FlickeringOn;
                    stageStartedAt = now;
                    GameSfx.Play(powerUpSound, volume);
                    break;
                case Stage.FlickeringOn when wantDark:
                    stage = Stage.Dark;
                    break;
            }
            switch (stage) {
                case Stage.FlickeringOut:
                    SetLamps(Flicker(now) ? 1f : lampsLeft);
                    if (now - stageStartedAt >= flickerOutSeconds) {
                        stage = Stage.Dark;
                        eyesSince = now;
                        SetLamps(lampsLeft);
                    }
                    break;
                case Stage.Dark:
                    SetLamps(lampsLeft);
                    break;
                case Stage.FlickeringOn:
                    SetLamps(Flicker(now) ? 1f : lampsLeft);
                    if (now - stageStartedAt >= flickerOnSeconds)
                        Restore();
                    break;
            }
            UpdateEyes(now, follow);
        }

        /// <summary>Puts every light back at once (round over, map change, HUD going away).</summary>
        public void Restore() {
            if (stage == Stage.Lit)
                return;
            foreach (SavedLight saved in lamps)
                if (saved.light != null)
                    saved.light.intensity = saved.intensity;
            lamps.Clear();
            foreach (Renderer renderer in glowing)
                if (renderer != null)
                    renderer.SetPropertyBlock(null);
            glowing.Clear();
            glowShown = true;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            if (moon != null)
                moon.intensity = moonIntensity;
            moon = null;
            if (eyes != null)
                eyes.enabled = false;
            stage = Stage.Lit;
        }

        /// <summary>Destroys the glow light (the HUD is going away).</summary>
        public void Dispose() {
            Restore();
            if (eyes != null)
                UnityEngine.Object.Destroy(eyes.gameObject);
            eyes = null;
        }

        void GoDark(float now) {
            lamps.Clear();
            MM_MapSite site = MM_MapSite.Find(MM_MapSite.Current);
            glowing.Clear();
            if (site != null) {
                foreach (Light light in site.GetComponentsInChildren<Light>())
                    if (light.type is LightType.Point or LightType.Spot)
                        lamps.Add(new SavedLight(light));
                foreach (Renderer renderer in site.GetComponentsInChildren<Renderer>())
                    if (!renderer.HasPropertyBlock() && Glows(renderer))
                        glowing.Add(renderer);
            }
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = ambientSky * ambientLeft;
            RenderSettings.ambientEquatorColor = ambientEquator * ambientLeft;
            RenderSettings.ambientGroundColor = ambientGround * ambientLeft;
            moon = RenderSettings.sun;
            if (moon != null) {
                moonIntensity = moon.intensity;
                moon.intensity = moonIntensity * moonLeft;
            }
            stage = Stage.FlickeringOut;
            stageStartedAt = now;
            GameSfx.Play(powerDownSound, volume);
        }

        void SetLamps(float share) {
            foreach (SavedLight saved in lamps)
                if (saved.light != null)
                    saved.light.intensity = saved.intensity * share;
            // A glowing shade is either lit or not: it follows the flicker, and is dark once the lamps are.
            bool glow = share >= 1f;
            if (glow == glowShown)
                return;
            glowShown = glow;
            darkGlow ??= new MaterialPropertyBlock();
            darkGlow.SetColor(EmissionColor, Color.black);
            foreach (Renderer renderer in glowing)
                if (renderer != null)
                    renderer.SetPropertyBlock(glow ? null : darkGlow);
        }

        /// <summary>Whether a renderer draws a lamp's glow: a material with emission switched on and a colour that is not black.</summary>
        static bool Glows(Renderer renderer) {
            if (renderer is ParticleSystemRenderer or TrailRenderer or LineRenderer)
                return false;
            foreach (Material material in renderer.sharedMaterials)
                if (material != null && material.IsKeywordEnabled("_EMISSION") && material.HasProperty(EmissionColor)
                    && material.GetColor(EmissionColor).maxColorComponent > 0.05f)
                    return true;
            return false;
        }

        /// <summary>A stutter that is mostly off towards the end of the flicker (a dying lamp), on/off in steps.</summary>
        bool Flicker(float now) {
            int step = Mathf.FloorToInt(now * flickerRate);
            // A cheap hash of the step: the same pattern for every lamp, like one circuit browning out.
            float noise = Mathf.Repeat(Mathf.Sin(step * 12.9898f) * 43758.547f, 1f);
            float progress = Mathf.Clamp01((now - stageStartedAt) / Mathf.Max(0.01f, stage == Stage.FlickeringOut ? flickerOutSeconds : flickerOnSeconds));
            float onChance = stage == Stage.FlickeringOut ? 1f - progress : progress;
            return noise < onChance;
        }

        void UpdateEyes(float now, Transform follow) {
            bool want = stage == Stage.Dark && follow != null && eyesIntensity > 0f;
            if (!want) {
                if (eyes != null)
                    eyes.enabled = false;
                return;
            }
            if (eyes == null) {
                GameObject go = new("MM_BlackoutEyes");
                eyes = go.AddComponent<Light>();
                eyes.type = LightType.Point;
                eyes.shadows = LightShadows.None;
                eyes.renderMode = LightRenderMode.ForcePixel;
            }
            eyes.enabled = true;
            eyes.color = eyesColor;
            eyes.range = eyesRange;
            eyes.intensity = eyesIntensity * Mathf.SmoothStep(0f, 1f, (now - eyesSince) / eyesFadeSeconds);
            eyes.transform.position = follow.position + Vector3.up * eyesHeight;
        }
    }
}
