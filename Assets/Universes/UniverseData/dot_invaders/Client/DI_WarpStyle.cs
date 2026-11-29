using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// How warp gates look the same everywhere: one near-white portal colour that no team colour can be
    /// mistaken for, and a mark shape per pair (dashes, diamonds) so two pairs on one board are told
    /// apart without relying on hue. Used by the gates, their warp line, the gate flashes and the vote picture.
    /// </summary>
    public static class DI_WarpStyle {
        /// <summary>The portal colour: a cool white, apart from every team colour and the neutral bases' grey-white body.</summary>
        public static readonly Color PortalColor = new(0.9f, 0.88f, 1f);

        /// <summary>Distinct mark shapes; pairs beyond this reuse them in turn.</summary>
        public const int MarkShapes = 2;

        /// <summary>Which mark shape pair <paramref name="pairIndex"/> wears (see <see cref="DI_Rules.WarpPairIndex"/>).</summary>
        public static int MarkShape(int pairIndex) => Mathf.Abs(pairIndex) % MarkShapes;
    }
}
