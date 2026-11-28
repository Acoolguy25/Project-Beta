using RyanAssets.Shared.Globals;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// The one reach rule: the server's take, place, hide and station checks and the editor's check that every hiding place
    /// can be used all go through it, so they cannot drift apart.
    /// </summary>
    public static class CH_Reach {
        /// <summary>How far (m) from the eye an investigator can take, place, hide and work a station.</summary>
        public const float Interaction = 3f;
        /// <summary>The server's slack over the client's reach, so a press the client allowed is not refused for lag.</summary>
        public const float Slack = 0.5f;
        /// <summary>Eye height above the feet when a character has no camera (and for authoring checks).</summary>
        public const float EyeHeight = 1.6f;

        /// <summary>What blocks a reach: everything but characters, UI and ignored colliders.</summary>
        public static int Mask => ~LayerMask.GetMask("Character", "LocalCharacter", "UI", "Ignore Raycast");

        /// <summary>From <paramref name="eye"/>, <paramref name="point"/> is within <paramref name="reach"/> (plus <see cref="Slack"/>) with nothing in the way.</summary>
        public static bool Reaches(Vector3 eye, Vector3 point, float reach) =>
            Vector3.Distance(eye, point) <= reach + Slack && WorldInteraction.CanReach(eye, point, reach + Slack, Mask);
    }
}
