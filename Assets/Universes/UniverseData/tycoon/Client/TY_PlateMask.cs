using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Hides the plated world labels of built items (a dropper's "$4/s", an upgrader's "x1.5", a landmark's name) while
    /// they would show behind or between the HUD's panels, so no plate draws half under the leaderboard or the wallet.
    /// A plate is a "Sign" with a "Back" sprite (see TY_Authoring.DarkSign); the pads' own tags are handled by
    /// <see cref="TY_BuildPreview"/>.
    /// </summary>
    public sealed class TY_PlateMask : MonoBehaviour {
        [Tooltip("Seconds between checks of every plate against the HUD (plates move only with the camera).")]
        [SerializeField, Min(0.02f)] float checkSeconds = 0.1f;

        sealed class Plate {
            public GameObject owner;
            public SpriteRenderer back;
            public Renderer[] renderers;
            public bool hidden;
        }

        readonly List<Plate> plates = new();
        TY_HudMask hud;
        float checkAt;

        public void Setup(TY_HudMask hudMask) => hud = hudMask;

        /// <summary>Starts watching the plates of a built item (it is dropped by itself once destroyed).</summary>
        public void Track(GameObject item) {
            foreach (Transform child in item.GetComponentsInChildren<Transform>(true)) {
                if (child.name != "Sign") continue;
                Transform back = child.Find("Back");
                if (back == null || !back.TryGetComponent(out SpriteRenderer sprite)) continue;
                plates.Add(new Plate { owner = item, back = sprite, renderers = child.GetComponentsInChildren<Renderer>(true) });
            }
        }

        void LateUpdate() {
            if (hud == null || Time.unscaledTime < checkAt) return;
            checkAt = Time.unscaledTime + checkSeconds;
            Camera view = Camera.main;
            for (int i = plates.Count - 1; i >= 0; i--) {
                Plate plate = plates[i];
                if (plate.owner == null || plate.back == null) { plates.RemoveAt(i); continue; }
                bool hide = view != null && TY_HudMask.ScreenRect(view, plate.back, out Rect rect) && hud.Covers(rect);
                if (hide == plate.hidden) continue;
                plate.hidden = hide;
                foreach (Renderer renderer in plate.renderers)
                    if (renderer != null) renderer.enabled = !hide;
            }
        }
    }
}
