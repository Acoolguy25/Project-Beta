using System.Collections.Generic;
using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Stops drawing another character while the camera is inside or right against it. A bot walking
    /// through you, or the death and result cameras ending up in a robot, filled the screen with the inside
    /// of its mesh (round-4 review). Uses <see cref="Renderer.forceRenderingOff"/>, so it never fights code
    /// that shows or hides a body.
    /// </summary>
    public sealed class CTF_NearCameraHider : MonoBehaviour {
        [Tooltip("A character is hidden while the camera is this close (metres) to its renderers' bounds, or inside them. " +
                 "Small: the bounds are a loose box, so an enemy in knife range must stay visible.")]
        [Min(0f)] public float hideDistance = 0.1f;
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
            float limit = hideDistance * hideDistance;
            GameCharacter own = LocalPlayer.Character != null ? LocalPlayer.Character.GetComponent<GameCharacter>() : null;
            foreach (var character in characters) {
                if (character == null || character == own || !renderers.TryGetValue(character, out Renderer[] parts)) continue;
                bool near = false;
                foreach (var part in parts)
                    if (part != null && part.enabled && part.bounds.SqrDistance(eye) <= limit) { near = true; break; }
                foreach (var part in parts) Hide(part, near);
            }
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
