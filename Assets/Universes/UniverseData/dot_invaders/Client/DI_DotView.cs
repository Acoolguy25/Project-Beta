using System;
using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// One moving troop: follows the server's snapshots and glows in its team colour. A shop skin can
    /// add a trail behind it and change its silhouette; both are chosen by <see cref="SetSkin"/>. While its
    /// team's Blitz runs a troop without a trail skin streaks (<see cref="SetBlitz"/>). Inside a warp gate the
    /// troop is hidden and reappears at the far gate without sliding or trailing across the board.
    /// </summary>
    public sealed class DI_DotView : MonoBehaviour {
#if !UNITY_SERVER
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Emission as a multiple of the team colour; above 1 blooms. Needs _EMISSION on the material (DI_Authoring).")]
        [SerializeField, Min(0f)] float glow = 1.8f;

        /// <summary>The look of one shape skin: a mesh and how it sits on the troop's body.</summary>
        [Serializable]
        public struct ShapeVariant {
            public string id;
            public Mesh mesh;
            public Vector3 scale;
            public Vector3 euler;
        }

        [Header("Skins (filled by DI_Authoring)")]
        [Tooltip("The body mesh, swapped for a shape skin.")]
        [SerializeField] MeshFilter body;
        [SerializeField] TrailRenderer trail;
        [SerializeField] List<ShapeVariant> shapes = new();
        [Tooltip("Trail width as a share of the troop's size.")]
        [SerializeField, Min(0.01f)] float trailWidth = 2.2f;
        [Tooltip("Seconds of path the Blitz streak shows on a troop that wears no trail skin.")]
        [SerializeField, Min(0.01f)] float blitzStreakSeconds = 0.35f;
        [Tooltip("Width of the Blitz streak as a share of the troop's size (thinner than a skin trail: it reads as speed, not a skin).")]
        [SerializeField, Min(0.01f)] float blitzStreakWidth = 1.3f;
        // How far along the trail (0 head, 1 tail) the accent colour is reached; it fades out after.
        const float TrailAccentAt = 0.6f;
        // Stretches every skin's trail so it reads at board zoom.
        const float TrailLength = 1.6f;

        // Keep a small snapshot buffer instead of repeatedly easing to each
        // packet, which made troops accelerate and brake ten times a second.
        const double InterpolationDelay = 0.15;
        readonly List<(double time, Vector3 position)> samples = new(4);
        MaterialPropertyBlock colorBlock;
        Renderer dotRenderer;
        Color teamColor = Color.white;
        DI_SkinDefinition trailSkin;
        bool blitzing;
        Mesh defaultMesh;
        Vector3 defaultScale, defaultEuler;

        /// <summary>True while the troop is inside a warp gate (drawn hidden).</summary>
        public bool Warping { get; private set; }

        void Awake() {
            // The body's renderer, never the trail's (a TrailRenderer is a Renderer too).
            dotRenderer = body != null ? body.GetComponent<Renderer>() : GetComponentInChildren<MeshRenderer>();
            colorBlock = new MaterialPropertyBlock();
            if (body != null) {
                defaultMesh = body.sharedMesh;
                defaultScale = body.transform.localScale;
                defaultEuler = body.transform.localEulerAngles;
            }
            if (trail != null)
                trail.emitting = false;
        }

        /// <summary>Dresses the troop in the trail and shape skins its owner equipped (null = the default look).</summary>
        public void SetSkin(DI_SkinDefinition trailSkin, DI_SkinDefinition shapeSkin) {
            this.trailSkin = trailSkin;
            if (trail != null)
                trail.Clear();
            RefreshTrail();
            if (body == null)
                return;
            foreach (ShapeVariant variant in shapes) {
                if (shapeSkin == null || variant.id != shapeSkin.Id)
                    continue;
                body.sharedMesh = variant.mesh;
                body.transform.localScale = variant.scale;
                body.transform.localEulerAngles = variant.euler;
                return;
            }
            body.sharedMesh = defaultMesh;
            body.transform.localScale = defaultScale;
            body.transform.localEulerAngles = defaultEuler;
        }

        /// <summary>Streaks a troop that wears no trail skin while its team's Blitz runs (a trail skin already streaks).</summary>
        public void SetBlitz(bool on) {
            if (on == blitzing)
                return;
            blitzing = on;
            RefreshTrail();
        }

        /// <summary>
        /// Shows the trail the troop should have now: its skin's, else the Blitz streak, else none. Hidden
        /// inside a warp.
        /// </summary>
        void RefreshTrail() {
            if (trail == null)
                return;
            bool streak = trailSkin == null && blitzing;
            trail.emitting = !Warping && (trailSkin != null || streak);
            if (trailSkin != null) {
                trail.time = trailSkin.Seconds * TrailLength;
                trail.widthMultiplier = trailWidth;
            } else if (streak) {
                trail.time = blitzStreakSeconds * TrailLength;
                trail.widthMultiplier = blitzStreakWidth;
            }
            if (trail.emitting)
                PaintTrail();
        }

        /// <summary>The trail fades from the team colour into the skin's accent (white for a Blitz streak), then out.</summary>
        void PaintTrail() {
            Color accent = trailSkin != null ? DI_Skins.TrailAccent(trailSkin, Time.unscaledTime) : Color.white;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(teamColor, 0f), new GradientColorKey(accent, TrailAccentAt) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, TrailAccentAt), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
        }

        public void SetState(Vector3 position, Color color, bool warping = false) {
            bool recolour = color != teamColor;
            teamColor = color;
            if (recolour && trail != null && trail.emitting)
                PaintTrail();
            if (warping != Warping)
                SetWarping(warping, position);
            if (samples.Count == 0) {
                transform.position = position;
            }
            samples.Add((Time.unscaledTimeAsDouble, position));
            if (samples.Count > 8)
                samples.RemoveAt(0);

            if (dotRenderer != null) {
                dotRenderer.GetPropertyBlock(colorBlock);
                colorBlock.SetColor(BaseColorId, color);
                colorBlock.SetColor(ColorId, color);
                colorBlock.SetColor(EmissionColorId, color * glow);
                dotRenderer.SetPropertyBlock(colorBlock);
            }
        }

        /// <summary>
        /// Hides the troop as it enters a warp and shows it again at the exit. Both ends drop the snapshot
        /// buffer and the trail, so the troop never slides or streaks between the two gates.
        /// </summary>
        void SetWarping(bool warping, Vector3 position) {
            Warping = warping;
            samples.Clear();
            transform.position = position;
            if (dotRenderer != null)
                dotRenderer.enabled = !warping;
            if (trail != null)
                trail.Clear();
            RefreshTrail();
        }

        void Update() {
            Interpolate(Time.unscaledTimeAsDouble - InterpolationDelay);
            if (trailSkin is { Prismatic: true })
                PaintTrail();
        }

        void Interpolate(double renderTime) {
            while (samples.Count > 2 && samples[1].time <= renderTime)
                samples.RemoveAt(0);
            if (samples.Count < 2)
                return;
            var from = samples[0];
            var to = samples[1];
            float progress = to.time > from.time ? (float)((renderTime - from.time) / (to.time - from.time)) : 1f;
            transform.position = Vector3.Lerp(from.position, to.position, progress);
        }
#endif
    }
}
