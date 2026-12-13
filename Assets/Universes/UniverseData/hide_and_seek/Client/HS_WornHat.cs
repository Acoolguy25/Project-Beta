using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>
    /// A shop hat on a character's head (made by <see cref="HS_Hats"/>). It marks the hat's renderers, so effects that
    /// hide a body (a blend, the first-person camera) can tell them apart, and switches them between drawn and shadow-only.
    /// </summary>
    public sealed class HS_WornHat : MonoBehaviour {
        public string HatId { get; private set; }
        Renderer[] renderers;
        bool? drawn;

        public void Init(string hatId) {
            HatId = hatId;
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>Draws the hat, or keeps only its shadow (the wearer in first person, a blended hider).</summary>
        public void SetDrawn(bool value) {
            if (drawn == value) return;
            drawn = value;
            foreach (Renderer r in renderers)
                if (r != null) r.shadowCastingMode = value ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        }
    }
}
