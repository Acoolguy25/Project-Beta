using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Keeps post-processing on for the main camera while the tycoon is shown, so the scene's grade (the "Post" volume
    /// in tycoon_start) applies; the shared camera renders without post effects otherwise. Gives it back when removed.
    /// </summary>
    public sealed class TY_CameraPost : MonoBehaviour {
        Camera bound;
        UniversalAdditionalCameraData data;
        bool forced;

        void LateUpdate() {
            Camera main = Camera.main;
            if (main != bound) {
                Release();
                bound = main;
                data = main != null ? main.GetUniversalAdditionalCameraData() : null;
            }
            // Checked every frame: the game-feel kit's mood blender turns it off again when a mood it forced on ends.
            if (data != null && !data.renderPostProcessing) {
                data.renderPostProcessing = true;
                forced = true;
            }
        }

        void OnDestroy() => Release();

        void Release() {
            if (forced && data != null) data.renderPostProcessing = false;
            forced = false;
            data = null;
            bound = null;
        }
    }
}
