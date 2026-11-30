using RyanAssets.Characters.Client;
using RyanAssets.Cameras;
using RyanAssets.Characters.Shared;
using RyanAssets.GameFeel;
using RyanAssets.Platformer;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Universes.UniverseData.obby.Client {
    /// <summary>
    /// How speed and impacts feel for the local player in Sky Obby: the camera widens its field of view
    /// (the kit's <see cref="CameraFov"/>) and speed lines streak in when they move fast (springs, boost
    /// pads, long drops), with an instant kick when a pad launches them, and a whoosh plays as they drop
    /// past the point of no return.
    /// Hard-landing camera shake comes from the kit's character feel; respawn teleports are reported
    /// to it so arriving on a checkpoint never shakes. Also turns on post-processing for the main camera while the obby is shown, since the
    /// shared camera renders without it and the obby's grade lives in a Volume.
    /// Everything is restored when this component is disabled.
    /// </summary>
    public sealed class OB_PlayerFeel : MonoBehaviour {
        [Header("Post-processing")]
        [Tooltip("Turn on post-processing for the main camera while the obby is shown (its Volume does nothing otherwise).")]
        public bool enablePostProcessing = true;

        [Header("Camera")]
        [Tooltip("Pitch (degrees above the horizon) the follow camera starts at when the player's robot appears. The shared camera starts almost straight down, which hides the jumps ahead; an obby reads best from behind and a little above. Applied only while the camera is steeper than startPitchAbove, so a player's own choice is kept.")]
        [Range(-10f, 85f)] public float startPitch = 24f;
        [Range(0f, 90f)] public float startPitchAbove = 60f;

        [Tooltip("After a respawn on a checkpoint pad, turn the racer and the camera to face the way on (a fall otherwise " +
                 "leaves you looking back at the gap you fell through).")]
        public bool faceCourseOnRespawn = true;
        [Tooltip("Camera pitch (degrees above the racer) after such a respawn: low, so the stage ahead and the pad's \"?\" block " +
                 "sit mid-screen rather than up under the top HUD, as they do from the start pitch.")]
        [Range(-10f, 60f)] public float respawnPitch = 6f;
        [Tooltip("Seconds a newly spawned robot keeps trying to face the course while the course or the camera is not ready yet.")]
        [Min(0f)] public float faceRetrySeconds = 3f;

        [Header("Speed")]
        [Tooltip("Speeds (m/s) where the speed effects start and reach full strength. Start above the dash's top speed (walk x 1.9, 19 m/s): the dash brings its own FOV kick and speed lines, so only launches and long falls add these.")]
        public Vector2 speedRange = new(22f, 34f);
        [Tooltip("Extra field of view (degrees) at full speed.")]
        [Range(0f, 30f)] public float fovKick = 10f;
        [Tooltip("Speed line intensity (0..1) at full speed.")]
        [Range(0f, 1f)] public float speedLines = 0.75f;
        [Tooltip("Seconds the effects take to build up.")]
        [Min(0.01f)] public float attackSeconds = 0.12f;
        [Tooltip("Seconds the effects take to fade after slowing down.")]
        [Min(0.01f)] public float releaseSeconds = 0.5f;

        [Tooltip("Speed effect strength (0..1) a launch pad kicks in at once, before the speed itself builds up.")]
        [Range(0f, 1f)] public float launchKick = 0.6f;
        [Tooltip("Extra field of view (degrees) the kit's camera kicks in when a pad launches you.")]
        [Range(0f, 20f)] public float launchFovKick = 6f;

        [Header("Falling off")]
        public OB_Cue fallSound = new(SfxCue.Whoosh, 0.9f, 0.7f);
        [Tooltip("The whoosh plays this many metres above the height where the server sends a falling player back.")]
        [Min(0f)] public float fallWarningHeight = 7f;
        [Tooltip("Smallest downward speed (m/s) that counts as falling off.")]
        [Min(0f)] public float fallWarningSpeed = 8f;

        /// <summary>World height below which the server returns the local player to their checkpoint.</summary>
        public float KillHeight { get; set; } = float.NegativeInfinity;

        CharacterMovement player;
        OB_Course course;
        // Course facing at each stage's respawn point, for the layout with this seed.
        float[] facings;
        int facingsSeed;
        ThirdPersonController view;
        float faceUntil;
        bool fallWarned;
        float intensity, shownLines;

        Camera mainCamera;
        UniversalAdditionalCameraData cameraData;
        bool forcedPostProcessing;
        float shownBoost;

        void OnEnable() {
            LocalCharacter.Teleported += OnTeleported;
            LaunchPad.Launched += OnLaunched;
        }

        void OnDisable() {
            LocalCharacter.Teleported -= OnTeleported;
            LaunchPad.Launched -= OnLaunched;
            ReleaseCamera();
            intensity = 0f;
            if (shownLines > 0f) ScreenFx.SetSpeedLines(0f);
            shownLines = 0f;
            if (shownBoost > 0f) CameraFov.SetBoostDegrees(0f);
            shownBoost = 0f;
        }

        void Update() {
            TrackPlayer();
            UpdateSpeed();
        }

        void LateUpdate() => BindCamera();

        // ---------------------------------------------------------------- local player
        void TrackPlayer() {
            var local = CharacterMovement.Local;
            if (local != player) {
                player = local;
                fallWarned = false;
                if (player != null) {
                    FramePlayer();
                    // A new race spawns a new robot rather than teleporting the old one: it faces the course too, or the
                    // camera keeps the yaw it had at the last finish line. The course or the camera may not be ready on the
                    // robot's first frame, so this retries for a moment.
                    FaceCourseSoon();
                }
            }
            if (player == null || player.Body == null) return;
            if (faceUntil > 0f) {
                // Off any pad by the end of the window, the camera at least goes behind the racer.
                bool last = Time.unscaledTime > faceUntil;
                if (FaceCourse(player.transform, float.NaN, last) || last) faceUntil = 0f;
            }
            if (player.Grounded) {
                fallWarned = false;
            } else if (!fallWarned && player.Body.linearVelocity.y < -fallWarningSpeed && player.Body.position.y < KillHeight + fallWarningHeight) {
                fallWarned = true;
                fallSound.Play();
            }
        }

        /// <summary>
        /// Turns the local racer and the camera to the course over the next moments (as soon as both are ready). The client
        /// calls it when a new race's countdown starts: a pooled robot can come back as the same object, which
        /// <see cref="TrackPlayer"/> would not see as new.
        /// </summary>
        public void FaceCourseSoon() => faceUntil = faceCourseOnRespawn ? Time.unscaledTime + faceRetrySeconds : 0f;

        /// <summary>Tilts the follow camera from the shared top-down start to a view of the course ahead.</summary>
        void FramePlayer() {
            var orbit = FindAnyObjectByType<CinemachineOrbitalFollow>();
            if (orbit == null) return;
            InputAxis pitch = orbit.VerticalAxis;
            if (pitch.Value <= startPitchAbove) return;
            pitch.Value = pitch.ClampValue(startPitch);
            orbit.VerticalAxis = pitch;
        }

        /// <summary>A respawn is not a landing: the kit must not shake the camera when the player arrives.</summary>
        void OnTeleported(LocalCharacter character) {
            if (character == null || LocalPlayer.Character != character) return;
            fallWarned = false;
            CharacterFeel.NotifyTeleported(character);
            if (faceCourseOnRespawn) FaceCourse(character.transform, respawnPitch);
        }

        /// <summary>
        /// Turns a racer standing on a checkpoint or lobby pad, and the camera behind it, to face the way on; <paramref name="pitch"/>
        /// also sets the camera's height (NaN keeps it). Off a pad (or before the course is built) a freshly spawned racer,
        /// <paramref name="orOwnYaw"/>, keeps the facing the server spawned it with and only the camera turns. False while
        /// the camera is not ready, or off a pad otherwise.
        /// </summary>
        bool FaceCourse(Transform racer, float pitch, bool orOwnYaw = false) {
            if (view == null || !view.isActiveAndEnabled) view = ActiveView();
            if (view == null) return false;
            if (!TryCourseHeading(racer.position, out float yaw)) {
                if (!orOwnYaw) return false;
                yaw = racer.eulerAngles.y;
            }
            racer.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (racer.TryGetComponent(out Rigidbody body)) body.rotation = racer.rotation;
            view.FaceHeading(yaw, pitch);
            return true;
        }

        /// <summary>The follow camera in use (other camera rigs in the scene may be disabled).</summary>
        static ThirdPersonController ActiveView() {
            foreach (var candidate in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))
                if (candidate.isActiveAndEnabled) return candidate;
            return null;
        }

        /// <summary>The course's facing at the respawn point <paramref name="position"/> stands on, if it is on one.</summary>
        bool TryCourseHeading(Vector3 position, out float yaw) {
            yaw = 0f;
            if (course == null) course = FindAnyObjectByType<OB_Course>();
            var layout = course != null ? course.Layout : null;
            if (layout == null || layout.StageCount == 0) return false;
            if (facings == null || facingsSeed != layout.seed || facings.Length != layout.StageCount) {
                facings = OB_SpawnSlots.Facings(layout, course.courseStart.eulerAngles.y);
                facingsSeed = layout.seed;
            }
            int nearest = -1;
            float best = OB_CourseGenerator.PadSize * OB_CourseGenerator.PadSize;
            for (int s = 0; s < layout.StageCount; s++) {
                float d = Vector3.ProjectOnPlane(layout.stages[s].spawn - position, Vector3.up).sqrMagnitude;
                if (d < best && Mathf.Abs(layout.stages[s].spawn.y - position.y) < 4f) { best = d; nearest = s; }
            }
            if (nearest < 0) return false;
            yaw = facings[nearest];
            return true;
        }

        void OnLaunched(LaunchPad pad, CharacterMovement movement) {
            if (movement != CharacterMovement.Local) return;
            intensity = Mathf.Max(intensity, launchKick);
            CameraFov.Kick(launchFovKick);
        }

        void UpdateSpeed() {
            float speed = player != null && player.Body != null ? player.Body.linearVelocity.magnitude : 0f;
            float target = Mathf.InverseLerp(speedRange.x, speedRange.y, speed);
            float seconds = target > intensity ? attackSeconds : releaseSeconds;
            intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime / seconds);
            float boost = intensity * fovKick;
            if (!Mathf.Approximately(boost, shownBoost)) {
                shownBoost = boost;
                CameraFov.SetBoostDegrees(boost);
            }
            float lines = intensity * speedLines;
            if (Mathf.Approximately(lines, shownLines)) return;
            shownLines = lines;
            ScreenFx.SetSpeedLines(lines);
        }

        // ---------------------------------------------------------------- camera
        /// <summary>Follows the main camera and keeps its post-processing on, restoring it when it is left.</summary>
        void BindCamera() {
            Camera main = Camera.main;
            if (main != mainCamera) {
                ReleaseCamera();
                mainCamera = main;
                cameraData = main != null ? main.GetUniversalAdditionalCameraData() : null;
            }
            // Re-asserted every frame: the kit's mood blender turns post-processing back off when a mood it forced on ends.
            if (enablePostProcessing && cameraData != null && !cameraData.renderPostProcessing) {
                cameraData.renderPostProcessing = true;
                forcedPostProcessing = true;
            }
        }

        void ReleaseCamera() {
            if (forcedPostProcessing && cameraData != null) cameraData.renderPostProcessing = false;
            forcedPostProcessing = false;
            cameraData = null;
            mainCamera = null;
        }
    }
}
