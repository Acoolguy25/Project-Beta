using RyanAssets.GameFeel;
using RyanAssets.Rounds;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Draws every plot owner's equipped trail (a <see cref="TY_Cosmetics"/> entry) behind their feet. One effect per
    /// plot, restarted when the owner's trail or character changes (a respawn makes a new character).
    /// Added and fed by <see cref="TY_ClientController"/>.
    /// </summary>
    public sealed class TY_TrailFollowers : MonoBehaviour {
        [Tooltip("Height above the feet where the trail is emitted.")]
        [Min(0f)] public float height = 0.35f;

        sealed class Slot {
            public int ownerId = -2, trail;
            public Transform target;
            public FxHandle fx;
        }

        Slot[] slots;

        public void Setup(int plotCount) {
            slots = new Slot[plotCount];
            for (int i = 0; i < slots.Length; i++) slots[i] = new Slot();
        }

        /// <summary>Plot <paramref name="plot"/>'s owner (-1: none) wears trail <paramref name="trail"/> (0: none).</summary>
        public void Set(int plot, int ownerId, int trail) {
            if (slots == null || plot < 0 || plot >= slots.Length) return;
            Slot s = slots[plot];
            if (ownerId < 0) trail = 0;
            if (s.ownerId == ownerId && s.trail == trail) return;
            Stop(s);
            s.ownerId = ownerId;
            s.trail = trail;
        }

        void LateUpdate() {
            if (slots == null) return;
            foreach (Slot s in slots) {
                if (!TY_Cosmetics.HasTrail(s.trail)) continue;
                var owner = CharacterLookup.ByClientId(s.ownerId);
                Transform body = owner != null && !owner.IsDead ? owner.transform : null;
                if (body != s.target || (body != null && !s.fx.IsPlaying)) {
                    Stop(s);
                    s.target = body;
                    if (body != null) {
                        TY_Trail trail = TY_Cosmetics.Trail(s.trail);
                        FxKind kind = trail.style == TY_TrailStyle.Confetti ? FxKind.Confetti : FxKind.Trail;
                        s.fx = GameFx.Attach(kind, body, Vector3.up * height, trail.tint, trail.scale);
                    }
                }
            }
        }

        static void Stop(Slot s) {
            s.fx.Stop(true);
            s.fx = default;
            s.target = null;
        }

        void OnDestroy() {
            if (slots != null) foreach (Slot s in slots) s.fx.Stop(true);
        }
    }
}
