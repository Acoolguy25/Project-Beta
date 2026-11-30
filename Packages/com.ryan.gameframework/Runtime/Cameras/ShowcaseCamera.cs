using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RyanAssets.Cameras {
    /// <summary>
    /// A slow establishing shot for a result screen: a camera that circles a point (the winners' base, say) in
    /// place of whichever <see cref="CameraController"/> mode is live, so the result cards are not drawn over
    /// whatever wall or crate the player happened to face when the match ended. Each mode is its own camera
    /// (there is no Cinemachine brain), so this one copies the live camera's look and mutes it while showing,
    /// including a mode camera that turns on mid-result (a respawn). <see cref="Hide"/> hands the view back.
    /// The placement maths is in the static helpers, which the EditMode tests cover.
    /// </summary>
    public sealed class ShowcaseCamera : MonoBehaviour {
        const float FlatEpsilon = 1e-4f;

        [Tooltip("Vertical field of view of the shot (degrees).")]
        [SerializeField, Range(20f, 90f)] float fieldOfView = 50f;
        [Tooltip("Metres from the focus point, along the ground.")]
        [SerializeField, Min(1f)] float distance = 20f;
        [Tooltip("Metres above the focus point the camera sits.")]
        [SerializeField, Min(0f)] float height = 12f;
        [Tooltip("Metres above the focus point the shot looks at; looking above the focus sinks it below result cards in the middle of the screen.")]
        [SerializeField, Range(-5f, 20f)] float lookHeight = 8f;
        [Tooltip("How fast the camera circles the focus (degrees per second; 0 holds still, negative turns the other way).")]
        [SerializeField, Range(-30f, 30f)] float orbitSpeed = 2f;
        [Tooltip("How fast the camera eases in and out when a wall cuts the circle short (higher is snappier).")]
        [SerializeField, Min(0.1f)] float easeSharpness = 3f;
        [Tooltip("Metres the camera keeps from anything between it and the focus.")]
        [SerializeField, Min(0f)] float clearance = 0.6f;
        [Tooltip("Metres around the focus where blockers are ignored (the flag stand or prop being filmed).")]
        [SerializeField, Min(0f)] float ignoreNear = 2.5f;
        [Tooltip("What the camera may not see through.")]
        [SerializeField] LayerMask blockers = Physics.DefaultRaycastLayers;

        readonly List<Camera> muted = new();
        Camera shot;
        bool copied;
        Vector3 focus;
        float heading;

        public bool Showing => shot != null && shot.gameObject.activeSelf;

        /// <summary>The heading (degrees about y, 0 along +z) of <paramref name="from"/> flattened; 0 when it is vertical or zero.</summary>
        public static float HeadingOf(Vector3 from) {
            from.y = 0f;
            return from.sqrMagnitude > FlatEpsilon ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
        }

        /// <summary>Where the camera wants to be on its circle: <paramref name="distance"/> out along <paramref name="heading"/> and <paramref name="height"/> up.</summary>
        public static Vector3 OrbitSpot(Vector3 focus, float heading, float distance, float height) =>
            focus + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * distance + Vector3.up * height;

        /// <summary>Circles <paramref name="point"/>, starting from the side <paramref name="from"/> points to (flattened).</summary>
        public void Show(Vector3 point, Vector3 from) {
            if (shot == null) Build();
            focus = point;
            heading = HeadingOf(from);
            copied = false;
            Place(true);
            shot.gameObject.SetActive(true);
            TakeOver();
        }

        public void Hide() {
            if (shot != null) shot.gameObject.SetActive(false);
            foreach (Camera live in muted)
                if (live != null) live.enabled = true;
            muted.Clear();
        }

        void Build() {
            var holder = new GameObject("ShowcaseShot");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            shot = holder.AddComponent<Camera>();
            shot.fieldOfView = fieldOfView;
        }

        /// <summary>
        /// Copies the first live camera it meets (a late joiner may have none at <see cref="Show"/>) and mutes
        /// every live one, so the scene is drawn once and a mode switching on mid-result cannot cover the shot.
        /// </summary>
        void TakeOver() {
            Camera live = Camera.main;
            while (live != null && live != shot) {
                if (!copied) Copy(live);
                live.enabled = false;
                muted.Add(live);
                live = Camera.main;
            }
        }

        /// <summary>Takes the live camera's look (sky, culling, post-processing) so the cut does not change the picture.</summary>
        void Copy(Camera live) {
            shot.CopyFrom(live);
            shot.fieldOfView = fieldOfView;
            shot.targetTexture = null;
            if (live.TryGetComponent(out UniversalAdditionalCameraData from)) {
                UniversalAdditionalCameraData to = shot.GetUniversalAdditionalCameraData();
                to.renderPostProcessing = from.renderPostProcessing;
                to.antialiasing = from.antialiasing;
                to.renderShadows = from.renderShadows;
                to.volumeLayerMask = from.volumeLayerMask;
            }
            copied = true;
        }

        void LateUpdate() {
            if (!Showing) return;
            TakeOver();
            heading += orbitSpeed * Time.deltaTime;
            Place(false);
        }

        void Place(bool snap) {
            Vector3 look = focus + Vector3.up * lookHeight;
            Vector3 wanted = OrbitSpot(focus, heading, distance, height);
            // Pull in in front of a wall rather than film its back.
            Vector3 offset = wanted - look;
            Vector3 direction = offset.normalized;
            float near = Mathf.Min(ignoreNear, offset.magnitude);
            if (Physics.SphereCast(look + direction * near, clearance, direction, out RaycastHit hit, offset.magnitude - near, blockers, QueryTriggerInteraction.Ignore))
                wanted = look + direction * (near + hit.distance);
            if (!snap) wanted = Vector3.Lerp(shot.transform.position, wanted, 1f - Mathf.Exp(-easeSharpness * Time.deltaTime));
            shot.transform.SetPositionAndRotation(wanted, Quaternion.LookRotation(look - wanted, Vector3.up));
        }

        void OnDisable() => Hide();

        void OnDestroy() {
            if (shot != null) Destroy(shot.gameObject);
        }
    }
}
