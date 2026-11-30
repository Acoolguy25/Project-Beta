using RyanAssets.GameFeel;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// Transient encounter presentation: the priest's face, a sting, a camera jolt, and a burst of
    /// chromatic aberration and vignette from <see cref="lensVolume"/> that then eases away so the
    /// view recovers cleanly. No input capture or gameplay time changes.
    /// </summary>
    public sealed class CH_Jumpscare : MonoBehaviour {
        [System.Serializable]
        public struct Encounter {
            public CH_ScareKind kind;
            [Min(0.1f)] public float seconds;
            [Range(0.25f, 3f)] public float stingPitch;
            [Range(0f, 1f)] public float shake;
            [Min(0f)] public float shakeSeconds;
            [Tooltip("Peak weight of the lens volume (chromatic aberration and vignette).")]
            [Range(0f, 1f)] public float lens;
            [Tooltip("Colour the face is multiplied by, so a catch does not look like a warning.")]
            public Color tint;
            [Tooltip("How close the face is cropped (1 = the full portrait).")]
            [Range(1f, 2f)] public float zoom;
        }

        public CanvasGroup overlay;
        public RectTransform face;
        [Tooltip("The face picture, tinted per encounter.")]
        public UnityEngine.UI.Graphic picture;
        public AudioSource sting;
        [Tooltip("Global volume with the scare's chromatic aberration and vignette. Its weight is animated from 0.")]
        public Volume lensVolume;
        [Tooltip("How each kind of scare looks; a kind with no entry uses the first.")]
        public Encounter[] encounters = {
            new() { kind = CH_ScareKind.Warning, seconds = 1.1f, stingPitch = 0.85f, shake = 0.55f, shakeSeconds = 0.45f, lens = 0.8f, tint = Color.white, zoom = 1f },
            // The catch: drowned in red and a little closer; at 1.06 x the 1.22 end scale the mouth still sits inside a 16:9 frame.
            new() { kind = CH_ScareKind.Fatal, seconds = 3.5f, stingPitch = 0.7f, shake = 0.9f, shakeSeconds = 0.7f, lens = 1f, tint = new Color(1f, 0.42f, 0.36f), zoom = 1.06f },
            // You turned round and he was there: a flash, gone before you are sure.
            new() { kind = CH_ScareKind.Apparition, seconds = 0.45f, stingPitch = 1.1f, shake = 0.6f, shakeSeconds = 0.3f, lens = 0.9f, tint = new Color(0.85f, 0.9f, 1f), zoom = 1.12f },
            // The watcher never shows his face.
            new() { kind = CH_ScareKind.Watcher, seconds = 0.1f, stingPitch = 1f, shake = 0f, shakeSeconds = 0f, lens = 0f, tint = Color.clear, zoom = 1f },
            // The bell leaves the altar: the longest, closest, reddest look at him.
            new() { kind = CH_ScareKind.BellGrab, seconds = 2.4f, stingPitch = 0.6f, shake = 1f, shakeSeconds = 0.8f, lens = 1f, tint = new Color(1f, 0.3f, 0.25f), zoom = 1.1f },
            // The wardrobe door is torn off: his face, short and hard, then the view comes back while he stares. Run.
            new() { kind = CH_ScareKind.DraggedOut, seconds = 1.2f, stingPitch = 0.75f, shake = 1f, shakeSeconds = 0.6f, lens = 1f, tint = new Color(1f, 0.55f, 0.5f), zoom = 1.14f },
        };
        [Tooltip("Fraction of the encounter the face stays fully visible before fading.")]
        [Range(0f, 1f)] public float holdFraction = 0.55f;
        [Tooltip("When the lens effect is gone, as a multiple of the encounter's length. It holds at its peak while the face is up, "
            + "so the world comes back through it as the face fades, and eases out after.")]
        [Range(1f, 3f)] public float lensRecoveryFraction = 1.6f;
        [Tooltip("Scale of the full-screen face when it appears and when it starts to fade: it lunges at the camera.")]
        [SerializeField] Vector2 faceScale = new(1f, 1.22f);
        [SerializeField, Min(0f)] float faceWobbleDegrees = 2.5f;
        [SerializeField, Min(0f)] float faceWobbleSpeed = 7f;

        int lastSequence;
        float started = -100, duration, lensPeak, zoom = 1f;
        public int PlayedCount { get; private set; }
        public bool Playing => Time.unscaledTime - started < duration;

        public void ResetNight() {
            lastSequence = 0;
            started = -100;
            Clear();
        }

        /// <summary>Plays the face for <paramref name="kind"/>. <paramref name="force"/> plays a client-side scare (an apparition) outside the server's sequence.</summary>
        public void Play(int sequence, CH_ScareKind kind, bool force = false) {
            if (overlay == null || (!force && sequence <= lastSequence)) return;
            if (!force) lastSequence = sequence;
            // A catch, the bell or a drag-out may replace a warning; warnings never restart an active scare.
            if (kind is not (CH_ScareKind.Fatal or CH_ScareKind.BellGrab or CH_ScareKind.DraggedOut) && Playing) return;
            if (encounters == null || encounters.Length == 0) return;
            Encounter encounter = EncounterFor(kind);
            PlayedCount++;
            started = Time.unscaledTime;
            duration = encounter.seconds;
            lensPeak = encounter.lens;
            zoom = Mathf.Max(1f, encounter.zoom);
            if (picture != null) picture.color = encounter.tint;
            overlay.alpha = 1;
            if (sting != null) { sting.pitch = encounter.stingPitch; sting.Play(); }
            CameraShake.Kick(encounter.shake, encounter.shakeSeconds);
        }

        Encounter EncounterFor(CH_ScareKind kind) {
            foreach (Encounter candidate in encounters) if (candidate.kind == kind) return candidate;
            return encounters[0];
        }

        void Update() {
            if (overlay == null) return;
            float t = (Time.unscaledTime - started) / Mathf.Max(0.01f, duration);
            if (t >= lensRecoveryFraction) {
                if (started > 0f) Clear();
                started = -100f;
                return;
            }
            // One sudden appearance and a fade, without repeated flashes.
            overlay.alpha = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(holdFraction, 1f, t));
            face.localScale = Vector3.one * (zoom * Mathf.Lerp(faceScale.x, faceScale.y, Mathf.Sqrt(Mathf.Clamp01(t))));
            face.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * faceWobbleSpeed) * faceWobbleDegrees);
            if (lensVolume != null)
                lensVolume.weight = lensPeak * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(holdFraction, lensRecoveryFraction, t)));
        }

        /// <summary>Back to a clean view: no face, no sting, no lens effect.</summary>
        void Clear() {
            if (overlay != null) overlay.alpha = 0;
            if (sting != null && sting.isPlaying) sting.Stop();
            if (lensVolume != null) lensVolume.weight = 0f;
        }

        void OnDisable() => Clear();
    }
}
