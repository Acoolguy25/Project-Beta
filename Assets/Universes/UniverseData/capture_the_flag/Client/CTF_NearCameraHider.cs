using System.Collections.Generic;
using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Stops drawing another character while the camera is inside or right against it, so the view never fills with the
    /// inside of a robot's mesh (one walking through you, or the death and result cameras ending up in one). Teammates and
    /// bodies on the ground clear the lens from further off: they are never something you need to see that close, while
    /// an enemy at knife range must stay visible. Uses <see cref="Renderer.forceRenderingOff"/>, so it never fights code
    /// that shows or hides a body.
    /// </summary>
    public sealed class CTF_NearCameraHider : MonoBehaviour {
        [Tooltip("A character is hidden while the camera is this close (metres) to its renderers' bounds, or inside them. " +
                 "Small: the bounds are a loose box, so an enemy in knife range must stay visible.")]
        [Min(0f)] public float hideDistance = 0.1f;
        [Tooltip("A living teammate is hidden while the camera is this close (metres) to its renderers' bounds: a squad-mate " +
                 "squeezed against you at the start or on the results view would otherwise fill a side of the screen. Small " +
                 "enough that one walking beside you stays drawn.")]
        [Min(0f)] public float teammateHideDistance = 1f;
        [Tooltip("While you are dead, another body on the ground is hidden while the camera is this close (metres) to its " +
                 "renderers' bounds: the death camera looks down past bodies near yours. In play, a robot you just " +
                 "eliminated keeps falling in view.")]
        [Min(0f)] public float bodyHideDistance = 3f;
        [Tooltip("Seconds between scans for characters that joined or left.")]
        [Min(0.1f)] public float rescanSeconds = 1f;

        readonly List<GameCharacter> characters = new();
        readonly List<Renderer> scratch = new();
        readonly Dictionary<GameCharacter, Renderer[]> renderers = new();
        readonly HashSet<Renderer> hidden = new();
        float nextScan;

        void LateUpdate() {
            Camera cam = Camera.main;
            if (cam == null) return;
            if (Time.unscaledTime >= nextScan) Rescan();
            Vector3 eye = cam.transform.position;
            GameCharacter own = LocalPlayer.Character != null ? LocalPlayer.Character.GetComponent<GameCharacter>() : null;
            foreach (var character in characters) {
                if (character == null || character == own || !renderers.TryGetValue(character, out Renderer[] parts)) continue;
                float distance = HideDistance(character, own);
                float limit = distance * distance;
                bool near = false;
                foreach (var part in parts)
                    if (part != null && part.enabled && part.bounds.SqrDistance(eye) <= limit) { near = true; break; }
                foreach (var part in parts) Hide(part, near);
            }
        }

        /// <summary>How close the camera may come to <paramref name="character"/> before it is hidden.</summary>
        float HideDistance(GameCharacter character, GameCharacter own) {
            bool teammate = own != null && character.Team != null && own.Team != null && character.Team.realTeam == own.Team.realTeam;
            return HideDistanceFor(character.IsDead, teammate, own != null && own.IsDead, hideDistance, teammateHideDistance, bodyHideDistance);
        }

        /// <summary>
        /// The hide distance for a character that is <paramref name="dead"/> and/or a <paramref name="teammate"/>, seen while
        /// you are alive or dead (<paramref name="viewerDead"/>): bodies clear the lens only in the death view.
        /// </summary>
        public static float HideDistanceFor(bool dead, bool teammate, bool viewerDead, float near, float teammateNear, float bodyNear) {
            if (dead && viewerDead) return Mathf.Max(near, bodyNear);
            if (teammate && !dead) return Mathf.Max(near, teammateNear);
            return near;
        }

        void Hide(Renderer part, bool hide) {
            if (part == null || part.forceRenderingOff == hide) return;
            part.forceRenderingOff = hide;
            if (hide) hidden.Add(part);
            else hidden.Remove(part);
        }

        void Rescan() {
            nextScan = Time.unscaledTime + rescanSeconds;
            characters.Clear();
            characters.AddRange(FindObjectsByType<GameCharacter>(FindObjectsSortMode.None));
            renderers.Clear();
            foreach (var character in characters) {
                character.GetComponentsInChildren(true, scratch);
                renderers[character] = scratch.ToArray();
            }
        }

        void OnDisable() {
            foreach (var part in hidden) if (part != null) part.forceRenderingOff = false;
            hidden.Clear();
        }
    }
}
