using System.Collections.Generic;
using RyanAssets.Shared.Declarations;

namespace RyanAssets.Cameras {
    /// <summary>
    /// Which camera mode <see cref="CameraController"/> shows, kept apart so the rule can be tested without a scene.
    /// A lock wins. Otherwise the highest available mode in <see cref="GameCameraType"/> order wins, except that
    /// while the character is dead the modes riding on its living body give way: first person ranks above the
    /// death camera, so it used to stay active and follow the falling ragdoll's head into the floor.
    /// </summary>
    public static class CameraSelection {
        public const int None = -1;

        /// <summary>Modes that show the living character from its own body.</summary>
        public static bool FollowsLivingCharacter(int mode) =>
            mode == (int) GameCameraType.FirstPersonCamera || mode == (int) GameCameraType.ThirdPersonCamera;

        /// <summary>Whether <paramref name="mode"/> may be shown in the character's current state.</summary>
        public static bool Usable(int mode, bool characterDead) => !(characterDead && FollowsLivingCharacter(mode));

        /// <summary>True when <paramref name="lockedMode"/> names one of the <paramref name="modeCount"/> modes.</summary>
        public static bool IsLocked(int lockedMode, int modeCount) => lockedMode >= 0 && lockedMode < modeCount;

        /// <summary>
        /// The mode to show: the locked one if any, else the highest available usable one, else <see cref="None"/>.
        /// </summary>
        public static int Best(IReadOnlyList<bool> available, int lockedMode, bool characterDead) {
            if (IsLocked(lockedMode, available.Count)) return lockedMode;
            for (int mode = available.Count - 1; mode >= 0; mode--)
                if (available[mode] && Usable(mode, characterDead)) return mode;
            return None;
        }

        /// <summary>The highest available usable mode below <paramref name="mode"/> (the fallback when it is turned off).</summary>
        public static int Below(IReadOnlyList<bool> available, int mode, bool characterDead) {
            for (int i = mode - 1; i >= 0; i--)
                if (available[i] && Usable(i, characterDead)) return i;
            return None;
        }
    }
}
