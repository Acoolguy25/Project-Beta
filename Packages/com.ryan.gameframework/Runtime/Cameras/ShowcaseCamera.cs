using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RyanAssets.Cameras {
    /// <summary>
    /// A slow establishing shot for a result screen: a camera that circles a point (the winners' base, say) in
    /// place of whichever <see cref="CameraController"/> mode is live, so the result cards are not drawn over
    /// whatever wall or crate the player happened to face when the match ended. Each mode is its own camera
    /// (there is no Cinemachine brain), so this one copies the live camera's look and mutes it while showing,
    /// including a mode camera that turns on mid-result (a respawn). The shot also takes the MainCamera tag for
    /// that time, so everything reading <see cref="Camera.main"/> (billboards, confetti, shake) follows it.
    /// <see cref="Hide"/> hands the view and the tag back.
    /// The placement maths is in the static helpers, which the EditMode tests cover.
    /// </summary>
    public sealed class ShowcaseCamera : MonoBehaviour {
        const float FlatEpsilon = 1e-4f;
        const string MainTag = "MainCamera", UntaggedTag = "Untagged";

        [Tooltip("Vertical field of view of the shot (degrees).")]
        [SerializeField, Range(20f, 90f)] float fieldOfView = 50f;
        [Tooltip("Metres from the focus point, along the ground.")]
        [SerializeField, Min(1f)] float distance = 20f;
        [Tooltip("Metres above the focus point the camera sits.")]
        [SerializeField, Min(0f)] float height = 12f;
        [Tooltip("Metres above the focus point the shot looks at; looking above the focus sinks it below result cards in the middle of the screen.")]
        [SerializeField, Range(-5f, 20f)] float lookHeight = 10f;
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
        /// <summary>Reused for <see cref="Camera.GetAllCameras"/>, which fills it without allocating each frame.</summary>
        Camera[] cameraBuffer = new Camera[8];
        Camera shot;
        bool copied, requested;
        Vector3 focus;
        float heading;

        public bool Showing => shot != null && shot.gameObject.activeInHierarchy;

        /// <summary>The shot's own camera (null until the first <see cref="Show"/>).</summary>
        public Camera Shot => shot;

        /// <summary>The heading (degrees about y, 0 along +z) of <paramref name="from"/> flattened; 0 when it is vertical or zero.</summary>
        public static float HeadingOf(Vector3 from) {
            from.y = 0f;
            return from.sqrMagnitude > FlatEpsilon ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
        }

        /// <summary>Where the camera wants to be on its circle: <paramref name="distance"/> out along <paramref name="heading"/> and <paramref name="height"/> up.</summary>
        public static Vector3 OrbitSpot(Vector3 focus, float heading, float distance, float height) =>
            focus + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * distance + Vector3.up * height;

        /// <summary>
        /// Circles <paramref name="point"/>, starting from the side <paramref name="from"/> points to (flattened).
        /// A second call while showing just moves the shot: the live camera is already muted, so its look is
        /// not copied again.
        /// </summary>
        public void Show(Vector3 point, Vector3 from) {
            if (shot == null) Build();
            focus = point;
            heading = HeadingOf(from);
            copied = false;
            requested = true;
            Begin();
        }

        public void Hide() {
            requested = false;
            End();
        }

        void Begin() {
            Place(true);
            shot.gameObject.SetActive(true);
            shot.gameObject.tag = MainTag; // TakeOver skips the shot by reference, so tagging it first is safe
            TakeOver();
        }

        /// <summary>Hands the view and the MainCamera tag back to the cameras it muted.</summary>
        void End() {
            if (shot != null) {
                shot.gameObject.tag = UntaggedTag;
                shot.gameObject.SetActive(false);
            }
            foreach (Camera live in muted) {
                if (live == null) continue;
                // Only MainCamera-tagged cameras are ever muted, so the tag they get back is the one they had.
                live.gameObject.tag = MainTag;
                live.enabled = true;
            }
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
        /// every other enabled main camera, so the scene is drawn once and a mode switching on mid-result cannot
        /// cover the shot. Muted cameras lose the MainCamera tag until <see cref="End"/>.
        /// </summary>
        void TakeOver() {
            if (cameraBuffer.Length < Camera.allCamerasCount) cameraBuffer = new Camera[Camera.allCamerasCount * 2];
            int count = Camera.GetAllCameras(cameraBuffer);
            for (int i = 0; i < count; i++) {
                Camera live = cameraBuffer[i];
                cameraBuffer[i] = null;
                if (live == shot || !live.CompareTag(MainTag)) continue;
                if (!copied) Copy(live);
                live.enabled = false;
                live.gameObject.tag = UntaggedTag;
                muted.Add(live);
            }
        }

        /// <summary>
        /// Takes the live camera's look (sky, culling, post-processing) so the cut does not change the picture.
        /// The renderer index, volume trigger and stack and depth-texture request are deliberately not copied:
        /// the shot is a plain scene view on the default renderer, and the volumes are global in these games.
        /// </summary>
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
            Vector3 spot = PulledIn(look, OrbitSpot(focus, heading, distance, height), ignoreNear, clearance, blockers);
            if (!snap) spot = Vector3.Lerp(shot.transform.position, spot, 1f - Mathf.Exp(-easeSharpness * Time.deltaTime));
            shot.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(look - spot, Vector3.up));
        }

        /// <summary>
        /// <paramref name="spot"/>, or pulled in towards <paramref name="look"/> to just in front of the first
        /// blocker between them, so the shot films the focus rather than the back of a wall. Blockers within
        /// <paramref name="ignoreNear"/> of the look point (the stand being filmed) do not count.
        /// </summary>
        public static Vector3 PulledIn(Vector3 look, Vector3 spot, float ignoreNear, float clearance, LayerMask blockers) {
            Vector3 offset = spot - look;
            float length = offset.magnitude;
            if (length < FlatEpsilon) return spot;
            Vector3 direction = offset / length;
            float near = Mathf.Min(ignoreNear, length);
            return Physics.SphereCast(look + direction * near, clearance, direction, out RaycastHit hit, length - near, blockers, QueryTriggerInteraction.Ignore)
                ? look + direction * (near + hit.distance)
                : spot;
        }

        // A HUD switched off and on mid-result keeps its shot: End hands the view back, Begin takes it again.
        void OnDisable() => End();

        void OnEnable() {
            if (requested && shot != null) Begin();
        }

        void OnDestroy() {
            End();
            if (shot == null) return;
            if (Application.isPlaying) Destroy(shot.gameObject);
            else DestroyImmediate(shot.gameObject);
        }
    }
}
