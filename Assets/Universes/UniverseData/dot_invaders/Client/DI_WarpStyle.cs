using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// The colours that tell warp gate pairs apart: both gates of a pair, their warp line, the flash as
    /// troops step through and the board-vote picture all use the pair's colour, whoever holds the gates.
    /// </summary>
    public static class DI_WarpStyle {
        // A violet and a coral: apart from each other and from the role colours (speed mint, super cyan,
        // factory orange, fortress ice blue, bounty gold).
        static readonly Color[] PairColors = {
            new(0.86f, 0.45f, 1f),
            new(1f, 0.47f, 0.58f),
        };

        /// <summary>The colour of warp pair <paramref name="pairIndex"/> (see <see cref="DI_Rules.WarpPairIndex"/>).</summary>
        public static Color PairColor(int pairIndex) =>
            PairColors[Mathf.Abs(pairIndex) % PairColors.Length];
    }
}
