using Unity.Cinemachine;
using UnityEngine;

namespace RyanAssets.Cameras {
    /// <summary>
    /// A slow establishing shot for a result screen: a high-priority Cinemachine camera that circles a point
    /// (the winners' base, say) and takes the view from whichever <see cref="CameraController"/> mode is live,
    /// so the result cards are not drawn over whatever wall or crate the player happened to face when the
    /// match ended. <see cref="Hide"/> hands the view back with the brain's usual blend.
    /// </summary>
    public sealed class ShowcaseCamera : MonoBehaviour {
        [Tooltip("Cinemachine priority while showing; above every gameplay camera mode (they use the default 0).")]
        [SerializeField] int priority = 100;
        [Tooltip("Vertical field of view of the shot (degrees).")]
        [SerializeField, Range(20f, 90f)] float fieldOfView = 50f;
        [Tooltip("Metres from the focus point, along the ground.")]
        [SerializeField, Min(1f)] float distance = 16f;
        [Tooltip("Metres above the focus point the camera sits.")]
        [SerializeField, Min(0f)] float height = 7f;
        [Tooltip("Metres above the focus point the shot looks at.")]
        [SerializeField] float lookHeight = 1.5f;
        [Tooltip("How fast the camera circles the focus (degrees per second; 0 holds still).")]
        [SerializeField] float orbitSpeed = 3f;
        [Tooltip("Metres the camera keeps from anything between it and the focus.")]
        [SerializeField, Min(0f)] float clearance = 0.6f;
        [Tooltip("Metres around the focus where blockers are ignored (the flag stand or prop being filmed).")]
        [SerializeField, Min(0f)] float ignoreNear = 2.5f;
        [Tooltip("What the camera may not see through.")]
        [SerializeField] LayerMask blockers = Physics.DefaultRaycastLayers;

        CinemachineCamera shot;
        Vector3 focus;
        float heading;

        public bool Showing => shot != null && shot.gameObject.activeSelf;

        /// <summary>Circles <paramref name="point"/>, starting from the side <paramref name="from"/> points to (flattened).</summary>
        public void Show(Vector3 point, Vector3 from) {
            if (shot == null) Build();
            focus = point;
            from.y = 0f;
            heading = from.sqrMagnitude > 1e-4f ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
            Place();
            shot.gameObject.SetActive(true);
        }

        public void Hide() {
            if (shot != null) shot.gameObject.SetActive(false);
        }

        void Build() {
            var holder = new GameObject("ShowcaseShot");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            shot = holder.AddComponent<CinemachineCamera>();
            shot.Priority = priority;
            LensSettings lens = shot.Lens;
            lens.FieldOfView = fieldOfView;
            shot.Lens = lens;
        }

        void LateUpdate() {
            if (!Showing) return;
            heading += orbitSpeed * Time.deltaTime;
            Place();
        }

        void Place() {
            Vector3 look = focus + Vector3.up * lookHeight;
            Vector3 around = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            Vector3 wanted = focus + around * distance + Vector3.up * height;
            // Pull in in front of a wall rather than film its back.
            Vector3 offset = wanted - look;
            Vector3 direction = offset.normalized;
            float near = Mathf.Min(ignoreNear, offset.magnitude);
            if (Physics.SphereCast(look + direction * near, clearance, direction, out RaycastHit hit, offset.magnitude - near, blockers, QueryTriggerInteraction.Ignore))
                wanted = look + direction * (near + hit.distance);
            shot.transform.SetPositionAndRotation(wanted, Quaternion.LookRotation(look - wanted, Vector3.up));
        }

        void OnDestroy() {
            if (shot != null) Destroy(shot.gameObject);
        }
    }
}
