using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RyanAssets.Cameras {
    /// <summary>
    /// A slow establishing shot for a result screen: a camera that circles a point (the winners' base, say) and
    /// draws over whichever <see cref="CameraController"/> mode is live (each mode is its own camera, so this one
    /// copies the live camera's settings and renders after it), so the result cards are not drawn over whatever
    /// wall or crate the player happened to face when the match ended. <see cref="Hide"/> hands the view back.
    /// </summary>
    public sealed class ShowcaseCamera : MonoBehaviour {
        [Tooltip("How far above the live camera's depth this one renders (it must draw last to cover it).")]
        [SerializeField, Min(1f)] float depthAbove = 10f;
        [Tooltip("Vertical field of view of the shot (degrees).")]
        [SerializeField, Range(20f, 90f)] float fieldOfView = 50f;
        [Tooltip("Metres from the focus point, along the ground.")]
        [SerializeField, Min(1f)] float distance = 20f;
        [Tooltip("Metres above the focus point the camera sits.")]
        [SerializeField, Min(0f)] float height = 12f;
        [Tooltip("Metres above the focus point the shot looks at; above the focus sinks it below the result cards in the middle of the screen.")]
        [SerializeField] float lookHeight = 5f;
        [Tooltip("How fast the camera circles the focus (degrees per second; 0 holds still).")]
        [SerializeField] float orbitSpeed = 2f;
        [Tooltip("How fast the camera eases in and out when a wall cuts the circle short (higher is snappier).")]
        [SerializeField, Min(0.1f)] float easeSharpness = 3f;
        [Tooltip("Metres the camera keeps from anything between it and the focus.")]
        [SerializeField, Min(0f)] float clearance = 0.6f;
        [Tooltip("Metres around the focus where blockers are ignored (the flag stand or prop being filmed).")]
        [SerializeField, Min(0f)] float ignoreNear = 2.5f;
        [Tooltip("What the camera may not see through.")]
        [SerializeField] LayerMask blockers = Physics.DefaultRaycastLayers;

        Camera shot;
        Vector3 focus;
        float heading;

        public bool Showing => shot != null && shot.gameObject.activeSelf;

        /// <summary>Circles <paramref name="point"/>, starting from the side <paramref name="from"/> points to (flattened).</summary>
        public void Show(Vector3 point, Vector3 from) {
            if (shot == null) Build();
            Copy(Camera.main);
            focus = point;
            from.y = 0f;
            heading = from.sqrMagnitude > 1e-4f ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
            Place(true);
            shot.gameObject.SetActive(true);
        }

        public void Hide() {
            if (shot != null) shot.gameObject.SetActive(false);
        }

        void Build() {
            var holder = new GameObject("ShowcaseShot");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            shot = holder.AddComponent<Camera>();
        }

        /// <summary>Takes the live camera's look (sky, culling, post-processing) so the cut does not change the picture.</summary>
        void Copy(Camera live) {
            if (live == null || live == shot) return;
            shot.CopyFrom(live);
            shot.depth = live.depth + depthAbove;
            shot.fieldOfView = fieldOfView;
            shot.targetTexture = null;
            if (live.TryGetComponent(out UniversalAdditionalCameraData from)) {
                UniversalAdditionalCameraData to = shot.GetUniversalAdditionalCameraData();
                to.renderPostProcessing = from.renderPostProcessing;
                to.antialiasing = from.antialiasing;
                to.renderShadows = from.renderShadows;
                to.volumeLayerMask = from.volumeLayerMask;
            }
        }

        void LateUpdate() {
            if (!Showing) return;
            heading += orbitSpeed * Time.deltaTime;
            Place(false);
        }

        void Place(bool snap) {
            Vector3 look = focus + Vector3.up * lookHeight;
            Vector3 around = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            Vector3 wanted = focus + around * distance + Vector3.up * height;
            // Pull in in front of a wall rather than film its back.
            Vector3 offset = wanted - look;
            Vector3 direction = offset.normalized;
            float near = Mathf.Min(ignoreNear, offset.magnitude);
            if (Physics.SphereCast(look + direction * near, clearance, direction, out RaycastHit hit, offset.magnitude - near, blockers, QueryTriggerInteraction.Ignore))
                wanted = look + direction * (near + hit.distance);
            if (!snap) wanted = Vector3.Lerp(shot.transform.position, wanted, 1f - Mathf.Exp(-easeSharpness * Time.deltaTime));
            shot.transform.SetPositionAndRotation(wanted, Quaternion.LookRotation(look - wanted, Vector3.up));
        }

        void OnDestroy() {
            if (shot != null) Destroy(shot.gameObject);
        }
    }
}
