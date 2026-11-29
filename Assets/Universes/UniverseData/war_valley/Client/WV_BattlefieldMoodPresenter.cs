using System;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// Paints the scene's fog, ambient light and sun with the active map's <see cref="WV_BattlefieldMood"/>, so each
    /// battlefield keeps its own weather although they share one scene. The settings belong to the
    /// War Valley scene, so they go away with it; nothing needs restoring when the commander leaves.
    /// </summary>
    public sealed class WV_BattlefieldMoodPresenter : IDisposable {
        public WV_BattlefieldMoodPresenter() {
            WV_Battlefield.ActiveChanged += Apply;
            if (WV_Battlefield.Active != null)
                Apply(WV_Battlefield.Active);
        }

        public void Dispose() => WV_Battlefield.ActiveChanged -= Apply;

        static void Apply(WV_Battlefield battlefield) {
            WV_BattlefieldMood mood = battlefield.Mood;
            RenderSettings.fogColor = mood.fogColor;
            RenderSettings.fogStartDistance = mood.fogStart;
            RenderSettings.fogEndDistance = Mathf.Max(mood.fogStart + 1f, mood.fogEnd);
            RenderSettings.ambientSkyColor = mood.ambientSky;
            RenderSettings.ambientEquatorColor = mood.ambientEquator;
            RenderSettings.ambientGroundColor = mood.ambientGround;
            Light sun = RenderSettings.sun;
            if (sun == null)
                return;
            sun.color = mood.sunColor;
            sun.intensity = mood.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(mood.sunEuler);
        }
    }
}
